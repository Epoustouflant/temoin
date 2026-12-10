using System.Text.Json;

namespace Temoin.Coeur;

/// <summary>Exe d'une publication GitHub du dépôt : sa version, et de quoi le télécharger et le vérifier.</summary>
public sealed record VersionPubliee(Version Version, long IdFichier, long Taille, string? Sha256);

/// <summary>
/// Mise à jour de Témoin par les publications GitHub du dépôt, que la CI crée à chaque push sur main
/// (tag v0.1.N, fichier Temoin.exe).
/// </summary>
public static class MiseAJour
{
    public const string NomExe = "Temoin.exe";

    /// <summary>
    /// Met le nouvel exe à la place de celui qui tourne : Windows refuse d'écraser un exe en marche
    /// mais accepte de le renommer. L'ancien reste en .ancien jusqu'au lancement suivant.
    /// </summary>
    public static void Remplacer(string cheminExe, string cheminNouveau)
    {
        var ancien = cheminExe + ".ancien";
        File.Move(cheminExe, ancien, overwrite: true);
        try
        {
            File.Move(cheminNouveau, cheminExe);
        }
        catch
        {
            File.Move(ancien, cheminExe);
            throw;
        }
    }

    /// <summary>Au lancement : efface l'ancien exe et un téléchargement interrompu, s'il en reste.</summary>
    public static void Nettoyer(string cheminExe)
    {
        foreach (var reste in new[] { ".ancien", ".nouveau", ".nouveau.partiel" })
        {
            try { File.Delete(cheminExe + reste); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Lit la réponse de /releases/latest ; null si elle n'a pas d'exe ou de version lisible.</summary>
    public static VersionPubliee? Lire(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var racine = doc.RootElement;
            if (!racine.TryGetProperty("tag_name", out var tag) || tag.GetString() is not { } texte
                || !Version.TryParse(texte.TrimStart('v', 'V'), out var version)
                || !racine.TryGetProperty("assets", out var fichiers) || fichiers.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            foreach (var f in fichiers.EnumerateArray())
            {
                if (f.GetProperty("name").GetString() != NomExe) continue;
                string? sha = null;
                if (f.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String
                    && d.GetString() is { } digest && digest.StartsWith("sha256:", StringComparison.Ordinal))
                {
                    sha = digest["sha256:".Length..].ToLowerInvariant();
                }
                return new VersionPubliee(version, f.GetProperty("id").GetInt64(), f.GetProperty("size").GetInt64(), sha);
            }
            return null;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>Résultat d'une vérification : une version plus récente, rien (à jour), ou une erreur à afficher.</summary>
public sealed record Verification(VersionPubliee? Disponible, string? Erreur);

/// <summary>
/// Publications du dépôt sur l'API GitHub. Seul appel réseau de Témoin hors du partage des clips :
/// une requête à api.github.com, puis le téléchargement de l'exe quand Léo l'installe. Le jeton
/// (lecture seule du dépôt privé) n'est envoyé qu'à GitHub.
/// </summary>
public sealed class SourceMiseAJour(HttpClient http, string? jeton, string racineApi = SourceMiseAJour.ApiGitHub)
{
    public const string ApiGitHub = "https://api.github.com";
    public const string Depot = "Epoustouflant/temoin";
    private readonly string Api = $"{racineApi.TrimEnd('/')}/repos/{Depot}";

    public async Task<Verification> Verifier(Version actuelle, CancellationToken ct)
    {
        try
        {
            using var reponse = await http.SendAsync(Requete($"{Api}/releases/latest", "application/vnd.github+json"), ct);
            if (!reponse.IsSuccessStatusCode) return new Verification(null, Explication(reponse.StatusCode));
            var publiee = MiseAJour.Lire(await reponse.Content.ReadAsStringAsync(ct));
            if (publiee is null) return new Verification(null, "Dernière version sans Temoin.exe");
            return new Verification(publiee.Version > actuelle ? publiee : null, null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return new Verification(null, "GitHub injoignable : vérifie la connexion");
        }
    }

    /// <summary>
    /// Télécharge l'exe dans <paramref name="destination"/>, vérifié par sa taille et son empreinte
    /// SHA-256 quand GitHub la donne. Null si tout va bien ; sinon l'erreur, et rien n'est laissé.
    /// </summary>
    public async Task<string?> Telecharger(VersionPubliee exe, string destination, CancellationToken ct)
    {
        var partiel = destination + ".partiel";
        try
        {
            // GitHub redirige vers son stockage ; HttpClient y retire le jeton de lui-même.
            using var reponse = await http.SendAsync(
                Requete($"{Api}/releases/assets/{exe.IdFichier}", "application/octet-stream"),
                HttpCompletionOption.ResponseHeadersRead, ct);
            if (!reponse.IsSuccessStatusCode) return Explication(reponse.StatusCode);
            string sha;
            await using (var fichier = File.Create(partiel))
            using (var hachage = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256))
            {
                await using var flux = await reponse.Content.ReadAsStreamAsync(ct);
                var tampon = new byte[81920];
                int lus;
                while ((lus = await flux.ReadAsync(tampon, ct)) > 0)
                {
                    hachage.AppendData(tampon, 0, lus);
                    await fichier.WriteAsync(tampon.AsMemory(0, lus), ct);
                }
                sha = Convert.ToHexStringLower(hachage.GetHashAndReset());
            }
            if (new FileInfo(partiel).Length != exe.Taille || (exe.Sha256 is { } attendu && attendu != sha))
            {
                File.Delete(partiel);
                return "Téléchargement abîmé : réessaie";
            }
            File.Move(partiel, destination, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            try { File.Delete(partiel); } catch (IOException) { }
            return e is HttpRequestException or TaskCanceledException
                ? "GitHub injoignable : vérifie la connexion"
                : "Impossible d'écrire le nouvel exe à côté de l'ancien";
        }
    }

    private HttpRequestMessage Requete(string url, string accepte)
    {
        var requete = new HttpRequestMessage(HttpMethod.Get, url);
        requete.Headers.Accept.ParseAdd(accepte);
        requete.Headers.UserAgent.ParseAdd("Temoin");
        requete.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (!string.IsNullOrWhiteSpace(jeton)) requete.Headers.Authorization = new("Bearer", jeton.Trim());
        return requete;
    }

    private string Explication(System.Net.HttpStatusCode code) => code switch
    {
        System.Net.HttpStatusCode.NotFound when string.IsNullOrWhiteSpace(jeton) => "Dépôt privé : jeton GitHub absent",
        System.Net.HttpStatusCode.NotFound => "Aucune version publiée, ou jeton sans accès au dépôt",
        System.Net.HttpStatusCode.Unauthorized => "Jeton GitHub refusé : expiré ou révoqué",
        System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests =>
            "GitHub limite les vérifications : réessaie dans une heure",
        _ => "GitHub ne répond pas : réessaie plus tard",
    };
}
