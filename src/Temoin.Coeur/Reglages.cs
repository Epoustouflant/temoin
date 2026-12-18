using System.Text.Json;
using System.Text.Json.Serialization;

namespace Temoin.Coeur;

public enum Affichage { Detaille, Minimal, Masque }

/// <summary>
/// Réglages du témoin, retenus entre deux lancements. La position est l'ancrage du témoin sur
/// l'écran, de 0 à 1 sur chaque axe (0,5 ; 0 = en haut au milieu) : elle survit à un changement
/// de définition.
/// </summary>
public sealed class Reglages
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public Affichage Affichage { get; set; } = Affichage.Detaille;
    public double X { get; set; } = 0.5;
    public double Y { get; set; }

    /// <summary>Collé au bas de l'écran, sur la barre des tâches, plutôt qu'au-dessus (Y vaut 1).</summary>
    public bool ToutEnBas { get; set; }

    public static string CheminWindows =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Temoin", "reglages.json");

    public static Reglages Charger(string chemin)
    {
        Reglages r;
        try
        {
            r = JsonSerializer.Deserialize<Reglages>(File.ReadAllText(chemin), Options) ?? new Reglages();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Reglages();
        }
        r.X = Math.Clamp(r.X, 0, 1);
        r.Y = r.ToutEnBas ? 1 : Math.Clamp(r.Y, 0, 1);
        return r;
    }

    public void Enregistrer(string chemin)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        var provisoire = chemin + ".tmp";
        File.WriteAllText(provisoire, JsonSerializer.Serialize(this, Options));
        File.Move(provisoire, chemin, overwrite: true);
    }
}
