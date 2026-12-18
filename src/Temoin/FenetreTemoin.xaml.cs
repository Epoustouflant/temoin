using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Temoin.Coeur;
using Brush = System.Windows.Media.Brush;

namespace Temoin;

/// <summary>
/// Témoin permanent par-dessus le jeu. Fenêtre à la taille du témoin seulement, traversée par
/// les clics, qui ne prend jamais le focus. Redessinée sur événement d'OBS, et une fois par seconde
/// tant que le tampon se remplit (rien une fois plein).
/// </summary>
public partial class FenetreTemoin : Window
{
    private readonly LiaisonObs _liaison;
    private readonly DispatcherTimer _horloge;
    private Reglages _reglages;
    /// <summary>Gardé en vie tant que la fenêtre vit : Windows l'appelle.</summary>
    private readonly Natif.RappelEvenement _premierPlanChange;
    private readonly DispatcherTimer _remonterEncore;

    public FenetreTemoin(LiaisonObs liaison, Reglages reglages)
    {
        InitializeComponent();
        _liaison = liaison;
        _reglages = reglages;
        _horloge = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1) };
        _horloge.Tick += (_, _) => Redessiner();
        _liaison.Change += Redessiner;
        SourceInitialized += (_, _) => Natif.RendreTraversante(new WindowInteropHelper(this).Handle);
        _remonterEncore = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
        _remonterEncore.Tick += (_, _) => { _remonterEncore.Stop(); RemonterSurLaBarre(); };
        _premierPlanChange = (_, _, _, _, _, _, _) => { RemonterSurLaBarre(); _remonterEncore.Start(); };
        Natif.SuivrePremierPlan(_premierPlanChange);
        SizeChanged += (_, _) => Positionner();
        Plaque.SizeChanged += (_, _) => Detourer();
        SuivreChangementsEcran();
    }

    public void Appliquer(Reglages reglages)
    {
        _reglages = reglages;
        Redessiner();
    }

    /// <summary>Au-dessus du voile de placement, sans prendre le focus.</summary>
    public void MettreAuDessus() => Natif.MettreAuDessus(new WindowInteropHelper(this).Handle);

    /// <summary>
    /// Tout en bas, le témoin est sur la barre des tâches, qui repasse devant les fenêtres
    /// toujours au-dessus dès que le premier plan change (panneau refermé, clic sur le bureau).
    /// Il remonte alors, à chaque changement seulement, et une seconde fois peu après, le temps
    /// que la barre ait fini de se replacer.
    /// </summary>
    private void RemonterSurLaBarre()
    {
        if (_reglages.ToutEnBas && IsVisible) MettreAuDessus();
    }

    public void Redessiner()
    {
        if (_reglages.Affichage == Affichage.Masque)
        {
            _horloge.Stop();
            Hide();
            return;
        }

        var suivi = _liaison.Suivi;
        var maintenant = DateTimeOffset.Now;
        var enregistre = suivi.Etat == EtatObs.Enregistre;
        var couleurPoint = (Brush)FindResource(enregistre ? "Rec" : "Doux");

        var minimal = _reglages.Affichage == Affichage.Minimal;
        Encoche.Visibility = minimal ? Visibility.Collapsed : Visibility.Visible;
        PointSeul.Visibility = minimal ? Visibility.Visible : Visibility.Collapsed;

        Point.Fill = PointMinimal.Fill = couleurPoint;
        Lueur.Opacity = LueurMinimal.Opacity = enregistre ? 1 : 0;

        Texte.Text = suivi.Etat switch
        {
            EtatObs.Enregistre => $"Replay · {Format.Duree(suivi.Tampon.EnMemoire(maintenant))}",
            EtatObs.TamponArrete => "Replay arrêté",
            _ => "OBS fermé",
        };
        Texte.Foreground = (Brush)FindResource(enregistre ? "Texte" : "Doux");

        Micro.Visibility = suivi.Etat != EtatObs.Deconnecte && _liaison.EntreeMicro is not null
            ? Visibility.Visible : Visibility.Collapsed;
        var muet = suivi.MicroSilencieux;
        IconeMicro.Stroke = (Brush)FindResource(muet ? "Alerte" : "Texte");
        BarreMicro.Visibility = muet ? Visibility.Visible : Visibility.Collapsed;

        var remplissage = suivi.Tampon.Remplissage(maintenant);
        Bande.Width = Plaque.ActualWidth * remplissage;

        var bord = Placement.BordColle(_reglages.Y);
        Plaque.CornerRadius = bord switch
        {
            Bord.Haut => new CornerRadius(0, 0, 10, 10),
            Bord.Bas => new CornerRadius(10, 10, 0, 0),
            _ => new CornerRadius(10),
        };
        Bande.VerticalAlignment = bord == Bord.Bas ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        Detourer();

        // L'horloge ne tourne que tant que la durée affichée change.
        if (enregistre && remplissage < 1) _horloge.Start(); else _horloge.Stop();

        if (!IsVisible) Show();
        Positionner();
    }

    /// <summary>
    /// Placé dans la zone de travail de l'écran principal : les aimants du bas (et d'un bord où
    /// serait la barre des tâches) la longent au lieu de passer dessous, sauf tout en bas.
    /// </summary>
    private void Positionner()
    {
        if (!IsLoaded && !IsVisible) return;
        var zone = ZoneEcran.De(_reglages.ToutEnBas);
        var (gauche, haut) = Placement.CoinHautGauche(_reglages.X, _reglages.Y,
            zone.Width, zone.Height, ActualWidth, ActualHeight);
        Left = zone.Left + gauche;
        Top = zone.Top + haut;
        // La plaque a pu changer de largeur (texte) : la ligne suit.
        Bande.Width = Plaque.ActualWidth * _liaison.Suivi.Tampon.Remplissage(DateTimeOffset.Now);
    }

    /// <summary>
    /// Découpe l'encoche selon les coins arrondis de la plaque : sans cela, la ligne du tampon
    /// dépasse de l'arrondi à ses extrémités. Calculé au changement de taille ou de bord seulement.
    /// </summary>
    private void Detourer()
    {
        var (l, h) = (Plaque.ActualWidth, Plaque.ActualHeight);
        if (l <= 0 || h <= 0) return;
        var r = Plaque.CornerRadius;
        var contour = new StreamGeometry();
        using (var g = contour.Open())
        {
            g.BeginFigure(new System.Windows.Point(r.TopLeft, 0), true, true);
            g.LineTo(new System.Windows.Point(l - r.TopRight, 0), false, false);
            Coin(g, l, r.TopRight, r.TopRight);
            g.LineTo(new System.Windows.Point(l, h - r.BottomRight), false, false);
            Coin(g, l - r.BottomRight, h, r.BottomRight);
            g.LineTo(new System.Windows.Point(r.BottomLeft, h), false, false);
            Coin(g, 0, h - r.BottomLeft, r.BottomLeft);
            g.LineTo(new System.Windows.Point(0, r.TopLeft), false, false);
            Coin(g, r.TopLeft, 0, r.TopLeft);
        }
        contour.Freeze();
        Encoche.Clip = contour;

        static void Coin(StreamGeometryContext g, double x, double y, double rayon)
        {
            if (rayon > 0)
                g.ArcTo(new System.Windows.Point(x, y), new System.Windows.Size(rayon, rayon), 0,
                    false, SweepDirection.Clockwise, false, false);
        }
    }

    private void SuivreChangementsEcran()
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(Positionner);
        // Barre des tâches déplacée, agrandie ou masquée : la zone de travail change.
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.WorkArea)) Dispatcher.BeginInvoke(Positionner);
        };
    }
}
