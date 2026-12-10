namespace Temoin.Coeur.Tests;

public class EtatServeurTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 7, 2, TimeSpan.Zero);

    [Fact]
    public void Inconnu_avant_la_premiere_reponse()
    {
        var s = new EtatServeur();
        Assert.Null(s.Joignable);
    }

    [Fact]
    public void Joignable_des_la_premiere_reponse()
    {
        var s = new EtatServeur();
        Assert.True(s.Constater(T0, 1_500_000_000_000));
        Assert.True(s.Joignable);
        Assert.Equal(1_500_000_000_000, s.OctetsLibres);
    }

    [Fact]
    public void Un_echec_isole_au_lancement_ne_dit_pas_injoignable()
    {
        // Partage SMB à reconnecter au lancement : la première vérification échoue, la suivante répond.
        var s = new EtatServeur();
        s.Constater(T0, null);
        Assert.Null(s.Joignable);
        s.Constater(T0.AddSeconds(5), 1_000);
        Assert.True(s.Joignable);
    }

    [Fact]
    public void Un_echec_isole_ne_fait_pas_tomber_un_serveur_joignable()
    {
        var s = new EtatServeur();
        s.Constater(T0, 1_000);
        Assert.False(s.Constater(T0.AddSeconds(30), null));
        Assert.True(s.Joignable);
    }

    [Fact]
    public void Injoignable_quand_les_echecs_durent()
    {
        var s = new EtatServeur();
        s.Constater(T0, 1_000);
        s.Constater(T0.AddSeconds(30), null);
        s.Constater(T0.AddSeconds(35), null);
        Assert.True(s.Joignable); // 5 s d'échecs : pas encore
        Assert.True(s.Constater(T0.AddSeconds(50), null));
        Assert.False(s.Joignable);
    }

    [Fact]
    public void Plusieurs_echecs_rapproches_ne_suffisent_pas_sans_la_duree()
    {
        var s = new EtatServeur();
        for (var i = 0; i < 5; i++) s.Constater(T0.AddSeconds(i), null);
        Assert.Null(s.Joignable);
    }

    [Fact]
    public void Une_reponse_efface_les_echecs()
    {
        var s = new EtatServeur();
        s.Constater(T0, null);
        s.Constater(T0.AddSeconds(20), null);
        Assert.False(s.Joignable);
        Assert.True(s.Constater(T0.AddSeconds(25), 2_000));
        Assert.True(s.Joignable);
        // Les échecs repartent de zéro.
        s.Constater(T0.AddSeconds(55), null);
        Assert.True(s.Joignable);
    }

    [Fact]
    public void Reverifie_vite_tant_que_ca_echoue()
    {
        var s = new EtatServeur();
        Assert.Equal(EtatServeur.PeriodeNormale, s.ProchaineVerification);
        s.Constater(T0, null);
        Assert.Equal(EtatServeur.PeriodeEchec, s.ProchaineVerification);
        s.Constater(T0.AddSeconds(5), 1_000);
        Assert.Equal(EtatServeur.PeriodeNormale, s.ProchaineVerification);
    }

    [Fact]
    public void La_place_libre_qui_change_est_un_changement()
    {
        var s = new EtatServeur();
        s.Constater(T0, 1_000);
        Assert.False(s.Constater(T0.AddSeconds(30), 1_000));
        Assert.True(s.Constater(T0.AddSeconds(60), 900));
    }
}
