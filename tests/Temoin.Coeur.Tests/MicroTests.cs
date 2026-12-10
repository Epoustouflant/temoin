namespace Temoin.Coeur.Tests;

public class MicroTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Parle_pas_silencieux()
    {
        var micro = new Micro();
        micro.Niveau(T0, 0.05);
        micro.Niveau(T0.AddSeconds(30), 0.02);
        Assert.False(micro.Silencieux);
    }

    [Fact]
    public void Coupe_sur_le_casque_silencieux_en_une_seconde()
    {
        // Le casque coupé envoie des zéros exacts (mesuré le 2026-12-10) ; ouvert, jamais.
        var micro = new Micro();
        micro.Niveau(T0, 0.05);
        Assert.False(micro.Niveau(T0.AddSeconds(0.25), 0));
        Assert.False(micro.Niveau(T0.AddSeconds(1), 0));
        Assert.True(micro.Niveau(T0.AddSeconds(1.25), 0)); // vrai = l'état vient de changer
        Assert.True(micro.Silencieux);
        Assert.False(micro.Niveau(T0.AddSeconds(1.5), 0));  // pas de nouveau changement
    }

    [Fact]
    public void Niveau_infime_non_nul_silencieux_apres_dix_secondes()
    {
        var micro = new Micro();
        micro.Niveau(T0, 0.000_01); // -100 dB
        Assert.False(micro.Niveau(T0.AddSeconds(5), 0.000_01));
        Assert.True(micro.Niveau(T0.AddSeconds(10), 0.000_01));
    }

    [Fact]
    public void Bruit_de_piece_ne_compte_pas_comme_silence()
    {
        var micro = new Micro();
        for (var s = 0; s <= 60; s++) micro.Niveau(T0.AddSeconds(s), 0.0005); // ≈ -66 dB
        Assert.False(micro.Silencieux);
    }

    [Fact]
    public void Le_son_revient_fin_du_silence_aussitot()
    {
        var micro = new Micro();
        micro.Niveau(T0, 0);
        micro.Niveau(T0.AddSeconds(20), 0);
        Assert.True(micro.Silencieux);
        Assert.True(micro.Niveau(T0.AddSeconds(21), 0.01));
        Assert.False(micro.Silencieux);
    }
}
