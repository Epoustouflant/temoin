using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Temoin.Coeur;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace Temoin;

/// <summary>
/// Placement du témoin (placement.png) : voile plein écran qui prend la souris et le clavier le
/// temps de choisir. Le témoin reste sa propre fenêtre, gardée juste au-dessus, et suit le glisser
/// en aperçu ; rien n'est retenu avant Entrée. Échap, ou quitter la fenêtre, annule.
/// </summary>
public partial class FenetrePlacement : Window
{
    private static readonly (double X, double Y)[] Aimants =
        [(0, 0), (0.5, 0), (1, 0), (0, 0.5), (0.5, 0.5), (1, 0.5), (0, 1), (0.5, 1), (1, 1)];

    private readonly FenetreTemoin _temoin;
    private readonly Reglages _reglages;
    private readonly Action<Position> _valider;
    private readonly Reglages _apercu;
    private Position _position;
    private Vector _prise;
    private bool _fini;
    private bool _active;

    public FenetrePlacement(FenetreTemoin temoin, Reglages reglages, Action<Position> valider)
    {
        InitializeComponent();
        _temoin = temoin;
        _reglages = reglages;
        _valider = valider;
        // Masqué, il faut tout de même le voir pour le placer.
        _apercu = new Reglages
        {
            Affichage = reglages.Affichage == Affichage.Masque ? Affichage.Detaille : reglages.Affichage,
            X = reglages.X,
            Y = reglages.Y,
            ToutEnBas = reglages.ToutEnBas,
        };
        _position = new Position(reglages.X, reglages.Y, AimantDe(reglages.X), AimantDe(reglages.Y),
            reglages.ToutEnBas);

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        // Au-dessus de la barre des tâches, comme les aimants du bas.
        Consigne.Margin = new Thickness(0, 0, 0, 60 + Math.Max(0, Height - Zone.Bottom));

        _temoin.SizeChanged += TemoinBouge;
        _temoin.LocationChanged += TemoinBouge;
        Loaded += (_, _) =>
        {
            Appliquer();
            Activate();
            _temoin.MettreAuDessus();
        };
        // Quitter la fenêtre (Alt+Tab, clic dans le jeu) annule, mais seulement une fois qu'elle
        // a eu la main : le menu de l'icône qui se ferme rend un instant le focus ailleurs.
        Activated += (_, _) => _active = true;
        Deactivated += (_, _) => { if (_active) Terminer(null); };
    }

    /// <summary>Zone des aimants ordinaires : l'écran principal sans la barre des tâches.</summary>
    private static Rect Zone => ZoneEcran.De(toutEnBas: false);

    private static double? AimantDe(double ancrage) => ancrage is 0 or 0.5 or 1 ? ancrage : null;

    private Rect Cadre => new(_temoin.Left, _temoin.Top, _temoin.ActualWidth, _temoin.ActualHeight);

    private void Appliquer()
    {
        _apercu.X = _position.X;
        _apercu.Y = _position.Y;
        _apercu.ToutEnBas = _position.ToutEnBas;
        _temoin.Appliquer(_apercu);
        TracerScene();
    }

    private void TemoinBouge(object? sender, EventArgs e) => TracerScene();

    /// <summary>
    /// Repères des aimants à la taille du témoin (les neuf de la zone, et trois tout en bas s'il
    /// reste la barre des tâches dessous), contour de saisie et guides.
    /// </summary>
    private void TracerScene()
    {
        var cadre = Cadre;
        if (cadre.Width <= 0) return;

        Reperes.Children.Clear();
        var toutEnBas = ZoneEcran.SousLaZone > 0
            ? new[] { (0.0, 1.0), (0.5, 1.0), (1.0, 1.0) }.Select(a => (a.Item1, a.Item2, true))
            : [];
        foreach (var (x, y, bas) in Aimants.Select(a => (a.X, a.Y, false)).Concat(toutEnBas))
        {
            var zone = ZoneEcran.De(bas);
            var (g, h) = Placement.CoinHautGauche(x, y, zone.Width, zone.Height, cadre.Width, cadre.Height);
            var repere = new Rectangle
            {
                Width = cadre.Width,
                Height = cadre.Height,
                RadiusX = 8,
                RadiusY = 8,
                Stroke = new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF)),
                StrokeThickness = 1,
                StrokeDashArray = [4, 3],
            };
            Canvas.SetLeft(repere, zone.Left + g);
            Canvas.SetTop(repere, zone.Top + h);
            Reperes.Children.Add(repere);
        }

        Saisie.Width = cadre.Width + 10;
        Saisie.Height = cadre.Height + 10;
        Canvas.SetLeft(Saisie, cadre.Left - 5);
        Canvas.SetTop(Saisie, cadre.Top - 5);

        var z = ZoneEcran.De(_position.ToutEnBas);
        GuideX.Visibility = _position.AimantX is null ? Visibility.Collapsed : Visibility.Visible;
        if (_position.AimantX is { } ax)
        {
            Canvas.SetTop(GuideX, z.Top);
            GuideX.Height = z.Height;
            Canvas.SetLeft(GuideX, Math.Clamp(cadre.Left + ax * cadre.Width - 0.5, z.Left, z.Right - 1));
        }
        GuideY.Visibility = _position.AimantY is null ? Visibility.Collapsed : Visibility.Visible;
        if (_position.AimantY is { } ay)
        {
            Canvas.SetLeft(GuideY, z.Left);
            GuideY.Width = z.Width;
            Canvas.SetTop(GuideY, Math.Clamp(cadre.Top + ay * cadre.Height - 0.5, z.Top, z.Bottom - 1));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var point = e.GetPosition(this);
        var cadre = Cadre;
        cadre.Inflate(6, 6);
        // Saisi par lui-même, il garde le point de prise ; ailleurs, il saute sous la souris.
        _prise = cadre.Contains(point)
            ? point - new Point(_temoin.Left, _temoin.Top)
            : new Vector(_temoin.ActualWidth / 2, _temoin.ActualHeight / 2);
        CaptureMouse();
        Deplacer(point);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var point = e.GetPosition(this);
        if (IsMouseCaptured)
        {
            Deplacer(point);
            return;
        }
        var cadre = Cadre;
        cadre.Inflate(6, 6);
        Cursor = cadre.Contains(point) ? Cursors.SizeAll : Cursors.Hand;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    private void Deplacer(Point point)
    {
        var coin = point - _prise;
        var zone = Zone;
        _position = Placement.Aimanter(coin.X - zone.Left, coin.Y - zone.Top, zone.Width, zone.Height,
            _temoin.ActualWidth, _temoin.ActualHeight, ZoneEcran.SousLaZone);
        Appliquer();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                Terminer(_position);
                break;
            case Key.Escape:
                Terminer(null);
                break;
            case Key.R:
                _position = Placement.EnHaut;
                Appliquer();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>Valide la position choisie, ou rend au témoin la sienne (null).</summary>
    private void Terminer(Position? choisie)
    {
        if (_fini) return;
        _fini = true;
        _temoin.SizeChanged -= TemoinBouge;
        _temoin.LocationChanged -= TemoinBouge;
        if (choisie is { } p) _valider(p);
        _temoin.Appliquer(_reglages);
        Close();
    }
}
