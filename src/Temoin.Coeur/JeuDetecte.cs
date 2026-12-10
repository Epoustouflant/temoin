using System.Text.RegularExpressions;

namespace Temoin.Coeur;

/// <summary>
/// Jeu en cours, nommé comme le fait <c>obs/replay_par_jeu.lua</c> pour ranger les clips : nom
/// pris dans jeux.txt, sinon titre de la fenêtre captée ; rien de capté, la fenêtre au premier plan
/// si c'est un jeu connu ; sinon « Desktop ».
/// </summary>
public sealed partial record JeuDetecte(string Nom, string Source)
{
    public static string CheminTableWindows =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "obs-studio", "scripts", "jeux.txt");

    /// <summary>Lignes « exe=Nom » de jeux.txt ; # commente.</summary>
    public static IReadOnlyDictionary<string, string> LireTable(string contenu)
    {
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var brute in contenu.Split('\n'))
        {
            var ligne = brute.TrimStart('﻿').Trim();
            if (ligne.StartsWith('#')) continue;
            var egal = ligne.IndexOf('=');
            if (egal <= 0) continue;
            var exe = ligne[..egal].Trim();
            var nom = ligne[(egal + 1)..].Trim();
            if (exe != "" && nom != "") table[exe] = nom;
        }
        return table;
    }

    /// <param name="exe">Exécutable de la fenêtre au premier plan.</param>
    /// <param name="captureAccrochee">La source « Jeu » d'OBS capte une image.</param>
    public static JeuDetecte Detecter(string exe, string titre, bool captureAccrochee, IReadOnlyDictionary<string, string> table)
    {
        var connu = exe != "" && table.TryGetValue(exe, out var nom) ? Nettoyer(nom) : null;
        if (captureAccrochee && exe != "")
        {
            var t = Nettoyer(titre);
            var parDefaut = t != "" ? t : Nettoyer(Regex.Replace(exe, @"\.exe$", "", RegexOptions.IgnoreCase));
            return new JeuDetecte(connu ?? parDefaut, "détecté par la capture de jeu");
        }
        if (connu is not null) return new JeuDetecte(connu, "fenêtre au premier plan");
        return new JeuDetecte("Desktop", "aucun jeu détecté");
    }

    /// <summary>Comme nettoyer() du script : sans ™ ® ©, sans caractère interdit dans un nom de dossier.</summary>
    private static string Nettoyer(string nom)
    {
        nom = nom.Replace("™", "").Replace("®", "").Replace("©", "");
        nom = Interdits().Replace(nom, " ");
        return nom.TrimStart().TrimEnd(' ', '\t', '.', '\r', '\n');
    }

    [GeneratedRegex(@"[<>:""/\\|?*\x00-\x1F]")]
    private static partial Regex Interdits();
}
