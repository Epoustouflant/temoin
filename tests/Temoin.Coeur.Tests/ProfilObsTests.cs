namespace Temoin.Coeur.Tests;

public sealed class ProfilObsTests : IDisposable
{
    private readonly string _profils = Directory.CreateTempSubdirectory("temoin-profils").FullName;

    private const string IniAvance = """
        [General]
        Name=Sans nom

        [Output]
        Mode=Advanced

        [SimpleOutput]
        VBitrate=6000
        ABitrate=160
        RecRBSize=512

        [AdvOut]
        RecTracks=3
        RecEncoder=obs_nvenc_hevc_tex
        Track1Bitrate=192
        Track2Bitrate=160
        Track3Bitrate=160
        RecRBSize=5000
        """;

    private void Profil(string dossier, string ini, string? enregistrement = null, string? diffusion = null)
    {
        var d = Directory.CreateDirectory(Path.Combine(_profils, dossier)).FullName;
        File.WriteAllText(Path.Combine(d, "basic.ini"), "﻿" + ini.Replace("\n", "\r\n"));
        if (enregistrement is not null) File.WriteAllText(Path.Combine(d, "recordEncoder.json"), enregistrement);
        if (diffusion is not null) File.WriteAllText(Path.Combine(d, "streamEncoder.json"), diffusion);
    }

    [Fact]
    public void Mode_avance_encodeur_d_enregistrement_et_pistes_choisies()
    {
        Profil("Autre", IniAvance.Replace("Name=Sans nom", "Name=Autre"), """{"bitrate":3000}""");
        Profil("Sans_nom", IniAvance, """{"rate_control":"VBR","bitrate":15000,"max_bitrate":25000}""");

        // 15 000 vidéo + pistes 1 et 2 (RecTracks=3) : 192 + 160.
        Assert.Equal(new MemoireTampon(15_352, 5000), ProfilObs.Lire(_profils, "Sans nom"));
    }

    [Fact]
    public void Mode_avance_qui_reprend_l_encodeur_de_diffusion()
    {
        Profil("P", IniAvance.Replace("RecEncoder=obs_nvenc_hevc_tex", "RecEncoder=none"), """{"bitrate":1}""", """{"bitrate":8000}""");
        Assert.Equal(new MemoireTampon(8_352, 5000), ProfilObs.Lire(_profils, "Sans nom"));
    }

    [Fact]
    public void Mode_simple()
    {
        Profil("P", IniAvance.Replace("Mode=Advanced", "Mode=Simple"));
        Assert.Equal(new MemoireTampon(6_160, 512), ProfilObs.Lire(_profils, "Sans nom"));
    }

    [Fact]
    public void Encodeur_sans_debit_donne_zero()
    {
        Profil("P", IniAvance, "{}");
        Assert.Equal(new MemoireTampon(0, 5000), ProfilObs.Lire(_profils, "Sans nom"));
    }

    [Fact]
    public void Profil_introuvable_donne_null() =>
        Assert.Null(ProfilObs.Lire(_profils, "Sans nom"));

    public void Dispose() => Directory.Delete(_profils, true);
}
