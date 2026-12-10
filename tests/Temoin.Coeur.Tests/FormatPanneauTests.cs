namespace Temoin.Coeur.Tests;

public class FormatPanneauTests
{
    [Theory]
    [InlineData(3.2, "3 %")]
    [InlineData(1.0, "1 %")]
    [InlineData(12.6, "13 %")]
    public void Pourcent_arrondi(double valeur, string attendu) =>
        Assert.Equal(attendu, FormatPanneau.Pourcent(valeur));

    [Theory]
    [InlineData(0, "0 image perdue")]
    [InlineData(1, "1 image perdue")]
    [InlineData(1250, "1 250 images perdues")]
    public void Images_perdues_accordees(long n, string attendu) =>
        Assert.Equal(attendu, FormatPanneau.ImagesPerdues(n));

    [Fact]
    public void Serveur_joignable_avec_la_place_libre() =>
        Assert.Equal("joignable, 1,2 To libres", FormatPanneau.Serveur(1_319_413_953_331L));

    private static readonly DateTime Maintenant = new(2026, 12, 10, 22, 0, 0); // un jeudi

    [Theory]
    [InlineData("2026-12-10 21:14", "aujourd'hui 21:14")]
    [InlineData("2026-12-09 22:46", "hier 22:46")]
    [InlineData("2026-12-07 20:31", "lun. 20:31")]
    [InlineData("2026-12-04 19:02", "ven. 19:02")]  // six jours avant
    [InlineData("2026-12-03 19:02", "3 déc. 19:02")]
    [InlineData("2025-11-12 08:05", "12 nov. 2025")]
    public void Date_d_un_clip_relative_a_aujourd_hui(string date, string attendu) =>
        Assert.Equal(attendu, FormatPanneau.DateClip(DateTime.Parse(date), Maintenant));
}
