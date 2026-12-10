namespace Temoin.Coeur.Tests;

public sealed class CheminReelTests : IDisposable
{
    private readonly string _racine = Directory.CreateTempSubdirectory("temoin-chemin-").FullName;

    public void Dispose() => Directory.Delete(_racine, recursive: true);

    private string Dossier(string relatif) => Directory.CreateDirectory(Path.Combine(_racine, relatif)).FullName;

    [Fact]
    public void Chemin_sans_lien_inchange()
    {
        var d = Dossier("partage/GeForce");
        Assert.Equal(d, CheminReel.Resoudre(d));
    }

    [Fact]
    public void Remplace_le_lien_par_sa_cible()
    {
        // Comme C:\GeForceVideos → \\192.168.1.10\storage\…\GeForce.
        var cible = Dossier("partage/GeForce");
        var lien = Path.Combine(_racine, "GeForceVideos");
        Directory.CreateSymbolicLink(lien, cible);

        Assert.Equal(cible, CheminReel.Resoudre(lien));
    }

    [Fact]
    public void Garde_la_suite_du_chemin_apres_le_lien()
    {
        var cible = Dossier("partage/GeForce");
        Dossier("partage/GeForce/Desktop");
        var lien = Path.Combine(_racine, "GeForceVideos");
        Directory.CreateSymbolicLink(lien, cible);

        Assert.Equal(Path.Combine(cible, "Desktop", "clip.mkv"),
            CheminReel.Resoudre(Path.Combine(lien, "Desktop", "clip.mkv")));
    }

    [Fact]
    public void Suit_un_lien_relatif_et_une_chaine_de_liens()
    {
        var cible = Dossier("partage/GeForce");
        Directory.CreateSymbolicLink(Path.Combine(_racine, "intermediaire"), Path.Combine("partage", "GeForce"));
        var lien = Path.Combine(_racine, "GeForceVideos");
        Directory.CreateSymbolicLink(lien, Path.Combine(_racine, "intermediaire"));

        Assert.Equal(cible, CheminReel.Resoudre(lien));
    }

    [Fact]
    public void Chemin_inexistant_rendu_tel_quel()
    {
        var absent = Path.Combine(_racine, "absent", "Desktop");
        Assert.Equal(absent, CheminReel.Resoudre(absent));
    }

    [Fact]
    public void Boucle_de_liens_ne_bloque_pas()
    {
        var a = Path.Combine(_racine, "a");
        var b = Path.Combine(_racine, "b");
        Directory.CreateSymbolicLink(a, b);
        Directory.CreateSymbolicLink(b, a);

        CheminReel.Resoudre(a); // rend quelque chose, sans tourner sans fin
    }
}
