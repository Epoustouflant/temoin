namespace Temoin.Coeur;

public enum TypeAlerte { Serveur, Images, Replay }

/// <summary>Couleur du liseré : rouge, orange ou gris (alertes.png).</summary>
public enum Gravite { Grave, Alerte, Info }

public sealed record Alerte(TypeAlerte Type, Gravite Gravite, string Titre, string Texte);

/// <summary>
/// Ce que l'overlay sait à un instant donné. <paramref name="ServeurJoignable"/> : null tant que le
/// partage n'a pas été vérifié. <paramref name="PertesPourcent"/> : part d'images perdues quand
/// elle dépasse le seuil, null sinon. <paramref name="RelanceEnCours"/> : Témoin relance OBS après
/// une veille, son replay arrêté est normal.
/// </summary>
public sealed record Constat(EtatObs Obs, bool? ServeurJoignable, double? PertesPourcent, bool RelanceEnCours = false);

/// <summary>
/// Alertes en jeu, seulement quand quelque chose cloche. Chacune s'affiche
/// <see cref="DureeAffichage"/> quand le problème apparaît, puis s'efface ; elle ne revient que si
/// le problème disparaît puis réapparaît. Résolu, il l'efface aussitôt.
/// </summary>
public sealed class Alertes(DateTimeOffset demarrage)
{
    private readonly Dictionary<TypeAlerte, (Alerte Alerte, DateTimeOffset Depuis)> _levees = [];
    private bool _aEnregistre;

    public TimeSpan DureeAffichage { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>Au lancement de Windows, OBS démarre en même temps que le témoin : on lui laisse ce délai.</summary>
    public TimeSpan DelaiDemarrage { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Rend vrai quand les alertes visibles ont changé.</summary>
    public bool Constater(DateTimeOffset maintenant, Constat c)
    {
        var avant = Visibles(maintenant);

        if (c.Obs == EtatObs.Enregistre) _aEnregistre = true;
        var replayEnPanne = !c.RelanceEnCours && c.Obs != EtatObs.Enregistre && (_aEnregistre || maintenant - demarrage >= DelaiDemarrage);
        Suivre(TypeAlerte.Replay, replayEnPanne, maintenant, () => new Alerte(TypeAlerte.Replay, Gravite.Info, "Replay arrêté",
            c.Obs == EtatObs.Deconnecte
                ? "OBS n'est plus lancé. Relance-le pour enregistrer à nouveau."
                : "Le tampon de relecture est arrêté dans OBS. Relance-le pour enregistrer à nouveau."));

        Suivre(TypeAlerte.Serveur, c.ServeurJoignable == false, maintenant, () => new Alerte(TypeAlerte.Serveur, Gravite.Grave,
            "Serveur injoignable",
            "Les clips ne peuvent pas être enregistrés. Vérifie que le PC voit le partage Z: du serveur."));

        Suivre(TypeAlerte.Images, c.PertesPourcent is not null, maintenant, () => new Alerte(TypeAlerte.Images, Gravite.Alerte,
            "Images perdues",
            $"{FormatPanneau.Pourcent(c.PertesPourcent ?? 0)} depuis 5 min : l'encodeur n'arrive pas à suivre. Baisse la qualité du jeu ou du replay."));

        return !avant.SequenceEqual(Visibles(maintenant));
    }

    private void Suivre(TypeAlerte type, bool probleme, DateTimeOffset maintenant, Func<Alerte> creer)
    {
        if (!probleme) _levees.Remove(type);
        else if (!_levees.ContainsKey(type)) _levees[type] = (creer(), maintenant);
    }

    public IReadOnlyList<Alerte> Visibles(DateTimeOffset maintenant) =>
        _levees.Values
            .Where(l => maintenant - l.Depuis < DureeAffichage)
            .Select(l => l.Alerte)
            .OrderBy(a => a.Type)
            .ToList();

    /// <summary>Prochain effacement d'une alerte affichée, null s'il n'y en a pas : de quoi régler une minuterie.</summary>
    public DateTimeOffset? ProchaineFin(DateTimeOffset maintenant)
    {
        var fins = _levees.Values.Select(l => l.Depuis + DureeAffichage).Where(f => f > maintenant).ToList();
        return fins.Count == 0 ? null : fins.Min();
    }
}
