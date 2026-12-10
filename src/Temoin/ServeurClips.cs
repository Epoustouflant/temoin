using System.Windows.Threading;
using Temoin.Coeur;

namespace Temoin;

/// <summary>
/// Partage des clips sur leo-server (C:\GeForceVideos, lien vers \\192.168.1.10\storage\…) :
/// joignable ou non, et sa place libre. Vérifié toutes les 30 s hors du fil de l'interface ; un
/// partage qui ne répond pas en 5 s compte comme injoignable.
/// </summary>
internal sealed class ServeurClips
{
    public const string DossierClips = @"C:\GeForceVideos";

    private readonly DispatcherTimer _minuterie;
    private Task<long?>? _enCours;

    /// <summary>Null tant que la première vérification n'a pas répondu.</summary>
    public bool? Joignable { get; private set; }
    public long OctetsLibres { get; private set; }
    public event Action? Change;

    public ServeurClips()
    {
        _minuterie = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
        _minuterie.Tick += async (_, _) => await Verifier();
        _minuterie.Start();
    }

    public async Task Verifier()
    {
        // Un partage bloqué peut tenir un fil une minute : jamais deux vérifications à la fois.
        if (_enCours is { IsCompleted: false }) return;
        var tache = _enCours = Task.Run(() => Natif.PlaceLibre(DossierClips));
        long? libres;
        try
        {
            libres = await tache.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            libres = null;
        }
        var joignable = libres is not null;
        var change = joignable != Joignable || (libres ?? 0) != OctetsLibres;
        Joignable = joignable;
        OctetsLibres = libres ?? 0;
        if (change) Change?.Invoke();
    }

    public string Texte => Joignable switch
    {
        true => FormatPanneau.Serveur(OctetsLibres),
        false => "injoignable",
        null => "vérification…",
    };
}
