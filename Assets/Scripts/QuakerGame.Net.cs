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
    enum Msg : byte { Join = 1, Input = 2, Fire = 3, Leave = 4, Choose = 5, Welcome = 10, Snapshot = 11, Shot = 12, Full = 13 }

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
        hostInfo = $"Hosting {(mode == GameMode.Pvp ? "PvP" : mode == GameMode.Team ? "Team Battle" : "Co-op")} on UDP {Port}  |  LAN IP: {ips}";
        return true;
    }

    void CloseNet()
    {
        CloseLanServe();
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
            var w = Begin(Msg.Join); w.Write(CleanName(playerName) + "\u001f" + QuakerLook.Mine.ToStr()); SendTo(serverEp);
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
                        if (r.BaseStream.Position < r.BaseStream.Length) { int fl = r.ReadByte(); p.cloakWant = (fl & 1) != 0; p.stance = Mathf.Min(2, (fl >> 1) & 3); }      // bit 0 cloak, bits 1-2 stance
                        else p.cloakWant = false;
                        if (p.alive && Time.time >= p.ignoreInputUntil) p.pos = pos;
                    }
                    break;
                case Msg.Fire:
                    if (byEp.TryGetValue(ep, out var q)) { q.lastSeen = Time.time; Vector3 fd = RV(r); HostFire(q.id, fd, r.ReadByte()); }
                    break;
                case Msg.Choose:
                    if (byEp.TryGetValue(ep, out var cp)) { cp.lastSeen = Time.time; int ccls = r.ReadByte(), ctm = r.ReadByte(); HostChoose(cp, ccls, ctm); }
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
                    players[localId] = new PlayerState { id = localId, name = CleanName(playerName), lookStr = QuakerLook.Mine.ToStr(), spawnSeq = 255 };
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
            if (HumanPlayers >= MaxPlayersNow) { Begin(Msg.Full); SendTo(ep); return; }
            if (RealPlayers >= MaxPlayersNow)                                    // the server is full of bots: one of them makes room for a person
            {
                int pref = mode == GameMode.Team ? BalancedTeam() : 0; PlayerState victim = null;
                foreach (var q in players.Values) if (q.isBot && (victim == null || q.team == pref && victim.team != pref)) victim = q;
                if (victim == null) { Begin(Msg.Full); SendTo(ep); return; }
                RemovePlayer(victim);
            }
            int id = 1; while (players.ContainsKey(id)) id++;
            var nl = (name ?? "").Split((char)31); p = new PlayerState { id = id, name = CleanName(nl[0]), lookStr = nl.Length > 1 ? nl[1] : "", ep = ep, lastSeen = Time.time };
            if (mode == GameMode.Team) p.team = BalancedTeam();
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
        if (mode == GameMode.Team && p.hasFlag && role == NetRole.Host) DropFlag(p);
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
        WriteTeamBlock(w, t);
        w.Write((byte)RealPlayers);
        foreach (var p in players.Values)
        {
            if (p.ghost) continue;
            w.Write((byte)p.id); w.Write(p.name + "\u001f" + p.lookStr); W(w, p.pos); w.Write(p.yaw); w.Write(p.pitch);
            w.Write((short)p.health); w.Write((short)p.kills); w.Write((short)p.deaths);
            w.Write((byte)((p.alive ? 1 : 0) | (Mathf.Clamp(p.stance, 0, 2) << 1))); w.Write(p.spawnSeq);      // bit 0 alive, bits 1-2 stance
            w.Write((byte)Mathf.Clamp(Mathf.CeilToInt(p.respawnAt - t), 0, 99));
            w.Write((byte)((p.team & 1) | (Mathf.Clamp(p.cls, 0, 15) << 1) | (p.hasFlag ? 32 : 0) | (p.Unseen ? 64 : 0) | (p.isBot ? 128 : 0)));
            w.Write(p.owned); for (int i = 0; i < Weapons.Count; i++) if (((p.owned >> i) & 1) != 0) w.Write((short)p.ammos[i]);      // only the weapons they own (keeps 18-player snapshots small)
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
            var w = Begin(Msg.Input); W(w, ps.pos); w.Write(ps.yaw); w.Write(ps.pitch); w.Write((byte)((wantCloak ? 1 : 0) | (Mathf.Clamp(ps.stance, 0, 2) << 1))); SendTo(serverEp);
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
        ReadTeamBlock(r);
        int n = r.ReadByte(); seen.Clear();
        for (int i = 0; i < n; i++)
        {
            int id = r.ReadByte(); string name = r.ReadString(); Vector3 pos = RV(r); float yw = r.ReadSingle(), pt = r.ReadSingle();
            int hp = r.ReadInt16(), kills = r.ReadInt16(), deaths = r.ReadInt16();
            int aliveByte = r.ReadByte(); bool alive = (aliveByte & 1) != 0; int stn = Mathf.Min(2, (aliveByte >> 1) & 3); byte seq = r.ReadByte(); int rin = r.ReadByte();
            int tc = r.ReadByte();
            ushort owned = r.ReadUInt16(); var ammos = new int[Weapons.Count]; for (int k = 0; k < Weapons.Count; k++) if (((owned >> k) & 1) != 0) ammos[k] = r.ReadInt16();
            int armor = r.ReadInt16(), armorTier = r.ReadSByte();
            seen.Add(id);
            if (!players.TryGetValue(id, out var p)) { p = new PlayerState { id = id, spawnSeq = seq }; players[id] = p; if (id != localId) p.pos = pos; }
            bool respawned = false;
            if (id == localId)
            {
                if (hp < p.health && alive) { hurt = 1; PlayLocal(Sfx.Hurt); }
                if (seq != p.spawnSeq) { Teleport(pos); p.pos = pos; respawned = true; }
            }
            else { p.pos = pos; p.yaw = yw; p.pitch = pt; p.stance = stn; }
            { var nl = name.Split((char)31); p.name = nl[0]; if (nl.Length > 1) p.lookStr = nl[1]; } p.health = hp; p.owned = owned; p.ammos = ammos; p.armor = armor; p.armorTier = armorTier; p.kills = kills; p.deaths = deaths;
            p.alive = alive; p.spawnSeq = seq; p.respawnIn = rin;
            p.team = tc & 1; p.cls = (tc >> 1) & 15; p.hasFlag = (tc & 32) != 0; p.cloak = (tc & 64) != 0; p.isBot = (tc & 128) != 0;
            if (respawned && mode == GameMode.Team) { var cd = Classes[Mathf.Clamp(p.cls, 0, Classes.Length - 1)]; lastOwned = owned; SelectWeapon(cd.guns[cd.guns.Length - 1]); airJumps = 1; }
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
                bool tm = mode == GameMode.Team; float sz = tm ? (p.cls == 4 ? 1.2f : p.cls == 0 ? .92f : 1f) : 1f;       // the Tank is bigger, the Runner smaller
                av.rig = tm ? CreatureBuilder.Build(this, CreatureType.Soldier, g.transform, CreatureBuilder.ClassColors[Mathf.Clamp(p.cls, 0, 8)], sz, Mathf.Clamp(p.cls, 0, 8), TeamColor(p.team), p.Look) : CreatureBuilder.Build(this, CreatureType.Soldier, g.transform, AvatarColor(p.id), sz, -1, default, p.Look);
                p.avatar = av; p.avTeam = p.team; p.avCls = p.cls; p.avLook = p.lookStr;
            }
            else if (p.avLook != p.lookStr || mode == GameMode.Team && (p.avTeam != p.team || p.avCls != p.cls)) { Destroy(p.avatar.gameObject); p.avatar = null; continue; }      // changed team or class: rebuild next frame
            p.avatar.target = p.pos; p.avatar.yaw = p.yaw; p.avatar.stance = p.stance; if (p.avatar.rig) p.avatar.rig.aimPitch = p.pitch;
            bool vis = p.alive && !(p.Unseen && players.TryGetValue(localId, out var me) && (mode == GameMode.Pvp || (mode == GameMode.Team && me.team != p.team)));      // a cloaked or just-spawned enemy cannot be seen
            if (p.avatar.gameObject.activeSelf != vis) p.avatar.gameObject.SetActive(vis);
        }
    }
}


