namespace Temoin.Coeur;

/// <summary>Textes affichés par l'overlay.</summary>
public static class Format
{
    /// <summary>Durée en minutes et secondes entières, « 18:42 ».</summary>
    public static string Duree(TimeSpan duree)
    {
        var secondes = (int)Math.Max(0, Math.Floor(duree.TotalSeconds));
        return $"{secondes / 60:00}:{secondes % 60:00}";
    }

    /// <summary>Durée d'un clip, en clair : « 20 min », « 3 min 20 s », « 45 s ».</summary>
    public static string DureeClip(TimeSpan duree)
    {
        var secondes = (int)Math.Max(0, Math.Floor(duree.TotalSeconds));
        int minutes = secondes / 60, reste = secondes % 60;
        if (minutes == 0) return $"{reste} s";
        return reste == 0 ? $"{minutes} min" : $"{minutes} min {reste} s";
    }

    private static readonly string[] Unites = ["o", "Ko", "Mo", "Go", "To"];
    private static readonly System.Globalization.CultureInfo Francais = new("fr-FR");

    /// <summary>Taille en unités binaires, une décimale sous 10 : « 2,3 Go », « 17 Mo ».</summary>
    public static string Taille(long octets)
    {
        double valeur = Math.Max(0, octets);
        var unite = 0;
        while (valeur >= 1024 && unite < Unites.Length - 1)
        {
            valeur /= 1024;
            unite++;
        }
        var arrondi = valeur < 10 ? Math.Round(valeur, 1) : Math.Round(valeur);
        return $"{arrondi.ToString("0.#", Francais)} {Unites[unite]}";
    }
}
