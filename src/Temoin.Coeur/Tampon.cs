namespace Temoin.Coeur;

/// <summary>Tampon de relecture d'OBS : ce qu'il a en mémoire à un instant donné.</summary>
public sealed class Tampon(TimeSpan dureeMax)
{
    private DateTimeOffset? _demarreLe;

    /// <summary>Durée du tampon réglée dans OBS (20 min chez Léo).</summary>
    public TimeSpan DureeMax { get; set; } = dureeMax;

    public bool Actif => _demarreLe is not null;

    public void Demarrer(DateTimeOffset quand) => _demarreLe = quand;

    /// <summary>Tampon trouvé en marche à la connexion, actif depuis <paramref name="depuis"/>.</summary>
    public void DejaActif(DateTimeOffset maintenant, TimeSpan depuis) => _demarreLe = maintenant - depuis;

    public void Arreter() => _demarreLe = null;

    public TimeSpan EnMemoire(DateTimeOffset maintenant)
    {
        if (_demarreLe is not { } debut) return TimeSpan.Zero;
        var ecoule = maintenant - debut;
        if (ecoule < TimeSpan.Zero) return TimeSpan.Zero;
        return ecoule > DureeMax ? DureeMax : ecoule;
    }

    /// <summary>Part du tampon remplie, de 0 à 1 (ligne sous le témoin).</summary>
    public double Remplissage(DateTimeOffset maintenant) =>
        DureeMax <= TimeSpan.Zero ? 0 : EnMemoire(maintenant) / DureeMax;
}
