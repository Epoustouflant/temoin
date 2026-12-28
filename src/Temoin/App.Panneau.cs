using System.IO;
using System.Windows.Threading;
using Temoin.Coeur;
using Forms = System.Windows.Forms;

namespace Temoin;

/// <summary>Panneau complet (Alt+Z) et alertes en jeu.</summary>
public partial class App
{
    /// <summary>Source « Capture de jeu » de la scène d'OBS, celle que lit le script de rangement.</summary>
    private const string SourceJeu = "Jeu";

    /// <summary>Panneau ouvert, null sinon.</summary>
    private FenetrePanneau? _panneau;
    private MemoireTampon? _memoireTampon;
    private FenetreAlertes _fenetreAlertes = null!;
    private ServeurClips _serveur = null!;
    private RaccourciGlobal? _raccourciPanneau;
    private Alertes _alertes = null!;
    private DispatcherTimer _finAlerte = null!;

    private void DemarrerPanneauEtAlertes()
    {
        _serveur = new ServeurClips();

        _fenetreAlertes = new FenetreAlertes();
        _alertes = new Alertes(DateTimeOffset.Now);
        _finAlerte = new DispatcherTimer(DispatcherPriority.Background);
        _finAlerte.Tick += (_, _) => ConstaterAlertes();
        _liaison.Change += ConstaterAlertes;
        _liaison.Statistiques += ConstaterAlertes;
        _serveur.Change += ConstaterAlertes;
        _liaison.Change += LireProfil;

        _raccourciPanneau = new RaccourciGlobal(Natif.MOD_ALT, Natif.VK_Z);
        _raccourciPanneau.Appuye += BasculerPanneau;
        if (!_raccourciPanneau.Enregistre)
        {
            _icone.ShowBalloonTip(5000, "Alt+Z déjà pris",
                "Une autre application utilise Alt+Z : le panneau ne s'ouvrira pas. Ferme-la puis relance Témoin.",
                Forms.ToolTipIcon.Warning);
        }
        _ = _serveur.Verifier();
    }

    /// <summary>Débit du tampon, lu dans le profil OBS une fois connecté.</summary>
    private void LireProfil()
    {
        if (_liaison.NomProfil is not { } profil || _memoireTampon is not null) return;
        _memoireTampon = ProfilObs.Lire(ProfilObs.DossierProfilsWindows, profil);
    }

    /// <summary>Depuis l'icône : une fois son menu refermé, sinon le panneau perd aussitôt le focus.</summary>
    private void OuvrirPanneauPlusTard() => Dispatcher.BeginInvoke(() =>
    {
        if (_panneau is null) BasculerPanneau();
    }, DispatcherPriority.ApplicationIdle);

    private void BasculerPanneau()
    {
        if (_panneau is not null)
        {
            _panneau.Fermer();
            return;
        }
        // Lue avant d'ouvrir : la fenêtre au premier plan est encore le jeu.
        var precedente = Natif.GetForegroundWindow();
        Natif.GetWindowThreadProcessId(precedente, out var pid);
        if (pid == Environment.ProcessId) precedente = 0;
        var (exe, titre) = Natif.InfosFenetre(precedente);
        var table = LireTableJeux();

        var panneau = _panneau = new FenetrePanneau(_liaison, _serveur) { MemoireTampon = _memoireTampon };
        panneau.AffichageChoisi += ChoisirAffichage;
        panneau.MiseAJourDemandee += () => _ = AgirMiseAJour();
        void RedessinerMiseAJour() => panneau.AfficherMiseAJour(EtatMiseAJour);
        MiseAJourChange += RedessinerMiseAJour;
        RedessinerMiseAJour();
        // Après la fermeture du panneau, comme depuis le menu de l'icône.
        panneau.PlacementDemande += () => Dispatcher.BeginInvoke(OuvrirPlacement, DispatcherPriority.ApplicationIdle);
        panneau.Closed += (_, _) =>
        {
            MiseAJourChange -= RedessinerMiseAJour;
            _panneau = null;
            ConstaterAlertes();
        };
        panneau.Ouvrir(JeuDetecte.Detecter(exe, titre, false, table), _reglages.Affichage, precedente);
        ConstaterAlertes();
        _ = _serveur.Verifier();
        _ = PreciserJeu(panneau, exe, titre, table);
    }

    /// <summary>OBS dit ensuite si sa capture de jeu est accrochée : le nom du jeu se précise.</summary>
    private async Task PreciserJeu(FenetrePanneau panneau, string exe, string titre, IReadOnlyDictionary<string, string> table)
    {
        if (await _liaison.CaptureAccrochee(SourceJeu) == true && _panneau == panneau)
        {
            panneau.AfficherJeu(JeuDetecte.Detecter(exe, titre, true, table));
        }
    }

    private static IReadOnlyDictionary<string, string> LireTableJeux()
    {
        try
        {
            return JeuDetecte.LireTable(File.ReadAllText(JeuDetecte.CheminTableWindows));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Dictionary<string, string>();
        }
    }

    private void ConstaterAlertes()
    {
        var maintenant = DateTimeOffset.Now;
        var pertes = _liaison.Pertes;
        _alertes.Constater(maintenant, new Constat(_liaison.Suivi.Etat, _serveur.Joignable,
            pertes.Alerte ? pertes.Pourcentage : null, _relance.EnCours));
        // Panneau ouvert : il dit déjà tout, les alertes attendent.
        _fenetreAlertes.Afficher(_panneau is not null ? [] : _alertes.Visibles(maintenant));

        _finAlerte.Stop();
        if (_alertes.ProchaineFin(maintenant) is { } fin)
        {
            _finAlerte.Interval = (fin - maintenant) + TimeSpan.FromMilliseconds(50);
            _finAlerte.Start();
        }
    }
}
