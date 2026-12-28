using System.IO;
using Temoin.Coeur;

namespace Temoin;

/// <summary>Réveil du PC après une veille : OBS remis d'aplomb.</summary>
public partial class App
{
    private static readonly string JournalReveil =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Temoin", "reveil.log");

    private RelanceObs _relance = null!;
    private ReveilWindows? _reveil;

    private void DemarrerRelance()
    {
        _relance = new RelanceObs(_liaison, new ProcessusObs(), NoterReveil);
        _relance.Change += ConstaterAlertes;
        _reveil = new ReveilWindows();
        _reveil.Reveille += () => _ = _relance.Reveil(_arret.Token);
    }

    private static void NoterReveil(string texte)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(JournalReveil)!);
            var info = new FileInfo(JournalReveil);
            if (info.Exists && info.Length > 64_000) info.Delete();
            File.AppendAllText(JournalReveil, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {texte}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
