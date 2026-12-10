namespace Temoin.Coeur.Tests;

public class PertesImagesTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Compte_les_images_perdues_sur_les_cinq_dernieres_minutes()
    {
        var p = new PertesImages();
        p.Relever(T0, perdues: 100, total: 10_000);
        p.Relever(T0.AddMinutes(4), perdues: 130, total: 24_400);
        p.Relever(T0.AddMinutes(7), perdues: 400, total: 35_200);

        // Fenêtre depuis le relevé de 4 min (le plus ancien dans les 5 dernières minutes, ou juste avant).
        Assert.Equal(270, p.Perdues);
        Assert.Equal(2.5, p.Pourcentage, 3);
    }

    [Fact]
    public void Alerte_au_dela_d_un_pour_cent_apres_une_minute_d_observation()
    {
        var p = new PertesImages();
        p.Relever(T0, 0, 0);
        p.Relever(T0.AddSeconds(30), 100, 1_800);
        Assert.False(p.Alerte); // trop tôt pour juger

        p.Relever(T0.AddSeconds(65), 200, 3_900);
        Assert.True(p.Alerte);
    }

    [Fact]
    public void Pas_d_alerte_sous_un_pour_cent()
    {
        var p = new PertesImages();
        p.Relever(T0, 0, 0);
        p.Relever(T0.AddMinutes(2), 50, 7_200);
        Assert.Equal(50, p.Perdues);
        Assert.False(p.Alerte);
    }

    [Fact]
    public void Repart_de_zero_quand_OBS_redemarre()
    {
        var p = new PertesImages();
        p.Relever(T0, 500, 100_000);
        p.Relever(T0.AddMinutes(1), 10, 3_600); // compteurs remis à zéro
        Assert.Equal(0, p.Perdues);
        p.Oublier();
        Assert.Equal(0, p.Perdues);
        Assert.False(p.Alerte);
    }
}
