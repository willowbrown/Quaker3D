using System.Linq;
using UnityEngine;

// Sitting (Z) and lying prone (X). The body's centre (ps.pos) never moves: only the capsule, the eye height and the
// avatar's pose change, so everything that already uses ps.pos keeps working.
public partial class QuakerGame
{
    int stance;                                                                   // this machine's own player: 0 stand, 1 sit, 2 prone
    public static readonly float[] EyeY = { .7f, .05f, -.55f };                  // eye height above the body centre
    static readonly float[] StanceSpeed = { 1f, .5f, .25f }, StanceH = { 2f, 1.3f, .7f }, StanceR = { .4f, .4f, .33f };
    readonly Collider[] stanceHits = new Collider[8];

    void SetStance(int s)
    {
        s = Mathf.Clamp(s, 0, 2); stance = s;
        float h = StanceH[s];
        cc.radius = StanceR[s]; cc.height = h; cc.center = new Vector3(0, h / 2f - 1f, 0);      // the feet stay where they are
    }

    // Is there room for the taller stance s? (Our own capsule, other players and monsters do not count.)
    bool RoomFor(int s)
    {
        float h = StanceH[s], r = StanceR[s];
        Vector3 feet = cc.transform.position + Vector3.down;
        Vector3 a = feet + Vector3.up * (r + .3f), b = feet + Vector3.up * (h - r);
        if (b.y < a.y) b = a;
        int n = Physics.OverlapCapsuleNonAlloc(a, b, r - .1f, stanceHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = stanceHits[i];
            if (c == cc || c.transform.IsChildOf(cc.transform)) continue;
            if (c.GetComponentInParent<PlayerAvatar>() != null || c.GetComponentInParent<Enemy>() != null) continue;
            return false;
        }
        return true;
    }

    void StanceTick(PlayerState ps, ref bool jump, ref bool sprint, out float speedMul)
    {
        int want = stance;
        bool live = ps.alive && !bot && !classMenu && QuakerCursor.lockState == CursorLockMode.Locked;
        if (live)
        {
            if (Input.GetKeyDown(KeyCode.Z) || QuakerPad.Down(PadAct.Sit)) want = stance == 1 ? 0 : 1;
            else if (Input.GetKeyDown(KeyCode.X) || QuakerPad.Down(PadAct.Prone)) want = stance == 2 ? 0 : 2;
            else if (jump && stance != 0) { want = 0; jump = false; }               // jump gets you up
        }
        bool force = !ps.alive || launch;                                           // dead, or blown into the air: on your feet at once
        if (force) want = 0;
        if (want != stance && (force || want > stance || RoomFor(want))) SetStance(want);
        if (stance != 0) sprint = false;
        speedMul = StanceSpeed[stance]; ps.stance = stance;
    }
}

// Test hook (-stancetest): three frozen soldiers on the open field, standing, sitting and lying prone, side by side in front of you.
public partial class QuakerGame
{
    public static bool stanceTest, uniformTest; int stStage;
    void StanceTestTick(PlayerState ps)
    {
        float t = Time.time;
        if (stStage == 0 && t > 4f)
        {
            stStage = 1; classMenu = false; QuakerCursor.lockState = CursorLockMode.Locked; var at = new Vector3(15.5f * Cell, 1.1f, 20.5f * Cell); Teleport(at); yaw = 0; pitch = 10f;
            if (uniformTest)
            {
                int tm = ps.team == 0 ? 1 : 0, n = 0;     // one soldier of each class, in a row, facing you
                foreach (var q in players.Values.Where(z => z.isBot && z.alive && z.team == tm).OrderBy(z => z.cls))
                { q.pos = at + new Vector3((n - 4) * 1.7f, 0, 12.5f); q.yaw = 180f; q.pitch = 0; q.stance = 0; q.cloak = false; n++; }
                Debug.Log("[Quaker] UNIFORMS: placed " + n);
                stStage = 3; return;
            }
            int k = 0;
            foreach (var q in players.Values)
            {
                if (!q.isBot || !q.alive || k > 2) continue;
                q.pos = at + new Vector3((k - 1) * 3.4f, 0, 7.5f); q.yaw = 90f; q.pitch = 0; q.stance = k; q.cloak = false; k++;
            }
            Debug.Log("[Quaker] STANCE: placed " + k + " soldiers");
        }
        else if (stStage == 1 && t > 7f) { stStage = 2; SetStance(2); Debug.Log($"[Quaker] STANCE: prone cc h={cc.height:0.0} r={cc.radius:0.00} centre={cc.center.y:0.00} eye={EyeY[stance]:0.00}"); }
        else if (stStage == 2 && t > 8f) { stStage = 3; bool room = RoomFor(0); Debug.Log($"[Quaker] STANCE: room to stand={room}"); if (room) SetStance(0); Debug.Log($"[Quaker] STANCE: stood up, cc h={cc.height:0.0} stance={stance} feetY={cc.transform.position.y - 1f:0.00}"); }
    }
}
