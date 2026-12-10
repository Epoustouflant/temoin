using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows.Threading;
using Temoin.Coeur;
using Forms = System.Windows.Forms;

namespace Temoin;

/// <summary>
/// Mise à jour depuis les publications GitHub du dépôt : vérifiée une minute après le lancement puis
/// chaque jour, et à la demande depuis le panneau (Alt+Z), qui montre la version et propose
/// l'installation. Rien ne s'installe seul : Léo choisit le moment.
/// </summary>
public partial class App
{
    /// <summary>Argument du Témoin relancé après une mise à jour : il attend que l'ancien se ferme.</summary>
    private const string ArgumentApresMiseAJour = "--apres-mise-a-jour";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private DispatcherTimer _minuterieMiseAJour = null!;
    private VersionPubliee? _disponible;
    private Version? _versionAnnoncee;
    private PhaseMiseAJour _phaseMiseAJour;
    private string? _erreurMiseAJour;
    private DateTimeOffset? _miseAJourVerifieeA;

    /// <summary>L'état de la mise à jour a changé : le panneau ouvert se redessine.</summary>
    private event Action? MiseAJourChange;

    private static string CheminExe => Environment.ProcessPath!;

    /// <summary>Version de cet exe, sur trois chiffres (0.1.N) comme les tags de la CI.</summary>
    private static Version VersionActuelle
    {
        get
        {
            var v = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }
    }

    private EtatMiseAJour EtatMiseAJour =>
        new(VersionActuelle, _phaseMiseAJour, _disponible?.Version, _erreurMiseAJour, _miseAJourVerifieeA);

    /// <summary>Bouton du panneau : installer la version connue, sinon vérifier.</summary>
    private Task AgirMiseAJour() => _disponible is { } d ? Installer(d) : Rechercher(manuelle: true);

    private void DemarrerMiseAJour()
    {
        MiseAJour.Nettoyer(CheminExe);
        _minuterieMiseAJour = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _minuterieMiseAJour.Tick += async (_, _) =>
        {
            _minuterieMiseAJour.Interval = TimeSpan.FromDays(1);
            await Rechercher(manuelle: false);
        };
        _minuterieMiseAJour.Start();
    }

    private void ChangerMiseAJour(PhaseMiseAJour phase, string? erreur)
    {
        _phaseMiseAJour = phase;
        _erreurMiseAJour = erreur;
        MiseAJourChange?.Invoke();
    }

    private async Task Rechercher(bool manuelle)
    {
        if (_phaseMiseAJour != PhaseMiseAJour.Attente) return;
        ChangerMiseAJour(PhaseMiseAJour.Recherche, null);
        var r = await new SourceMiseAJour(Http).Verifier(VersionActuelle, _arret.Token);
        if (r.Erreur is null) _miseAJourVerifieeA = DateTimeOffset.Now;
        if (r.Disponible is not null) _disponible = r.Disponible;
        ChangerMiseAJour(PhaseMiseAJour.Attente, r.Erreur);

        // Demandée depuis le panneau, la réponse s'y lit. Trouvée seule, une nouvelle version
        // s'annonce une fois par une bulle.
        if (!manuelle && _disponible is { } dispo && dispo.Version != _versionAnnoncee)
        {
            _versionAnnoncee = dispo.Version;
            _icone.ShowBalloonTip(5000, $"Témoin {dispo.Version} disponible",
                "Alt+Z > Installer : Témoin se relance en quelques secondes.", Forms.ToolTipIcon.Info);
        }
    }

    private async Task Installer(VersionPubliee version)
    {
        if (_phaseMiseAJour != PhaseMiseAJour.Attente) return;
        ChangerMiseAJour(PhaseMiseAJour.Telechargement, null);
        var nouveau = CheminExe + ".nouveau";
        var erreur = await new SourceMiseAJour(Http).Telecharger(version, nouveau, _arret.Token);
        if (erreur is null)
        {
            try
            {
                MiseAJour.Remplacer(CheminExe, nouveau);
                Process.Start(new ProcessStartInfo(CheminExe, ArgumentApresMiseAJour) { UseShellExecute = false });
                Quitter();
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                erreur = "Impossible de remplacer Temoin.exe : relance Témoin puis réessaie";
            }
        }
        ChangerMiseAJour(PhaseMiseAJour.Attente, erreur);
    }

    /// <summary>
    /// Verrou d'instance. Relancé après une mise à jour, Témoin attend que l'ancien l'ait rendu
    /// (il se ferme aussitôt après l'avoir lancé).
    /// </summary>
    private bool PrendreInstance(string[] arguments)
    {
        _instance = new Mutex(true, @"Local\Temoin", out var seule);
        if (seule || !arguments.Contains(ArgumentApresMiseAJour)) return seule;
        try
        {
            return _instance.WaitOne(TimeSpan.FromSeconds(15));
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }
}
