namespace Temoin.Coeur.Tests;

public class JeuDetecteTests
{
    private const string Jeux = "﻿# Nom du dossier pour un exécutable : exe=Nom\nPaladins.exe=Paladins\n  FC26.exe = EA SPORTS FC 26 \ncod.exe=Call of Duty\n";

    private static JeuDetecte Detecter(string exe, string titre, bool accrochee) =>
        JeuDetecte.Detecter(exe, titre, accrochee, JeuDetecte.LireTable(Jeux));

    [Fact]
    public void Capture_accrochee_sur_un_jeu_connu()
    {
        var jeu = Detecter("Paladins.exe", "Paladins (64-bit, DX11)", true);
        Assert.Equal("Paladins", jeu.Nom);
        Assert.Equal("détecté par la capture de jeu", jeu.Source);
    }

    [Fact]
    public void Exe_insensible_a_la_casse_et_espaces_ignores() =>
        Assert.Equal("EA SPORTS FC 26", Detecter("fc26.EXE", "FC 26", true).Nom);

    [Fact]
    public void Titre_nettoye_comme_le_script_OBS() =>
        Assert.Equal("Hades II   Early", Detecter("Hades2.exe", "Hades II™: \"Early\"...", true).Nom);

    [Fact]
    public void Sans_titre_le_nom_de_l_exe() =>
        Assert.Equal("Hades2", Detecter("Hades2.exe", "", true).Nom);

    [Fact]
    public void Sans_capture_la_fenetre_au_premier_plan_si_c_est_un_jeu_connu()
    {
        var jeu = Detecter("cod.exe", "Call of Duty®", false);
        Assert.Equal("Call of Duty", jeu.Nom);
        Assert.Equal("fenêtre au premier plan", jeu.Source);
    }

    [Fact]
    public void Ni_capture_ni_jeu_connu_Desktop()
    {
        var jeu = Detecter("firefox.exe", "Mozilla Firefox", false);
        Assert.Equal("Desktop", jeu.Nom);
        Assert.Equal("aucun jeu détecté", jeu.Source);
    }
}
