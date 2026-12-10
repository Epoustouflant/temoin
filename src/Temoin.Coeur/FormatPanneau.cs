using System.Globalization;

namespace Temoin.Coeur;

/// <summary>Textes du panneau complet et des alertes.</summary>
public static class FormatPanneau
{
    private static readonly CultureInfo Francais = new("fr-FR");

    public static string Pourcent(double valeur) => $"{Math.Round(valeur):0} %";

    public static string ImagesPerdues(long n)
    {
        // Espace simple comme séparateur de milliers : la police n'a pas toujours l'espace fine.
        var nombre = n.ToString("#,0", Francais).Replace(' ', ' ').Replace(' ', ' ');
        return n > 1 ? $"{nombre} images perdues" : $"{nombre} image perdue";
    }

    public static string Serveur(long octetsLibres) => $"joignable, {Format.Taille(octetsLibres)} libres";

    /// <summary>« aujourd'hui 21:14 », « hier 22:46 », « lun. 20:31 » dans la semaine, puis la date.</summary>
    public static string DateClip(DateTime quand, DateTime maintenant)
    {
        var jours = (maintenant.Date - quand.Date).Days;
        var heure = quand.ToString("HH:mm", Francais);
        if (jours <= 0) return $"aujourd'hui {heure}";
        if (jours == 1) return $"hier {heure}";
        if (jours < 7) return $"{quand.ToString("ddd", Francais)} {heure}";
        if (quand.Year == maintenant.Year) return $"{quand.ToString("d MMM", Francais)} {heure}";
        return quand.ToString("d MMM yyyy", Francais);
    }
}
