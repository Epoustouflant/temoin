namespace Temoin.Coeur;

/// <summary>
/// Repère le micro coupé sur le casque. Coupé, il envoie des zéros exacts (mesuré le 2026-12-10,
/// aucun filtre sur l'entrée dans OBS) ; ouvert, jamais : <see cref="DelaiZero"/> de zéros suffit.
/// En secours, un niveau infime non nul (sous <see cref="SeuilDb"/>) compte après <see cref="Delai"/>.
/// </summary>
public sealed class Micro
{
    public double SeuilDb { get; init; } = -80;
    public TimeSpan Delai { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan DelaiZero { get; init; } = TimeSpan.FromSeconds(1);

    private DateTimeOffset? _silenceDepuis;
    private DateTimeOffset? _zeroDepuis;

    public bool Silencieux { get; private set; }

    /// <summary>
    /// Note le niveau reçu d'OBS (amplitude linéaire de 0 à 1, crête de tous les canaux).
    /// Rend vrai quand <see cref="Silencieux"/> vient de changer : le témoin se redessine alors.
    /// </summary>
    public bool Niveau(DateTimeOffset quand, double amplitude)
    {
        var db = amplitude <= 0 ? double.NegativeInfinity : 20 * Math.Log10(amplitude);
        if (db < SeuilDb) _silenceDepuis ??= quand; else _silenceDepuis = null;
        if (amplitude <= 0) _zeroDepuis ??= quand; else _zeroDepuis = null;

        var silencieux = (_zeroDepuis is { } z && quand - z >= DelaiZero)
                         || (_silenceDepuis is { } s && quand - s >= Delai);
        var change = silencieux != Silencieux;
        Silencieux = silencieux;
        return change;
    }
}
