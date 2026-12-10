namespace Temoin.Coeur;

/// <summary>
/// Images que l'encodeur n'a pas su traiter, d'après les compteurs de GetStats d'OBS
/// (outputSkippedFrames, outputTotalFrames), sur les <see cref="Fenetre"/> dernières minutes.
/// </summary>
public sealed class PertesImages
{
    private readonly Queue<(DateTimeOffset Quand, long Perdues, long Total)> _releves = new();

    public TimeSpan Fenetre { get; init; } = TimeSpan.FromMinutes(5);
    /// <summary>Part perdue au-delà de laquelle on alerte, en pour cent.</summary>
    public double SeuilPourcent { get; init; } = 1;
    /// <summary>Observation minimale avant de juger : un à-coup au lancement d'un jeu ne compte pas.</summary>
    public TimeSpan ObservationMin { get; init; } = TimeSpan.FromMinutes(1);

    public long Perdues { get; private set; }
    public double Pourcentage { get; private set; }
    public bool Alerte { get; private set; }

    public void Relever(DateTimeOffset quand, long perdues, long total)
    {
        if (_releves.Count > 0)
        {
            var dernier = _releves.Last();
            // OBS relancé : ses compteurs repartent de zéro.
            if (perdues < dernier.Perdues || total < dernier.Total) _releves.Clear();
        }
        _releves.Enqueue((quand, perdues, total));
        while (_releves.Peek().Quand < quand - Fenetre) _releves.Dequeue();

        var debut = _releves.Peek();
        Perdues = perdues - debut.Perdues;
        var images = total - debut.Total;
        Pourcentage = images > 0 ? 100.0 * Perdues / images : 0;
        Alerte = quand - debut.Quand >= ObservationMin && Pourcentage >= SeuilPourcent;
    }

    /// <summary>OBS déconnecté : plus rien à juger.</summary>
    public void Oublier()
    {
        _releves.Clear();
        Perdues = 0;
        Pourcentage = 0;
        Alerte = false;
    }
}
