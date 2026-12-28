using System.Text.Json.Nodes;

namespace Temoin.Coeur.Tests;

public class SuiviObsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    private static MessageObs.Evenement Ev(string json) => Assert.IsType<MessageObs.Evenement>(ProtocoleObs.Lire(json));

    private static MessageObs.Evenement Niveaux(string entree, double crete) => Ev("""
        {"op":5,"d":{"eventType":"InputVolumeMeters","eventIntent":65536,"eventData":{"inputs":[
          {"inputName":"Bureau","inputLevelsMul":[[0.3,0.4,0.4],[0.3,0.4,0.4]]},
          {"inputName":"ENTREE","inputLevelsMul":[[CRETE,CRETE,CRETE],[0,0,0]]}]}}}
        """.Replace("ENTREE", entree).Replace("CRETE", crete.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Deconnecte_au_depart()
    {
        var suivi = new SuiviObs();
        Assert.Equal(EtatObs.Deconnecte, suivi.Etat);
    }

    [Fact]
    public void Tampon_demarre_par_evenement()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, tamponActifDepuis: null, dureeTampon: TimeSpan.FromMinutes(20), micro: "Mic/Aux");
        Assert.Equal(EtatObs.TamponArrete, suivi.Etat);

        var change = suivi.Recevoir(Ev("""
            {"op":5,"d":{"eventType":"ReplayBufferStateChanged","eventData":{"outputActive":true,"outputState":"OBS_WEBSOCKET_OUTPUT_STARTED"}}}
            """), T0);
        Assert.True(change);
        Assert.Equal(EtatObs.Enregistre, suivi.Etat);
        Assert.Equal(TimeSpan.FromMinutes(2), suivi.Tampon.EnMemoire(T0.AddMinutes(2)));
    }

    [Fact]
    public void Tampon_deja_actif_a_la_connexion()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, tamponActifDepuis: TimeSpan.FromMinutes(25), dureeTampon: TimeSpan.FromMinutes(20), micro: null);
        Assert.Equal(EtatObs.Enregistre, suivi.Etat);
        Assert.Equal(TimeSpan.FromMinutes(20), suivi.Tampon.EnMemoire(T0));
    }

    private static MessageObs.Evenement Tampon(string etat) => Ev("""
        {"op":5,"d":{"eventType":"ReplayBufferStateChanged","eventData":{"outputState":"OBS_WEBSOCKET_OUTPUT_ETAT"}}}
        """.Replace("ETAT", etat));

    [Fact]
    public void Tampon_vide_apres_un_clip_repart_de_zero_sans_passer_pour_arrete()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, TimeSpan.FromMinutes(12), TimeSpan.FromMinutes(20), null);

        Assert.True(suivi.Recevoir(Tampon("STOPPED"), T0));
        Assert.Equal(EtatObs.Enregistre, suivi.Etat);
        Assert.Equal(TimeSpan.Zero, suivi.Tampon.EnMemoire(T0.AddSeconds(1)));

        Assert.True(suivi.Recevoir(Tampon("STARTED"), T0.AddSeconds(1)));
        Assert.False(suivi.ConstaterArret(T0.AddSeconds(10)));
        Assert.Equal(EtatObs.Enregistre, suivi.Etat);
        Assert.Equal(TimeSpan.FromSeconds(9), suivi.Tampon.EnMemoire(T0.AddSeconds(10)));
    }

    [Fact]
    public void Tampon_pas_relance_a_temps_est_arrete()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(20), null);
        suivi.Recevoir(Tampon("STOPPED"), T0);

        Assert.False(suivi.ConstaterArret(T0 + SuiviObs.DelaiRelance - TimeSpan.FromMilliseconds(1)));
        Assert.True(suivi.ConstaterArret(T0 + SuiviObs.DelaiRelance));
        Assert.Equal(EtatObs.TamponArrete, suivi.Etat);
        Assert.False(suivi.ConstaterArret(T0.AddMinutes(1)));
    }

    [Fact]
    public void Obs_ferme_pendant_la_relance_reste_deconnecte()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(20), null);
        suivi.Recevoir(Tampon("STOPPED"), T0);
        suivi.Deconnecte();

        Assert.False(suivi.ConstaterArret(T0.AddMinutes(1)));
        Assert.Equal(EtatObs.Deconnecte, suivi.Etat);
    }

    [Fact]
    public void Obs_qui_se_ferme_deconnecte_et_vide_le_tampon()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(20), null);
        suivi.Deconnecte();
        Assert.Equal(EtatObs.Deconnecte, suivi.Etat);
        Assert.False(suivi.Tampon.Actif);
    }

    [Fact]
    public void Micro_suivi_sur_son_entree_seulement()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(20), micro: "Mic/Aux");
        Assert.False(suivi.Recevoir(Niveaux("Mic/Aux", 0), T0));
        Assert.True(suivi.Recevoir(Niveaux("Mic/Aux", 0), T0.AddSeconds(12)));
        Assert.True(suivi.MicroSilencieux);
        Assert.True(suivi.Recevoir(Niveaux("Mic/Aux", 0.2), T0.AddSeconds(13)));
        Assert.False(suivi.MicroSilencieux);
    }

    [Fact]
    public void Evenement_inconnu_ne_change_rien()
    {
        var suivi = new SuiviObs();
        suivi.Connecte(T0, null, TimeSpan.FromMinutes(20), null);
        Assert.False(suivi.Recevoir(Ev("""{"op":5,"d":{"eventType":"SceneNameChanged","eventData":{}}}"""), T0));
    }
}
