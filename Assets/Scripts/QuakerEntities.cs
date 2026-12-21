using UnityEngine;

public class PlayerAvatar : MonoBehaviour
{
    public int id; public bool isLocal; public CreatureRig rig;
    public Vector3 target; public float yaw;
    public int stance; int shown = -1; CapsuleCollider col;
    void Update()
    {
        if (isLocal) return;
        if (stance != shown)          // sitting or lying down: reshape the hit box and pose the body
        {
            shown = stance; if (col == null) col = GetComponent<CapsuleCollider>();
            if (col != null)
            {
                if (stance == 2) { col.direction = 2; col.radius = .3f; col.height = 2.2f; col.center = new Vector3(0, -.7f, .1f); }
                else if (stance == 1) { col.direction = 1; col.radius = .45f; col.height = 1.7f; col.center = new Vector3(0, -.15f, 0); }
                else { col.direction = 1; col.radius = .45f; col.height = 2f; col.center = Vector3.zero; }
            }
            if (rig != null) rig.stance = stance;
        }
        transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(Time.deltaTime * 14f));
        transform.rotation = Quaternion.Euler(0, yaw, 0);
    }
}

public class Enemy : MonoBehaviour
{
    public QuakerGame game; public CreatureRig rig; public Vector3 home;
    public int hp = 60, maxHp = 60, netPct = 100; public bool dead, boss;
    public int Pct => game.role == NetRole.Client ? netPct : Mathf.Clamp(Mathf.CeilToInt(100f * hp / Mathf.Max(1, maxHp)), 0, 100);
    float nextSlam, nextBall, ballAt; int ballsLeft; bool roared;
    bool Enraged => boss && hp < maxHp * .4f;
    public float speed = 3.5f, radius = 0.5f, reach = 2.2f, yOff = 1.1f, scale = 1f;
    public bool ranged; public int gunMin = 1, gunMax = 3; int burstLeft; static bool loggedHit; float nextShot, restUntil;
    public int dmgMin = 8, dmgMax = 14;
    public Vector3 netPos; public float netYaw;
    float nextAttack, flash;

    void Update()
    {
        if (flash > 0) { flash -= Time.deltaTime; if (flash <= 0) rig.SetFlash(false); }
        if (game.role == NetRole.Client)
        {
            transform.position = Vector3.Lerp(transform.position, netPos, Mathf.Clamp01(Time.deltaTime * 12f));
            transform.rotation = Quaternion.Euler(0, netYaw, 0);
            return;
        }
        if (game.phase != Phase.Playing) return;

        PlayerState tgt = null; float best = float.MaxValue;
        foreach (var p in game.players.Values)
        {
            if (!p.alive) continue;
            float d2 = (p.pos - transform.position).sqrMagnitude + (Mathf.Abs(p.pos.y - transform.position.y) > 2.8f ? 2500f : 0f);   // prefer players on this floor
            if (d2 < best) { best = d2; tgt = p; }
        }
        if (tgt == null) { SnapToFloor(); return; }

        bool sameFloor = Mathf.Abs(tgt.pos.y - transform.position.y) < 2.8f;
        Vector3 goal = tgt.pos;
        if (!sameFloor)
        {
            if (!game.StairsOn) { SnapToFloor(); return; }
            goal = game.StairGoal(transform.position, tgt.pos);
        }
        Vector3 to = goal - transform.position; to.y = 0;
        float d = to.magnitude;
        bool see;
        if (sameFloor)
            see = d < 6 || !Physics.Linecast(transform.position, tgt.pos, out var h, ~0, QueryTriggerInteraction.Ignore)
                         || h.collider.GetComponentInParent<PlayerAvatar>() != null;
        else
            see = !Physics.Linecast(transform.position, new Vector3(goal.x, transform.position.y, goal.z), ~0, QueryTriggerInteraction.Ignore);
        if (!see || d > 40 || d < 0.01f) { SnapToFloor(); return; }
        transform.rotation = Quaternion.LookRotation(to.normalized);
        if (boss && sameFloor) BossAttacks(tgt, d);
        if (ranged && sameFloor && d < 32f)
        {
            Minigun(tgt);
            if (d < 13f) { SnapToFloor(); return; }              // stands its ground and shoots
        }
        if (!sameFloor || d > reach)
        {
            Vector3 step = to.normalized * speed * (Enraged ? 1.35f : 1f) * Time.deltaTime;
            if (!Physics.SphereCast(transform.position, radius, to.normalized, out _, step.magnitude + .1f, ~0, QueryTriggerInteraction.Ignore))
                transform.position += step;
        }
        else if (Time.time >= nextAttack)
        {
            nextAttack = Time.time + (boss ? 1.2f : 0.9f);
            game.ApplyDamage(tgt.id, Random.Range(dmgMin, dmgMax + 1), -1);
        }
        SnapToFloor();
    }

    // The boss: a roar when it first sees you, a ground stomp when you are close, volleys of three fireballs when you are not.
    void BossAttacks(PlayerState tgt, float d)
    {
        float t = Time.time, rage = Enraged ? .6f : 1f;
        if (!roared && d < 34f) { roared = true; nextSlam = t + 2.5f; nextBall = t + 1.6f; Sfx.Play(Sfx.Death, transform.position, 1f); game.ShakeCam(transform.position, .5f); }
        if (!roared) return;
        if (t >= nextSlam && d < 8f + scale * 1.6f) { nextSlam = t + 5.5f * rage; game.BossSlam(this); return; }
        if (ballsLeft > 0)
        {
            if (t < ballAt) return;
            ballsLeft--; ballAt = t + .35f;
            Vector3 from = transform.position + Vector3.up * .5f * scale + transform.forward * 1.5f * scale, aim = tgt.pos;
            bool hit = Random.value < .65f; Vector3 to = hit ? aim : aim + Random.insideUnitSphere * 2.6f;
            if (Physics.Linecast(from, aim, out var h, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<PlayerAvatar>() == null && h.collider.GetComponentInParent<Enemy>() == null) { to = h.point; hit = false; }
            game.BroadcastShot(-1, from, to, hit, 3); if (ballsLeft == 2) Debug.Log("[Quaker] boss fireball volley hit=" + hit);
            if (hit) game.ApplyDamage(tgt.id, Random.Range(dmgMin, dmgMax + 1), -1);
        }
        else if (t >= nextBall && d > 7f && d < 36f) { ballsLeft = 3; ballAt = t; nextBall = t + 4.2f * rage; }
    }

    // Undead soldiers: a spin-up, then a long burst from the minigun, then a short rest. Half the rounds find you.
    void Minigun(PlayerState tgt)
    {
        float t = Time.time;
        if (t < restUntil) return;
        if (burstLeft <= 0) { burstLeft = 18; nextShot = t + .45f; }
        if (t < nextShot) return;
        nextShot = t + .085f; burstLeft--;
        if (burstLeft <= 0) restUntil = t + 1.3f;
        Vector3 from = transform.position + Vector3.up * .3f * scale + transform.forward * 1.2f * scale;
        Vector3 aim = tgt.pos;
        bool hit = Random.value < .5f;
        Vector3 to = hit ? aim : aim + Random.insideUnitSphere * 1.8f;
        if (Physics.Linecast(from, aim, out var h, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<PlayerAvatar>() == null && h.collider.GetComponentInParent<Enemy>() == null) { to = h.point; hit = false; }
        game.BroadcastShot(-1, from, to, hit, 2);
        if (hit) { game.ApplyDamage(tgt.id, Random.Range(gunMin, gunMax + 1), -1); if (!loggedHit) { loggedHit = true; Debug.Log($"[Quaker] minigun hit, player health {tgt.health}"); } }
    }

    // follow the floor: up and down the stairs, otherwise stay on the floor you are on
    void SnapToFloor()
    {
        var pos = transform.position;
        float gy = game.GroundY(pos, pos.y - yOff);
        pos.y = Mathf.MoveTowards(pos.y, gy + yOff, 10f * Time.deltaTime);
        transform.position = pos;
    }
    public void Damage(int dmg, int killer)
    {
        if (dead) return;
        hp -= dmg; rig.SetFlash(true); flash = .1f;
        if (hp <= 0) { dead = true; game.SpawnGibs(transform.position, rig.gibColor, boss ? scale * 1.2f : 1f); game.SpawnCorpse(rig, transform.position, boss ? scale * 1.2f : 1f); gameObject.SetActive(false); game.EnemyKilled(killer); }
    }
}

public class Pickup : MonoBehaviour
{
    public bool isHealth, isKey; public float respawnAt; public int weapon = -1, armorTier = -1; public GameObject ring; float y0 = float.NaN;
    public bool isDrop; public int cell = -1; public float spawnedAt;
    public void Rebase() { y0 = float.NaN; }
    void Update()
    {
        if (float.IsNaN(y0)) y0 = transform.position.y;
        transform.Rotate(0, 90 * Time.deltaTime, 0);
        var p = transform.position; p.y = y0 + Mathf.Sin(Time.time * 2f + y0 * 3f) * .08f; transform.position = p;
    }
    void OnEnable() { if (ring) ring.SetActive(true); }
    void OnDisable() { if (ring) ring.SetActive(false); }
}



