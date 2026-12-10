namespace Temoin.Coeur;

public enum PhaseMiseAJour { Attente, Recherche, Telechargement }

public enum TonMiseAJour { Doux, Ok, Alerte }

/// <summary>Ligne de la mise à jour dans le panneau : texte, couleur, et bouton (null : aucun, occupé).</summary>
public sealed record DescriptionMiseAJour(string Texte, TonMiseAJour Ton, string? Bouton);

/// <summary>
/// Où en est la mise à jour, pour le panneau. <paramref name="Erreur"/> : la dernière vérification ou
/// installation a échoué ; <paramref name="Disponible"/> reste connue après un échec d'installation.
/// </summary>
public sealed record EtatMiseAJour(Version Actuelle, PhaseMiseAJour Phase, Version? Disponible, string? Erreur,
    DateTimeOffset? VerifieeA)
{
    public string Version => $"Témoin {Actuelle}";

    public DescriptionMiseAJour Decrire(DateTimeOffset maintenant) => Phase switch
    {
        PhaseMiseAJour.Recherche => new("recherche d'une mise à jour…", TonMiseAJour.Doux, null),
        PhaseMiseAJour.Telechargement => new($"téléchargement de la {Disponible}…", TonMiseAJour.Doux, null),
        _ when Erreur is not null => new(Erreur, TonMiseAJour.Alerte, Disponible is null ? "Réessayer" : "Installer"),
        _ when Disponible is not null => new($"version {Disponible} disponible", TonMiseAJour.Ok, "Installer"),
        _ when VerifieeA is { } quand => new(
            $"à jour, vérifiée {FormatPanneau.DateClip(quand.ToOffset(maintenant.Offset).DateTime, maintenant.DateTime)}", TonMiseAJour.Doux, "Vérifier"),
        _ => new("pas encore vérifiée", TonMiseAJour.Doux, "Vérifier"),
    };
}
