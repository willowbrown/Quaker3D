using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

// Finding games on the local network. A host shouts "here I am" every second or so on UDP port 7778 (to the broadcast address of each
// network it is on); the Multiplayer menu listens on that port and lists what it hears, with a Join button for each.
public partial class QuakerGame
{
    public const int LanPort = 7778;
    const byte LanAnnounce = 20;

    public class LanGame { public IPEndPoint ep; public string name; public GameMode mode; public int level, players; public Difficulty diff; public float seenAt; }

    readonly Dictionary<string, LanGame> lanGames = new();
    public List<LanGame> lanView = new();                       // a snapshot for the menu (safe to read while the GUI lays out)
    UdpClient lanListen, lanSend; float nextAnnounce, lanFind;
    List<IPAddress> lanTargets; bool lanLogged, lanWarned;
    MemoryStream lanMs; BinaryWriter lanBw;

    public float quitTestAt;                                    // test hook (-quitmenu N): choose "Find / Join a Game" after N seconds
    void LanTick()
    {
        if (quitTestAt > 0 && started && Time.time > quitTestAt) { quitTestAt = 0; Debug.Log("[Quaker] test: Find / Join a Game"); QuitToMenuPage(MenuPage.Multi); return; }
        // host: announce this game
        if (started && role == NetRole.Host && udp != null && Time.unscaledTime >= nextAnnounce)
        {
            nextAnnounce = Time.unscaledTime + 1.2f;
            try { Announce(); } catch (Exception e) { if (!lanWarned) { lanWarned = true; Debug.LogWarning("[Quaker] LAN announce failed: " + e); } }
        }
        // host: answer direct queries (how games are found over Tailscale, where broadcasts do not reach)
        if (started && role == NetRole.Host && udp != null) { try { ServeQueries(); } catch (Exception e) { Debug.LogWarning("[Quaker] LAN query error: " + e.Message); } }
        // menu: listen only while the Multiplayer page is open
        bool want = !started && page == MenuPage.Multi && !connecting;
        if (want && lanListen == null) OpenLanListener();
        else if (!want && lanListen != null) CloseLanListener();
        if (lanListen == null) return;
        QueryTailscale();
        try
        {
            while (lanListen.Available > 0)
            {
                IPEndPoint from = null; byte[] data = lanListen.Receive(ref from);
                if (data.Length < 3 || data[0] != Magic || data[1] != LanAnnounce) continue;
                using var r = new BinaryReader(new MemoryStream(data, 2, data.Length - 2));
                r.ReadByte();
                var g = new LanGame { name = r.ReadString(), mode = (GameMode)r.ReadByte(), level = r.ReadByte(), players = r.ReadByte(), diff = (Difficulty)r.ReadByte() };
                int port = r.ReadUInt16(); g.ep = new IPEndPoint(from.Address, port); g.seenAt = Time.unscaledTime;
                string key = g.name + ":" + port;                                  // a host on several networks announces on each: show it once
                if (lanGames.TryGetValue(key, out var old) && !old.ep.Address.Equals(g.ep.Address) && (IsPrivateLan(old.ep.Address) || !IsPrivateLan(g.ep.Address))) { old.seenAt = g.seenAt; old.level = g.level; old.players = g.players; continue; }
                if (!lanGames.ContainsKey(key)) Debug.Log($"[Quaker] LAN game found: {g.name} at {g.ep} level {g.level + 1} players {g.players}");
                lanGames[key] = g;
            }
        }
        catch (Exception e) { Debug.LogWarning("[Quaker] LAN listen error: " + e.Message); }
        foreach (var k in lanGames.Where(kv => Time.unscaledTime - kv.Value.seenAt > 4.5f).Select(kv => kv.Key).ToList()) lanGames.Remove(k);
        lanView = lanGames.Values.OrderBy(g => g.name).ToList();
    }

    // "Host and join from one PC": open a second copy of the game, windowed, that joins this host straight away.
    public bool joinSelf, secondWindow;
    void LaunchSecondWindow()
    {
        try
        {
            string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            string name = CleanName(playerName).Replace(' ', '_'); if (name.Length > 14) name = name.Substring(0, 14); name += "2";
            var psi = new System.Diagnostics.ProcessStartInfo(exe, $"-second -join 127.0.0.1 -name {name} -screen-width 1024 -screen-height 576 -screen-fullscreen 0") { UseShellExecute = false };
            System.Diagnostics.Process.Start(psi);
            Debug.Log("[Quaker] opened a second window to join this game as " + name);
        }
        catch (Exception e) { Debug.LogWarning("[Quaker] could not open a second window: " + e.Message); }
    }

    static bool IsPrivateLan(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31));
    }

    void BuildAnnounce()
    {
        if (lanSend == null) { lanSend = new UdpClient(); lanSend.EnableBroadcast = true; lanMs = new MemoryStream(256); lanBw = new BinaryWriter(lanMs); }
        lanMs.SetLength(0); lanMs.Position = 0;
        lanBw.Write(Magic); lanBw.Write(LanAnnounce);
        lanBw.Write((byte)1); lanBw.Write(dedicated ? "Server" : CleanName(playerName)); lanBw.Write((byte)mode); lanBw.Write((byte)level); lanBw.Write((byte)HumanPlayers); lanBw.Write((byte)difficulty); lanBw.Write((ushort)Port);
    }

    // ---- Tailscale: broadcasts do not cross it, so the menu asks each Tailscale peer directly and a hosting game answers.
    const byte LanQuery = 21;
    UdpClient lanServe; float nextServeTry;
    volatile List<IPAddress> tsPeers = new(); float tsRefreshAt, tsQueryAt; volatile bool tsBusy;

    void ServeQueries()
    {
        if (lanServe == null)
        {
            if (Time.unscaledTime < nextServeTry) return;
            nextServeTry = Time.unscaledTime + 5f;
            try
            {
                lanServe = new UdpClient(AddressFamily.InterNetwork);
                lanServe.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                lanServe.Client.Bind(new IPEndPoint(IPAddress.Any, LanPort));
            }
            catch (Exception e) { Debug.LogWarning("[Quaker] LAN query socket failed: " + e.Message); try { lanServe?.Close(); } catch { } lanServe = null; return; }
        }
        while (lanServe.Available > 0)
        {
            IPEndPoint from = null; byte[] data = lanServe.Receive(ref from);
            if (data.Length < 2 || data[0] != Magic || data[1] != LanQuery) continue;
            BuildAnnounce();
            lanSend.Send(lanMs.GetBuffer(), (int)lanMs.Length, from);
        }
    }

    void CloseLanServe() { try { lanServe?.Close(); } catch (Exception) { } lanServe = null; }

    void QueryTailscale()
    {
        if (lanListen == null) return;
        if (Time.unscaledTime >= tsRefreshAt && !tsBusy)
        {
            tsRefreshAt = Time.unscaledTime + 20f; tsBusy = true;
            System.Threading.Tasks.Task.Run(() => { try { tsPeers = ReadTailscalePeers(); } catch (Exception) { } finally { tsBusy = false; } });
        }
        if (Time.unscaledTime < tsQueryAt) return;
        tsQueryAt = Time.unscaledTime + 1.5f;
        var q = new byte[] { Magic, LanQuery };
        foreach (var ip in tsPeers)
            try { lanListen.Client.SendTo(q, new IPEndPoint(ip, LanPort)); } catch (Exception) { }
    }

    // peers' Tailscale addresses from "tailscale status --json" (empty if Tailscale is not installed or not running)
    static List<IPAddress> ReadTailscalePeers()
    {
        var l = new List<IPAddress>();
        string[] exes = { "tailscale", @"C:\Program Files\Tailscale\tailscale.exe", "/Applications/Tailscale.app/Contents/MacOS/Tailscale", "/usr/local/bin/tailscale" };
        foreach (var exe in exes)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, "status --json") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                string json = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(4000)) { try { p.Kill(); } catch { } continue; }
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(json, "\"(100\\.\\d{1,3}\\.\\d{1,3}\\.\\d{1,3})\""))
                    if (IPAddress.TryParse(m.Groups[1].Value, out var ip) && !l.Contains(ip) && l.Count < 64) l.Add(ip);
                if (l.Count > 0 || json.Contains("\"Peer\"")) return l;
            }
            catch (Exception) { }
        }
        return l;
    }

    void Announce()
    {
        BuildAnnounce();
        if (lanTargets == null) lanTargets = BroadcastAddresses();
        foreach (var a in lanTargets)
        {
            try { lanSend.Send(lanMs.GetBuffer(), (int)lanMs.Length, new IPEndPoint(a, LanPort)); if (!lanLogged) Debug.Log("[Quaker] LAN announce sent to " + a); }
            catch (Exception e) { if (!lanWarned) Debug.LogWarning("[Quaker] LAN send to " + a + " failed: " + e.Message); }
        }
        lanLogged = true; lanWarned = true;
    }

    // the broadcast address of every network card that is up (plus the general one)
    static List<IPAddress> BroadcastAddresses()
    {
        var l = new List<IPAddress> { IPAddress.Broadcast };
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                    byte[] a = ua.Address.GetAddressBytes(), m = ua.IPv4Mask.GetAddressBytes();
                    for (int i = 0; i < 4; i++) a[i] |= (byte)~m[i];
                    var b = new IPAddress(a); if (!l.Contains(b)) l.Add(b);
                }
            }
        }
        catch (Exception) { }
        return l;
    }

    void OpenLanListener()
    {
        try
        {
            lanListen = new UdpClient(AddressFamily.InterNetwork);
            lanListen.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            lanListen.Client.Bind(new IPEndPoint(IPAddress.Any, LanPort));
            Debug.Log("[Quaker] LAN listening on UDP " + LanPort);
        }
        catch (Exception e) { Debug.LogWarning("[Quaker] LAN listener failed: " + e.Message); CloseLanListener(); }
    }

    void CloseLanListener()
    {
        try { lanListen?.Close(); } catch (Exception) { }
        lanListen = null; lanGames.Clear(); lanView = new List<LanGame>();
    }
}
