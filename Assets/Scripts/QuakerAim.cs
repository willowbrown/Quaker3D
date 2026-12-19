using UnityEngine;

// Auto aim: when you fire, the shot is pulled toward the enemy nearest to your crosshair (inside a small cone, in clear view).
// Options > Aiming sets how strong it is (0 = off). Only your own shots are changed; the host still does all the hit checks.
public partial class QuakerGame
{
    static bool aimTest; int aimLogged;

    Vector3 AimDir(PlayerState ps, Vector3 fwd)
    {
        float k = QuakerSettings.aim; if (k <= .01f || cam == null || bot || ps.isBot) return fwd;      // people only: bots never get auto aim
        Vector3 eye = cam.position; float cone = 3f + 12f * k, best = cone; Vector3 bestDir = fwd;
        void Try(Vector3 at, Transform owner)
        {
            Vector3 v = at - eye; float d = v.magnitude; if (d < 1.2f || d > 70f) return;
            float ang = Vector3.Angle(fwd, v); if (ang >= best) return;
            if (Physics.Raycast(eye, v / d, out var hit, d + .5f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(owner)) return;      // something in the way
            best = ang; bestDir = v / d;
        }
        if (mode == GameMode.Coop)
            foreach (var e in enemies)
            {
                if (e == null || e.dead || !e.gameObject.activeInHierarchy) continue;
                var col = e.GetComponentInChildren<Collider>(); Try(col ? col.bounds.center : e.transform.position + Vector3.up, e.transform);
            }
        foreach (var o in players.Values)
        {
            if (o.id == localId || !o.alive || o.ghost || o.Unseen || o.avatar == null || !o.avatar.gameObject.activeInHierarchy) continue;
            if (mode == GameMode.Team && o.team == ps.team) continue;
            if (mode == GameMode.Coop) continue;
            Try(o.Body + Vector3.up * .3f, o.avatar.transform);
        }
        if (best >= cone) return fwd;
        if (aimTest && aimLogged++ < 6) Debug.Log($"[Quaker] aim assist: target {best:0.0} deg off, pulled {k * 100:0}%");
        return Vector3.Slerp(fwd, bestDir, k).normalized;
    }

    // Test hook (-aimtest): turns on full auto aim and slowly spins on the spot, logging when a target gets picked up.
    void AimTestTick(PlayerState ps)
    {
        QuakerSettings.aim = 1f; yaw += 25f * Time.deltaTime; AimDir(ps, cam.forward);
        if (Time.time > 40f) { Debug.Log("[Quaker] aimtest done, logged=" + aimLogged); Application.Quit(); }
    }
}
