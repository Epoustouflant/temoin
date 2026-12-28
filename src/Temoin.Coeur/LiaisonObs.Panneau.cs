using System.Net.WebSockets;
using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>
/// Ce que le panneau complet et les alertes demandent à OBS en plus du témoin : statistiques de
/// l'encodeur (sondées toutes les <see cref="PeriodeStatistiques"/>), nom de l'appareil du micro,
/// profil en cours, capture de jeu accrochée ou non.
/// </summary>
public sealed partial class LiaisonObs
{
    public TimeSpan PeriodeStatistiques { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Images perdues par l'encodeur, sur les cinq dernières minutes.</summary>
    public PertesImages Pertes { get; } = new();
    /// <summary>Appareil du micro (« Sennheiser Profile »), null s'il est inconnu.</summary>
    public string? NomMicro { get; private set; }
    /// <summary>Profil OBS en cours, pour lire son débit dans ses fichiers.</summary>
    public string? NomProfil { get; private set; }

    /// <summary>Nouveau relevé des statistiques de l'encodeur.</summary>
    public event Action? Statistiques;

    private bool _pertesSuspendues;

    /// <summary>Le PC sort de veille : OBS compte la veille en images perdues, on ne relève plus rien.</summary>
    public void SuspendrePertes()
    {
        _pertesSuspendues = true;
        Pertes.Oublier();
        Statistiques?.Invoke();
    }

    /// <summary>Le compteur repart de zéro au prochain relevé.</summary>
    public void ReprendrePertes() => _pertesSuspendues = false;

    private async Task InitialiserPanneau(CancellationToken arret)
    {
        // EntreeMicro n'est posée qu'au passage sur le fil de l'interface : on redemande l'entrée.
        string? nomMicro = null;
        var entrees = await Demander("GetInputList", new JsonObject { ["inputKind"] = "wasapi_input_capture" }, arret);
        if (entrees.Donnees["inputs"] is JsonArray { Count: > 0 } liste0 && (string?)liste0[0]?["inputName"] is { } entree)
        {
            var reglages = await Demander("GetInputSettings", new JsonObject { ["inputName"] = entree }, arret);
            var liste = await Demander("GetInputPropertiesListPropertyItems",
                new JsonObject { ["inputName"] = entree, ["propertyName"] = "device_id" }, arret);
            if ((string?)reglages.Donnees["inputSettings"]?["device_id"] is { } id
                && liste.Donnees["propertyItems"] is JsonArray elements)
            {
                var appareils = elements
                    .Select(e => ((string?)e?["itemName"] ?? "", (string?)e?["itemValue"] ?? ""))
                    .ToList();
                nomMicro = AppareilMicro.Nom(id, appareils);
            }
        }
        var profil = (string?)(await Demander("GetProfileList", null, arret)).Donnees["currentProfileName"];
        surFilUi(() =>
        {
            NomMicro = nomMicro;
            NomProfil = profil;
        });
    }

    private async Task Sonder(CancellationToken fin)
    {
        try
        {
            while (true)
            {
                var stats = await Demander("GetStats", null, fin);
                if (stats.Reussie)
                {
                    var perdues = (long?)stats.Donnees["outputSkippedFrames"] ?? 0;
                    var total = (long?)stats.Donnees["outputTotalFrames"] ?? 0;
                    var quand = DateTimeOffset.Now;
                    surFilUi(() =>
                    {
                        if (!_pertesSuspendues) Pertes.Relever(quand, perdues, total);
                        Statistiques?.Invoke();
                    });
                }
                await Task.Delay(PeriodeStatistiques, fin);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or InvalidOperationException
                                       or TimeoutException)
        {
            // Fin de la session : Executer s'occupe de la reconnexion.
        }
    }

    private void OublierPanneau()
    {
        Pertes.Oublier();
        NomMicro = null;
        Statistiques?.Invoke();
    }

    /// <summary>
    /// La source <paramref name="source"/> de la scène en cours capte-t-elle une image ? Une capture
    /// de jeu décrochée a une taille nulle. Null si OBS est fermé ou n'a pas cette source.
    /// </summary>
    public async Task<bool?> CaptureAccrochee(string source)
    {
        try
        {
            using var delai = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var scene = (string?)(await Demander("GetCurrentProgramScene", null, delai.Token)).Donnees["currentProgramSceneName"];
            if (scene is null) return null;
            var item = await Demander("GetSceneItemId", new JsonObject { ["sceneName"] = scene, ["sourceName"] = source }, delai.Token);
            if (!item.Reussie || (int?)item.Donnees["sceneItemId"] is not { } id) return null;
            var transformation = await Demander("GetSceneItemTransform",
                new JsonObject { ["sceneName"] = scene, ["sceneItemId"] = id }, delai.Token);
            if (!transformation.Reussie) return null;
            return ((double?)transformation.Donnees["sceneItemTransform"]?["sourceWidth"] ?? 0) > 0;
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or InvalidOperationException
                                       or TimeoutException)
        {
            return null;
        }
    }
}
