using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

// UDP networking. Host is authoritative: it runs enemies, validates shots, owns health/ammo/score.
// Clients move themselves (position is reported ~20x/s) and ask the host to fire.
public partial class QuakerGame
{
    public const int Port = 7777;
    public const int MaxPlayers = 8;          // host + 7 clients
    public const int FragLimit = 10;
    const byte Magic = 0x51;
    enum Msg : byte { Join = 1, Input = 2, Fire = 3, Leave = 4, Welcome = 10, Snapshot = 11, Shot = 12, Full = 13 }

    UdpClient udp;
    IPEndPoint serverEp;
    readonly Dictionary<IPEndPoint, PlayerState> byEp = new();
    readonly HashSet<int> seen = new();
    readonly MemoryStream ms = new MemoryStream(1400);
    BinaryWriter bw;
    float nextSend, nextInput, lastRecv, joinStart, nextJoin;
    public string netStatus = "";
    public bool connecting;
    public string hostInfo = "";

    // ---------------------------------------------------------------- helpers
    BinaryWriter Begin(Msg m)
    {
        bw ??= new BinaryWriter(ms);
        ms.SetLength(0); ms.Position = 0;
        bw.Write(Magic); bw.Write((byte)m);
        return bw;
    }
    void SendTo(IPEndPoint ep)
    {
        try { udp.Send(ms.GetBuffer(), (int)ms.Length, ep); } catch (Exception) { }
    }
    static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    static Vector3 RV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    bool OpenSocket(int port)
    {
        try
        {
            udp = new UdpClient(port);
            try { udp.Client.IOControl((IOControlCode)(-1744830452), new byte[] { 0, 0, 0, 0 }, null); } catch { }
            return true;
        }
        catch (Exception e) { netStatus = "Network error: " + e.Message; udp = null; return false; }
    }

    bool OpenHostSocket()
    {
        if (!OpenSocket(Port)) return false;
        string ips = "";
        try
        {
            foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork) ips += (ips.Length > 0 ? ", " : "") + a;
        }
        catch { }
        hostInfo = $"Hosting {(mode == GameMode.Pvp ? "PvP" : "Co-op")} on UDP {Port}  |  LAN IP: {ips}";
        return true;
    }

    void CloseNet()
    {
        if (udp == null) return;
        try
        {
            if (role == NetRole.Client && serverEp != null) { Begin(Msg.Leave); SendTo(serverEp); }
            udp.Close();
        }
        catch { }
        udp = null;
    }
    void OnDestroy() { CloseNet(); }
    void OnApplicationQuit() { CloseNet(); }

    // ---------------------------------------------------------------- joining
    public void BeginJoin()
    {
        if (!secondWindow) { PlayerPrefs.SetString("q_name", playerName); PlayerPrefs.SetString("q_ip", joinIp); }
        try
        {
            string s = joinIp.Trim(); int port = Port;
            int c = s.LastIndexOf(':');
            if (c > 0 && s.IndexOf(':') == c) { int.TryParse(s.Substring(c + 1), out port); s = s.Substring(0, c); }
            IPAddress ip;
            if (!IPAddress.TryParse(s, out ip))
            {
                ip = null;
                foreach (var a in Dns.GetHostAddresses(s)) if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a; break; }
                if (ip == null) throw new Exception("host not found");
            }
            serverEp = new IPEndPoint(ip, port);
        }
        catch (Exception e) { netStatus = "Bad address: " + e.Message; return; }
        if (!OpenSocket(0)) return;
        role = NetRole.Client; connecting = true; joinStart = Time.time; nextJoin = 0;
        netStatus = "Connecting to " + serverEp + " ...";
    }

    public void CancelJoin()
    {
        CloseNet(); connecting = false; role = NetRole.Offline; netStatus = "";
    }

    void ConnectTick()
    {
        if (!connecting) return;
        if (Time.time >= nextJoin)
        {
            nextJoin = Time.time + 0.5f;
            var w = Begin(Msg.Join); w.Write(CleanName(playerName)); SendTo(serverEp);
        }
        if (Time.time - joinStart > 8f)
        {
            CloseNet(); connecting = false; role = NetRole.Offline;
            netStatus = "Could not connect (no reply). Check the IP, and that the host has UDP " + Port + " open.";
        }
    }

    // ---------------------------------------------------------------- receive
    void PumpNet()
    {
        if (udp == null) return;
        try
        {
            while (udp != null && udp.Available > 0)
            {
                IPEndPoint ep = null;
                byte[] data = udp.Receive(ref ep);
                try { Handle(data, ep); } catch (Exception e) { if (!(e is EndOfStreamException)) Debug.LogWarning(e.Message); }
            }
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    void Handle(byte[] data, IPEndPoint ep)
    {
        if (data.Length < 2 || data[0] != Magic) return;
        using var r = new BinaryReader(new MemoryStream(data, 2, data.Length - 2));
        var m = (Msg)data[1];
        if (role == NetRole.Host && started)
        {
            switch (m)
            {
                case Msg.Join: HostJoin(ep, r.ReadString()); break;
                case Msg.Input:
                    if (byEp.TryGetValue(ep, out var p))
                    {
                        p.lastSeen = Time.time;
                        Vector3 pos = RV(r); p.yaw = r.ReadSingle(); p.pitch = r.ReadSingle();
                        if (p.alive && Time.time >= p.ignoreInputUntil) p.pos = pos;
                    }
                    break;
                case Msg.Fire:
                    if (byEp.TryGetValue(ep, out var q)) { q.lastSeen = Time.time; Vector3 fd = RV(r); HostFire(q.id, fd, r.ReadByte()); }
                    break;
                case Msg.Leave:
                    if (byEp.TryGetValue(ep, out var l)) RemovePlayer(l);
                    break;
            }
        }
        else if (role == NetRole.Client)
        {
            switch (m)
            {
                case Msg.Welcome:
                    if (started) break;
                    localId = r.ReadByte(); mode = (GameMode)r.ReadByte(); level = r.ReadByte(); difficulty = (Difficulty)r.ReadByte();
                    players[localId] = new PlayerState { id = localId, name = CleanName(playerName), spawnSeq = 255 };
                    connecting = false; lastRecv = Time.time;
                    StartWorld();
                    Debug.Log("[Quaker] joined as id " + localId);
                    break;
                case Msg.Full:
                    CloseNet(); connecting = false; role = NetRole.Offline; netStatus = "Server is full (max " + MaxPlayers + ")."; break;
                case Msg.Snapshot: if (started) ReadSnapshot(r); break;
                case Msg.Shot:
                    if (started)
                    {
                        int who = r.ReadByte(); Vector3 a = RV(r), b = RV(r); bool hit = r.ReadBoolean(); int wp = r.ReadByte();
                        SpawnShotFx(a, b, hit, wp, who);
                    }
                    break;
            }
        }
    }

    // ---------------------------------------------------------------- host
    void HostJoin(IPEndPoint ep, string name)
    {
        if (!byEp.TryGetValue(ep, out var p))
        {
            if (RealPlayers >= MaxPlayers) { Begin(Msg.Full); SendTo(ep); return; }
            int id = 1; while (players.ContainsKey(id)) id++;
            p = new PlayerState { id = id, name = CleanName(name), ep = ep, lastSeen = Time.time };
            players[id] = p; byEp[ep] = p;
            Respawn(p);
            Debug.Log($"[Quaker] {p.name} joined as {id} from {ep}");
        }
        p.lastSeen = Time.time;
        var w = Begin(Msg.Welcome); w.Write((byte)p.id); w.Write((byte)mode); w.Write((byte)level); w.Write((byte)difficulty); SendTo(ep);
    }

    void RemovePlayer(PlayerState p)
    {
        if (p.avatar) Destroy(p.avatar.gameObject);
        players.Remove(p.id); if (p.ep != null) byEp.Remove(p.ep);
        Debug.Log($"[Quaker] {p.name} left");
    }

    void HostNetTick()
    {
        float t = Time.time;
        List<PlayerState> drop = null;
        foreach (var p in players.Values)
            if (p.ep != null && t - p.lastSeen > 8f) (drop ??= new()).Add(p);
        if (drop != null) foreach (var p in drop) RemovePlayer(p);

        if (t < nextSend) return;
        nextSend = t + 0.05f;
        var w = Begin(Msg.Snapshot);
        w.Write((byte)level);
        w.Write((byte)phase); w.Write((sbyte)winnerId); w.Write(Mathf.Max(0, phaseEnd - t));
        w.Write((byte)RealPlayers);
        foreach (var p in players.Values)
        {
            if (p.ghost) continue;
            w.Write((byte)p.id); w.Write(p.name); W(w, p.pos); w.Write(p.yaw); w.Write(p.pitch);
            w.Write((short)p.health); w.Write((short)p.kills); w.Write((short)p.deaths);
            w.Write(p.alive); w.Write(p.spawnSeq);
            w.Write((byte)Mathf.Clamp(Mathf.CeilToInt(p.respawnAt - t), 0, 99));
            w.Write(p.owned); for (int i = 0; i < Weapons.Count; i++) w.Write((short)p.ammos[i]);
            w.Write((short)p.armor); w.Write((sbyte)p.armorTier);
        }
        w.Write((byte)enemies.Count);
        foreach (var e in enemies) { w.Write(!e.dead); W(w, e.transform.position); w.Write(e.transform.eulerAngles.y); w.Write((byte)e.Pct); }
        w.Write((byte)pickups.Count);
        foreach (var pk in pickups) w.Write(pk.gameObject.activeSelf);
        w.Write((byte)drops.Count); foreach (var d in drops) w.Write((short)d.cell);
        foreach (var p in players.Values) if (p.ep != null) SendTo(p.ep);
    }

    public void BroadcastShot(int shooter, Vector3 from, Vector3 to, bool hit, int weapon)
    {
        SpawnShotFx(from, to, hit, weapon, shooter);
        if (role != NetRole.Host) return;
        var w = Begin(Msg.Shot); w.Write((byte)shooter); W(w, from); W(w, to); w.Write(hit); w.Write((byte)weapon);
        foreach (var p in players.Values) if (p.ep != null) SendTo(p.ep);
    }

    // ---------------------------------------------------------------- client
    void SendFire(Vector3 dir, int weapon)
    {
        var w = Begin(Msg.Fire); W(w, dir); w.Write((byte)weapon); SendTo(serverEp);
    }

    void ClientTick()
    {
        if (Time.time >= nextInput)
        {
            nextInput = Time.time + 0.05f;
            var ps = players[localId];
            var w = Begin(Msg.Input); W(w, ps.pos); w.Write(ps.yaw); w.Write(ps.pitch); SendTo(serverEp);
        }
        if (Time.time - lastRecv > 8f)
        {
            Debug.Log("[Quaker] connection lost");
            QuitToMenu();
        }
    }

    void ReadSnapshot(BinaryReader r)
    {
        lastRecv = Time.time;
        int lv = r.ReadByte();
        if (lv != level) LoadLevel(lv);            // host moved on to another level: build the same one here
        phase = (Phase)r.ReadByte(); winnerId = r.ReadSByte(); phaseEnd = Time.time + r.ReadSingle();
        int n = r.ReadByte(); seen.Clear();
        for (int i = 0; i < n; i++)
        {
            int id = r.ReadByte(); string name = r.ReadString(); Vector3 pos = RV(r); float yw = r.ReadSingle(), pt = r.ReadSingle();
            int hp = r.ReadInt16(), kills = r.ReadInt16(), deaths = r.ReadInt16();
            bool alive = r.ReadBoolean(); byte seq = r.ReadByte(); int rin = r.ReadByte();
            ushort owned = r.ReadUInt16(); var ammos = new int[Weapons.Count]; for (int k = 0; k < Weapons.Count; k++) ammos[k] = r.ReadInt16();
            int armor = r.ReadInt16(), armorTier = r.ReadSByte();
            seen.Add(id);
            if (!players.TryGetValue(id, out var p)) { p = new PlayerState { id = id, spawnSeq = seq }; players[id] = p; if (id != localId) p.pos = pos; }
            if (id == localId)
            {
                if (hp < p.health && alive) { hurt = 1; PlayLocal(Sfx.Hurt); }
                if (seq != p.spawnSeq) { Teleport(pos); p.pos = pos; }
            }
            else { p.pos = pos; p.yaw = yw; p.pitch = pt; }
            p.name = name; p.health = hp; p.owned = owned; p.ammos = ammos; p.armor = armor; p.armorTier = armorTier; p.kills = kills; p.deaths = deaths;
            p.alive = alive; p.spawnSeq = seq; p.respawnIn = rin;
        }
        List<PlayerState> gone = null;
        foreach (var p in players.Values) if (!seen.Contains(p.id)) (gone ??= new()).Add(p);
        if (gone != null) foreach (var p in gone) RemovePlayer(p);

        int en = r.ReadByte();
        for (int i = 0; i < en; i++)
        {
            bool alive = r.ReadBoolean(); Vector3 pos = RV(r); float yw = r.ReadSingle(); int pct = r.ReadByte();
            if (i >= enemies.Count) continue;
            var e = enemies[i]; e.netPos = pos; e.netYaw = yw; e.netPct = pct;
            if (e.dead && alive) { e.dead = false; e.transform.position = pos; e.gameObject.SetActive(true); }
            else if (!e.dead && !alive) { e.dead = true; SpawnGibs(e.transform.position, e.rig.gibColor, e.boss ? e.scale * 1.2f : 1f); SpawnCorpse(e.rig, e.transform.position, e.boss ? e.scale * 1.2f : 1f); e.gameObject.SetActive(false); }
        }
        int pn = r.ReadByte(); var onFlags = new bool[pn];
        for (int i = 0; i < pn; i++) onFlags[i] = r.ReadBoolean();
        int dn = r.ReadByte();
        for (int k = 0; k < dn; k++) { int cell = r.ReadInt16(); if (k < drops.Count && cell >= 0 && cell < openCells.Count && cell != drops[k].cell) PlaceDrop(drops[k], cell); }
        for (int i = 0; i < pn && i < pickups.Count; i++) pickups[i].gameObject.SetActive(onFlags[i]);
    }

    // ---------------------------------------------------------------- avatars of other players
    void SyncAvatars()
    {
        foreach (var p in players.Values)
        {
            if (p.id == localId) continue;
            if (p.avatar == null)
            {
                var g = new GameObject("Avatar " + p.id);
                g.transform.position = p.pos;
                var col = g.AddComponent<CapsuleCollider>(); col.radius = .45f; col.height = 2f;
                var av = g.AddComponent<PlayerAvatar>(); av.id = p.id;
                av.rig = CreatureBuilder.Build(this, CreatureType.Soldier, g.transform, AvatarColor(p.id), 1f);
                p.avatar = av;
            }
            p.avatar.target = p.pos; p.avatar.yaw = p.yaw; if (p.avatar.rig) p.avatar.rig.aimPitch = p.pitch;
            if (p.avatar.gameObject.activeSelf != p.alive) p.avatar.gameObject.SetActive(p.alive);
        }
    }
}


