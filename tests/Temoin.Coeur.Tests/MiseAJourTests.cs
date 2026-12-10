using System.Net;
using System.Security.Cryptography;

namespace Temoin.Coeur.Tests;

public class MiseAJourTests
{
    private const string Publication = """
        {
          "tag_name": "v0.1.12",
          "html_url": "https://github.com/Epoustouflant/temoin/releases/tag/v0.1.12",
          "assets": [
            { "id": 11, "name": "notes.txt", "size": 3, "digest": null },
            { "id": 42, "name": "Temoin.exe", "size": 240128,
              "digest": "sha256:9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08" }
          ]
        }
        """;

    [Fact]
    public void Lit_la_version_et_l_exe_de_la_publication()
    {
        var v = MiseAJour.Lire(Publication)!;
        Assert.Equal(new Version(0, 1, 12), v.Version);
        Assert.Equal(42, v.IdFichier);
        Assert.Equal(240128, v.Taille);
        Assert.Equal("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08", v.Sha256);
    }

    [Fact]
    public void Sans_exe_dans_la_publication_rien_a_proposer()
    {
        Assert.Null(MiseAJour.Lire("""{"tag_name":"v0.1.3","assets":[]}"""));
        Assert.Null(MiseAJour.Lire("pas du json"));
    }

    /// <summary>Faux GitHub : répond par la fonction donnée et retient les requêtes reçues.</summary>
    private sealed class FauxGitHub(Func<HttpRequestMessage, HttpResponseMessage> repondre) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requetes { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken ct)
        {
            Requetes.Add(requete);
            return Task.FromResult(repondre(requete));
        }
    }

    private static HttpResponseMessage Reponse(HttpStatusCode code, string corps = "") =>
        new(code) { Content = new StringContent(corps) };

    [Fact]
    public async Task Version_plus_recente_proposee()
    {
        var github = new FauxGitHub(_ => Reponse(HttpStatusCode.OK, Publication));
        var source = new SourceMiseAJour(new HttpClient(github), jeton: null);

        var r = await source.Verifier(new Version(0, 1, 11), default);

        Assert.Equal(new Version(0, 1, 12), r.Disponible?.Version);
        Assert.Null(r.Erreur);
        Assert.Equal("https://api.github.com/repos/Epoustouflant/temoin/releases/latest",
            github.Requetes[0].RequestUri!.ToString());
    }

    [Theory]
    [InlineData(0, 1, 12)]
    [InlineData(0, 2, 0)]
    public async Task Meme_version_ou_plus_recente_deja_a_jour(int majeure, int mineure, int build)
    {
        var source = new SourceMiseAJour(new HttpClient(new FauxGitHub(_ => Reponse(HttpStatusCode.OK, Publication))), null);
        var r = await source.Verifier(new Version(majeure, mineure, build), default);
        Assert.Null(r.Disponible);
        Assert.Null(r.Erreur);
    }

    [Fact]
    public async Task Jeton_envoye_a_github()
    {
        var github = new FauxGitHub(_ => Reponse(HttpStatusCode.OK, Publication));
        await new SourceMiseAJour(new HttpClient(github), "github_pat_abc").Verifier(new Version(0, 1, 0), default);
        Assert.Equal("Bearer github_pat_abc", github.Requetes[0].Headers.Authorization?.ToString());
        Assert.Contains("Temoin", github.Requetes[0].Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, null, "Dépôt privé : jeton GitHub absent")]
    [InlineData(HttpStatusCode.NotFound, "jeton", "Aucune version publiée, ou jeton sans accès au dépôt")]
    [InlineData(HttpStatusCode.Unauthorized, "jeton", "Jeton GitHub refusé : expiré ou révoqué")]
    [InlineData(HttpStatusCode.Forbidden, null, "GitHub limite les vérifications : réessaie dans une heure")]
    [InlineData(HttpStatusCode.InternalServerError, null, "GitHub ne répond pas : réessaie plus tard")]
    public async Task Refus_de_github_explique(HttpStatusCode code, string? jeton, string attendu)
    {
        var source = new SourceMiseAJour(new HttpClient(new FauxGitHub(_ => Reponse(code))), jeton);
        var r = await source.Verifier(new Version(0, 1, 0), default);
        Assert.Null(r.Disponible);
        Assert.Equal(attendu, r.Erreur);
    }

    [Fact]
    public async Task Reseau_coupe_github_injoignable()
    {
        var source = new SourceMiseAJour(new HttpClient(new FauxGitHub(_ => throw new HttpRequestException("coupé"))), null);
        var r = await source.Verifier(new Version(0, 1, 0), default);
        Assert.Equal("GitHub injoignable : vérifie la connexion", r.Erreur);
    }

    private static string DossierNeuf()
    {
        var d = Path.Combine(Path.GetTempPath(), $"temoin-maj-{Guid.NewGuid()}");
        Directory.CreateDirectory(d);
        return d;
    }

    private static VersionPubliee Exe(byte[] contenu, string? sha = "auto") =>
        new(new Version(0, 1, 12), 42, contenu.Length,
            sha == "auto" ? Convert.ToHexStringLower(SHA256.HashData(contenu)) : sha);

    [Fact]
    public async Task Telecharge_l_exe_par_l_api_et_le_verifie()
    {
        byte[] contenu = [77, 90, 1, 2, 3];
        var github = new FauxGitHub(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(contenu) });
        var destination = Path.Combine(DossierNeuf(), "Temoin.exe.nouveau");

        var erreur = await new SourceMiseAJour(new HttpClient(github), "jeton").Telecharger(Exe(contenu), destination, default);

        Assert.Null(erreur);
        Assert.Equal(contenu, File.ReadAllBytes(destination));
        var requete = github.Requetes[0];
        Assert.Equal("https://api.github.com/repos/Epoustouflant/temoin/releases/assets/42", requete.RequestUri!.ToString());
        Assert.Equal("application/octet-stream", requete.Headers.Accept.ToString());
    }

    [Theory]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000", 5)]
    [InlineData(null, 6)]
    public async Task Exe_abime_jete(string? sha, int taille)
    {
        byte[] contenu = [77, 90, 1, 2, 3];
        var github = new FauxGitHub(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(contenu) });
        var destination = Path.Combine(DossierNeuf(), "Temoin.exe.nouveau");

        var erreur = await new SourceMiseAJour(new HttpClient(github), null)
            .Telecharger(Exe(contenu, sha) with { Taille = taille }, destination, default);

        Assert.Equal("Téléchargement abîmé : réessaie", erreur);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(destination)!));
    }

    [Fact]
    public void Remplace_l_exe_en_marche_et_garde_l_ancien_jusqu_au_prochain_lancement()
    {
        var dossier = DossierNeuf();
        var exe = Path.Combine(dossier, "Temoin.exe");
        File.WriteAllText(exe, "ancien");
        File.WriteAllText(exe + ".nouveau", "nouveau");

        MiseAJour.Remplacer(exe, exe + ".nouveau");

        Assert.Equal("nouveau", File.ReadAllText(exe));
        Assert.Equal("ancien", File.ReadAllText(exe + ".ancien"));
        Assert.False(File.Exists(exe + ".nouveau"));

        MiseAJour.Nettoyer(exe);
        Assert.Equal(["Temoin.exe"], Directory.GetFiles(dossier).Select(Path.GetFileName));
    }
}
