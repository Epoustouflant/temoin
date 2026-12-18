namespace Temoin.Coeur.Tests;

public class PlacementTests
{
    [Theory]
    [InlineData(0.5, 0, 725, 0)]      // en haut au milieu, collé au bord
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 1, 1450, 870)]     // en bas à droite, collé aux deux bords
    [InlineData(0.5, 0.5, 725, 435)]  // centre
    public void Coin_haut_gauche_a_partir_de_l_ancrage(double x, double y, double gauche, double haut)
    {
        // Écran 1600 × 900, témoin 150 × 30 (planche placement.png).
        var (g, h) = Placement.CoinHautGauche(x, y, 1600, 900, 150, 30);
        Assert.Equal(gauche, g, 3);
        Assert.Equal(haut, h, 3);
    }

    [Theory]
    [InlineData(0, Bord.Haut)]
    [InlineData(1, Bord.Bas)]
    [InlineData(0.5, Bord.Aucun)]
    public void Bord_colle_pour_arrondir_les_bons_coins(double y, Bord attendu)
    {
        Assert.Equal(attendu, Placement.BordColle(y));
    }
}

public class AimantationTests
{
    // Écran 1600 × 900, témoin 150 × 30 (planche placement.png) : zone libre 1450 × 870.
    private static Position Poser(double gauche, double haut) =>
        Placement.Aimanter(gauche, haut, 1600, 900, 150, 30);

    [Fact]
    public void Position_libre_hors_des_aimants()
    {
        var p = Poser(1180, 300);
        Assert.Equal(1180 / 1450.0, p.X, 6);
        Assert.Equal(300 / 870.0, p.Y, 6);
        Assert.Null(p.AimantX);
        Assert.Null(p.AimantY);
    }

    [Fact]
    public void S_aimante_au_coin_proche()
    {
        var p = Poser(1440, 12);
        Assert.Equal(1, p.X);
        Assert.Equal(0, p.Y);
        Assert.Equal(1, p.AimantX);
        Assert.Equal(0, p.AimantY);
    }

    [Fact]
    public void S_aimante_au_milieu_du_bord_et_au_centre()
    {
        var haut = Poser(735, 5);
        Assert.Equal((0.5, 0.0), (haut.X, haut.Y));
        var centre = Poser(716, 444);
        Assert.Equal((0.5, 0.5), (centre.X, centre.Y));
    }

    [Fact]
    public void Glisse_le_long_d_un_bord_en_y_restant_colle()
    {
        var p = Poser(300, 880);
        Assert.Equal(1, p.Y);
        Assert.Null(p.AimantX);
    }

    [Fact]
    public void Ne_sort_jamais_de_l_ecran()
    {
        var p = Poser(-400, 2000);
        Assert.Equal((0.0, 1.0), (p.X, p.Y));
        Assert.Equal((0.0, 1.0), (p.AimantX, p.AimantY));
    }

    [Fact]
    public void Aimant_au_dela_du_seuil_ignore()
    {
        var p = Poser(Placement.Seuil + 1, 400);
        Assert.Null(p.AimantX);
        Assert.True(p.X > 0);
    }

    // Même zone, avec une barre des tâches de 48 px dessous : l'écran va jusqu'à 948.
    private static Position PoserAvecBarre(double gauche, double haut) =>
        Placement.Aimanter(gauche, haut, 1600, 900, 150, 30, sousLaZone: 48);

    [Fact]
    public void S_aimante_tout_en_bas_de_l_ecran_sur_la_barre()
    {
        // Bas de l'écran : 948 - 30 = 918.
        var p = PoserAvecBarre(1440, 910);
        Assert.Equal((1.0, 1.0), (p.X, p.Y));
        Assert.True(p.ToutEnBas);
        Assert.Equal((1.0, 1.0), (p.AimantX, p.AimantY));
        Assert.True(PoserAvecBarre(300, 3000).ToutEnBas);
    }

    [Fact]
    public void Garde_l_aimant_au_dessus_de_la_barre()
    {
        var p = PoserAvecBarre(735, 875);
        Assert.Equal((0.5, 1.0), (p.X, p.Y));
        Assert.False(p.ToutEnBas);
    }

    [Fact]
    public void Sans_barre_dessous_pas_d_aimant_tout_en_bas()
    {
        Assert.False(Poser(735, 3000).ToutEnBas);
        Assert.False(PoserAvecBarre(735, 400).ToutEnBas);
    }

    [Fact]
    public void En_haut_au_milieu_par_defaut()
    {
        Assert.Equal((0.5, 0.0), (Placement.EnHaut.X, Placement.EnHaut.Y));
    }
}
