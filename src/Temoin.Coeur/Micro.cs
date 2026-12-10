namespace Temoin.Coeur;

/// <summary>
/// Repère le micro coupé sur le casque : le Sennheiser coupé envoie des zéros numériques, bien
/// en dessous du bruit de la pièce. Silencieux après <see cref="Delai"/> sous <see cref="SeuilDb"/>.
/// </summary>
public sealed class Micro
{
    public double SeuilDb { get; init; } = -80;
    public TimeSpan Delai { get; init; } = TimeSpan.FromSeconds(10);

    private DateTimeOffset? _silenceDepuis;

    public bool Silencieux { get; private set; }

    /// <summary>
    /// Note le niveau reçu d'OBS (amplitude linéaire de 0 à 1, crête de tous les canaux).
    /// Rend vrai quand <see cref="Silencieux"/> vient de changer : le témoin se redessine alors.
    /// </summary>
    public bool Niveau(DateTimeOffset quand, double amplitude)
    {
        var db = amplitude <= 0 ? double.NegativeInfinity : 20 * Math.Log10(amplitude);
        bool silencieux;
        if (db < SeuilDb)
        {
            _silenceDepuis ??= quand;
            silencieux = quand - _silenceDepuis.Value >= Delai;
        }
        else
        {
            _silenceDepuis = null;
            silencieux = false;
        }
        var change = silencieux != Silencieux;
        Silencieux = silencieux;
        return change;
    }
}
