using System.Text.Json;
using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>
/// Débit et limite du tampon, lus dans le profil OBS du PC
/// (%APPDATA%\obs-studio\basic\profiles\&lt;dossier&gt;\) : obs-websocket ne donne pas le débit
/// d'un encodeur du mode avancé.
/// </summary>
public static class ProfilObs
{
    public static string DossierProfilsWindows =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "obs-studio", "basic", "profiles");

    /// <summary>Profil dont basic.ini porte ce nom ; null s'il est introuvable ou illisible.</summary>
    public static MemoireTampon? Lire(string dossierProfils, string nomProfil)
    {
        try
        {
            foreach (var dossier in Directory.EnumerateDirectories(dossierProfils))
            {
                var chemin = Path.Combine(dossier, "basic.ini");
                if (!File.Exists(chemin)) continue;
                var ini = LireIni(File.ReadAllText(chemin));
                if (Valeur(ini, "General", "Name") != nomProfil) continue;
                return Memoire(ini, dossier);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
        }
        return null;
    }

    private static MemoireTampon Memoire(Dictionary<string, string> ini, string dossier)
    {
        if (Valeur(ini, "Output", "Mode") != "Advanced")
        {
            return new MemoireTampon(
                Entier(ini, "SimpleOutput", "VBitrate") + Entier(ini, "SimpleOutput", "ABitrate"),
                Entier(ini, "SimpleOutput", "RecRBSize"));
        }

        var fichier = Valeur(ini, "AdvOut", "RecEncoder") is null or "none" ? "streamEncoder.json" : "recordEncoder.json";
        var chemin = Path.Combine(dossier, fichier);
        var video = File.Exists(chemin) ? (int?)JsonNode.Parse(File.ReadAllText(chemin))?["bitrate"] ?? 0 : 0;
        var pistes = Entier(ini, "AdvOut", "RecTracks");
        var son = 0;
        for (var i = 1; i <= 6; i++)
        {
            if ((pistes & (1 << (i - 1))) != 0) son += Entier(ini, "AdvOut", $"Track{i}Bitrate");
        }
        return new MemoireTampon(video > 0 ? video + son : 0, Entier(ini, "AdvOut", "RecRBSize"));
    }

    private static Dictionary<string, string> LireIni(string texte)
    {
        var valeurs = new Dictionary<string, string>();
        var section = "";
        foreach (var brute in texte.Split('\n'))
        {
            var ligne = brute.Trim().TrimStart('﻿');
            if (ligne.StartsWith('[') && ligne.EndsWith(']')) section = ligne[1..^1];
            else if (ligne.IndexOf('=') is > 0 and var egal) valeurs[$"{section}/{ligne[..egal]}"] = ligne[(egal + 1)..];
        }
        return valeurs;
    }

    private static string? Valeur(Dictionary<string, string> ini, string section, string cle) =>
        ini.GetValueOrDefault($"{section}/{cle}");

    private static int Entier(Dictionary<string, string> ini, string section, string cle) =>
        int.TryParse(Valeur(ini, section, cle), out var n) ? n : 0;
}
