using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Temoin.Coeur;
using Brush = System.Windows.Media.Brush;

namespace Temoin;

/// <summary>
/// Bandeau du clip, à l'emplacement du témoin qu'il recouvre le temps de l'envoi et de la
/// confirmation. Traversé par les clics, jamais de focus ; redessiné seulement quand
/// <see cref="GardienClips"/> le demande.
/// </summary>
public partial class FenetreClip : Window
{
    private const double LargeurBarre = 430 - 2 * 14;
    private readonly Reglages _reglages;

    public FenetreClip(Reglages reglages)
    {
        InitializeComponent();
        _reglages = reglages;
        SourceInitialized += (_, _) => Natif.RendreTraversante(new WindowInteropHelper(this).Handle);
        SizeChanged += (_, _) => Positionner();
    }

    /// <summary>Miniature en JPEG venue d'OBS, null pour la laisser vide.</summary>
    public void Miniaturiser(byte[]? jpeg)
    {
        if (jpeg is null)
        {
            Miniature.Source = null;
            return;
        }
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 256;
            image.StreamSource = new MemoryStream(jpeg);
            image.EndInit();
            image.Freeze();
            Miniature.Source = image;
        }
        catch (Exception e) when (e is NotSupportedException or IOException or FileFormatException)
        {
            Miniature.Source = null;
        }
    }

    public void Afficher(Bandeau? bandeau)
    {
        if (bandeau is null)
        {
            Hide();
            return;
        }

        Titre.Text = bandeau.Titre;
        Detail.Text = bandeau.Detail;
        Detail.Visibility = bandeau.Detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Avant.Text = bandeau.Avant;
        Dossier.Text = bandeau.Dossier;
        Apres.Text = bandeau.Apres;

        var couleur = (Brush)FindResource(bandeau.Ton switch
        {
            Ton.Ok => "Ok",
            Ton.Alerte => "Alerte",
            _ => "Texte",
        });
        Dossier.Foreground = Rempli.Background = couleur;
        Avant.Foreground = bandeau.Ton == Ton.Alerte && bandeau.Dossier.Length == 0
            ? couleur : (Brush)FindResource("Doux");
        Rempli.Width = LargeurBarre * Math.Clamp(bandeau.Avancement, 0, 1);
        Barre.Visibility = bandeau.Ton == Ton.Alerte && bandeau.Avancement <= 0
            ? Visibility.Collapsed : Visibility.Visible;

        var bord = Placement.BordColle(_reglages.Y);
        Plaque.CornerRadius = bord switch
        {
            Bord.Haut => new CornerRadius(0, 0, 12, 12),
            Bord.Bas => new CornerRadius(12, 12, 0, 0),
            _ => new CornerRadius(12),
        };

        if (!IsVisible) Show();
        Positionner();
    }

    private void Positionner()
    {
        if (!IsVisible) return;
        // À la place du témoin : même zone que lui.
        var zone = ZoneEcran.De(_reglages.ToutEnBas);
        var (gauche, haut) = Placement.CoinHautGauche(_reglages.X, _reglages.Y,
            zone.Width, zone.Height, ActualWidth, ActualHeight);
        Left = zone.Left + gauche;
        Top = zone.Top + haut;
    }
}
