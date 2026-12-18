namespace Temoin.Coeur.Tests;

public class ReglagesTests
{
    [Fact]
    public void Par_defaut_detaille_en_haut_au_milieu()
    {
        var r = new Reglages();
        Assert.Equal(Affichage.Detaille, r.Affichage);
        Assert.Equal(0.5, r.X);
        Assert.Equal(0, r.Y);
    }

    [Fact]
    public void Retenus_entre_deux_lancements()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"temoin-{Guid.NewGuid()}", "reglages.json");
        new Reglages { Affichage = Affichage.Minimal, X = 0.74, Y = 1 }.Enregistrer(chemin);
        var relu = Reglages.Charger(chemin);
        Assert.Equal(Affichage.Minimal, relu.Affichage);
        Assert.Equal(0.74, relu.X);
        Assert.Equal(1, relu.Y);
    }

    [Fact]
    public void Fichier_absent_ou_abime_valeurs_par_defaut()
    {
        var dossier = Path.Combine(Path.GetTempPath(), $"temoin-{Guid.NewGuid()}");
        Assert.Equal(Affichage.Detaille, Reglages.Charger(Path.Combine(dossier, "absent.json")).Affichage);
        Directory.CreateDirectory(dossier);
        var abime = Path.Combine(dossier, "abime.json");
        File.WriteAllText(abime, "{pas du json");
        Assert.Equal(0.5, Reglages.Charger(abime).X);
    }

    [Fact]
    public void Position_hors_ecran_ramenee_dedans()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"temoin-{Guid.NewGuid()}.json");
        File.WriteAllText(chemin, """{"Affichage":"Masque","X":3.2,"Y":-1}""");
        var r = Reglages.Charger(chemin);
        Assert.Equal(Affichage.Masque, r.Affichage);
        Assert.Equal(1, r.X);
        Assert.Equal(0, r.Y);
    }

    [Fact]
    public void Tout_en_bas_retenu_et_toujours_colle_au_bord()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"temoin-{Guid.NewGuid()}", "reglages.json");
        new Reglages { X = 0, Y = 1, ToutEnBas = true }.Enregistrer(chemin);
        Assert.True(Reglages.Charger(chemin).ToutEnBas);

        File.WriteAllText(chemin, """{"X":0,"Y":0.3,"ToutEnBas":true}""");
        Assert.Equal(1, Reglages.Charger(chemin).Y);
    }
}
