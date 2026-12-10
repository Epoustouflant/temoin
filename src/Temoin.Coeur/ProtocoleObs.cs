using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>Message reçu d'obs-websocket.</summary>
public abstract record MessageObs
{
    /// <summary>Hello (op 0) : <see cref="Authentification"/> présent si OBS demande le mot de passe.</summary>
    public sealed record Bonjour(JsonObject? Authentification) : MessageObs;
    /// <summary>Identified (op 2) : la session est ouverte.</summary>
    public sealed record Identifie : MessageObs;
    /// <summary>Event (op 5).</summary>
    public sealed record Evenement(string Type, JsonObject Donnees) : MessageObs;
    /// <summary>RequestResponse (op 7).</summary>
    public sealed record Reponse(string Id, bool Reussie, string? Commentaire, JsonObject Donnees) : MessageObs;
    public sealed record Autre(int Op) : MessageObs;
}

/// <summary>Protocole obs-websocket 5 : messages JSON échangés avec OBS.</summary>
public static class ProtocoleObs
{
    /// <summary>Catégories d'événements à recevoir (champ eventSubscriptions).</summary>
    [Flags]
    public enum Abonnement
    {
        General = 1 << 0,
        Entrees = 1 << 3,
        Sorties = 1 << 6,
        /// <summary>Niveaux des entrées audio, 20 fois par seconde.</summary>
        NiveauxAudio = 1 << 16,
    }

    /// <summary>Octets d'une capture de GetSourceScreenshot (« data:image/jpg;base64,… »), null si illisible.</summary>
    public static byte[]? ImageDe(string? donnees)
    {
        if (string.IsNullOrEmpty(donnees)) return null;
        var virgule = donnees.IndexOf(',');
        try
        {
            return Convert.FromBase64String(donnees[(virgule + 1)..]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static string Authentification(string motDePasse, string sel, string defi)
    {
        var secret = Base64Sha256(motDePasse + sel);
        return Base64Sha256(secret + defi);
    }

    public static string Identifier(MessageObs bonjour, string motDePasse, int abonnements)
    {
        var d = new JsonObject { ["rpcVersion"] = 1, ["eventSubscriptions"] = abonnements };
        if (bonjour is MessageObs.Bonjour { Authentification: { } auth })
        {
            d["authentication"] = Authentification(motDePasse, (string)auth["salt"]!, (string)auth["challenge"]!);
        }
        return new JsonObject { ["op"] = 1, ["d"] = d }.ToJsonString();
    }

    public static string Requete(string type, string id, JsonObject? donnees = null)
    {
        var d = new JsonObject { ["requestType"] = type, ["requestId"] = id };
        if (donnees is not null) d["requestData"] = donnees;
        return new JsonObject { ["op"] = 6, ["d"] = d }.ToJsonString();
    }

    public static MessageObs Lire(string json)
    {
        var racine = JsonNode.Parse(json)!.AsObject();
        var op = (int)racine["op"]!;
        var d = racine["d"]?.AsObject() ?? new JsonObject();
        switch (op)
        {
            case 0:
                return new MessageObs.Bonjour(d["authentication"]?.AsObject());
            case 2:
                return new MessageObs.Identifie();
            case 5:
                return new MessageObs.Evenement((string)d["eventType"]!, d["eventData"]?.AsObject() ?? new JsonObject());
            case 7:
                var statut = d["requestStatus"]!;
                return new MessageObs.Reponse(
                    (string)d["requestId"]!,
                    (bool)statut["result"]!,
                    (string?)statut["comment"],
                    d["responseData"]?.AsObject() ?? new JsonObject());
            default:
                return new MessageObs.Autre(op);
        }
    }

    private static string Base64Sha256(string texte) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(texte)));
}
