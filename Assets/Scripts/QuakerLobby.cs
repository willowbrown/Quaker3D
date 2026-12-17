using System;
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Internet games: a host that opts in reports its game to the lobby service (see the Lobby folder) every 15 seconds, and the
// Multiplayer menu asks the lobby which games are open. The lobby only lists them; the game itself still runs host to player over UDP.
public partial class QuakerGame
{
    // The address of the deployed lobby (see Lobby/README.md). Empty = no internet list. Can be overridden with -lobby <url>.
    const string DefaultLobby = "";

    [Serializable] class LobbyEntry { public string name, ip; public int mode, level, players, diff, port; }
    [Serializable] class LobbyList { public LobbyEntry[] games; }
    [Serializable] class AnnounceBody { public string name, ip4; public int mode, level, players, diff, port; }

    string lobbyOverride;
    public bool listOnline;                                       // the host ticked "list my game on the internet"
    LobbyEntry[] inetGames = new LobbyEntry[0];
    string inetStatus = ""; float nextLobbyPost, nextLobbyPoll; bool lobbyBusy; string hostIp4;

    string LobbyUrl => (string.IsNullOrEmpty(lobbyOverride) ? DefaultLobby : lobbyOverride).TrimEnd('/');
    bool LobbyOn => LobbyUrl.Length > 0;

    void LobbyTick()
    {
        if (!LobbyOn) return;
        float t = Time.unscaledTime;
        if (started && role == NetRole.Host && listOnline && t >= nextLobbyPost) { nextLobbyPost = t + 15f; StartCoroutine(PostAnnounce()); }
        bool browse = !started && page == MenuPage.Multi && !connecting;
        if (browse && t >= nextLobbyPoll && !lobbyBusy) { nextLobbyPoll = t + 5f; StartCoroutine(PollList()); }
        if (!browse) nextLobbyPoll = 0;
    }

    IEnumerator PostAnnounce()
    {
        if (hostIp4 == null)                                      // our public IPv4 address, for the case where the lobby only sees an IPv6 one
        {
            hostIp4 = "";
            using var ip = UnityWebRequest.Get("https://api4.ipify.org"); ip.timeout = 6;
            yield return ip.SendWebRequest();
            if (ip.result == UnityWebRequest.Result.Success) hostIp4 = ip.downloadHandler.text.Trim();
        }
        var body = new AnnounceBody { name = CleanName(playerName), mode = (int)mode, level = level, players = players.Count, diff = (int)difficulty, port = Port, ip4 = hostIp4 };
        using var req = new UnityWebRequest(LobbyUrl + "/announce", "POST");
        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
        req.downloadHandler = new DownloadHandlerBuffer(); req.SetRequestHeader("Content-Type", "application/json"); req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success) Debug.LogWarning("[Quaker] lobby announce failed: " + req.error + " " + req.downloadHandler.text);
        else if (!lobbyLogged) { lobbyLogged = true; Debug.Log("[Quaker] listed on the internet lobby"); }
    }
    bool lobbyLogged;

    IEnumerator PollList()
    {
        lobbyBusy = true;
        using var req = UnityWebRequest.Get(LobbyUrl + "/list"); req.timeout = 6;
        yield return req.SendWebRequest();
        lobbyBusy = false;
        if (started) yield break;
        if (req.result != UnityWebRequest.Result.Success) { inetStatus = "Could not reach the game list"; yield break; }
        try
        {
            var list = JsonUtility.FromJson<LobbyList>(req.downloadHandler.text);
            inetGames = (list?.games ?? new LobbyEntry[0]).Where(g => g != null && g.port > 0 && !string.IsNullOrEmpty(g.ip)).Take(8).ToArray();
            inetStatus = "";
            if (!lobbySeenLogged && inetGames.Length > 0) { lobbySeenLogged = true; Debug.Log($"[Quaker] internet game found: {inetGames[0].name} at {inetGames[0].ip}:{inetGames[0].port}"); }
        }
        catch (Exception) { inetStatus = "Could not read the game list"; }
    }
    bool lobbySeenLogged;
}
