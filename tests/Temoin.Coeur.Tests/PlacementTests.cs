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
