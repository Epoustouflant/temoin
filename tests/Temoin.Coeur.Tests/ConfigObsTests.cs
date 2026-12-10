namespace Temoin.Coeur.Tests;

public class ConfigObsTests
{
    [Fact]
    public void Lit_le_fichier_d_obs_websocket()
    {
        var config = ConfigObs.Lire("""
            {"alerts_enabled":false,"auth_required":true,"first_load":false,
             "server_enabled":true,"server_password":"abcDEF123","server_port":4455}
            """);
        Assert.True(config.Active);
        Assert.Equal(4455, config.Port);
        Assert.Equal("abcDEF123", config.MotDePasse);
    }

    [Fact]
    public void Sans_authentification_mot_de_passe_vide()
    {
        var config = ConfigObs.Lire("""{"auth_required":false,"server_enabled":false,"server_password":"x","server_port":4460}""");
        Assert.False(config.Active);
        Assert.Equal(4460, config.Port);
        Assert.Equal("", config.MotDePasse);
    }

    [Fact]
    public void Champs_absents_valeurs_d_obs()
    {
        var config = ConfigObs.Lire("{}");
        Assert.False(config.Active);
        Assert.Equal(4455, config.Port);
        Assert.Equal("", config.MotDePasse);
    }
}
