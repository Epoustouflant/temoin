using System.Windows;
using System.Windows.Interop;
using Temoin.Coeur;
using Brush = System.Windows.Media.Brush;

namespace Temoin;

/// <summary>
/// Alertes en jeu, traversées par les clics et sans jamais prendre le focus, comme le témoin.
/// Rien n'est dessiné tant que tout va bien : la fenêtre est cachée.
/// </summary>
public partial class FenetreAlertes : Window
{
    private sealed record Carte(string Titre, string Texte, Brush Lisere, CornerRadius Coins, Thickness Marge);

    public FenetreAlertes()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Natif.RendreTraversante(new WindowInteropHelper(this).Handle);
        SizeChanged += (_, _) => Positionner();
    }

    public void Afficher(IReadOnlyList<Alerte> alertes)
    {
        if (alertes.Count == 0)
        {
            Liste.ItemsSource = null;
            Hide();
            return;
        }
        Liste.ItemsSource = alertes.Select((a, i) => new Carte(
            a.Titre,
            a.Texte,
            (Brush)FindResource(a.Gravite switch { Gravite.Grave => "Rec", Gravite.Alerte => "Alerte", _ => "Doux" }),
            i == 0 ? new CornerRadius(0, 0, 8, 0) : new CornerRadius(0, 8, 8, 0),
            new Thickness(0, 0, 0, i == alertes.Count - 1 ? 0 : 10))).ToList();
        if (!IsVisible) Show();
        Positionner();
    }

    /// <summary>En haut à droite, à 7 % du bord comme sur la maquette (110 px sur 1600).</summary>
    private void Positionner()
    {
        var ecran = SystemParameters.PrimaryScreenWidth;
        Left = ecran - ActualWidth - Math.Round(ecran * 0.07);
        Top = 0;
    }
}
