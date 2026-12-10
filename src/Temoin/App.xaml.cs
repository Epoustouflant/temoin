using System.Drawing;
using System.IO;
using System.Windows;
using Temoin.Coeur;
using Forms = System.Windows.Forms;

namespace Temoin;

public partial class App : System.Windows.Application
{
    private Mutex? _instance;
    private readonly CancellationTokenSource _arret = new();
    private LiaisonObs _liaison = null!;
    private FenetreTemoin _fenetre = null!;
    private GardienClips _clips = null!;
    private Forms.NotifyIcon _icone = null!;
    private Reglages _reglages = null!;
    private FenetrePlacement? _placement;
    private readonly Dictionary<Affichage, Forms.ToolStripMenuItem> _choixAffichage = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (!PrendreInstance(e.Args))
        {
            Shutdown();
            return;
        }

        _reglages = Reglages.Charger(Reglages.CheminWindows);
        _liaison = new LiaisonObs(LireConfigObs, action => Dispatcher.BeginInvoke(action));
        _fenetre = new FenetreTemoin(_liaison, _reglages);
        _clips = new GardienClips(_liaison, new FenetreClip(_reglages));
        _liaison.Change += MettreAJourIcone;
        CreerIcone();
        _fenetre.Redessiner();
        DemarrerPanneauEtAlertes();
        DemarrerMiseAJour();
        _ = _liaison.Executer(_arret.Token);
    }

    private static ConfigObs LireConfigObs()
    {
        try
        {
            return ConfigObs.Lire(File.ReadAllText(ConfigObs.CheminWindows));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return new ConfigObs(false, ConfigObs.PortParDefaut, "");
        }
    }

    private void CreerIcone()
    {
        var menu = new Forms.ContextMenuStrip();
        foreach (var (affichage, libelle) in new[]
                 {
                     (Affichage.Detaille, "Témoin détaillé"),
                     (Affichage.Minimal, "Témoin minimal"),
                     (Affichage.Masque, "Témoin masqué"),
                 })
        {
            var item = new Forms.ToolStripMenuItem(libelle) { Checked = _reglages.Affichage == affichage };
            item.Click += (_, _) => ChoisirAffichage(affichage);
            _choixAffichage[affichage] = item;
            menu.Items.Add(item);
        }
        // Ouvert une fois le menu refermé, pour que le placement garde le focus.
        menu.Items.Add("Placer le témoin…", null,
            (_, _) => Dispatcher.BeginInvoke(OuvrirPlacement, System.Windows.Threading.DispatcherPriority.ApplicationIdle));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(CreerItemMiseAJour());
        menu.Items.Add("Quitter", null, (_, _) => Quitter());

        _icone = new Forms.NotifyIcon
        {
            Icon = DessinerIcone(),
            ContextMenuStrip = menu,
            Visible = true,
        };
        MettreAJourIcone();
    }

    private void ChoisirAffichage(Affichage affichage)
    {
        _reglages.Affichage = affichage;
        foreach (var (a, item) in _choixAffichage) item.Checked = a == affichage;
        _reglages.Enregistrer(Reglages.CheminWindows);
        _fenetre.Appliquer(_reglages);
        _panneau?.AfficherAffichage(affichage);
    }

    /// <summary>Ouvre le placement du témoin (menu de l'icône, panneau complet).</summary>
    public void OuvrirPlacement()
    {
        if (_placement is not null)
        {
            _placement.Activate();
            return;
        }
        _placement = new FenetrePlacement(_fenetre, _reglages, position =>
        {
            _reglages.X = position.X;
            _reglages.Y = position.Y;
            _reglages.Enregistrer(Reglages.CheminWindows);
        });
        _placement.Closed += (_, _) => _placement = null;
        _placement.Show();
    }

    private void MettreAJourIcone()
    {
        var texte = _liaison.Suivi.Etat switch
        {
            EtatObs.Enregistre => "Témoin : replay en cours",
            EtatObs.TamponArrete => "Témoin : replay arrêté dans OBS",
            _ => $"Témoin : {_liaison.Probleme ?? "OBS injoignable"}",
        };
        _icone.Text = texte.Length > 63 ? texte[..63] : texte;
    }

    /// <summary>Point rouge sur fond sombre, dessiné à la volée : pas de fichier .ico à livrer.</summary>
    private static Icon DessinerIcone()
    {
        using var image = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(image))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var fond = new SolidBrush(Color.FromArgb(230, 18, 20, 26));
            using var rouge = new SolidBrush(Color.FromArgb(255, 59, 59));
            g.FillEllipse(fond, 1, 1, 30, 30);
            g.FillEllipse(rouge, 9, 9, 14, 14);
        }
        return Icon.FromHandle(image.GetHicon());
    }

    private void Quitter()
    {
        _arret.Cancel();
        _icone.Visible = false;
        _icone.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        _minuterieMiseAJour?.Stop();
        base.OnExit(e);
    }
}
