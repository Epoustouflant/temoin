namespace Temoin.Coeur.Tests;

public class FormatTests
{
    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(1122, "18:42")]
    [InlineData(1200, "20:00")]
    [InlineData(59.9, "00:59")]
    public void Duree_en_minutes_et_secondes(double secondes, string attendu)
    {
        Assert.Equal(attendu, Format.Duree(TimeSpan.FromSeconds(secondes)));
    }
}

public class FormatTailleTests
{
    [Theory]
    [InlineData(2_469_606_195L, "2,3 Go")]   // 2,3 × 1024³
    [InlineData(17_825_792L, "17 Mo")]       // 17 × 1024²
    [InlineData(1_319_413_953_331L, "1,2 To")]
    [InlineData(512L, "512 o")]
    [InlineData(0L, "0 o")]
    [InlineData(1_073_741_824L, "1 Go")]     // pas de « 1,0 Go »
    public void Taille_en_unites_binaires_a_la_francaise(long octets, string attendu)
    {
        Assert.Equal(attendu, Format.Taille(octets));
    }
}

public class FormatDureeClipTests
{
    [Theory]
    [InlineData(1200, "20 min")]
    [InlineData(45, "45 s")]
    [InlineData(200, "3 min 20 s")]
    [InlineData(1199.6, "19 min 59 s")]
    [InlineData(0, "0 s")]
    public void Duree_du_clip_en_clair(double secondes, string attendu)
    {
        Assert.Equal(attendu, Format.DureeClip(TimeSpan.FromSeconds(secondes)));
    }
}
