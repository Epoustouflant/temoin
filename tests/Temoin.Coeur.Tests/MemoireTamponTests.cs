namespace Temoin.Coeur.Tests;

public class MemoireTamponTests
{
    [Fact]
    public void Vingt_minutes_a_quinze_megabits_plus_le_son()
    {
        // (15 000 + 160) kbit/s × 1 200 s / 8 = 2 274 000 000 octets.
        var m = new MemoireTampon(DebitKbps: 15_160, LimiteMo: 5000);
        Assert.Equal(2_274_000_000L, m.Estimer(TimeSpan.FromMinutes(20)));
        Assert.Equal("2,1 Go sur 4,9 Go", m.Texte(TimeSpan.FromMinutes(20)));
    }

    [Fact]
    public void Plafonnee_par_la_limite_d_OBS()
    {
        var m = new MemoireTampon(DebitKbps: 50_000, LimiteMo: 512);
        Assert.Equal(512L * 1024 * 1024, m.Estimer(TimeSpan.FromMinutes(20)));
    }

    [Fact]
    public void Debit_inconnu_ne_donne_que_la_limite()
    {
        var m = new MemoireTampon(DebitKbps: 0, LimiteMo: 5000);
        Assert.Equal("4,9 Go au plus", m.Texte(TimeSpan.FromMinutes(20)));
    }
}
