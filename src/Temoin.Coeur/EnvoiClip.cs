namespace Temoin.Coeur;

/// <summary>Couleur du bandeau : envoi en cours (blanc), clip rangé (vert), problème (orange).</summary>
public enum Ton { EnCours, Ok, Alerte }

/// <summary>
/// Ce que montre le bandeau (maquettes clipcours.png et clip.png). La seconde ligne se lit
/// <c>Avant + Dossier + Apres</c> ; seul le dossier du jeu prend la couleur du ton.
/// </summary>
public sealed record Bandeau(string Titre, string Detail, string Avant, string Dossier, string Apres,
    double Avancement, Ton Ton);

/// <summary>
/// Un clip, d'Alt+F10 à sa confirmation : envoi vers le serveur avec avancement, puis
/// « Clip enregistré » pendant <see cref="DureeConfirmation"/>. Le temps est toujours passé en
/// paramètre : <see cref="ProchainChangement"/> dit quand redessiner sans attendre d'événement.
/// </summary>
public sealed class EnvoiClip
{
    public static readonly TimeSpan DureeConfirmation = TimeSpan.FromSeconds(4);
    /// <summary>Sans un octet de plus pendant ce temps, l'envoi est tenu pour bloqué.</summary>
    public static readonly TimeSpan DelaiBlocage = TimeSpan.FromMinutes(1);
    /// <summary>La barre ne touche le bout qu'une fois le clip confirmé par OBS.</summary>
    private const double AvancementMaxEnvoi = 0.99;

    /// <summary>Annoncé par Alt+F10, pas encore confirmé par OBS (même tenu pour bloqué).</summary>
    private bool _annonce;
    private string? _jeu;
    private TimeSpan _duree;
    private long _sortieDepart, _ecrit, _total;
    private DateTimeOffset _dernierProgres;
    private Bandeau? _fin;
    private DateTimeOffset _finLe;

    private DateTimeOffset BloqueLe => _dernierProgres + DelaiBlocage;

    /// <summary>Quand le bandeau changera de lui-même (blocage, fin de la confirmation) ; null : jamais.</summary>
    public DateTimeOffset? ProchainChangement(DateTimeOffset maintenant)
    {
        if (_annonce && maintenant < BloqueLe) return BloqueLe;
        var finLe = _annonce ? BloqueLe : _finLe;
        if (_annonce || _fin is not null) return maintenant < finLe + DureeConfirmation ? finLe + DureeConfirmation : null;
        return null;
    }

    /// <summary>Vrai tant que le fichier s'écrit : l'avancement est à suivre.</summary>
    public bool EnvoiEnCours(DateTimeOffset maintenant) => _annonce && maintenant < BloqueLe;

    /// <param name="duree">Durée du clip (le tampon en mémoire au moment d'Alt+F10).</param>
    /// <param name="octetsSortie">Octets déjà écrits par le tampon d'OBS (cumul de ses sauvegardes).</param>
    public void Commencer(DateTimeOffset maintenant, string? jeu, TimeSpan duree, long octetsSortie)
    {
        _annonce = true;
        _jeu = jeu;
        _duree = duree;
        _sortieDepart = octetsSortie;
        _ecrit = _total = 0;
        _dernierProgres = maintenant;
        _fin = null;
    }

    /// <param name="ecrit">Taille du fichier sur le serveur.</param>
    /// <param name="octetsSortie">Octets écrits par le tampon d'OBS : il donne le clip au fichier un
    /// peu en avance, ce qui sert de total.</param>
    /// <returns>Vrai si le bandeau doit être redessiné.</returns>
    public bool Avancer(DateTimeOffset maintenant, long ecrit, long octetsSortie)
    {
        if (!EnvoiEnCours(maintenant)) return false;
        ecrit = Math.Max(0, ecrit);
        var total = Math.Max(ecrit, octetsSortie - _sortieDepart);
        if (ecrit == _ecrit && total == _total) return false;
        _ecrit = ecrit;
        _total = total;
        _dernierProgres = maintenant;
        return true;
    }

    /// <summary>Alt+F10 alors que le tampon est arrêté : rien n'a été sauvegardé.</summary>
    public void Impossible(DateTimeOffset maintenant) =>
        Finir(maintenant, new Bandeau("Pas de clip", "", "Le replay est arrêté : relance-le dans OBS", "", "", 0, Ton.Alerte));

    /// <summary>OBS a écrit le clip, et le script l'a rangé (ou pas) dans le dossier du jeu.
    /// Accepté même après un envoi tenu pour bloqué.</summary>
    /// <param name="duree">Durée du clip s'il n'a pas été annoncé par <see cref="Commencer"/>.</param>
    public void Enregistre(DateTimeOffset maintenant, string? jeu, long taille, bool range, TimeSpan? duree = null)
    {
        var dureeClip = _annonce ? _duree : duree ?? TimeSpan.Zero;
        var detail = $"{Format.DureeClip(dureeClip)} · {Format.Taille(taille)}";
        Finir(maintenant, range
            ? new Bandeau("Clip enregistré", detail, "Rangé dans ", jeu ?? _jeu ?? "le dossier des clips", "", 1, Ton.Ok)
            : new Bandeau("Clip enregistré, pas rangé", detail, "Resté à la racine des clips", "", "", 1, Ton.Alerte));
    }

    public Bandeau? Bandeau(DateTimeOffset maintenant)
    {
        if (_annonce)
        {
            if (maintenant < BloqueLe) return BandeauEnvoi();
            return maintenant < BloqueLe + DureeConfirmation
                ? new Bandeau("Clip non enregistré", "", "L'envoi vers le serveur s'est bloqué", "", "", 0, Ton.Alerte)
                : null;
        }
        return _fin is not null && maintenant < _finLe + DureeConfirmation ? _fin : null;
    }

    private Bandeau BandeauEnvoi()
    {
        var detail = Format.DureeClip(_duree);
        if (_total > 0) detail += $" · {Format.Taille(_ecrit)} sur {Format.Taille(_total)}";
        var avancement = _total > 0 ? Math.Min(AvancementMaxEnvoi, (double)_ecrit / _total) : 0;
        return _jeu is null
            ? new Bandeau("Enregistrement du clip…", detail, "Vers le serveur", "", "", avancement, Ton.EnCours)
            : new Bandeau("Enregistrement du clip…", detail, "Vers ", _jeu, " sur le serveur", avancement, Ton.EnCours);
    }

    private void Finir(DateTimeOffset quand, Bandeau bandeau)
    {
        _annonce = false;
        _fin = bandeau;
        _finLe = quand;
    }
}
