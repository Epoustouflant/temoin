namespace Temoin.Coeur.Tests;

public class AlertesTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);
    private static readonly Constat ToutVa = new(EtatObs.Enregistre, ServeurJoignable: true, PertesPourcent: null);

    private static string[] Titres(Alertes a, DateTimeOffset quand) => a.Visibles(quand).Select(x => x.Titre).ToArray();

    [Fact]
    public void Rien_quand_tout_va()
    {
        var a = new Alertes(T0);
        Assert.False(a.Constater(T0.AddSeconds(5), ToutVa));
        Assert.Empty(a.Visibles(T0.AddSeconds(5)));
    }

    [Fact]
    public void Replay_arrete_quand_OBS_se_ferme_pendant_l_enregistrement()
    {
        var a = new Alertes(T0);
        a.Constater(T0.AddSeconds(1), ToutVa);
        Assert.True(a.Constater(T0.AddSeconds(20), ToutVa with { Obs = EtatObs.Deconnecte }));

        var alerte = Assert.Single(a.Visibles(T0.AddSeconds(21)));
        Assert.Equal("Replay arrêté", alerte.Titre);
        Assert.Equal("OBS n'est plus lancé. Relance-le pour enregistrer à nouveau.", alerte.Texte);
        Assert.Equal(Gravite.Info, alerte.Gravite);
    }

    [Fact]
    public void Relance_apres_une_veille_ne_dit_rien_sauf_si_elle_echoue()
    {
        var a = new Alertes(T0);
        a.Constater(T0.AddSeconds(1), ToutVa);
        var ferme = ToutVa with { Obs = EtatObs.Deconnecte };
        Assert.False(a.Constater(T0.AddSeconds(20), ferme with { RelanceEnCours = true }));
        Assert.True(a.Constater(T0.AddSeconds(80), ferme));
        Assert.Equal(["Replay arrêté"], Titres(a, T0.AddSeconds(80)));
    }

    [Fact]
    public void Tampon_arrete_dans_OBS_le_dit()
    {
        var a = new Alertes(T0);
        a.Constater(T0.AddSeconds(1), ToutVa);
        a.Constater(T0.AddSeconds(2), ToutVa with { Obs = EtatObs.TamponArrete });
        Assert.Equal("Le tampon de relecture est arrêté dans OBS. Relance-le pour enregistrer à nouveau.",
            Assert.Single(a.Visibles(T0.AddSeconds(2))).Texte);
    }

    [Fact]
    public void Au_lancement_OBS_a_une_minute_pour_demarrer()
    {
        var a = new Alertes(T0);
        var obsFerme = ToutVa with { Obs = EtatObs.Deconnecte, ServeurJoignable = null };
        Assert.False(a.Constater(T0.AddSeconds(30), obsFerme));
        Assert.True(a.Constater(T0.AddSeconds(61), obsFerme));
        Assert.Equal(["Replay arrêté"], Titres(a, T0.AddSeconds(61)));
    }

    [Fact]
    public void Une_alerte_s_efface_apres_dix_secondes_sans_revenir_tant_que_le_probleme_dure()
    {
        var a = new Alertes(T0);
        var injoignable = ToutVa with { ServeurJoignable = false };
        a.Constater(T0, injoignable);
        Assert.Equal(T0.AddSeconds(10), a.ProchaineFin(T0));
        Assert.Equal(["Serveur injoignable"], Titres(a, T0.AddSeconds(9)));
        Assert.Empty(a.Visibles(T0.AddSeconds(10)));
        Assert.Null(a.ProchaineFin(T0.AddSeconds(10)));

        Assert.False(a.Constater(T0.AddSeconds(40), injoignable));
        Assert.Empty(a.Visibles(T0.AddSeconds(40)));

        // Résolu puis revenu : nouvelle alerte.
        a.Constater(T0.AddSeconds(70), ToutVa);
        Assert.True(a.Constater(T0.AddSeconds(100), injoignable));
        Assert.Equal(["Serveur injoignable"], Titres(a, T0.AddSeconds(100)));
    }

    [Fact]
    public void Disparait_des_que_le_probleme_est_resolu()
    {
        var a = new Alertes(T0);
        a.Constater(T0, ToutVa with { ServeurJoignable = false });
        Assert.True(a.Constater(T0.AddSeconds(3), ToutVa));
        Assert.Empty(a.Visibles(T0.AddSeconds(3)));
    }

    [Fact]
    public void Images_perdues_donne_la_part_perdue()
    {
        var a = new Alertes(T0);
        a.Constater(T0, ToutVa with { PertesPourcent = 3.2 });
        var alerte = Assert.Single(a.Visibles(T0));
        Assert.Equal("Images perdues", alerte.Titre);
        Assert.Equal("3 % depuis 5 min : l'encodeur n'arrive pas à suivre. Baisse la qualité du jeu ou du replay.", alerte.Texte);
        Assert.Equal(Gravite.Alerte, alerte.Gravite);
    }

    [Fact]
    public void Les_alertes_sont_rangees_de_la_plus_grave_a_la_moins_grave()
    {
        var a = new Alertes(T0);
        a.Constater(T0, ToutVa);
        a.Constater(T0.AddSeconds(1), new Constat(EtatObs.TamponArrete, false, 2));
        Assert.Equal(["Serveur injoignable", "Images perdues", "Replay arrêté"], Titres(a, T0.AddSeconds(1)));
        Assert.Equal(Gravite.Grave, a.Visibles(T0.AddSeconds(1))[0].Gravite);
        Assert.Equal("Les clips ne peuvent pas être enregistrés. Vérifie que le PC voit le partage Z: du serveur.",
            a.Visibles(T0.AddSeconds(1))[0].Texte);
    }
}
