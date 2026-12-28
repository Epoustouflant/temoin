using System.Text.Json.Nodes;

namespace Temoin.Coeur.Tests;

public sealed class RelanceObsTests : IAsyncDisposable
{
    /// <summary>OBS fermé puis relancé : une nouvelle instance prend la place de l'ancienne.</summary>
    private sealed class FauxProcessus : IProcessusObs
    {
        public FauxObs Obs = new() { Supplement = Statistiques };
        public bool EnMarche { get; set; } = true;
        public bool PeutRelancer { get; set; } = true;
        public bool RefuseDeFermer { get; set; }
        public bool TamponAuLancement { get; set; } = true;
        public bool? TamponActifALaFermeture { get; private set; }
        public int Lancements { get; private set; }

        public void DemanderFermeture()
        {
            TamponActifALaFermeture = Obs.TamponActif;
            if (RefuseDeFermer) return;
            EnMarche = false;
            _ = Obs.Fermer();
        }

        public void Lancer()
        {
            Lancements++;
            Obs = new FauxObs { DureeSortie = TimeSpan.Zero, TamponActif = TamponAuLancement, Supplement = Statistiques };
            EnMarche = true;
        }
    }

    private static long _perdues;

    private static JsonObject? Statistiques(string type, JsonNode? d) => type == "GetStats"
        ? new JsonObject { ["outputSkippedFrames"] = Interlocked.Read(ref _perdues), ["outputTotalFrames"] = 18_000 }
        : null;

    private readonly CancellationTokenSource _arret = new();
    private readonly FauxProcessus _processus = new();
    private readonly LiaisonObs _liaison;
    private readonly List<string> _journal = [];
    private Task? _executer;

    public RelanceObsTests()
    {
        Interlocked.Exchange(ref _perdues, 0);
        _liaison = new LiaisonObs(() => new ConfigObs(true, _processus.Obs.Port, FauxObs.MotDePasse), a => a())
        {
            DelaiReconnexion = TimeSpan.FromMilliseconds(30),
            PeriodeStatistiques = TimeSpan.FromMilliseconds(20),
        };
    }

    private RelanceObs Relance() => new(_liaison, _processus, _journal.Add)
    {
        Repos = TimeSpan.FromMilliseconds(100),
        DelaiLiaison = TimeSpan.FromSeconds(3),
        DelaiArretTampon = TimeSpan.FromSeconds(1),
        DelaiFermeture = TimeSpan.FromMilliseconds(300),
        DelaiLancement = TimeSpan.FromSeconds(5),
        Pas = TimeSpan.FromMilliseconds(10),
    };

    private static async Task Attendre(Func<bool> condition)
    {
        // Au-delà des 5 s que la liaison laisse à une requête restée sans réponse (OBS fermé entre-temps).
        var limite = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            if (DateTime.UtcNow > limite) throw new TimeoutException();
            await Task.Delay(10);
        }
    }

    private Task Connecter()
    {
        _executer = _liaison.Executer(_arret.Token);
        return Attendre(() => _liaison.Suivi.Etat != EtatObs.Deconnecte);
    }

    public async ValueTask DisposeAsync()
    {
        _arret.Cancel();
        if (_executer is not null) await _executer;
        await _processus.Obs.DisposeAsync();
    }

    [Fact]
    public async Task Ferme_OBS_tampon_arrete_puis_le_relance()
    {
        await Connecter();
        var relance = Relance();

        var tache = relance.Reveil(_arret.Token);
        Assert.True(relance.EnCours);
        await tache;

        Assert.False(relance.EnCours);
        Assert.False(_processus.TamponActifALaFermeture); // sinon OBS demande confirmation
        Assert.Equal(1, _processus.Lancements);
        Assert.Equal(EtatObs.Enregistre, _liaison.Suivi.Etat);
        Assert.Equal(["OBS relancé, tampon reparti"], _journal);
    }

    [Fact]
    public async Task Les_images_de_la_veille_ne_comptent_pas()
    {
        _processus.PeutRelancer = false; // OBS reste ouvert : ses compteurs gardent la veille
        await Connecter();
        await Task.Delay(100);

        Interlocked.Exchange(ref _perdues, 1_000);
        await Attendre(() => _liaison.Pertes.Perdues == 1_000);
        var tache = Relance().Reveil(_arret.Token);
        Assert.Equal(0, _liaison.Pertes.Perdues);
        Interlocked.Exchange(ref _perdues, 3_618);
        await tache;
        await Task.Delay(100);
        Assert.Equal(0, _liaison.Pertes.Perdues);

        Interlocked.Exchange(ref _perdues, 3_620);
        await Attendre(() => _liaison.Pertes.Perdues == 2);
    }

    [Fact]
    public async Task OBS_ferme_reste_ferme()
    {
        _processus.EnMarche = false;
        await Relance().Reveil(_arret.Token);
        Assert.Equal(0, _processus.Lancements);
    }

    [Fact]
    public async Task Ne_coupe_pas_un_enregistrement()
    {
        _processus.Obs.EnregistrementActif = true;
        await Connecter();
        await Relance().Reveil(_arret.Token);
        Assert.Null(_processus.TamponActifALaFermeture);
        Assert.True(_processus.Obs.TamponActif);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Sans_raccourci_ou_si_OBS_ne_se_ferme_pas_relance_le_tampon_seul(bool peutRelancer, bool refuse)
    {
        _processus.PeutRelancer = peutRelancer;
        _processus.RefuseDeFermer = refuse;
        await Connecter();
        await Relance().Reveil(_arret.Token);

        Assert.Equal(0, _processus.Lancements);
        lock (_processus.Obs.Requetes)
            Assert.Equal(["StopReplayBuffer", "StartReplayBuffer"], _processus.Obs.Requetes.Where(r => r.EndsWith("ReplayBuffer")));
        await Attendre(() => _liaison.Suivi.Etat == EtatObs.Enregistre);
    }

    [Fact]
    public async Task Demarre_le_tampon_si_OBS_revient_sans_lui()
    {
        _processus.TamponAuLancement = false;
        await Connecter();
        await Relance().Reveil(_arret.Token);
        Assert.Equal(EtatObs.Enregistre, _liaison.Suivi.Etat);
        Assert.Equal(["OBS relancé, tampon reparti au second essai"], _journal);
    }

    [Fact]
    public async Task Un_second_reveil_pendant_la_relance_la_recommence_apres()
    {
        await Connecter();
        var relance = Relance();
        var tache = relance.Reveil(_arret.Token);
        await Attendre(() => _processus.Lancements == 1);
        await relance.Reveil(_arret.Token);
        await tache;
        Assert.Equal(2, _processus.Lancements);
    }
}
