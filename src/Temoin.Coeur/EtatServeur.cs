namespace Temoin.Coeur;

/// <summary>
/// Joignable ou non, d'après les vérifications successives du partage des clips. Un échec isolé
/// (partage SMB à reconnecter, réponse lente au lancement de Témoin) ne compte pas : le serveur
/// n'est dit injoignable que si toutes les vérifications échouent depuis <see cref="DureePanne"/>.
/// Tant que ça échoue, on revérifie toutes les <see cref="PeriodeEchec"/>.
/// </summary>
public sealed class EtatServeur
{
    public static readonly TimeSpan PeriodeNormale = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan PeriodeEchec = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DureePanne = TimeSpan.FromSeconds(15);

    private DateTimeOffset? _premierEchec;

    /// <summary>Null tant qu'on ne sait pas (aucune réponse, échecs trop récents).</summary>
    public bool? Joignable { get; private set; }
    public long OctetsLibres { get; private set; }

    public TimeSpan ProchaineVerification => _premierEchec is null ? PeriodeNormale : PeriodeEchec;

    /// <summary>
    /// Résultat d'une vérification : la place libre, ou null si elle a échoué. Rend vrai quand ce
    /// qu'affiche le panneau change.
    /// </summary>
    public bool Constater(DateTimeOffset maintenant, long? octetsLibres)
    {
        var avant = (Joignable, OctetsLibres);
        if (octetsLibres is { } libres)
        {
            _premierEchec = null;
            Joignable = true;
            OctetsLibres = libres;
        }
        else
        {
            _premierEchec ??= maintenant;
            if (maintenant - _premierEchec >= DureePanne)
            {
                Joignable = false;
                OctetsLibres = 0;
            }
        }
        return avant != (Joignable, OctetsLibres);
    }
}
