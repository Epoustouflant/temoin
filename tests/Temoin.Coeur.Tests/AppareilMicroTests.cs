namespace Temoin.Coeur.Tests;

public class AppareilMicroTests
{
    private static readonly (string Nom, string Valeur)[] ListeObs =
    [
        ("Par défaut", "default"),
        ("Microphone (Sennheiser Profile)", "{0.0.1.00000000}.{438bb2b1}"),
    ];

    [Fact]
    public void Par_defaut_avec_un_seul_micro_donne_son_nom() =>
        Assert.Equal("Sennheiser Profile", AppareilMicro.Nom("default", ListeObs));

    [Fact]
    public void Micro_choisi_dans_OBS() =>
        Assert.Equal("Sennheiser Profile", AppareilMicro.Nom("{0.0.1.00000000}.{438bb2b1}", ListeObs));

    [Fact]
    public void Plusieurs_micros_et_reglage_par_defaut_reste_par_defaut() =>
        Assert.Equal("Par défaut", AppareilMicro.Nom("default", [.. ListeObs, ("Réseau de microphones (Realtek)", "{2}")]));

    [Fact]
    public void Nom_sans_parentheses_garde_tel_quel() =>
        Assert.Equal("Yeti", AppareilMicro.Nom("{3}", [("Yeti", "{3}")]));

    [Fact]
    public void Appareil_inconnu_donne_null() =>
        Assert.Null(AppareilMicro.Nom("{9}", ListeObs));

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.0005, 0)]   // -66 dB : bruit
    [InlineData(0.01, 2)]     // -40 dB
    [InlineData(0.1, 4)]      // -20 dB : voix
    [InlineData(1.0, 5)]
    public void Barres_de_niveau_sur_cinq(double amplitude, int attendu) =>
        Assert.Equal(attendu, AppareilMicro.Barres(amplitude));
}
