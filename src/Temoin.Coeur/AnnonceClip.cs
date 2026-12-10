namespace Temoin.Coeur;

/// <summary>
/// Ce que le script OBS (<c>obs/replay_par_jeu.lua</c>) dit du dernier clip dans
/// <c>clip-en-cours.txt</c>, à côté de lui. OBS ne signale pas le début d'une sauvegarde ni le
/// dossier du jeu : le script écrit le jeu au moment d'Alt+F10, puis la place du clip une fois rangé.
/// Une ligne par champ, <c>clé=valeur</c>, en UTF-8.
/// </summary>
/// <param name="Quand">Heure d'Alt+F10 (ou de la sauvegarde, faute de raccourci).</param>
/// <param name="Jeu">Dossier du jeu choisi par le script.</param>
/// <param name="Source">Fichier écrit par OBS, avant rangement (chemin de ReplayBufferSaved).</param>
/// <param name="Fichier">Place du clip une fois rangé.</param>
/// <param name="Erreur">« tampon arrêté » (rien à sauvegarder) ou « rangement » (clip laissé sur place).</param>
public sealed record AnnonceClip(DateTimeOffset Quand, string? Jeu, string? Source, string? Fichier, string? Erreur)
{
    public const string NomFichier = "clip-en-cours.txt";
    public const string ErreurTamponArrete = "tampon arrêté";
    public const string ErreurRangement = "rangement";

    /// <summary>Null si le fichier est vide ou à moitié écrit (pas d'heure lisible).</summary>
    public static AnnonceClip? Lire(string texte)
    {
        var champs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ligne in texte.Split('\n'))
        {
            var egal = ligne.IndexOf('=');
            if (egal <= 0) continue;
            var valeur = ligne[(egal + 1)..].TrimEnd('\r');
            if (valeur.Length > 0) champs[ligne[..egal].Trim()] = valeur;
        }
        if (!champs.TryGetValue("quand", out var quand) || !long.TryParse(quand, out var secondes)) return null;
        return new AnnonceClip(
            DateTimeOffset.FromUnixTimeSeconds(secondes),
            champs.GetValueOrDefault("jeu"),
            champs.GetValueOrDefault("source"),
            champs.GetValueOrDefault("fichier"),
            champs.GetValueOrDefault("erreur"));
    }

    /// <summary>
    /// Vrai si cette annonce parle du fichier que vient d'écrire OBS. OBS donne des barres obliques
    /// (« C:/GeForceVideos/… ») ; Windows ignore la casse.
    /// </summary>
    public bool Concerne(string cheminObs) =>
        Source is not null && string.Equals(Normaliser(Source), Normaliser(cheminObs), StringComparison.OrdinalIgnoreCase);

    private static string Normaliser(string chemin) => chemin.Replace('/', '\\');
}
