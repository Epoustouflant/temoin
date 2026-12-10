using System.Text.Json.Nodes;

namespace Temoin.Coeur.Tests;

public class ProtocoleObsTests
{
    [Fact]
    public void Authentification_selon_l_exemple_du_protocole()
    {
        // Exemple de la documentation d'obs-websocket 5 (protocol.md, « Creating an authentication string »).
        var auth = ProtocoleObs.Authentification(
            "supersecretpassword",
            "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=",
            "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=");
        Assert.Equal("1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", auth);
    }

    [Fact]
    public void Identification_avec_mot_de_passe()
    {
        var hello = ProtocoleObs.Lire("""
            {"op":0,"d":{"obsWebSocketVersion":"5.6.3","rpcVersion":1,
             "authentication":{"challenge":"+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=","salt":"lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI="}}}
            """);
        var json = JsonNode.Parse(ProtocoleObs.Identifier(hello, "supersecretpassword", 65)).AsObject();
        Assert.Equal(1, (int)json["op"]!);
        Assert.Equal(1, (int)json["d"]!["rpcVersion"]!);
        Assert.Equal(65, (int)json["d"]!["eventSubscriptions"]!);
        Assert.Equal("1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", (string)json["d"]!["authentication"]!);
    }

    [Fact]
    public void Identification_sans_mot_de_passe_demande()
    {
        var hello = ProtocoleObs.Lire("""{"op":0,"d":{"obsWebSocketVersion":"5.6.3","rpcVersion":1}}""");
        var json = JsonNode.Parse(ProtocoleObs.Identifier(hello, "", 1)).AsObject();
        Assert.Null(json["d"]!["authentication"]);
    }

    [Fact]
    public void Requete_avec_donnees()
    {
        var json = JsonNode.Parse(ProtocoleObs.Requete("GetOutputStatus", "7",
            new JsonObject { ["outputName"] = "Replay Buffer" })).AsObject();
        Assert.Equal(6, (int)json["op"]!);
        Assert.Equal("GetOutputStatus", (string)json["d"]!["requestType"]!);
        Assert.Equal("7", (string)json["d"]!["requestId"]!);
        Assert.Equal("Replay Buffer", (string)json["d"]!["requestData"]!["outputName"]!);
    }

    [Fact]
    public void Lit_un_evenement()
    {
        var msg = ProtocoleObs.Lire("""
            {"op":5,"d":{"eventType":"ReplayBufferSaved","eventIntent":64,
             "eventData":{"savedReplayPath":"C:/GeForceVideos/Replay 2026-12-10 21-14-03.mp4"}}}
            """);
        var ev = Assert.IsType<MessageObs.Evenement>(msg);
        Assert.Equal("ReplayBufferSaved", ev.Type);
        Assert.Equal("C:/GeForceVideos/Replay 2026-12-10 21-14-03.mp4", (string)ev.Donnees["savedReplayPath"]!);
    }

    [Fact]
    public void Lit_une_reponse_en_echec()
    {
        var msg = ProtocoleObs.Lire("""
            {"op":7,"d":{"requestType":"GetOutputStatus","requestId":"7",
             "requestStatus":{"result":false,"code":600,"comment":"No output was found"}}}
            """);
        var rep = Assert.IsType<MessageObs.Reponse>(msg);
        Assert.Equal("7", rep.Id);
        Assert.False(rep.Reussie);
        Assert.Equal("No output was found", rep.Commentaire);
        Assert.Empty(rep.Donnees);
    }

    [Fact]
    public void Lit_l_identification_acceptee()
    {
        Assert.IsType<MessageObs.Identifie>(ProtocoleObs.Lire("""{"op":2,"d":{"negotiatedRpcVersion":1}}"""));
    }

    [Fact]
    public void Decode_la_capture_d_une_source()
    {
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, ProtocoleObs.ImageDe("data:image/jpg;base64,/9j/"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("data:image/jpg;base64,%%%")]
    public void Capture_illisible_rien(string? donnees)
    {
        Assert.Null(ProtocoleObs.ImageDe(donnees));
    }
}
