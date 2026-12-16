using UnityEngine;

public class PlayerAvatar : MonoBehaviour
{
    public int id; public bool isLocal; public CreatureRig rig;
    public Vector3 target; public float yaw;
    void Update()
    {
        if (isLocal) return;
        transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(Time.deltaTime * 14f));
        transform.rotation = Quaternion.Euler(0, yaw, 0);
    }
}

public class Enemy : MonoBehaviour
{
    public QuakerGame game; public CreatureRig rig; public Vector3 home;
    public int hp = 60; public bool dead, boss;
    public float speed = 3.5f, radius = 0.5f, reach = 2.2f;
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
            float d2 = (p.pos - transform.position).sqrMagnitude;
            if (d2 < best) { best = d2; tgt = p; }
        }
        if (tgt == null) return;

        Vector3 to = tgt.pos - transform.position; to.y = 0;
        float d = to.magnitude;
        bool see = d < 6 || !Physics.Linecast(transform.position, tgt.pos, out var h, ~0, QueryTriggerInteraction.Ignore)
                         || h.collider.GetComponentInParent<PlayerAvatar>() != null;
        if (!see || d > 40 || d < 0.01f) return;
        transform.rotation = Quaternion.LookRotation(to.normalized);
        if (d > reach)
        {
            Vector3 step = to.normalized * speed * Time.deltaTime;
            if (!Physics.SphereCast(transform.position, radius, to.normalized, out _, step.magnitude + .1f, ~0, QueryTriggerInteraction.Ignore))
                transform.position += step;
        }
        else if (Time.time >= nextAttack)
        {
            nextAttack = Time.time + (boss ? 1.2f : 0.9f);
            game.ApplyDamage(tgt.id, Random.Range(dmgMin, dmgMax + 1), -1);
        }
    }

    public void Damage(int dmg, int killer)
    {
        if (dead) return;
        hp -= dmg; rig.SetFlash(true); flash = .1f;
        if (hp <= 0) { dead = true; game.SpawnGibs(transform.position, rig.gibColor, boss ? 2.2f : 1f); game.SpawnCorpse(rig, transform.position, boss ? 2.2f : 1f); gameObject.SetActive(false); game.EnemyKilled(killer); }
    }
}

public class Pickup : MonoBehaviour
{
    public bool isHealth; public float respawnAt; public int weapon = -1, armorTier = -1;
    void Update() { transform.Rotate(0, 90 * Time.deltaTime, 0); }
}



