using System.Text.Json.Nodes;

namespace Temoin.Coeur;

/// <summary>
/// Réglages d'obs-websocket, lus dans
/// %APPDATA%\obs-studio\plugin_config\obs-websocket\config.json sur le même PC :
/// le mot de passe ne quitte jamais la machine et n'est jamais recopié ailleurs.
/// </summary>
public sealed record ConfigObs(bool Active, int Port, string MotDePasse)
{
    public const int PortParDefaut = 4455;

    public static string CheminWindows =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "obs-studio", "plugin_config", "obs-websocket", "config.json");

    public static ConfigObs Lire(string json)
    {
        var o = JsonNode.Parse(json)?.AsObject() ?? new JsonObject();
        var auth = (bool?)o["auth_required"] ?? false;
        return new ConfigObs(
            (bool?)o["server_enabled"] ?? false,
            (int?)o["server_port"] ?? PortParDefaut,
            auth ? (string?)o["server_password"] ?? "" : "");
    }
}
