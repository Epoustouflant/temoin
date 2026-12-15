namespace Temoin.Coeur;

/// <summary>
/// Repère le micro coupé sur le casque. Coupé, il envoie des zéros exacts (mesuré le 2026-12-10) ;
/// ouvert, jamais : <see cref="DelaiZero"/> de zéros suffit. Pas de seuil en décibels : depuis la
/// réduction de bruit d'Equalizer APO (2026-12-15), le silence micro ouvert descend vers -130 dB
/// (filet de son brut à -40 dB), sans jamais valoir zéro.
/// </summary>
public sealed class Micro
{
    public TimeSpan DelaiZero { get; init; } = TimeSpan.FromSeconds(1);

    private DateTimeOffset? _zeroDepuis;

    public bool Silencieux { get; private set; }

    /// <summary>
    /// Note le niveau reçu d'OBS (amplitude linéaire de 0 à 1, crête de tous les canaux).
    /// Rend vrai quand <see cref="Silencieux"/> vient de changer : le témoin se redessine alors.
    /// </summary>
    public bool Niveau(DateTimeOffset quand, double amplitude)
    {
        if (amplitude <= 0) _zeroDepuis ??= quand; else _zeroDepuis = null;

        var silencieux = _zeroDepuis is { } z && quand - z >= DelaiZero;
        var change = silencieux != Silencieux;
        Silencieux = silencieux;
        return change;
    }
}
