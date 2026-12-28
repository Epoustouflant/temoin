using System.Text.Json.Nodes;

namespace Temoin.Coeur;

public enum EtatObs
{
    /// <summary>OBS fermé ou obs-websocket injoignable.</summary>
    Deconnecte,
    /// <summary>OBS lancé, tampon de relecture arrêté : Alt+F10 ne donnerait rien.</summary>
    TamponArrete,
    /// <summary>Tampon de relecture en marche.</summary>
    Enregistre,
}

/// <summary>
/// État d'OBS vu par le témoin, tenu à jour par les événements d'obs-websocket.
/// <see cref="Recevoir"/> rend vrai quand l'affichage doit être redessiné.
/// </summary>
public sealed class SuiviObs
{
    /// <summary>
    /// Le script OBS vide le tampon après chaque clip en l'arrêtant puis en le relançant : un arrêt
    /// plus court que ce délai n'est pas une panne.
    /// </summary>
    public static readonly TimeSpan DelaiRelance = TimeSpan.FromSeconds(3);

    private DateTimeOffset? _arretLe;
    private Micro _micro = new();
    private string? _entreeMicro;

    public EtatObs Etat { get; private set; } = EtatObs.Deconnecte;
    public Tampon Tampon { get; } = new(TimeSpan.FromMinutes(20));
    public bool MicroSilencieux => _micro.Silencieux;
    /// <summary>Dernière crête du micro (amplitude de 0 à 1), pour le niveau du panneau.</summary>
    public double NiveauMicro { get; private set; }

    /// <param name="tamponActifDepuis">Durée de la sortie « Replay Buffer », null si elle est arrêtée.</param>
    /// <param name="micro">Nom de l'entrée audio du micro dans OBS, null si aucune.</param>
    public void Connecte(DateTimeOffset maintenant, TimeSpan? tamponActifDepuis, TimeSpan dureeTampon, string? micro)
    {
        _arretLe = null;
        Tampon.DureeMax = dureeTampon;
        _entreeMicro = micro;
        _micro = new Micro();
        if (tamponActifDepuis is { } depuis)
        {
            Tampon.DejaActif(maintenant, depuis);
            Etat = EtatObs.Enregistre;
        }
        else
        {
            Tampon.Arreter();
            Etat = EtatObs.TamponArrete;
        }
    }

    public void Deconnecte()
    {
        _arretLe = null;
        Tampon.Arreter();
        _micro = new Micro();
        NiveauMicro = 0;
        Etat = EtatObs.Deconnecte;
    }

    public bool Recevoir(MessageObs.Evenement ev, DateTimeOffset maintenant)
    {
        switch (ev.Type)
        {
            case "ReplayBufferStateChanged":
                return SurTampon(ev.Donnees, maintenant);
            case "InputVolumeMeters":
                return SurNiveaux(ev.Donnees, maintenant);
            default:
                return false;
        }
    }

    private bool SurTampon(JsonObject d, DateTimeOffset maintenant)
    {
        var etat = (string?)d["outputState"];
        if (etat == "OBS_WEBSOCKET_OUTPUT_STARTED")
        {
            _arretLe = null;
            Tampon.Demarrer(maintenant);
            Etat = EtatObs.Enregistre;
            return true;
        }
        if (etat == "OBS_WEBSOCKET_OUTPUT_STOPPED")
        {
            // Vide aussitôt ; « arrêté » seulement s'il n'est pas relancé (ConstaterArret).
            Tampon.Arreter();
            _arretLe = maintenant;
            return true;
        }
        return false; // STARTING, STOPPING : états de passage
    }

    /// <summary>
    /// À appeler <see cref="DelaiRelance"/> après un arrêt du tampon : rend vrai s'il n'a pas été
    /// relancé entre-temps, l'état passe alors à <see cref="EtatObs.TamponArrete"/>.
    /// </summary>
    public bool ConstaterArret(DateTimeOffset maintenant)
    {
        if (_arretLe is not { } arret || maintenant - arret < DelaiRelance) return false;
        _arretLe = null;
        Etat = EtatObs.TamponArrete;
        return true;
    }

    private bool SurNiveaux(JsonObject d, DateTimeOffset maintenant)
    {
        if (_entreeMicro is null || d["inputs"] is not JsonArray entrees) return false;
        foreach (var entree in entrees)
        {
            if ((string?)entree?["inputName"] != _entreeMicro) continue;
            double crete = 0;
            if (entree["inputLevelsMul"] is JsonArray canaux)
            {
                foreach (var canal in canaux)
                {
                    if (canal is JsonArray { Count: >= 2 } v) crete = Math.Max(crete, (double)v[1]!);
                }
            }
            NiveauMicro = crete;
            return _micro.Niveau(maintenant, crete);
        }
        return false;
    }
}
