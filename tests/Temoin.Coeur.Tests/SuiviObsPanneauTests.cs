namespace Temoin.Coeur.Tests;

public class SuiviObsPanneauTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    private static MessageObs.Evenement Niveaux(string entree, string crete) => Assert.IsType<MessageObs.Evenement>(ProtocoleObs.Lire("""
        {"op":5,"d":{"eventType":"InputVolumeMeters","eventData":{"inputs":[
          {"inputName":"Bureau","inputLevelsMul":[[0.9,0.9,0.9]]},
          {"inputName":"ENTREE","inputLevelsMul":[[0.1,CRETE,CRETE],[0,0.05,0.05]]}]}}}
        """.Replace("ENTREE", entree).Replace("CRETE", crete)));

    [Fact]
    public void Retient_la_crete_du_micro_pour_le_panneau()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, null, TimeSpan.FromMinutes(20), "Micro");
        suivi.Recevoir(Niveaux("Micro", "0.25"), T0);
        Assert.Equal(0.25, suivi.NiveauMicro);
    }

    [Fact]
    public void Niveau_a_zero_une_fois_deconnecte()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, null, TimeSpan.FromMinutes(20), "Micro");
        suivi.Recevoir(Niveaux("Micro", "0.25"), T0);
        suivi.Deconnecte();
        Assert.Equal(0, suivi.NiveauMicro);
    }
}
