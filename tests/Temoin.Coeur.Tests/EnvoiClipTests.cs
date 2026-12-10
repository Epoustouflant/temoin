namespace Temoin.Coeur.Tests;

public class EnvoiClipTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 21, 0, 0, TimeSpan.FromHours(1));
    private const long Go = 1024L * 1024 * 1024;

    [Fact]
    public void Rien_a_montrer_au_depart()
    {
        Assert.Null(new EnvoiClip().Bandeau(T0));
    }

    [Fact]
    public void Annonce_l_envoi_des_Alt_F10()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "EA SPORTS FC 26", TimeSpan.FromMinutes(20), octetsSortie: 0);

        var b = envoi.Bandeau(T0)!;
        Assert.Equal("Enregistrement du clip…", b.Titre);
        Assert.Equal("20 min", b.Detail);
        Assert.Equal("Vers ", b.Avant);
        Assert.Equal("EA SPORTS FC 26", b.Dossier);
        Assert.Equal(" sur le serveur", b.Apres);
        Assert.Equal(0, b.Avancement);
        Assert.Equal(Ton.EnCours, b.Ton);
    }

    [Fact]
    public void Sans_jeu_connu_l_envoi_va_vers_le_serveur()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, null, TimeSpan.FromMinutes(20), 0);

        var b = envoi.Bandeau(T0)!;
        Assert.Equal("Vers le serveur", b.Avant + b.Dossier + b.Apres);
    }

    [Fact]
    public void L_avancement_compare_le_fichier_ecrit_a_ce_qu_obs_a_deja_donne()
    {
        var envoi = new EnvoiClip();
        // Le tampon avait déjà écrit 1 Go lors d'un clip précédent.
        envoi.Commencer(T0, "EA SPORTS FC 26", TimeSpan.FromMinutes(20), octetsSortie: 1 * Go);

        Assert.True(envoi.Avancer(T0.AddSeconds(5), ecrit: (long)(1.4 * Go), octetsSortie: (long)(3.3 * Go)));

        var b = envoi.Bandeau(T0.AddSeconds(5))!;
        Assert.Equal("20 min · 1,4 Go sur 2,3 Go", b.Detail);
        Assert.Equal(1.4 / 2.3, b.Avancement, 3);
    }

    [Fact]
    public void Le_fichier_ne_depasse_jamais_le_total_ni_la_barre_le_bout_avant_la_fin()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Avancer(T0.AddSeconds(5), ecrit: 2 * Go, octetsSortie: 2 * Go);

        var b = envoi.Bandeau(T0.AddSeconds(5))!;
        Assert.Equal("20 min · 2 Go sur 2 Go", b.Detail);
        Assert.True(b.Avancement < 1);
    }

    [Fact]
    public void Tant_que_rien_n_est_ecrit_pas_de_tailles()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Avancer(T0.AddSeconds(1), ecrit: 0, octetsSortie: Go);

        Assert.Equal("20 min", envoi.Bandeau(T0.AddSeconds(1))!.Detail);
    }

    [Fact]
    public void Rien_de_change_rien_a_redessiner()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Avancer(T0.AddSeconds(1), Go, 2 * Go);

        Assert.False(envoi.Avancer(T0.AddSeconds(2), Go, 2 * Go));
    }

    [Fact]
    public void Clip_range_montre_son_dossier_quatre_secondes()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "EA SPORTS FC 26", TimeSpan.FromMinutes(20), 0);
        envoi.Enregistre(T0.AddSeconds(10), "EA SPORTS FC 26", taille: (long)(2.3 * Go), range: true);

        var b = envoi.Bandeau(T0.AddSeconds(13))!;
        Assert.Equal("Clip enregistré", b.Titre);
        Assert.Equal("20 min · 2,3 Go", b.Detail);
        Assert.Equal("Rangé dans ", b.Avant);
        Assert.Equal("EA SPORTS FC 26", b.Dossier);
        Assert.Equal("", b.Apres);
        Assert.Equal(1, b.Avancement);
        Assert.Equal(Ton.Ok, b.Ton);

        Assert.Null(envoi.Bandeau(T0.AddSeconds(14)));
        Assert.Equal(T0.AddSeconds(14), envoi.ProchainChangement(T0.AddSeconds(10)));
        Assert.Null(envoi.ProchainChangement(T0.AddSeconds(14)));
    }

    [Fact]
    public void Clip_sauve_sans_Alt_F10_se_confirme_directement()
    {
        var envoi = new EnvoiClip();
        envoi.Enregistre(T0, "Desktop", 17L * 1024 * 1024, range: true, duree: TimeSpan.FromSeconds(45));

        var b = envoi.Bandeau(T0)!;
        Assert.Equal("Clip enregistré", b.Titre);
        Assert.Equal("45 s · 17 Mo", b.Detail);
    }

    [Fact]
    public void Clip_non_range_le_dit_en_orange()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Enregistre(T0.AddSeconds(10), "Paladins", 2 * Go, range: false);

        var b = envoi.Bandeau(T0.AddSeconds(10))!;
        Assert.Equal("Clip enregistré, pas rangé", b.Titre);
        Assert.Equal("Resté à la racine des clips", b.Avant + b.Dossier + b.Apres);
        Assert.Equal(Ton.Alerte, b.Ton);
    }

    [Fact]
    public void Alt_F10_replay_arrete_pas_de_clip()
    {
        var envoi = new EnvoiClip();
        envoi.Impossible(T0);

        var b = envoi.Bandeau(T0)!;
        Assert.Equal("Pas de clip", b.Titre);
        Assert.Equal("Le replay est arrêté : relance-le dans OBS", b.Avant + b.Dossier + b.Apres);
        Assert.Equal(Ton.Alerte, b.Ton);
        Assert.Null(envoi.Bandeau(T0.AddSeconds(4)));
    }

    [Fact]
    public void Envoi_bloque_une_minute_le_clip_est_annonce_perdu()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Avancer(T0.AddSeconds(2), Go, 2 * Go);

        Assert.Equal("Enregistrement du clip…", envoi.Bandeau(T0.AddSeconds(61))!.Titre);
        Assert.Equal(T0.AddSeconds(62), envoi.ProchainChangement(T0.AddSeconds(61)));
        Assert.False(envoi.EnvoiEnCours(T0.AddSeconds(62)));
        Assert.Equal(T0.AddSeconds(66), envoi.ProchainChangement(T0.AddSeconds(62)));
        var b = envoi.Bandeau(T0.AddSeconds(62))!;
        Assert.Equal("Clip non enregistré", b.Titre);
        Assert.Equal("L'envoi vers le serveur s'est bloqué", b.Avant + b.Dossier + b.Apres);
        Assert.Equal(Ton.Alerte, b.Ton);
        Assert.Null(envoi.Bandeau(T0.AddSeconds(66)));
        Assert.Null(envoi.ProchainChangement(T0.AddSeconds(66)));
    }

    [Fact]
    public void Un_clip_qui_arrive_apres_l_abandon_se_confirme_quand_meme()
    {
        var envoi = new EnvoiClip();
        envoi.Commencer(T0, "Paladins", TimeSpan.FromMinutes(20), 0);
        envoi.Enregistre(T0.AddSeconds(90), "Paladins", 2 * Go, range: true);

        Assert.Equal("Clip enregistré", envoi.Bandeau(T0.AddSeconds(90))!.Titre);
        Assert.Equal("20 min · 2 Go", envoi.Bandeau(T0.AddSeconds(90))!.Detail);
    }
}
