using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Computer players for Team Battle. The host fills every class nobody has picked, on both teams, with a bot, so a server is always full.
// When a person picks a class and colour that a bot holds, the bot steps aside; if the person leaves, the bot comes back.
// Bots are only run by the host. To everyone else they look like any other player (they arrive in the snapshots).
public class BotBrain
{
    public float nextThink, nextShot, sawAt, strafeUntil, sideUntil, sideDir = 1, spotAt, checkAt, ammoAt, aimNoiseAt;
    public float dbgAt, nearAt; public int viaSeq = -1; public bool passedVia; public int targetId = -1; public float strafeDir = 1;
    public Vector3 goal, spot, lastPos, cover; public bool hasSpot, hasCover, popped = true; public float coverAt, stanceAt, coverMax, coverBan, seenAt, nextGrenade = 4f; public int seenId = -1; public Vector3 seenPos;     // cover: the crate position this bot ducks behind while it fights
}

public partial class QuakerGame
{
    public static bool tmBots = true; static bool noBots, botDebug;
    List<OutdoorMap.Prop> crateList;
    readonly Dictionary<int, int[,]> botFields = new Dictionary<int, int[,]>();
    static readonly RaycastHit[] botHits = new RaycastHit[40];
    float nextBotManage;
    const float BotR = .5f;

    // ---------------------------------------------------------------- who is on the field
    void ManageBots()
    {
        if (mode != GameMode.Team || role != NetRole.Host) return;
        var humanSlot = new bool[2, 9]; int humans = 0;
        foreach (var p in players.Values) { if (p.ghost || p.isBot) continue; humans++; humanSlot[p.team & 1, Mathf.Clamp(p.nextCls, 0, 8)] = true; }
        var have = new PlayerState[2, 9]; var drop = new List<PlayerState>();
        foreach (var p in players.Values.ToArray())
        {
            if (!p.isBot) continue;
            int t = p.team & 1, c = Mathf.Clamp(p.cls, 0, 8);
            if (have[t, c] == null) have[t, c] = p; else drop.Add(p);
        }
        var target = new bool[2, 9]; int n = 0, cap = Mathf.Max(0, MaxPlayersNow - humans);
        if (tmBots && !noBots)
            for (int c = 0; c < 9; c++) for (int t = 0; t < 2; t++) if (!humanSlot[t, c] && n < cap) { target[t, c] = true; n++; }
        for (int t = 0; t < 2; t++)
            for (int c = 0; c < 9; c++)
            {
                if (have[t, c] != null && !target[t, c]) drop.Add(have[t, c]);
                else if (have[t, c] == null && target[t, c]) AddBot(t, c);
            }
        foreach (var p in drop) { Debug.Log($"[Quaker] {p.name} ({TeamNames[p.team & 1]}) steps aside"); RemovePlayer(p); }
    }

    void AddBot(int team, int cls)
    {
        int id = 40; while (players.ContainsKey(id)) id++;
        var p = new PlayerState { id = id, name = "Bot " + Classes[cls].name, lookStr = QuakerLook.Random(id * 31 + Time.frameCount).ToStr(), isBot = true, team = team, cls = cls, nextCls = cls, brain = new BotBrain(), lastSeen = Time.time };
        players[id] = p; Respawn(p); p.brain.lastPos = p.pos;
    }

    void BotTick()
    {
        if (mode != GameMode.Team || role != NetRole.Host) return;
        float t = Time.time, dt = Time.deltaTime;
        if (t >= nextBotManage) { nextBotManage = t + .5f; ManageBots(); }
        if (phase != Phase.Playing || map == null) return;
        bool synced = false;
        foreach (var p in players.Values.ToArray())
        {
            if (!p.isBot || !p.alive) continue;
            if (!synced) { Physics.SyncTransforms(); synced = true; }                 // avatars move by transform: tell the physics engine before the sight checks
            BotThink(p, t, dt);
        }
    }

    // ---------------------------------------------------------------- roles
    static bool IsAttacker(int cls) => cls == 0 || cls == 2 || cls == 3 || cls == 8;      // Runner, Burner, Bomber, Infiltrator go for the enemy flag
    static bool IsSupport(int cls) => cls == 5 || cls == 6;                                // Builder and Healer stay with the pack; the rest (Trooper, Tank, Marksman) defend

    // ---------------------------------------------------------------- one bot, one frame
    void BotThink(PlayerState p, float t, float dt)
    {
        if (stanceTest) return;                      // test hook: frozen soldiers
        var b = p.brain; var cl = Classes[Mathf.Clamp(p.cls, 0, Classes.Length - 1)];
        int own = p.team & 1; Vector3 eye = p.pos + Vector3.up * EyeY[Mathf.Clamp(p.stance, 0, 2)];
        if (t >= b.ammoAt) { b.ammoAt = t + 1f; foreach (int g in cl.guns) if (Weapons.All[g].kind != 4) p.ammos[g] = Weapons.All[g].maxAmmo; }

        // look around and decide what to do about four times a second
        if (t >= b.nextThink)
        {
            b.nextThink = t + .22f + Random.value * .08f;
            PlayerState best = null; float bd = 1e9f;
            foreach (var q in players.Values)
            {
                if (q.ghost || !q.alive || q.team == own) continue;
                float d = (q.pos - p.pos).magnitude;
                if (d > (p.cls == 7 ? 70f : 42f) || d >= bd || (q.Unseen && d > 6f)) continue;
                if (!BotSees(b.hasCover ? p.pos + Vector3.up * EyeY[0] : eye, q)) continue;        // behind cover it judges from its standing eye, so ducking does not make it forget the enemy
                best = q; bd = d;
            }
            if (best != null) { b.seenId = best.id; b.seenPos = best.pos; b.seenAt = t; }
            int nt = best != null ? best.id : -1;
            if (nt != b.targetId) { b.targetId = nt; b.sawAt = t; }
            b.goal = BotGoal(p, b, t);
        }

        PlayerState tgt = null; float td = 0;
        if (b.targetId >= 0 && players.TryGetValue(b.targetId, out tgt) && tgt.alive) td = (tgt.pos - p.pos).magnitude; else tgt = null;

        // ---- where to move
        Vector3 move = Vector3.zero;
        float speed = 8f * cl.speed * .92f * (p.hasFlag ? 1.1f : 1f);
        Vector3 toGoal = b.goal - p.pos; toGoal.y = 0;
        bool atGoal = toGoal.magnitude < 1.3f;
        bool inCover = false;
        if (tgt != null && !p.hasFlag && !(IsAttacker(p.cls) && td > 7f) && !(IsSupport(p.cls) && td > BotRange(p) * 1.8f))
        {
            Vector3 flat = tgt.pos - p.pos; flat.y = 0; Vector3 fd = flat.normalized;
            if (b.hasCover && t >= b.coverMax) { b.hasCover = false; b.coverBan = t + 5f; }                       // no camping: after seven seconds in cover it moves on for five
            if (!b.hasCover && t >= b.coverBan && t >= b.coverAt && !IsAttacker(p.cls)) { b.coverAt = t + 1f; if (td > 3.5f && FindCover(p, tgt, out b.cover)) { b.hasCover = true; b.coverMax = t + 7f; } }
            if (b.hasCover) { Vector3 tc = b.cover - p.pos; tc.y = 0; if (tc.magnitude > .5f) move = tc.normalized; else inCover = true; }
            else {
            if (t >= b.strafeUntil) { b.strafeUntil = t + .7f + Random.value * 1.2f; b.strafeDir = Random.value < .5f ? -1f : 1f; }
            float closing = Mathf.Clamp((td - BotRange(p)) * .35f, -1f, 1f);
            if (p.cls == 7) closing = 0f;                                          // the Marksman holds still and shoots
            move = new Vector3(-fd.z, 0, fd.x) * b.strafeDir * .8f + fd * closing;
            }
        }
        else if (!atGoal) move = BotPathDir(p, b, b.goal);
        if (tgt == null) b.hasCover = false;

        // stuck? shuffle sideways for a moment and look for another way
        if (t >= b.checkAt)
        {
            b.checkAt = t + 1f;
            bool wanted = move.sqrMagnitude > .1f;
            if (wanted && (p.pos - b.lastPos).magnitude < speed * .25f) { b.sideUntil = t + .8f; b.sideDir = Random.value < .5f ? -1f : 1f; b.hasSpot = false; }
            b.lastPos = p.pos;
        }
        if (t < b.sideUntil && move.sqrMagnitude > .01f) { Vector3 m = move.normalized; move = new Vector3(-m.z, 0, m.x) * b.sideDir + m * .3f; }

        if (move.sqrMagnitude > .001f) BotMove(p, move.sqrMagnitude > 1f ? move.normalized : move, speed, dt);
        // behind a crate a soldier ducks out of sight, then stands to fire a burst over it, and ducks again
        if (inCover) { if (t >= b.stanceAt) { b.popped = !b.popped; if (botDebug) Debug.Log($"[Quaker] COVER {p.name} popped={b.popped} at ({p.pos.x:0},{p.pos.z:0}) cover=({b.cover.x:0},{b.cover.z:0})"); b.stanceAt = t + (b.popped ? .9f + Random.value * .7f : .8f + Random.value * .7f); } p.stance = b.popped ? 0 : 1; }
        else { p.stance = 0; b.popped = true; b.stanceAt = 0; }
        eye = p.pos + Vector3.up * EyeY[p.stance];

        if (botDebug && t >= b.dbgAt && (p.cls == 0 && own == 0)) { b.dbgAt = t + 1.5f; var pc0 = BotCell(p.pos); var gf = BotField(BotCell(b.goal)); Debug.Log($"[Quaker] BOT {p.name} {TeamNames[own]} pos=({p.pos.x:0.0},{p.pos.z:0.0}) cell=({pc0.x},{pc0.y}) f={gf[pc0.x, pc0.y]} move=({move.x:0.00},{move.z:0.00}) side={(t < b.sideUntil)} tgt={b.targetId} hp={p.health}"); }
        if (botDebug && t >= b.nearAt && (p.pos - flagHome[1 - own]).magnitude < 16f) { b.nearAt = t + 3f; Debug.Log($"[Quaker] NEAR {p.name} {TeamNames[own]} at ({p.pos.x:0},{p.pos.z:0}) hp={p.health} flagState={flagState[1 - own]}"); }
        // ---- cloak (Infiltrator): invisible while sneaking, visible when it needs to shoot
        if (p.cls == 8) p.cloakWant = p.cloakE > .6f && (tgt == null || td > 15f) && (p.hasFlag || !atGoal);

        // ---- aim and shoot
        if (tgt != null)
        {
            Vector3 to = (tgt.Body + Vector3.up * .15f) - eye; float flatLen = new Vector2(to.x, to.z).magnitude;
            float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, wantPitch = -Mathf.Atan2(to.y, flatLen) * Mathf.Rad2Deg;
            p.yaw = Mathf.MoveTowardsAngle(p.yaw, wantYaw, 420f * dt); p.pitch = Mathf.MoveTowards(p.pitch, wantPitch, 300f * dt);
            float err = Mathf.Abs(Mathf.DeltaAngle(p.yaw, wantYaw));
            if (err < 7f && t >= b.nextShot && t - b.sawAt > .5f && !p.cloak && (!inCover || b.popped))
            {
                int w = BotGun(cl, td); var def = Weapons.All[w];
                Vector3 dir = Quaternion.Euler(p.pitch, p.yaw, 0) * Vector3.forward;
                dir = Spread(dir, 3f + td * .11f);
                HostFire(p.id, dir, w);
                b.nextShot = t + def.rate * (1.05f + Random.value * .35f);
            }
        }
        else
        {
            if (move.sqrMagnitude > .01f) { float wy = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg; p.yaw = Mathf.MoveTowardsAngle(p.yaw, wy, 360f * dt); }
            else p.yaw += 35f * dt;                                                 // standing guard: look around
            if (!inCover && BotThrowGrenade(p, b, t, eye)) { }                   // an enemy that ducked out of sight gets a grenade over the cover
            p.pitch = Mathf.MoveTowards(p.pitch, 0f, 120f * dt);
        }
    }

    // The nearest crate that has room behind it, away from the enemy: stand there and the crate is between us.
    bool FindCover(PlayerState p, PlayerState foe, out Vector3 spot)
    {
        spot = p.pos; if (crateList == null) return false;
        float best = 14f; bool found = false;
        foreach (var c in crateList)
        {
            Vector3 cp = new Vector3(c.x, p.pos.y, c.z); float dp = (cp - p.pos).magnitude; if (dp > best + 3f) continue;
            Vector3 away = cp - foe.pos; away.y = 0; if (away.sqrMagnitude < 1f) continue; away.Normalize();
            Vector3 s = cp + away * (Mathf.Max(c.sx, c.sz) * .55f + BotR + .45f); s.y = p.pos.y;
            if (BotBlocked(s)) continue;
            float d = (s - p.pos).magnitude; if (d >= best) continue;
            if (Vector3.Dot((cp - p.pos).normalized, (foe.pos - p.pos).normalized) < -.2f && d > 4f) continue;           // not a crate on the far side of us
            best = d; spot = s; found = true;
        }
        return found;
    }

    float BotRange(PlayerState p)
    {
        switch (p.cls) { case 2: return 5f; case 5: return 3f; case 7: return 30f; case 3: case 1: return 13f; case 0: return 8f; case 6: return 14f; default: return 12f; }
    }

    static readonly float[] gunMin = { 0, 0, 0, 3.5f, 0, 8, 0, 0, 0, 0 }, gunMax = { 35, 13, 40, 28, 40, 70, 9, 3.4f, 40, 13 };
    static readonly int[] orderNear = { 7, 6, 1, 9, 8, 4, 2, 3, 5, 0 }, orderMid = { 8, 4, 2, 3, 1, 9, 6, 7, 0, 5 }, orderFar = { 5, 3, 8, 4, 2, 0, 1, 9, 6, 7 };
    int BotGun(ClassDef cl, float d)
    {
        var order = d < 5f ? orderNear : d < 18f ? orderMid : orderFar;
        foreach (int g in order) if (System.Array.IndexOf(cl.guns, g) >= 0 && d >= gunMin[g] && d <= gunMax[g]) return g;
        return cl.guns[cl.guns.Length - 1];
    }

    // ---------------------------------------------------------------- what each bot wants
    Vector3 BotGoal(PlayerState p, BotBrain b, float t)
    {
        int own = p.team & 1, foe = 1 - own;
        if (p.hasFlag) return flagHome[own];
        if (p.health < MaxHp(p) * .35f)
        {
            float bd = 2500f; Vector3 hp = Vector3.zero; bool found = false;
            foreach (var pk in pickups) if (pk.isHealth && pk.gameObject.activeSelf) { float d = (pk.transform.position - p.pos).sqrMagnitude; if (d < bd) { bd = d; hp = pk.transform.position; found = true; } }
            if (found) return hp;
        }
        if (flagState[own] == 1 && players.TryGetValue(flagCarrier[own], out var thief) && thief.pos.y - 1.1f <= BotSightCeiling) return thief.pos;                    // go and get our flag back
        bool attacker = IsAttacker(p.cls);
        if (flagState[own] == 2 && (!attacker || (flagPos[own] - p.pos).sqrMagnitude < 900f)) return flagPos[own];
        if (IsSupport(p.cls))                                                                                                // stay with the teammate who is furthest forward
        {
            PlayerState lead = null; float bestD = 1e9f;
            foreach (var q in players.Values)
            {
                if (q == p || q.ghost || !q.alive || q.team != own) continue;
                float d = q.hasFlag ? -1f : (q.pos - flagHome[foe]).sqrMagnitude;
                if (d < bestD) { bestD = d; lead = q; }
            }
            if (lead != null) return lead.pos;
        }
        if (attacker)
        {
            if (flagState[foe] == 1 && flagCarrier[foe] != p.id && players.TryGetValue(flagCarrier[foe], out var mate)) return mate.pos;    // escort our flag carrier
            if (outdoor)                                                                                                       // each attacker takes its own lane across the field, so they do not all die in the same place
            {
                if (b.viaSeq != p.spawnSeq) { b.viaSeq = p.spawnSeq; b.passedVia = false; }
                float cxm = map[0].Length * Cell / 2f; Vector3 via = new Vector3(cxm, p.pos.y, p.cls == 8 ? 112f : p.cls == 2 ? 80f : 48f);
                if (!b.passedVia && Mathf.Abs(p.pos.x - cxm) < 14f) b.passedVia = true;
                if (!b.passedVia && Mathf.Sign(p.pos.x - cxm) == (own == 0 ? -1f : 1f)) return via;
            }
            return flagPos[foe];
        }
        // defender: wander around our own flag
        if (!b.hasSpot || t >= b.spotAt || (b.spot - p.pos).magnitude < 1.5f && t >= b.spotAt - 4f)
        {
            b.spotAt = t + 6f + Random.value * 6f; b.hasSpot = false;
            Vector3 home = flagHome[own];
            for (int i = 0; i < 12 && !b.hasSpot; i++)
            {
                Vector3 c = home + new Vector3(Random.Range(-14f, 14f), 0, Random.Range(-14f, 14f));
                if (!BotBlocked(c) && BotSpotUsable(c, home)) { b.spot = new Vector3(c.x, p.pos.y, c.z); b.hasSpot = true; }
            }
            if (!b.hasSpot) b.spot = new Vector3(home.x, p.pos.y, home.z);
        }
        return b.spot;
    }

    bool BotSpotUsable(Vector3 c, Vector3 home)
    {
        var f = BotField(BotCell(home)); var cc = BotCell(c);
        return f != null && f[cc.x, cc.y] >= 0 && f[cc.x, cc.y] < 7;
    }

    // ---------------------------------------------------------------- sight
    const float BotSightCeiling = 1.83f;
    bool BotSees(Vector3 eye, PlayerState q)
    {
        if (q.pos.y - 1.1f > BotSightCeiling) return false;      // nobody standing higher than 6 feet above the ground can be seen: a roof is safe from bots
        Vector3 to = q.Body + Vector3.up * .15f, d = to - eye; float len = d.magnitude; if (len < .6f) return true;
        int n = Physics.RaycastNonAlloc(eye, d / len, botHits, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var col = botHits[i].collider;
            if (col.GetComponentInParent<PlayerAvatar>() != null || col.GetComponentInParent<Enemy>() != null) continue;
            return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- the map as a grid
    bool BotWalk(int x, int z)
    {
        if (x < 0 || z < 0 || z >= map.Length || x >= map[z].Length) return false;
        char c = map[z][x]; return c != '#' && c != '=' && c != 'w';
    }
    bool BotBlocked(Vector3 v) => !BotWalk(Mathf.FloorToInt(v.x / Cell), Mathf.FloorToInt(v.z / Cell));
    Vector2Int BotCell(Vector3 v) => new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(v.x / Cell), 0, map[0].Length - 1), Mathf.Clamp(Mathf.FloorToInt(v.z / Cell), 0, map.Length - 1));

    // distance (in steps) from every cell to the goal cell; shared by every bot heading for the same place
    int[,] BotField(Vector2Int g)
    {
        int w = map[0].Length, h = map.Length, key = g.y * w + g.x;
        if (botFields.TryGetValue(key, out var f)) return f;
        if (botFields.Count > 80) botFields.Clear();
        f = new int[w, h]; for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) f[x, z] = -1;
        if (!BotWalk(g.x, g.y)) { botFields[key] = f; return f; }
        var q = new Queue<Vector2Int>(); f[g.x, g.y] = 0; q.Enqueue(g);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = c.x + dx, nz = c.y + dz;
                    if (!BotWalk(nx, nz) || f[nx, nz] >= 0) continue;
                    if (dx != 0 && dz != 0 && (!BotWalk(c.x + dx, c.y) || !BotWalk(c.x, c.y + dz))) continue;      // no cutting corners
                    f[nx, nz] = f[c.x, c.y] + 1; q.Enqueue(new Vector2Int(nx, nz));
                }
        }
        botFields[key] = f; return f;
    }

    Vector3 BotPathDir(PlayerState p, BotBrain b, Vector3 goal)
    {
        var pc = BotCell(p.pos); var gc = BotCell(goal);
        Vector3 flatToGoal = goal - p.pos; flatToGoal.y = 0;
        if (pc == gc) return flatToGoal.normalized;
        var f = BotField(gc);
        if (f[pc.x, pc.y] < 0)                                                      // no way there from here: head for the goal anyway
            return flatToGoal.normalized;
        Vector2Int cur = pc; Vector2Int first = pc, second = pc;
        for (int step = 0; step < 2; step++)
        {
            int best = f[cur.x, cur.y]; Vector2Int nxt = cur;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cur.x + dx, nz = cur.y + dz;
                    if (!BotWalk(nx, nz) || f[nx, nz] < 0 || f[nx, nz] >= best) continue;
                    if (dx != 0 && dz != 0 && (!BotWalk(cur.x + dx, cur.y) || !BotWalk(cur.x, cur.y + dz))) continue;
                    best = f[nx, nz]; nxt = new Vector2Int(nx, nz);
                }
            if (step == 0) first = nxt; else second = nxt;
            cur = nxt; if (cur == gc) break;
        }
        Vector3 w1 = new Vector3((first.x + .5f) * Cell, p.pos.y, (first.y + .5f) * Cell), w2 = new Vector3((second.x + .5f) * Cell, p.pos.y, (second.y + .5f) * Cell);
        Vector3 aim = w1;
        if (second != first && BotLineClear(p.pos, w2)) aim = w2;                   // cut the corner when the way ahead is open
        if (cur == gc && BotLineClear(p.pos, goal)) aim = goal;
        Vector3 d = aim - p.pos; d.y = 0; return d.normalized;
    }

    bool BotLineClear(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; d.y = 0; float len = d.magnitude; if (len < .01f) return true;
        int n = Mathf.CeilToInt(len / 1.2f);
        for (int i = 1; i <= n; i++)
        {
            Vector3 s = a + d * (i / (float)n);
            if (BotBlocked(s)) return false;
            if (BotBlocked(s + new Vector3(BotR, 0, 0)) || BotBlocked(s - new Vector3(BotR, 0, 0)) || BotBlocked(s + new Vector3(0, 0, BotR)) || BotBlocked(s - new Vector3(0, 0, BotR))) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- moving without a physics body: walls are grid cells, crates are circles
    void BotMove(PlayerState p, Vector3 dir, float speed, float dt)
    {
        Vector3 pos = p.pos; Vector3 d = dir * speed * dt;
        pos.x += d.x; pos = BotPush(pos);
        pos.z += d.z; pos = BotPush(pos);
        pos.y = 1.1f; p.pos = pos;
    }

    Vector3 BotPush(Vector3 pos)
    {
        int cx = Mathf.FloorToInt(pos.x / Cell), cz = Mathf.FloorToInt(pos.z / Cell);
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = cx + dx, z = cz + dz; if (BotWalk(x, z)) continue;
                float x0 = x * Cell, x1 = x0 + Cell, z0 = z * Cell, z1 = z0 + Cell;
                float nx = Mathf.Clamp(pos.x, x0, x1), nz = Mathf.Clamp(pos.z, z0, z1);
                float ox = pos.x - nx, oz = pos.z - nz, dist = Mathf.Sqrt(ox * ox + oz * oz);
                if (dist >= BotR) continue;
                if (dist > .0001f) { pos.x += ox / dist * (BotR - dist); pos.z += oz / dist * (BotR - dist); }
                else
                {   // the centre is inside the cell: leave by the nearest side
                    float l = pos.x - x0, r = x1 - pos.x, f = pos.z - z0, bk = z1 - pos.z, m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(f, bk));
                    if (m == l) pos.x = x0 - BotR; else if (m == r) pos.x = x1 + BotR; else if (m == f) pos.z = z0 - BotR; else pos.z = z1 + BotR;
                }
            }
        if (crateList != null)
            foreach (var c in crateList)
            {
                float ox = pos.x - c.x, oz = pos.z - c.z; if (Mathf.Abs(ox) > 4f || Mathf.Abs(oz) > 4f) continue;
                float rad = Mathf.Max(c.sx, c.sz) * .55f + BotR, dist = Mathf.Sqrt(ox * ox + oz * oz);
                if (dist < rad && dist > .0001f) { pos.x = c.x + ox / dist * rad; pos.z = c.z + oz / dist * rad; }
            }
        return pos;
    }
}
