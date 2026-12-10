namespace Temoin.Coeur;

/// <summary>Un clip rangé par le script OBS : <c>&lt;dossier des clips&gt;\&lt;Jeu&gt;\…</c>.</summary>
public sealed record Clip(string Jeu, string Chemin, long Taille, DateTime Date);

public static class DerniersClips
{
    private static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".mov", ".flv", ".ts" };

    /// <summary>
    /// Les <paramref name="nombre"/> clips les plus récents, tous jeux confondus. Date et taille
    /// viennent du fichier, pas de son nom : Léo renomme certains clips.
    /// </summary>
    public static IReadOnlyList<Clip> Lister(string racine, int nombre)
    {
        var dossier = new DirectoryInfo(racine);
        if (!dossier.Exists) return [];
        return dossier.EnumerateDirectories()
            .SelectMany(jeu => jeu.EnumerateFiles()
                .Where(f => Videos.Contains(f.Extension))
                .Select(f => new Clip(jeu.Name, f.FullName, f.Length, f.LastWriteTime)))
            .OrderByDescending(c => c.Date)
            .Take(nombre)
            .ToList();
    }
}
