using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Temoin.Coeur;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Brush = System.Windows.Media.Brush;
using Forms = System.Windows.Forms;

namespace Temoin;

/// <summary>
/// Panneau complet (Alt+Z, panneau2.png) : au centre de l'écran, le jeu assombri et flouté
/// derrière. Il prend la souris et le clavier tant qu'il est ouvert, puis rend la main à la
/// fenêtre qui l'avait. Créé à l'ouverture et détruit à la fermeture : fermé, il ne coûte rien.
/// </summary>
public partial class FenetrePanneau : Window
{
    private sealed record LigneClip(string Jeu, string Chemin, string Detail);

    private readonly LiaisonObs _liaison;
    private readonly ServeurClips _serveur;
    private readonly DispatcherTimer _vif;
    private nint _precedente;
    private bool _fermeture;
    private bool _choixEnCours;

    /// <summary>Estimation de la mémoire du tampon, d'après le profil OBS ; null si inconnue.</summary>
    public MemoireTampon? MemoireTampon { get; set; }

    public event Action<Affichage>? AffichageChoisi;
    public event Action? PlacementDemande;

    internal FenetrePanneau(LiaisonObs liaison, ServeurClips serveur)
    {
        InitializeComponent();
        _liaison = liaison;
        _serveur = serveur;
        // Niveau du micro et durée en mémoire : 4 fois par seconde, panneau ouvert seulement.
        _vif = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(250) };
        _vif.Tick += (_, _) => RedessinerVif();
        _liaison.Change += RedessinerSiOuvert;
        _liaison.Statistiques += RedessinerSiOuvert;
        _serveur.Change += RedessinerSiOuvert;
        Closed += (_, _) =>
        {
            _vif.Stop();
            _liaison.Change -= RedessinerSiOuvert;
            _liaison.Statistiques -= RedessinerSiOuvert;
            _serveur.Change -= RedessinerSiOuvert;
        };
        // Sans capture de l'écran (refusée), le flou de Windows, plus fort que la maquette.
        SourceInitialized += (_, _) =>
        {
            if (Fond.Source is null) Natif.FlouterDerriere(new WindowInteropHelper(this).Handle);
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Fermer();
        };
        // Alt+Tab vers une autre fenêtre : le panneau s'efface sans reprendre la main.
        Deactivated += (_, _) =>
        {
            if (!_fermeture) Fermer(rendreLaMain: false);
        };
    }

    public void Ouvrir(JeuDetecte jeu, Affichage affichage, nint precedente)
    {
        _precedente = precedente;
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        Fond.Source = CapturerEcran();
        AfficherJeu(jeu);
        AfficherAffichage(affichage);
        Redessiner();
        Show();
        Activate();
        _vif.Start();
        _ = ChargerClips();
    }

    public void AfficherJeu(JeuDetecte jeu)
    {
        Jeu.Text = jeu.Nom;
        Source.Text = jeu.Source;
    }

    public void AfficherAffichage(Affichage affichage)
    {
        _choixEnCours = true;
        (affichage switch
        {
            Affichage.Minimal => Minimal,
            Affichage.Masque => Masque,
            _ => Detaille,
        }).IsChecked = true;
        _choixEnCours = false;
    }

    public void Fermer(bool rendreLaMain = true)
    {
        if (_fermeture) return;
        _fermeture = true;
        Close();
        if (rendreLaMain && _precedente != 0 && Natif.IsWindow(_precedente)) Natif.SetForegroundWindow(_precedente);
    }

    /// <summary>
    /// L'écran principal tel qu'il est avant l'ouverture, flouté ensuite par l'image (une fois, pas
    /// de rendu continu). Le flou de Windows derrière une fenêtre a un rayon fixe, bien plus fort que
    /// la maquette ; en échange, le jeu reste figé derrière le panneau tant qu'il est ouvert.
    /// </summary>
    private static BitmapSource? CapturerEcran()
    {
        try
        {
            var zone = Forms.Screen.PrimaryScreen!.Bounds;
            using var image = new Bitmap(zone.Width, zone.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(image)) g.CopyFromScreen(zone.Location, System.Drawing.Point.Empty, zone.Size);
            var hbitmap = image.GetHbitmap();
            try
            {
                var source = Imaging.CreateBitmapSourceFromHBitmap(hbitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                Natif.DeleteObject(hbitmap);
            }
        }
        catch (Exception e) when (e is Win32Exception or ExternalException or ArgumentException)
        {
            return null;
        }
    }

    private void RedessinerSiOuvert()
    {
        if (!_fermeture) Redessiner();
    }

    private void Redessiner()
    {
        var connecte = _liaison.Suivi.Etat != EtatObs.Deconnecte;

        if (!connecte) Valeur(Encodeur, "—", "Doux");
        else if (_liaison.Pertes.Alerte)
            Valeur(Encodeur, $"{FormatPanneau.ImagesPerdues(_liaison.Pertes.Perdues)} ({FormatPanneau.Pourcent(_liaison.Pertes.Pourcentage)})", "Alerte");
        else Valeur(Encodeur, FormatPanneau.ImagesPerdues(_liaison.Pertes.Perdues), "Ok");

        Valeur(Serveur, _serveur.Texte, _serveur.Joignable switch { true => "Ok", false => "Rec", null => "Doux" });

        if (!connecte) Valeur(Micro, "OBS fermé", "Doux");
        else if (_liaison.EntreeMicro is null) Valeur(Micro, "aucun micro dans OBS", "Doux");
        else Valeur(Micro, _liaison.NomMicro ?? _liaison.EntreeMicro, _liaison.Suivi.MicroSilencieux ? "Alerte" : "Texte");

        RedessinerVif();
    }

    /// <summary>Ce qui bouge tout seul : durée en mémoire, jauge, niveau du micro.</summary>
    private void RedessinerVif()
    {
        var suivi = _liaison.Suivi;
        var maintenant = DateTimeOffset.Now;
        var enMemoire = suivi.Tampon.EnMemoire(maintenant);
        EnMemoire.Text = suivi.Etat switch
        {
            EtatObs.Enregistre => $"{Format.Duree(enMemoire)} / {Format.Duree(suivi.Tampon.DureeMax)}",
            EtatObs.TamponArrete => "replay arrêté",
            _ => "OBS fermé",
        };
        var remplissage = suivi.Tampon.Remplissage(maintenant);
        JaugePleine.Width = new GridLength(remplissage, GridUnitType.Star);
        JaugeVide.Width = new GridLength(1 - remplissage, GridUnitType.Star);

        Valeur(Memoire, suivi.Etat == EtatObs.Enregistre && MemoireTampon is { } m ? m.Texte(enMemoire) : "—",
            suivi.Etat == EtatObs.Enregistre ? "Texte" : "Doux");

        var allumees = suivi.Etat == EtatObs.Deconnecte ? 0 : AppareilMicro.Barres(suivi.NiveauMicro);
        var ok = (Brush)FindResource("Ok");
        var eteinte = (Brush)FindResource("Filet");
        for (var i = 0; i < Barres.Children.Count; i++)
        {
            var barre = (System.Windows.Shapes.Rectangle)Barres.Children[i];
            var couleur = i < allumees ? ok : eteinte;
            if (barre.Fill != couleur) barre.Fill = couleur;
        }
    }

    private void Valeur(System.Windows.Controls.TextBlock bloc, string texte, string couleur)
    {
        bloc.Text = texte;
        bloc.Foreground = (Brush)FindResource(couleur);
    }

    private async Task ChargerClips()
    {
        IReadOnlyList<Clip> clips;
        try
        {
            // Le dossier est sur le serveur : lu hors du fil de l'interface, abandonné après 5 s.
            clips = await Task.Run(() => DerniersClips.Lister(ServeurClips.DossierReel, 5)).WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TimeoutException)
        {
            clips = [];
        }
        var maintenant = DateTime.Now;
        Clips.ItemsSource = clips
            .Select(c => new LigneClip(c.Jeu, c.Chemin,
                $"{FormatPanneau.DateClip(c.Date, maintenant)}, {Format.Taille(c.Taille)}"))
            .ToList();
        AucunClip.Visibility = clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AucunClip.Text = _serveur.Joignable == false
            ? "Serveur injoignable : clips illisibles."
            : "Aucun clip pour l'instant.";
    }

    private void Affichage_Choisi(object sender, RoutedEventArgs e)
    {
        if (_choixEnCours) return;
        var choix = sender == Minimal ? Affichage.Minimal : sender == Masque ? Affichage.Masque : Affichage.Detaille;
        AffichageChoisi?.Invoke(choix);
    }

    private void Placer_Clic(object sender, RoutedEventArgs e)
    {
        Fermer(rendreLaMain: false);
        PlacementDemande?.Invoke();
    }

    private void Clip_Clic(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string chemin }) Explorer($"/select,\"{chemin}\"");
    }

    private void Dossier_Clic(object sender, RoutedEventArgs e) => Explorer($"\"{ServeurClips.DossierClips}\"");

    private void Explorer(string arguments)
    {
        Fermer(rendreLaMain: false);
        Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = false });
    }

    private void Voile_Clic(object sender, MouseButtonEventArgs e) => Fermer();
}
