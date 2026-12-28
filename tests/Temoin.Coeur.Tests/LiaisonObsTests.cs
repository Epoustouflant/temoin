using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Temoin.Coeur.Tests;

/// <summary>Faux OBS : un serveur obs-websocket minimal sur la boucle locale.</summary>
internal sealed class FauxObs : IAsyncDisposable
{
    public const string MotDePasse = "supersecretpassword";
    private readonly HttpListener _ecoute = new();
    private WebSocket? _ws;
    public int Port { get; }
    public TaskCompletionSource Identifie { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool AuthRecueCorrecte { get; private set; }
    public TimeSpan DureeSortie { get; set; } = TimeSpan.FromMinutes(3);
    public bool TamponActif { get; set; } = true;
    /// <summary>Réponses aux requêtes que le faux OBS ne connaît pas d'office (panneau).</summary>
    public Func<string, JsonNode?, JsonObject?>? Supplement { get; set; }
    public long OctetsTampon { get; set; }
    public bool EnregistrementActif { get; set; }
    public List<string> Requetes { get; } = [];

    public FauxObs()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        Port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        _ecoute.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _ecoute.Start();
        _ = Servir();
    }

    private async Task Servir()
    {
        var ctx = await _ecoute.GetContextAsync();
        var wsCtx = await ctx.AcceptWebSocketAsync(null);
        _ws = wsCtx.WebSocket;
        await Envoyer("""
            {"op":0,"d":{"obsWebSocketVersion":"5.6.3","rpcVersion":1,
             "authentication":{"challenge":"+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=","salt":"lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI="}}}
            """);
        var tampon = new byte[64 * 1024];
        while (_ws.State == WebSocketState.Open)
        {
            WebSocketReceiveResult r;
            try { r = await _ws.ReceiveAsync(tampon, CancellationToken.None); }
            catch (WebSocketException) { return; }
            if (r.MessageType == WebSocketMessageType.Close) return;
            var msg = JsonNode.Parse(Encoding.UTF8.GetString(tampon, 0, r.Count))!;
            var d = msg["d"]!;
            switch ((int)msg["op"]!)
            {
                case 1:
                    AuthRecueCorrecte = (string?)d["authentication"] == "1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=";
                    if (!AuthRecueCorrecte) { await _ws.CloseAsync((WebSocketCloseStatus)4009, "Authentication failed.", default); return; }
                    await Envoyer("""{"op":2,"d":{"negotiatedRpcVersion":1}}""");
                    Identifie.TrySetResult();
                    break;
                case 6:
                    await Repondre((string)d["requestType"]!, (string)d["requestId"]!, d["requestData"]);
                    break;
            }
        }
    }

    private async Task ChangerTampon(bool actif)
    {
        TamponActif = actif;
        await Envoyer(new JsonObject { ["op"] = 5, ["d"] = new JsonObject
        {
            ["eventType"] = "ReplayBufferStateChanged",
            ["eventData"] = new JsonObject { ["outputActive"] = actif, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_" + (actif ? "STARTED" : "STOPPED") },
        } }.ToJsonString());
    }

    private async Task Repondre(string type, string id, JsonNode? donnees)
    {
        lock (Requetes) Requetes.Add(type);
        if (type is "StartReplayBuffer" or "StopReplayBuffer") await ChangerTampon(type == "StartReplayBuffer");
        JsonObject? rep = type switch
        {
            // OBS nomme ses sorties dans sa langue : seul le type est fiable.
            "GetOutputList" =>
                new JsonObject { ["outputs"] = new JsonArray(
                    new JsonObject { ["outputName"] = "adv_stream", ["outputKind"] = "rtmp_output", ["outputActive"] = EnregistrementActif },
                    new JsonObject { ["outputName"] = "Tampon de relecture", ["outputKind"] = "replay_buffer", ["outputActive"] = TamponActif }) },
            "GetOutputStatus" when (string?)donnees?["outputName"] == "Tampon de relecture" =>
                new JsonObject { ["outputActive"] = TamponActif, ["outputDuration"] = TamponActif ? (long)DureeSortie.TotalMilliseconds : 0, ["outputBytes"] = OctetsTampon },
            "StartReplayBuffer" or "StopReplayBuffer" => new JsonObject(),
            "GetRecordDirectory" => new JsonObject { ["recordDirectory"] = "C:\\GeForceVideos" },
            "GetCurrentProgramScene" => new JsonObject { ["currentProgramSceneName"] = "Scène" },
            "GetSourceScreenshot" when (string?)donnees?["sourceName"] == "Scène" && (int?)donnees?["imageWidth"] == 256 =>
                new JsonObject { ["imageData"] = "data:image/jpg;base64,/9j/" },
            "GetProfileParameter" when (string?)donnees?["parameterName"] == "Mode" =>
                new JsonObject { ["parameterValue"] = "Simple" },
            "GetProfileParameter" when (string?)donnees?["parameterCategory"] == "SimpleOutput" && (string?)donnees?["parameterName"] == "RecRBTime" =>
                new JsonObject { ["parameterValue"] = "600" },
            "GetInputList" =>
                new JsonObject { ["inputs"] = new JsonArray(new JsonObject { ["inputName"] = "Mic/Aux", ["inputKind"] = "wasapi_input_capture" }) },
            _ => Supplement?.Invoke(type, donnees),
        };
        var statut = rep is null
            ? new JsonObject { ["result"] = false, ["code"] = 204, ["comment"] = "inconnu" }
            : new JsonObject { ["result"] = true, ["code"] = 100 };
        var d = new JsonObject { ["requestType"] = type, ["requestId"] = id, ["requestStatus"] = statut };
        if (rep is not null) d["responseData"] = rep;
        await Envoyer(new JsonObject { ["op"] = 7, ["d"] = d }.ToJsonString());
    }

    public Task Envoyer(string json) =>
        _ws!.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);

    public async Task Fermer()
    {
        if (_ws is { State: WebSocketState.Open }) await _ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "OBS fermé", default);
    }

    public async ValueTask DisposeAsync()
    {
        try { await Fermer(); } catch { }
        _ecoute.Close();
    }
}

public class LiaisonObsTests
{
    private static async Task Attendre(Func<bool> condition)
    {
        // Au-delà des 5 s que la liaison laisse à une requête restée sans réponse (OBS fermé entre-temps).
        var limite = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            if (DateTime.UtcNow > limite) throw new TimeoutException();
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task Se_connecte_avec_le_mot_de_passe_et_reprend_l_etat()
    {
        await using var obs = new FauxObs();
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a());
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        Assert.True(obs.AuthRecueCorrecte);
        Assert.Equal(TimeSpan.FromMinutes(10), liaison.Suivi.Tampon.DureeMax);
        var enMemoire = liaison.Suivi.Tampon.EnMemoire(DateTimeOffset.Now);
        Assert.InRange(enMemoire.TotalSeconds, 179, 185);

        // Le micro est la première entrée de capture audio d'OBS.
        Assert.Equal("Mic/Aux", liaison.EntreeMicro);

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Previent_a_chaque_changement_et_a_la_fermeture_d_obs()
    {
        await using var obs = new FauxObs { TamponActif = false };
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a()) { DelaiReconnexion = TimeSpan.FromMinutes(1) };
        var changements = 0;
        liaison.Change += () => changements++;
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.TamponArrete);
        var avant = changements;
        await obs.Envoyer("""
            {"op":5,"d":{"eventType":"ReplayBufferStateChanged","eventData":{"outputActive":true,"outputState":"OBS_WEBSOCKET_OUTPUT_STARTED"}}}
            """);
        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        Assert.True(changements > avant);

        await obs.Fermer();
        await Attendre(() => liaison.Suivi.Etat == EtatObs.Deconnecte);

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Tampon_arrete_pour_de_bon_se_dit_sans_autre_evenement()
    {
        await using var obs = new FauxObs();
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a());
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        await obs.Envoyer("""
            {"op":5,"d":{"eventType":"ReplayBufferStateChanged","eventData":{"outputActive":false,"outputState":"OBS_WEBSOCKET_OUTPUT_STOPPED"}}}
            """);
        await Attendre(() => !liaison.Suivi.Tampon.Actif);
        Assert.Equal(EtatObs.Enregistre, liaison.Suivi.Etat);
        await Attendre(() => liaison.Suivi.Etat == EtatObs.TamponArrete);

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Clip_enregistre_transmis_avec_son_chemin()
    {
        await using var obs = new FauxObs();
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a());
        string? clip = null;
        liaison.ClipEnregistre += chemin => clip = chemin;
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        await obs.Envoyer("""
            {"op":5,"d":{"eventType":"ReplayBufferSaved","eventData":{"savedReplayPath":"C:/GeForceVideos/Replay.mp4"}}}
            """);
        await Attendre(() => clip is not null);
        Assert.Equal("C:/GeForceVideos/Replay.mp4", clip);

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Obs_websocket_desactive_reste_deconnecte()
    {
        var config = new ConfigObs(false, 1, "");
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a()) { DelaiReconnexion = TimeSpan.FromMilliseconds(50) };
        var tache = liaison.Executer(arret.Token);
        await Task.Delay(200);
        Assert.Equal(EtatObs.Deconnecte, liaison.Suivi.Etat);
        Assert.Equal("obs-websocket est désactivé dans OBS", liaison.Probleme);
        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Donne_le_dossier_des_clips_les_octets_du_tampon_et_une_capture()
    {
        await using var obs = new FauxObs { OctetsTampon = 536_000_000 };
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a());
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        Assert.Equal(@"C:\GeForceVideos", liaison.DossierClips);
        Assert.Equal(536_000_000, await liaison.OctetsEcritsParLeTampon());
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, await liaison.CaptureScene(256));

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Sans_obs_ni_octets_ni_capture()
    {
        var liaison = new LiaisonObs(() => new ConfigObs(false, 1, ""), a => a());

        Assert.Null(await liaison.OctetsEcritsParLeTampon());
        Assert.Null(await liaison.CaptureScene(256));
    }
}
