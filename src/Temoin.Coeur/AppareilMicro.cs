using System.Text.RegularExpressions;

namespace Temoin.Coeur;

/// <summary>Micro tel que le montre le panneau : nom de l'appareil et niveau en barres.</summary>
public static partial class AppareilMicro
{
    private const string ParDefaut = "default";
    private static readonly double[] SeuilsDb = [-55, -45, -35, -25, -5];

    /// <summary>
    /// Nom de l'appareil choisi dans l'entrée audio d'OBS (réglage device_id), d'après la liste des
    /// appareils qu'OBS propose. « Par défaut » avec un seul micro branché : le nom de ce micro.
    /// </summary>
    public static string? Nom(string idAppareil, IReadOnlyList<(string Nom, string Valeur)> liste)
    {
        var micros = liste.Where(a => a.Valeur != ParDefaut).ToList();
        if (idAppareil == ParDefaut && micros.Count == 1) return Raccourcir(micros[0].Nom);
        var choisi = liste.FirstOrDefault(a => a.Valeur == idAppareil);
        return choisi.Nom is null ? null : Raccourcir(choisi.Nom);
    }

    /// <summary>« Microphone (Sennheiser Profile) » : Windows met le modèle entre parenthèses.</summary>
    private static string Raccourcir(string nom) =>
        EntreParentheses().Match(nom) is { Success: true } m ? m.Groups[1].Value : nom;

    [GeneratedRegex(@"^[^(]*\((.+)\)\s*$")]
    private static partial Regex EntreParentheses();

    /// <summary>Barres allumées sur cinq pour une crête d'amplitude (0 à 1).</summary>
    public static int Barres(double amplitude)
    {
        var db = amplitude <= 0 ? double.NegativeInfinity : 20 * Math.Log10(amplitude);
        return SeuilsDb.Count(s => db >= s);
    }
}
