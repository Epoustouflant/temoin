namespace Temoin.Coeur;

/// <summary>
/// Chemin sans lien symbolique. Un Témoin lancé par l'installeur (ou relancé par sa mise à jour)
/// hérite de la protection « Redirection Guard » de Windows : il ne peut plus traverser un lien
/// créé sans droits d'administrateur, comme C:\GeForceVideos → \\192.168.1.10\storage\…
/// (erreur 448, ERROR_UNTRUSTED_MOUNT_POINT). Lire la cible d'un lien reste permis : on la lit et on
/// accède directement au partage.
/// </summary>
public static class CheminReel
{
    private const int ToursMax = 8;

    public static string Resoudre(string chemin)
    {
        var complet = Path.GetFullPath(chemin);
        for (var tour = 0; tour < ToursMax; tour++)
        {
            if (RemplacerPremierLien(complet) is not { } suivant) return complet;
            complet = suivant;
        }
        return complet;
    }

    /// <summary>Le chemin avec son premier lien remplacé par sa cible ; null s'il n'en a aucun.</summary>
    private static string? RemplacerPremierLien(string complet)
    {
        var racine = Path.GetPathRoot(complet) ?? "";
        var parties = complet[racine.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var courant = racine;
        for (var i = 0; i < parties.Length; i++)
        {
            courant = Path.Combine(courant, parties[i]);
            string? cible;
            try
            {
                cible = new DirectoryInfo(courant).LinkTarget;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
            if (cible is null) continue;
            var absolue = Path.IsPathRooted(cible) ? cible : Path.Combine(Path.GetDirectoryName(courant)!, cible);
            return Path.GetFullPath(Path.Combine([absolue, .. parties[(i + 1)..]]));
        }
        return null;
    }
}
