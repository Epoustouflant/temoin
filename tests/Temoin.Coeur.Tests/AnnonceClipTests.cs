namespace Temoin.Coeur.Tests;

public class AnnonceClipTests
{
    [Fact]
    public void Lit_l_annonce_du_raccourci_jeu_et_heure()
    {
        var a = AnnonceClip.Lire("quand=1765390675\njeu=EA SPORTS FC 26\n");

        Assert.NotNull(a);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765390675), a.Quand);
        Assert.Equal("EA SPORTS FC 26", a.Jeu);
        Assert.Null(a.Source);
        Assert.Null(a.Fichier);
        Assert.Null(a.Erreur);
    }

    [Fact]
    public void Lit_le_rangement_avec_le_fichier_d_origine_et_sa_place()
    {
        var a = AnnonceClip.Lire(
            "quand=1765390675\r\njeu=Paladins\r\nsource=C:/GeForceVideos/Replay 2026-12-10 19-17-55.mp4\r\n" +
            "fichier=C:\\GeForceVideos\\Paladins\\Paladins 2026.12.10 - 19.17.55.DVR.mp4\r\n");

        Assert.NotNull(a);
        Assert.Equal("C:/GeForceVideos/Replay 2026-12-10 19-17-55.mp4", a.Source);
        Assert.Equal(@"C:\GeForceVideos\Paladins\Paladins 2026.12.10 - 19.17.55.DVR.mp4", a.Fichier);
    }

    [Fact]
    public void Lit_une_erreur()
    {
        var a = AnnonceClip.Lire("quand=1765390675\nerreur=tampon arrêté\n");

        Assert.Equal("tampon arrêté", a?.Erreur);
    }

    [Theory]
    [InlineData("")]
    [InlineData("jeu=Paladins\n")]          // sans heure : fichier à moitié écrit
    [InlineData("quand=hier\njeu=Paladins")]
    public void Ignore_un_fichier_incomplet(string texte)
    {
        Assert.Null(AnnonceClip.Lire(texte));
    }

    [Theory]
    [InlineData("C:/GeForceVideos/Replay.mp4", @"C:\GeForceVideos\Replay.mp4", true)]
    [InlineData("c:/geforcevideos/replay.mp4", @"C:\GeForceVideos\Replay.mp4", true)]
    [InlineData("C:/GeForceVideos/Replay (2).mp4", @"C:\GeForceVideos\Replay.mp4", false)]
    public void Reconnait_le_clip_d_obs_malgre_les_barres(string source, string chemin, bool attendu)
    {
        var a = AnnonceClip.Lire($"quand=1\nsource={source}\n")!;

        Assert.Equal(attendu, a.Concerne(chemin));
    }
}
