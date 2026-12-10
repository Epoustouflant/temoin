namespace Temoin.Coeur.Tests;

public class EtatMiseAJourTests
{
    private static readonly Version Actuelle = new(0, 1, 4);
    private static readonly DateTimeOffset Maintenant = new(2026, 12, 10, 21, 40, 0, TimeSpan.FromHours(1));

    private static EtatMiseAJour Etat(PhaseMiseAJour phase = PhaseMiseAJour.Attente, Version? disponible = null,
        string? erreur = null, DateTimeOffset? verifieeA = null) =>
        new(Actuelle, phase, disponible, erreur, verifieeA);

    [Fact]
    public void Montre_la_version_actuelle()
    {
        Assert.Equal("Témoin 0.1.4", Etat().Version);
    }

    [Fact]
    public void Pas_encore_verifie_propose_de_verifier()
    {
        var d = Etat().Decrire(Maintenant);
        Assert.Equal("pas encore vérifiée", d.Texte);
        Assert.Equal(TonMiseAJour.Doux, d.Ton);
        Assert.Equal("Vérifier", d.Bouton);
    }

    [Fact]
    public void A_jour_dit_quand_elle_a_ete_verifiee()
    {
        Assert.Equal("à jour, vérifiée aujourd'hui 21:12",
            Etat(verifieeA: Maintenant.AddMinutes(-28)).Decrire(Maintenant).Texte);
        Assert.Equal("à jour, vérifiée hier 22:05",
            Etat(verifieeA: new DateTimeOffset(2026, 12, 9, 22, 5, 0, TimeSpan.FromHours(1))).Decrire(Maintenant).Texte);
    }

    [Fact]
    public void Recherche_en_cours_sans_bouton()
    {
        var d = Etat(PhaseMiseAJour.Recherche).Decrire(Maintenant);
        Assert.Equal("recherche d'une mise à jour…", d.Texte);
        Assert.Null(d.Bouton);
    }

    [Fact]
    public void Version_disponible_propose_l_installation()
    {
        var d = Etat(disponible: new Version(0, 1, 5), verifieeA: Maintenant).Decrire(Maintenant);
        Assert.Equal("version 0.1.5 disponible", d.Texte);
        Assert.Equal(TonMiseAJour.Ok, d.Ton);
        Assert.Equal("Installer", d.Bouton);
    }

    [Fact]
    public void Telechargement_sans_bouton()
    {
        var d = Etat(PhaseMiseAJour.Telechargement, disponible: new Version(0, 1, 5)).Decrire(Maintenant);
        Assert.Equal("téléchargement de la 0.1.5…", d.Texte);
        Assert.Null(d.Bouton);
    }

    [Fact]
    public void Erreur_dite_avec_reessai()
    {
        var d = Etat(erreur: "GitHub injoignable : vérifie la connexion").Decrire(Maintenant);
        Assert.Equal("GitHub injoignable : vérifie la connexion", d.Texte);
        Assert.Equal(TonMiseAJour.Alerte, d.Ton);
        Assert.Equal("Réessayer", d.Bouton);
    }

    [Fact]
    public void Erreur_d_installation_garde_la_version_disponible()
    {
        var d = Etat(disponible: new Version(0, 1, 5), erreur: "Téléchargement abîmé : réessaie").Decrire(Maintenant);
        Assert.Equal("Téléchargement abîmé : réessaie", d.Texte);
        Assert.Equal("Installer", d.Bouton);
    }
}
