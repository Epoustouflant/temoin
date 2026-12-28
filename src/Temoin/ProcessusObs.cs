using System.Diagnostics;
using System.IO;
using Temoin.Coeur;

namespace Temoin;

/// <summary>
/// L'OBS que lance le raccourci « OBS Replay » du démarrage de Windows. Reconnu à son chemin : un
/// autre OBS (copie portable) n'est jamais touché.
/// </summary>
internal sealed class ProcessusObs : IProcessusObs
{
    private const string ExeObs = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";

    private static readonly string Raccourci =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "OBS Replay.lnk");

    public bool EnMarche => Pids().Count > 0;

    public bool PeutRelancer => File.Exists(Raccourci);

    public void DemanderFermeture()
    {
        foreach (var pid in Pids()) Natif.FermerFenetrePrincipaleObs(pid);
    }

    /// <summary>
    /// Par l'Explorateur, pas comme enfant de Témoin : OBS hériterait de sa protection « Redirection
    /// Guard » (voir <see cref="CheminReel"/>) et n'écrirait plus dans C:\GeForceVideos.
    /// </summary>
    public void Lancer()
    {
        using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Raccourci}\"") { UseShellExecute = false });
    }

    private static List<uint> Pids()
    {
        var pids = new List<uint>();
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeObs)))
        {
            using (p)
            {
                if (string.Equals(Natif.CheminExe((uint)p.Id), ExeObs, StringComparison.OrdinalIgnoreCase)) pids.Add((uint)p.Id);
            }
        }
        return pids;
    }
}
