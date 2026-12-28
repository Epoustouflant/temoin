using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>
/// Liaison avec OBS par obs-websocket, sur la boucle locale seulement. Se reconnecte seule tant
/// qu'OBS est fermé. Tout ce qui touche <see cref="Suivi"/> et les événements passe par
/// <c>surFilUi</c> : l'interface n'a pas à se soucier des fils.
/// </summary>
public sealed partial class LiaisonObs(Func<ConfigObs> config, Action<Action> surFilUi)
{
    /// <summary>Type de la sortie du tampon ; son nom, lui, est traduit (« Tampon de relecture »).</summary>
    private const string TypeSortieTampon = "replay_buffer";
    private static readonly TimeSpan DureeTamponParDefaut = TimeSpan.FromMinutes(20);

    private readonly ConcurrentDictionary<string, TaskCompletionSource<MessageObs.Reponse>> _attente = new();
    private readonly SemaphoreSlim _envoi = new(1, 1);
    private ClientWebSocket? _ws;
    private int _numero;
    private string? _nomSortieTampon;

    public SuiviObs Suivi { get; } = new();
    /// <summary>Entrée audio suivie comme micro, null si OBS n'en a pas.</summary>
    public string? EntreeMicro { get; private set; }
    /// <summary>Pourquoi la liaison ne se fait pas, null si elle est établie.</summary>
    public string? Probleme { get; private set; } = "OBS pas encore joint";
    public TimeSpan DelaiReconnexion { get; init; } = TimeSpan.FromSeconds(3);
    /// <summary>Dossier où OBS écrit les clips avant leur rangement par jeu, null tant qu'OBS n'est pas joint.</summary>
    public string? DossierClips { get; private set; }

    /// <summary>L'état affiché a changé : redessiner.</summary>
    public event Action? Change;
    /// <summary>OBS a sauvegardé le tampon : chemin du fichier, avant son rangement par le script.</summary>
    public event Action<string>? ClipEnregistre;

    public async Task Executer(CancellationToken arret)
    {
        while (!arret.IsCancellationRequested)
        {
            try
            {
                await Session(arret);
            }
            catch (OperationCanceledException) when (arret.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e) when (e is WebSocketException or IOException or InvalidOperationException
                                           or TimeoutException or OperationCanceledException)
            {
                // OBS fermé ou en train de se fermer : on réessaie plus tard.
            }
            finally
            {
                foreach (var (id, tcs) in _attente)
                {
                    if (_attente.TryRemove(id, out _)) tcs.TrySetCanceled();
                }
                _ws?.Dispose();
                _ws = null;
            }
            surFilUi(() =>
            {
                var etaitConnecte = Suivi.Etat != EtatObs.Deconnecte;
                Suivi.Deconnecte();
                OublierPanneau();
                if (etaitConnecte) Change?.Invoke();
            });
            try { await Task.Delay(DelaiReconnexion, arret); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task Session(CancellationToken arret)
    {
        var cfg = config();
        if (!cfg.Active)
        {
            Probleme = "obs-websocket est désactivé dans OBS";
            return;
        }

        var ws = new ClientWebSocket();
        _ws = ws;
        try
        {
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{cfg.Port}"), arret);
        }
        catch (WebSocketException)
        {
            Probleme = "OBS n'est pas lancé";
            throw;
        }

        // Hello, puis Identify ; l'identification est confirmée avant toute requête.
        var bonjour = ProtocoleObs.Lire(await Recevoir(ws, arret) ?? throw new WebSocketException("Fermé avant Hello"));
        var abonnements = (int)(ProtocoleObs.Abonnement.General | ProtocoleObs.Abonnement.Sorties | ProtocoleObs.Abonnement.NiveauxAudio);
        await Envoyer(ProtocoleObs.Identifier(bonjour, cfg.MotDePasse, abonnements), arret);
        var identifie = await Recevoir(ws, arret);
        if (identifie is null || ProtocoleObs.Lire(identifie) is not MessageObs.Identifie)
        {
            Probleme = ws.CloseStatus == (WebSocketCloseStatus)4009
                ? "Mot de passe d'obs-websocket refusé"
                : "OBS a refusé la connexion";
            return;
        }
        Probleme = null;

        var lecture = Lire(ws, arret);
        await Initialiser(arret);
        await InitialiserPanneau(arret);
        using var finSession = CancellationTokenSource.CreateLinkedTokenSource(arret);
        var sondage = Sonder(finSession.Token);
        await lecture;
        await finSession.CancelAsync();
        await sondage;
    }

    private async Task Lire(ClientWebSocket ws, CancellationToken arret)
    {
        var releves = 0;
        while (await Recevoir(ws, arret) is { } texte)
        {
            // OBS envoie les niveaux audio 20 fois par seconde ; 4 suffisent pour repérer un
            // micro coupé depuis 10 s. Les autres sont écartés avant toute lecture du JSON.
            if (texte.Contains("\"InputVolumeMeters\"", StringComparison.Ordinal) && ++releves % 5 != 0) continue;
            switch (ProtocoleObs.Lire(texte))
            {
                case MessageObs.Reponse rep:
                    if (_attente.TryRemove(rep.Id, out var tcs)) tcs.TrySetResult(rep);
                    break;
                case MessageObs.Evenement { Type: "ReplayBufferSaved" } ev:
                    var chemin = (string?)ev.Donnees["savedReplayPath"];
                    if (chemin is not null) surFilUi(() => ClipEnregistre?.Invoke(chemin));
                    break;
                case MessageObs.Evenement ev:
                    surFilUi(() =>
                    {
                        if (Suivi.Recevoir(ev, DateTimeOffset.Now)) Change?.Invoke();
                    });
                    if (ev.Type == "ReplayBufferStateChanged") _ = VerifierArret(arret);
                    break;
            }
        }
        Probleme = "OBS n'est pas lancé";
    }

    /// <summary>Le tampon vidé après un clip repart aussitôt ; sinon, il est vraiment arrêté.</summary>
    private async Task VerifierArret(CancellationToken arret)
    {
        try { await Task.Delay(SuiviObs.DelaiRelance + TimeSpan.FromMilliseconds(100), arret); }
        catch (OperationCanceledException) { return; }
        surFilUi(() =>
        {
            if (Suivi.ConstaterArret(DateTimeOffset.Now)) Change?.Invoke();
        });
    }

    /// <summary>État de départ : tampon en marche ou non, sa durée, l'entrée du micro.</summary>
    private async Task Initialiser(CancellationToken arret)
    {
        TimeSpan? actifDepuis = null;
        var sorties = await Demander("GetOutputList", null, arret);
        var nomSortie = (sorties.Donnees["outputs"] as JsonArray)?
            .FirstOrDefault(s => (string?)s?["outputKind"] == TypeSortieTampon)?["outputName"]?.GetValue<string>();
        _nomSortieTampon = nomSortie;
        if (nomSortie is not null)
        {
            var sortie = await Demander("GetOutputStatus", new JsonObject { ["outputName"] = nomSortie }, arret);
            if (sortie.Reussie && (bool?)sortie.Donnees["outputActive"] == true)
            {
                actifDepuis = TimeSpan.FromMilliseconds((double?)sortie.Donnees["outputDuration"] ?? 0);
            }
        }

        var duree = DureeTamponParDefaut;
        var mode = await Demander("GetProfileParameter",
            new JsonObject { ["parameterCategory"] = "Output", ["parameterName"] = "Mode" }, arret);
        var categorie = (string?)mode.Donnees["parameterValue"] == "Advanced" ? "AdvOut" : "SimpleOutput";
        var rbTime = await Demander("GetProfileParameter",
            new JsonObject { ["parameterCategory"] = categorie, ["parameterName"] = "RecRBTime" }, arret);
        if (int.TryParse((string?)rbTime.Donnees["parameterValue"], out var secondes) && secondes > 0)
        {
            duree = TimeSpan.FromSeconds(secondes);
        }

        var entrees = await Demander("GetInputList", new JsonObject { ["inputKind"] = "wasapi_input_capture" }, arret);
        var micro = entrees.Donnees["inputs"] is JsonArray { Count: > 0 } liste ? (string?)liste[0]?["inputName"] : null;

        var dossier = await Demander("GetRecordDirectory", null, arret);
        var dossierClips = (string?)dossier.Donnees["recordDirectory"];

        var maintenant = DateTimeOffset.Now;
        surFilUi(() =>
        {
            DossierClips = dossierClips;
            EntreeMicro = micro;
            Suivi.Connecte(maintenant, actifDepuis, duree, micro);
            Change?.Invoke();
        });
    }

    /// <summary>
    /// Octets écrits par le tampon depuis son démarrage, cumul de toutes ses sauvegardes ;
    /// null si OBS ne répond pas.
    /// </summary>
    public async Task<long?> OctetsEcritsParLeTampon(CancellationToken arret = default)
    {
        if (_nomSortieTampon is not { } nom) return null;
        try
        {
            var rep = await Demander("GetOutputStatus", new JsonObject { ["outputName"] = nom }, arret);
            return rep.Reussie ? (long?)rep.Donnees["outputBytes"] : null;
        }
        catch (Exception e) when (e is WebSocketException or InvalidOperationException or TimeoutException
                                       or OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>
    /// Image de ce qu'OBS enregistre en ce moment (la scène du programme), en JPEG de
    /// <paramref name="largeur"/> pixels ; null si OBS ne répond pas. Une lecture du GPU, ≈ 15 ms.
    /// </summary>
    public async Task<byte[]?> CaptureScene(int largeur, CancellationToken arret = default)
    {
        try
        {
            var scene = await Demander("GetCurrentProgramScene", null, arret);
            var nom = (string?)scene.Donnees["currentProgramSceneName"];
            if (nom is null) return null;
            var capture = await Demander("GetSourceScreenshot", new JsonObject
            {
                ["sourceName"] = nom,
                ["imageFormat"] = "jpg",
                ["imageWidth"] = largeur,
            }, arret);
            return ProtocoleObs.ImageDe((string?)capture.Donnees["imageData"]);
        }
        catch (Exception e) when (e is WebSocketException or InvalidOperationException or TimeoutException
                                       or OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<MessageObs.Reponse> Demander(string type, JsonObject? donnees, CancellationToken arret)
    {
        var id = Interlocked.Increment(ref _numero).ToString();
        var tcs = new TaskCompletionSource<MessageObs.Reponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _attente[id] = tcs;
        await Envoyer(ProtocoleObs.Requete(type, id, donnees), arret);
        return await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5), arret);
    }

    private async Task Envoyer(string json, CancellationToken arret)
    {
        var ws = _ws ?? throw new InvalidOperationException("Pas de connexion");
        await _envoi.WaitAsync(arret);
        try
        {
            await ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, arret);
        }
        finally
        {
            _envoi.Release();
        }
    }

    /// <summary>Un message texte entier, null quand OBS ferme la connexion.</summary>
    private static async Task<string?> Recevoir(ClientWebSocket ws, CancellationToken arret)
    {
        var tampon = new byte[16 * 1024];
        using var morceaux = new MemoryStream();
        while (true)
        {
            var r = await ws.ReceiveAsync(tampon, arret);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            morceaux.Write(tampon, 0, r.Count);
            if (r.EndOfMessage) return Encoding.UTF8.GetString(morceaux.GetBuffer(), 0, (int)morceaux.Length);
        }
    }
}
