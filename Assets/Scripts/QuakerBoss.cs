using System.Linq;
using UnityEngine;

// Boss fights: a huge monster that stomps the ground, hurls fireballs and gets angrier when hurt, with a health bar and screen shake.
public class CamShake : MonoBehaviour
{
    public static float mag;
    void LateUpdate()
    {
        if (mag <= 0f) return;
        transform.localPosition += Random.insideUnitSphere * mag;
        mag = Mathf.MoveTowards(mag, 0f, Time.deltaTime * .9f);
    }
}

public partial class QuakerGame
{
    bool bossTest, bossTestDone, genAll, genDone;
    static readonly string[] BossNames = { "THE WARDEN", "THE IRON COLOSSUS", "THE OVERLORD", "THE GARGOYLE KING", "THE DOOM WYRM", "THE DREAD EMPEROR" };

    // test hook (-bosstest): stand 15 m from the boss, facing it, and cannot be killed
    void BossTestTick(PlayerState ps)
    {
        if (genAll && !genDone)
        {
            genDone = true;
            for (int l = 0; l < QuakerLevels.Count; l++)
                foreach (bool pvp in new[] { false, true })
                {
                    QuakerLevels.TestSkipConnCheck = true; var old = QuakerLevels.Generate(l, pvp, Difficulty.Normal); QuakerLevels.TestSkipConnCheck = false;
                    Debug.Log($"[Quaker] reach OLD level {l + 1} pvp={pvp} links={(old.links == null ? 0 : old.links.Count)} {QuakerLevels.CheckReach(old)}");
                    var d = QuakerLevels.Generate(l, pvp, Difficulty.Normal); int en = 0, bs = 0, pl = 0, wp = 0;
                    Debug.Log($"[Quaker] reach NEW level {l + 1} pvp={pvp} links={(d.links == null ? 0 : d.links.Count)} {QuakerLevels.CheckReach(d)}");
                    foreach (var row in d.lower) foreach (char c in row) { if (c == 'E') en++; else if (c == 'B') bs++; else if (c == 'P' || c == 'S') pl++; else if (c >= '1' && c <= '9') wp++; }
                    foreach (var row in (d.upper ?? new string[0])) foreach (char c in row) { if (c == 'E') en++; else if (c >= '1' && c <= '9') wp++; }
                    Debug.Log($"[Quaker] gen level {l + 1} pvp={pvp} size={d.lower.Length} enemies={en} bosses={bs} spawns={pl} weapons={wp} stairs={d.stairs} links={d.links.Count} theme={(l < 12 ? l % 6 : 6 + (l - 12) % 6)}");
                }
        }
        if (!bossTest) return;
        ps.health = 100;
        var b = enemies.FirstOrDefault(e => e.boss && !e.dead); if (b == null) return;
        if (!bossTestDone && Time.time > 2f)
        {
            bossTestDone = true; Vector3 dir = (ps.pos - b.transform.position); dir.y = 0; dir.Normalize();
            Teleport(b.transform.position + dir * 15f); yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg; pitch = -8f;
        }
        if (Time.frameCount % 240 == 0) Debug.Log($"[Quaker] boss pct={b.Pct} hp={b.hp}/{b.maxHp} scale={b.scale:0.0} dist={Vector3.Distance(b.transform.position, ps.pos):0.0} player hp={ps.health}");
    }

    public void ShakeCam(Vector3 at, float mag)
    {
        if (cam == null) return;
        float d = Vector3.Distance(cam.position, at);
        CamShake.mag = Mathf.Max(CamShake.mag, mag * Mathf.Clamp01(1.2f - d / 40f));
    }

    // The earth-shattering stomp: everyone close to the boss on its floor is hurt, less the further away they stand.
    public void BossSlam(Enemy b)
    {
        Vector3 at = b.transform.position - Vector3.up * (b.yOff - .15f);
        BroadcastShot(-1, at, at + Vector3.forward * .02f, true, 3); Debug.Log("[Quaker] boss slam");
        foreach (var p in new System.Collections.Generic.List<PlayerState>(players.Values))
        {
            if (!p.alive || Mathf.Abs(p.pos.y - b.transform.position.y) > 3.2f) continue;
            float d = new Vector2(p.pos.x - at.x, p.pos.z - at.z).magnitude, reach = 8f + b.scale * 1.6f;
            if (d > reach) continue;
            ApplyDamage(p.id, Mathf.RoundToInt(Random.Range(b.dmgMax * 1.1f, b.dmgMax * 1.7f) * (1f - .6f * d / reach)), -1);
        }
    }

    void DrawBossBar(float sc)
    {
        if (cam == null) return;
        Enemy boss = null; float bd = 55f;
        foreach (var e in enemies) { if (e == null || !e.boss || e.dead) continue; float d = Vector3.Distance(e.transform.position, cam.position); if (d < bd) { bd = d; boss = e; } }
        if (boss == null) return;
        float w = Mathf.Min(Screen.width * .5f, 640f * sc), h = 20 * sc, x = (Screen.width - w) / 2f, y = 62 * sc;
        string name = BossNames[Mathf.Clamp(level / 4, 0, BossNames.Length - 1)];
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * sc), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        st.normal.textColor = new Color(1f, .35f, .25f);
        GUI.color = Color.white; GUI.Label(new Rect(x, y - 30 * sc, w, 28 * sc), name, st);
        GUI.color = new Color(0, 0, 0, .75f); GUI.DrawTexture(new Rect(x - 3, y - 3, w + 6, h + 6), Texture2D.whiteTexture);
        float f = boss.Pct / 100f;
        GUI.color = f > .4f ? new Color(.8f, .08f, .06f) : new Color(1f, .45f, .05f); GUI.DrawTexture(new Rect(x, y, w * f, h), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
