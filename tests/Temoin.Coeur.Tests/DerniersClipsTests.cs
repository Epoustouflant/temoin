namespace Temoin.Coeur.Tests;

public sealed class DerniersClipsTests : IDisposable
{
    private readonly string _racine = Directory.CreateTempSubdirectory("temoin-clips").FullName;

    private void Clip(string jeu, string nom, int taille, string date)
    {
        var dossier = Directory.CreateDirectory(Path.Combine(_racine, jeu)).FullName;
        var chemin = Path.Combine(dossier, nom);
        File.WriteAllBytes(chemin, new byte[taille]);
        File.SetLastWriteTime(chemin, DateTime.Parse(date));
    }

    [Fact]
    public void Les_plus_recents_d_abord_tous_jeux_confondus()
    {
        Clip("Paladins", "Paladins 2026.12.10 - 21.14.00.DVR.mp4", 30, "2026-12-10 21:14");
        Clip("Paladins", "Belle game.mkv", 20, "2026-12-07 19:02");
        Clip("EA SPORTS FC 26", "EA SPORTS FC 26 2026.12.09 - 22.46.00.DVR.mp4", 10, "2026-12-09 22:46");
        Clip("Desktop", "Desktop 2026.12.01 - 10.00.00.DVR.mp4", 5, "2026-12-01 10:00");

        var clips = DerniersClips.Lister(_racine, 3);

        Assert.Equal(["Paladins", "EA SPORTS FC 26", "Paladins"], clips.Select(c => c.Jeu));
        Assert.Equal(30, clips[0].Taille);
        Assert.Equal(DateTime.Parse("2026-12-10 21:14"), clips[0].Date);
        Assert.Equal(Path.Combine(_racine, "Paladins", "Belle game.mkv"), clips[2].Chemin);
    }

    [Fact]
    public void Ignore_ce_qui_n_est_pas_une_video()
    {
        Clip("Paladins", "notes.txt", 1, "2026-12-10 23:00");
        Clip("Paladins", "clip.mkv", 1, "2026-12-10 21:00");
        File.WriteAllBytes(Path.Combine(_racine, "a-la-racine.mp4"), [1]);

        Assert.Equal(["clip.mkv"], DerniersClips.Lister(_racine, 5).Select(c => Path.GetFileName(c.Chemin)));
    }

    [Fact]
    public void Dossier_absent_donne_une_liste_vide() =>
        Assert.Empty(DerniersClips.Lister(Path.Combine(_racine, "absent"), 5));

    public void Dispose() => Directory.Delete(_racine, true);
}
