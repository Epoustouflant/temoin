using System.Net.WebSockets;
using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>Ce que la relance d'OBS après une veille demande à la liaison.</summary>
public sealed partial class LiaisonObs
{
    /// <summary>
    /// Un enregistrement, un direct ou une caméra virtuelle tourne-t-il en plus du tampon ?
    /// Null si OBS ne répond pas.
    /// </summary>
    public async Task<bool?> AutreSortieActive(CancellationToken arret = default)
    {
        var rep = await Essayer("GetOutputList", arret);
        if (rep is not { Reussie: true } || rep.Donnees["outputs"] is not JsonArray sorties) return null;
        return sorties.Any(s => (bool?)s?["outputActive"] == true && (string?)s?["outputKind"] != TypeSortieTampon);
    }

    public Task ArreterTampon(CancellationToken arret = default) => Essayer("StopReplayBuffer", arret);

    public Task DemarrerTampon(CancellationToken arret = default) => Essayer("StartReplayBuffer", arret);

    private async Task<MessageObs.Reponse?> Essayer(string type, CancellationToken arret)
    {
        try
        {
            return await Demander(type, null, arret);
        }
        catch (Exception e) when (!arret.IsCancellationRequested
                                  && e is (WebSocketException or InvalidOperationException or TimeoutException
                                      or OperationCanceledException))
        {
            return null;
        }
    }
}
