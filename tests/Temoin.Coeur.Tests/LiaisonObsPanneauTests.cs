using System.Text.Json.Nodes;

namespace Temoin.Coeur.Tests;

public class LiaisonObsPanneauTests
{
    private static async Task Attendre(Func<bool> condition)
    {
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > limite) throw new TimeoutException();
            await Task.Delay(20);
        }
    }

    private static long _perdues;
    private static long _total;

    private static JsonObject? ObsDuPc(string type, JsonNode? d) => type switch
    {
        "GetStats" => new JsonObject { ["outputSkippedFrames"] = Interlocked.Read(ref _perdues), ["outputTotalFrames"] = Interlocked.Read(ref _total) },
        "GetInputSettings" when (string?)d?["inputName"] == "Mic/Aux" =>
            new JsonObject { ["inputKind"] = "wasapi_input_capture", ["inputSettings"] = new JsonObject { ["device_id"] = "default" } },
        "GetInputPropertiesListPropertyItems" => new JsonObject { ["propertyItems"] = new JsonArray(
            new JsonObject { ["itemName"] = "Par défaut", ["itemValue"] = "default" },
            new JsonObject { ["itemName"] = "Microphone (Sennheiser Profile)", ["itemValue"] = "{0.0.1}" }) },
        "GetProfileList" => new JsonObject { ["currentProfileName"] = "Sans nom" },
        "GetCurrentProgramScene" => new JsonObject { ["currentProgramSceneName"] = "Scène" },
        "GetSceneItemId" when (string?)d?["sourceName"] == "Jeu" && (string?)d?["sceneName"] == "Scène" => new JsonObject { ["sceneItemId"] = 2 },
        "GetSceneItemTransform" when (int?)d?["sceneItemId"] == 2 =>
            new JsonObject { ["sceneItemTransform"] = new JsonObject { ["sourceWidth"] = 2560.0, ["sourceHeight"] = 1440.0 } },
        _ => null,
    };

    [Fact]
    public async Task Connait_le_micro_le_profil_et_les_images_perdues()
    {
        await using var obs = new FauxObs { Supplement = ObsDuPc };
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a()) { PeriodeStatistiques = TimeSpan.FromMilliseconds(50) };
        var statistiques = 0;
        liaison.Statistiques += () => statistiques++;
        Interlocked.Exchange(ref _perdues, 10);
        Interlocked.Exchange(ref _total, 1000);
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.NomMicro is not null && statistiques > 0);
        Assert.Equal("Sennheiser Profile", liaison.NomMicro);
        Assert.Equal("Sans nom", liaison.NomProfil);

        Interlocked.Exchange(ref _perdues, 40);
        Interlocked.Exchange(ref _total, 4000);
        await Attendre(() => liaison.Pertes.Perdues == 30);

        Assert.True(await liaison.CaptureAccrochee("Jeu"));
        Assert.Null(await liaison.CaptureAccrochee("Absente"));

        await obs.Fermer();
        await Attendre(() => liaison.Suivi.Etat == EtatObs.Deconnecte);
        Assert.Equal(0, liaison.Pertes.Perdues);
        Assert.Null(await liaison.CaptureAccrochee("Jeu"));

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Un_OBS_qui_ne_repond_pas_aux_requetes_du_panneau_reste_suivi()
    {
        await using var obs = new FauxObs();
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var liaison = new LiaisonObs(() => config, a => a()) { PeriodeStatistiques = TimeSpan.FromMilliseconds(50) };
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre);
        await Task.Delay(200);
        Assert.Equal(EtatObs.Enregistre, liaison.Suivi.Etat);
        Assert.Null(liaison.NomMicro);

        arret.Cancel();
        await tache;
    }

    [Fact]
    public async Task Nomme_le_micro_meme_quand_l_interface_traite_les_messages_plus_tard()
    {
        // Sur le PC, surFilUi passe par Dispatcher.BeginInvoke : l'entrée du micro n'est pas encore connue
        // quand la liaison demande le nom de son appareil.
        await using var obs = new FauxObs { Supplement = ObsDuPc };
        var config = new ConfigObs(true, obs.Port, FauxObs.MotDePasse);
        using var arret = new CancellationTokenSource();
        var fil = new SemaphoreSlim(1, 1);
        var liaison = new LiaisonObs(() => config, a => _ = Task.Run(async () =>
        {
            await Task.Delay(100);
            await fil.WaitAsync();
            try { a(); } finally { fil.Release(); }
        }));
        var tache = liaison.Executer(arret.Token);

        await Attendre(() => liaison.NomProfil is not null);
        await Task.Delay(300);
        Assert.Equal("Sennheiser Profile", liaison.NomMicro);

        arret.Cancel();
        await tache;
    }
}
