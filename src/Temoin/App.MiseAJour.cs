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
/// chaque jour, et à la demande par le menu de l'icône. Rien ne s'installe seul : Léo choisit le moment.
/// </summary>
public partial class App
{
    /// <summary>Argument du Témoin relancé après une mise à jour : il attend que l'ancien se ferme.</summary>
    private const string ArgumentApresMiseAJour = "--apres-mise-a-jour";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private Forms.ToolStripMenuItem _itemMiseAJour = null!;
    private DispatcherTimer _minuterieMiseAJour = null!;
    private VersionPubliee? _disponible;
    private Version? _versionAnnoncee;
    private bool _miseAJourEnCours;

    /// <summary>Jeton GitHub en lecture seule du dépôt privé, posé à la main sur le PC, jamais versionné.</summary>
    private static string CheminJeton =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Temoin", "jeton-github.txt");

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

    private Forms.ToolStripMenuItem CreerItemMiseAJour()
    {
        _itemMiseAJour = new Forms.ToolStripMenuItem("Rechercher une mise à jour");
        _itemMiseAJour.Click += async (_, _) =>
        {
            if (_disponible is not null) await Installer(_disponible);
            else await Rechercher(manuelle: true);
        };
        return _itemMiseAJour;
    }

    private void DemarrerMiseAJour()
    {
        MiseAJour.Nettoyer(CheminExe);
        AfficherMiseAJour();
        _minuterieMiseAJour = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _minuterieMiseAJour.Tick += async (_, _) =>
        {
            _minuterieMiseAJour.Interval = TimeSpan.FromDays(1);
            await Rechercher(manuelle: false);
        };
        _minuterieMiseAJour.Start();
    }

    private static string? LireJeton()
    {
        try
        {
            return File.ReadAllText(CheminJeton).Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task Rechercher(bool manuelle)
    {
        if (_miseAJourEnCours) return;
        _miseAJourEnCours = true;
        _itemMiseAJour.Enabled = false;
        _itemMiseAJour.Text = "Recherche d'une mise à jour…";
        var r = await new SourceMiseAJour(Http, LireJeton()).Verifier(VersionActuelle, _arret.Token);
        _miseAJourEnCours = false;
        _itemMiseAJour.Enabled = true;
        if (r.Disponible is not null) _disponible = r.Disponible;
        AfficherMiseAJour();

        if (r.Erreur is { } erreur)
        {
            // Une vérification automatique qui échoue ne dérange pas : le menu le dira à la prochaine.
            if (manuelle) _icone.ShowBalloonTip(5000, "Mise à jour impossible", erreur, Forms.ToolTipIcon.Warning);
        }
        else if (_disponible is { } dispo && (manuelle || dispo.Version != _versionAnnoncee))
        {
            _versionAnnoncee = dispo.Version;
            _icone.ShowBalloonTip(5000, $"Témoin {dispo.Version} disponible",
                "Menu de l'icône > Installer : Témoin se relance en quelques secondes.", Forms.ToolTipIcon.Info);
        }
        else if (manuelle)
        {
            _icone.ShowBalloonTip(3000, "Témoin est à jour", $"Version {VersionActuelle}", Forms.ToolTipIcon.None);
        }
    }

    private void AfficherMiseAJour() =>
        _itemMiseAJour.Text = _disponible is { } d
            ? $"Installer la version {d.Version}"
            : $"Rechercher une mise à jour (version {VersionActuelle})";

    private async Task Installer(VersionPubliee version)
    {
        if (_miseAJourEnCours) return;
        _miseAJourEnCours = true;
        _itemMiseAJour.Enabled = false;
        _itemMiseAJour.Text = $"Téléchargement de la version {version.Version}…";
        var nouveau = CheminExe + ".nouveau";
        var erreur = await new SourceMiseAJour(Http, LireJeton()).Telecharger(version, nouveau, _arret.Token);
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
        _miseAJourEnCours = false;
        _itemMiseAJour.Enabled = true;
        AfficherMiseAJour();
        _icone.ShowBalloonTip(5000, "Mise à jour impossible", erreur, Forms.ToolTipIcon.Warning);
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
