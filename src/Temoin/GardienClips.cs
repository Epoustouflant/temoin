using System.IO;
using System.Windows.Threading;
using Temoin.Coeur;

namespace Temoin;

/// <summary>
/// Suit chaque clip, d'Alt+F10 à sa confirmation, et tient le bandeau à jour. Rien ne tourne entre
/// deux clips : le fichier d'annonce du script OBS est surveillé par le système, et l'avancement
/// n'est relevé (trois fois par seconde) que pendant l'envoi.
/// </summary>
internal sealed class GardienClips
{
    private static readonly TimeSpan PasAvancement = TimeSpan.FromMilliseconds(300);
    /// <summary>Attente de l'annonce du rangement après la confirmation d'OBS.</summary>
    private static readonly TimeSpan AttenteRangement = TimeSpan.FromSeconds(3);
    /// <summary>Une annonce plus vieille date d'avant le lancement de l'overlay.</summary>
    private static readonly TimeSpan AnnonceRecente = TimeSpan.FromSeconds(30);

    private readonly LiaisonObs _liaison;
    private readonly FenetreClip _fenetre;
    private readonly Dispatcher _ui;
    private readonly EnvoiClip _envoi = new();
    private readonly DispatcherTimer _avancement;
    private readonly DispatcherTimer _echeance;
    private readonly DispatcherTimer _attenteRangement;
    private readonly FileSystemWatcher? _veille;

    private AnnonceClip? _annonce;
    private string? _cheminSauve;
    private long _sortieDepart;
    private DateTimeOffset _debutEnvoi;
    private bool _releveEnCours;
    /// <summary>Vrai d'Alt+F10 à la confirmation : la miniature est déjà prise.</summary>
    private bool _clipAnnonce;
    /// <summary>Fichier qu'OBS est en train d'écrire, repéré au premier relevé qui le trouve.</summary>
    private volatile string? _fichierEnCours;
    /// <summary>Veille du dossier des clips, ouverte seulement pendant l'envoi.</summary>
    private FileSystemWatcher? _veilleClips;
    private string? _dossierReel;

    public GardienClips(LiaisonObs liaison, FenetreClip fenetre)
    {
        _liaison = liaison;
        _fenetre = fenetre;
        _ui = fenetre.Dispatcher;
        _avancement = new DispatcherTimer(DispatcherPriority.Background) { Interval = PasAvancement };
        _avancement.Tick += async (_, _) => await ReleverAvancement();
        _echeance = new DispatcherTimer(DispatcherPriority.Render);
        _echeance.Tick += (_, _) => Redessiner();
        _attenteRangement = new DispatcherTimer { Interval = AttenteRangement };
        _attenteRangement.Tick += (_, _) => Confirmer();

        _liaison.ClipEnregistre += SurClipEnregistre;

        var dossier = DossierScripts;
        if (Directory.Exists(dossier))
        {
            _veille = new FileSystemWatcher(dossier, AnnonceClip.NomFichier)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };
            _veille.Changed += (_, _) => _ui.BeginInvoke(LireAnnonce);
            _veille.Created += (_, _) => _ui.BeginInvoke(LireAnnonce);
            _veille.EnableRaisingEvents = true;
        }
    }

    /// <summary>Dossier des scripts d'OBS, où <c>replay_par_jeu.lua</c> écrit son annonce.</summary>
    private static string DossierScripts =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio", "scripts");

    private async void LireAnnonce()
    {
        var annonce = await Task.Run(() =>
        {
            // Le script écrit le fichier d'un coup ; s'il est encore ouvert, la notification suivante suffira.
            try { return AnnonceClip.Lire(File.ReadAllText(Path.Combine(DossierScripts, AnnonceClip.NomFichier))); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        });
        var maintenant = DateTimeOffset.Now;
        if (annonce is null || annonce == _annonce || maintenant - annonce.Quand > AnnonceRecente) return;
        _annonce = annonce;

        if (annonce.Erreur == AnnonceClip.ErreurTamponArrete)
        {
            _envoi.Impossible(maintenant);
            _fenetre.Miniaturiser(null);
            Redessiner();
        }
        else if (annonce.Source is null)
        {
            await Commencer(annonce.Jeu);
        }
        else if (_cheminSauve is not null && annonce.Concerne(_cheminSauve))
        {
            Confirmer();
        }
    }

    /// <summary>Alt+F10 : le clip part vers le serveur.</summary>
    private async Task Commencer(string? jeu)
    {
        var maintenant = DateTimeOffset.Now;
        _cheminSauve = null;
        _debutEnvoi = maintenant;
        _clipAnnonce = true;
        _fichierEnCours = null;
        VeillerDossierClips();
        _sortieDepart = await _liaison.OctetsEcritsParLeTampon() ?? 0;
        _envoi.Commencer(maintenant, jeu, _liaison.Suivi.Tampon.EnMemoire(maintenant), _sortieDepart);
        _fenetre.Miniaturiser(null);
        Redessiner();
        _avancement.Start();
        // Ce qu'OBS enregistre à l'instant d'Alt+F10 : la fin du clip.
        _fenetre.Miniaturiser(await _liaison.CaptureScene(256));
    }

    private void SurClipEnregistre(string chemin)
    {
        _cheminSauve = chemin;
        if (_annonce?.Concerne(chemin) == true) Confirmer();
        else _attenteRangement.Start(); // le script n'a pas encore rangé le clip
    }

    /// <summary>OBS a écrit le clip ; le script l'a rangé, ou ne l'a pas dit à temps.</summary>
    private async void Confirmer()
    {
        _attenteRangement.Stop();
        ArreterAvancement();
        if (_cheminSauve is not { } chemin) return;
        _cheminSauve = null;

        var annonce = _annonce?.Concerne(chemin) == true ? _annonce : null;
        if (!_clipAnnonce) _fenetre.Miniaturiser(await _liaison.CaptureScene(256));
        _clipAnnonce = false;

        var fichier = annonce?.Fichier ?? chemin;
        var taille = await Task.Run(() =>
        {
            try { return new FileInfo(CheminReel.Resoudre(fichier)).Length; }
            catch (IOException) { return -1L; }
            catch (UnauthorizedAccessException) { return -1L; }
        });
        if (taille < 0) taille = Math.Max(0, (await _liaison.OctetsEcritsParLeTampon() ?? _sortieDepart) - _sortieDepart);

        _envoi.Enregistre(DateTimeOffset.Now, annonce?.Jeu, taille,
            range: annonce?.Erreur != AnnonceClip.ErreurRangement,
            duree: _liaison.Suivi.Tampon.EnMemoire(DateTimeOffset.Now));
        Redessiner();
    }

    /// <summary>Taille du fichier en cours d'écriture et octets donnés par le tampon.</summary>
    private async Task ReleverAvancement()
    {
        var maintenant = DateTimeOffset.Now;
        if (!_envoi.EnvoiEnCours(maintenant))
        {
            ArreterAvancement();
            Redessiner();
            return;
        }
        if (_releveEnCours) return;
        _releveEnCours = true;
        try
        {
            var dossier = _dossierReel;
            var debut = _debutEnvoi.LocalDateTime.AddSeconds(-5);
            var ecrit = dossier is null ? 0 : await Task.Run(() => TailleDuClipEnCours(dossier, debut));
            var sortie = await _liaison.OctetsEcritsParLeTampon() ?? _sortieDepart;
            if (_envoi.Avancer(DateTimeOffset.Now, ecrit, sortie)) Redessiner();
        }
        finally
        {
            _releveEnCours = false;
        }
    }

    /// <summary>
    /// Windows garde la liste d'un dossier SMB en cache une dizaine de secondes : le fichier qu'OBS
    /// vient de créer n'y paraît pas à temps. La notification du dossier, elle, arrive aussitôt.
    /// </summary>
    private void VeillerDossierClips()
    {
        _veilleClips?.Dispose();
        _veilleClips = null;
        _dossierReel = null;
        if (_liaison.DossierClips is not { } dossierObs) return;
        try
        {
            // Sans lien : un Témoin lancé par l'installeur ne traverse pas C:\GeForceVideos (CheminReel).
            var dossier = _dossierReel = CheminReel.Resoudre(dossierObs);
            var veille = new FileSystemWatcher(dossier) { NotifyFilter = NotifyFilters.FileName };
            veille.Created += (_, e) => _fichierEnCours ??= e.FullPath;
            veille.EnableRaisingEvents = true;
            _veilleClips = veille;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            // Dossier injoignable : l'avancement se rabat sur la liste du dossier.
        }
    }

    private void ArreterAvancement()
    {
        _avancement.Stop();
        _veilleClips?.Dispose();
        _veilleClips = null;
    }

    /// <summary>
    /// Taille du clip qu'OBS écrit à la racine des clips avant rangement : le plus gros fichier créé
    /// depuis Alt+F10. La liste d'un dossier SMB est mise en cache par Windows (tailles figées) :
    /// le fichier repéré est ensuite interrogé lui-même.
    /// </summary>
    private long TailleDuClipEnCours(string dossier, DateTime depuis)
    {
        try
        {
            if (_fichierEnCours is null)
            {
                _fichierEnCours = new DirectoryInfo(dossier).EnumerateFiles()
                    .Where(f => f.CreationTime >= depuis)
                    .OrderByDescending(f => f.CreationTime)
                    .FirstOrDefault()?.FullName;
                if (_fichierEnCours is null) return 0;
            }
            return new FileInfo(_fichierEnCours).Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private void Redessiner()
    {
        var maintenant = DateTimeOffset.Now;
        _fenetre.Afficher(_envoi.Bandeau(maintenant));
        _echeance.Stop();
        if (_envoi.ProchainChangement(maintenant) is { } quand)
        {
            _echeance.Interval = (quand - maintenant) + TimeSpan.FromMilliseconds(20);
            _echeance.Start();
        }
    }
}
