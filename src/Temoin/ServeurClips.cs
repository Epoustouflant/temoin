using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Temoin.Coeur;

namespace Temoin;

/// <summary>
/// Partage des clips sur leo-server (C:\GeForceVideos, lien vers \\192.168.1.10\storage\…) :
/// joignable ou non, et sa place libre. Vérifié hors du fil de l'interface, toutes les 30 s, toutes
/// les 5 s tant que ça échoue ; une vérification sans réponse en 5 s compte comme un échec, mais sa
/// réponse tardive est gardée. La règle (quand dire injoignable) est dans <see cref="EtatServeur"/>.
/// </summary>
internal sealed class ServeurClips
{
    public const string DossierClips = @"C:\GeForceVideos";

    /// <summary>
    /// <see cref="DossierClips"/> sans son lien : un Témoin lancé par l'installeur ne peut pas
    /// traverser le lien (voir <see cref="CheminReel"/>). Relu à chaque vérification.
    /// </summary>
    public static string DossierReel { get; private set; } = DossierClips;
    private static readonly TimeSpan Delai = TimeSpan.FromSeconds(5);

    /// <summary>Échecs notés pour comprendre une fausse alerte : code Windows et durée.</summary>
    private static readonly string Journal =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Temoin", "serveur.log");

    private readonly EtatServeur _etat = new();
    private readonly DispatcherTimer _minuterie;
    private Task<(long? Libres, int Erreur)>? _enCours;

    public bool? Joignable => _etat.Joignable;
    public long OctetsLibres => _etat.OctetsLibres;
    public event Action? Change;

    public ServeurClips()
    {
        _minuterie = new DispatcherTimer(DispatcherPriority.Background) { Interval = _etat.ProchaineVerification };
        _minuterie.Tick += async (_, _) => await Verifier();
        _minuterie.Start();
    }

    public async Task Verifier()
    {
        // Un partage bloqué peut tenir un fil une minute : jamais deux vérifications à la fois.
        if (_enCours is { IsCompleted: false }) return;
        var chrono = Stopwatch.StartNew();
        var tache = _enCours = Task.Run(() => Natif.PlaceLibre(DossierReel = CheminReel.Resoudre(DossierClips)));
        try
        {
            var (libres, erreur) = await tache.WaitAsync(Delai);
            if (libres is null) Noter($"erreur {erreur} en {chrono.ElapsedMilliseconds} ms");
            Constater(libres);
        }
        catch (TimeoutException)
        {
            Noter("pas de réponse en 5 s");
            Constater(null);
            // La réponse tardive compte : un partage lent à se reconnecter n'est pas en panne.
            var (libres, erreur) = await tache;
            Noter(libres is null
                ? $"erreur {erreur} en {chrono.ElapsedMilliseconds} ms"
                : $"réponse tardive en {chrono.ElapsedMilliseconds} ms");
            Constater(libres);
        }
    }

    private void Constater(long? libres)
    {
        var change = _etat.Constater(DateTimeOffset.Now, libres);
        _minuterie.Interval = _etat.ProchaineVerification;
        if (change) Change?.Invoke();
    }

    private static void Noter(string texte)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
            var info = new FileInfo(Journal);
            if (info.Exists && info.Length > 64_000) info.Delete();
            File.AppendAllText(Journal, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {DossierReel} : {texte}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public string Texte => Joignable switch
    {
        true => FormatPanneau.Serveur(OctetsLibres),
        false => "injoignable",
        null => "vérification…",
    };
}
