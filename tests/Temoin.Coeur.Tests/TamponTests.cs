namespace Temoin.Coeur.Tests;

public class TamponTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Vingt = TimeSpan.FromMinutes(20);

    [Fact]
    public void Arrete_rien_en_memoire()
    {
        var tampon = new Tampon(Vingt);
        Assert.False(tampon.Actif);
        Assert.Equal(TimeSpan.Zero, tampon.EnMemoire(T0));
        Assert.Equal(0, tampon.Remplissage(T0));
    }

    [Fact]
    public void Demarre_depuis_5_minutes_le_quart()
    {
        var tampon = new Tampon(Vingt);
        tampon.Demarrer(T0);
        var maintenant = T0.AddMinutes(5);
        Assert.Equal(TimeSpan.FromMinutes(5), tampon.EnMemoire(maintenant));
        Assert.Equal(0.25, tampon.Remplissage(maintenant), 3);
    }

    [Fact]
    public void Plafonne_a_la_duree_du_tampon()
    {
        var tampon = new Tampon(Vingt);
        tampon.Demarrer(T0);
        Assert.Equal(Vingt, tampon.EnMemoire(T0.AddMinutes(45)));
        Assert.Equal(1, tampon.Remplissage(T0.AddMinutes(45)));
    }

    [Fact]
    public void Deja_actif_a_la_connexion_reprend_sa_duree()
    {
        // OBS donne la durée de sortie du tampon (GetOutputStatus) quand on s'y connecte en route.
        var tampon = new Tampon(Vingt);
        tampon.DejaActif(T0, TimeSpan.FromMinutes(3));
        Assert.Equal(TimeSpan.FromMinutes(4), tampon.EnMemoire(T0.AddMinutes(1)));
    }

    [Fact]
    public void Arreter_vide_le_tampon()
    {
        var tampon = new Tampon(Vingt);
        tampon.Demarrer(T0);
        tampon.Arreter();
        Assert.False(tampon.Actif);
        Assert.Equal(TimeSpan.Zero, tampon.EnMemoire(T0.AddMinutes(5)));
    }
}
