using System.Collections.Generic;
using UnityEngine;

// Connections between the two floors: staircases and ramps. Also slabs laid cell by cell (so the openings stay open)
// and the helpers enemies use to walk up and down.
public class RLink
{
    public Vector3 origin, dir, right; public float run; public bool ramp;
    public RLink(QuakerLevels.Link L)
    {
        const float Cell = 4f;
        dir = new Vector3(L.dx, 0, L.dz); right = Vector3.Cross(Vector3.up, dir); ramp = L.ramp; run = L.len * Cell;
        origin = new Vector3((L.x + .5f) * Cell, 0, (L.z + .5f) * Cell) - dir * (Cell / 2);
    }
}

public partial class QuakerGame
{
    bool stairsOn; readonly List<RLink> links = new List<RLink>(); int testLink;

    // Cell-by-cell floor or ceiling, grouped in 4x4-cell chunks (one mesh + box colliders per chunk).
    void SlabCells(List<Vector2Int> cells, float y, bool up, Material m, float thick)
    {
        var groups = new Dictionary<Vector2Int, List<Vector2Int>>();
        foreach (var c in cells)
        {
            var key = new Vector2Int(c.x / 4, c.y / 4);
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Vector2Int>();
            list.Add(c);
        }
        foreach (var kv in groups)
        {
            var go = new GameObject(up ? "Floor" : "Ceiling"); go.transform.SetParent(levelRoot.transform); go.transform.position = new Vector3(0, y, 0);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            foreach (var c in kv.Value)
            {
                float x0 = c.x * Cell, x1 = x0 + Cell, z0 = c.y * Cell, z1 = z0 + Cell; int b = v.Count;
                v.Add(new Vector3(x0, 0, z0)); v.Add(new Vector3(x0, 0, z1)); v.Add(new Vector3(x1, 0, z1)); v.Add(new Vector3(x1, 0, z0));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                if (up) { tr.Add(b); tr.Add(b + 1); tr.Add(b + 2); tr.Add(b); tr.Add(b + 2); tr.Add(b + 3); }
                else { tr.Add(b); tr.Add(b + 2); tr.Add(b + 1); tr.Add(b); tr.Add(b + 3); tr.Add(b + 2); }
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(Cell, thick, Cell); bc.center = new Vector3(x0 + Cell / 2, up ? -thick / 2 : thick / 2, z0 + Cell / 2);
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tr, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
    }

    // A staircase (18 solid steps over two cells) or a ramp (one smooth slope over three cells), both rising UY.
    void BuildLink(RLink rl, float rise = UY)
    {
        var go = new GameObject(rl.ramp ? "Ramp" : "Stairs"); go.transform.SetParent(levelRoot.transform);
        go.transform.position = rl.origin; go.transform.rotation = Quaternion.LookRotation(rl.dir, Vector3.up);
        float hw = Cell / 2, run = rl.run;
        int steps = rl.ramp ? 1 : Mathf.RoundToInt(rise / .25f);
        float tr = run / steps, rs = rise / steps;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            int j = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);      // the same quad facing the other way, so no side is ever see-through
            tri.Add(j); tri.Add(j + 2); tri.Add(j + 1); tri.Add(j); tri.Add(j + 3); tri.Add(j + 2);
        }
        if (!rl.ramp)
            for (int i = 0; i < steps; i++)
            {
                float z0 = i * tr, z1 = z0 + tr, y1 = (i + 1) * rs, y0 = i * rs;
                Q(new Vector3(-hw, y1, z0), new Vector3(-hw, y1, z1), new Vector3(hw, y1, z1), new Vector3(hw, y1, z0), new Vector2(0, z0 / Cell), new Vector2(0, z1 / Cell), new Vector2(1, z1 / Cell), new Vector2(1, z0 / Cell));
                Q(new Vector3(-hw, y0, z0), new Vector3(-hw, y1, z0), new Vector3(hw, y1, z0), new Vector3(hw, y0, z0), new Vector2(0, y0 / Cell), new Vector2(0, y1 / Cell), new Vector2(1, y1 / Cell), new Vector2(1, y0 / Cell));
                Q(new Vector3(-hw, 0, z0), new Vector3(-hw, 0, z1), new Vector3(-hw, y1, z1), new Vector3(-hw, y1, z0), new Vector2(z0 / Cell, 0), new Vector2(z1 / Cell, 0), new Vector2(z1 / Cell, y1 / Cell), new Vector2(z0 / Cell, y1 / Cell));
                Q(new Vector3(hw, 0, z0), new Vector3(hw, y1, z0), new Vector3(hw, y1, z1), new Vector3(hw, 0, z1), new Vector2(z0 / Cell, 0), new Vector2(z0 / Cell, y1 / Cell), new Vector2(z1 / Cell, y1 / Cell), new Vector2(z1 / Cell, 0));
            }
        else
        {
            float len = Mathf.Sqrt(run * run + rise * rise);
            Q(new Vector3(-hw, 0, 0), new Vector3(-hw, rise, run), new Vector3(hw, rise, run), new Vector3(hw, 0, 0), new Vector2(0, 0), new Vector2(0, len / Cell), new Vector2(1, len / Cell), new Vector2(1, 0));          // surface
            Q(new Vector3(-hw, 0, 0), new Vector3(-hw, 0, run), new Vector3(-hw, rise, run), new Vector3(-hw, 0, 0), new Vector2(0, 0), new Vector2(run / Cell, 0), new Vector2(run / Cell, rise / Cell), new Vector2(0, 0));    // left wall (triangle)
            Q(new Vector3(hw, 0, 0), new Vector3(hw, rise, run), new Vector3(hw, 0, run), new Vector3(hw, 0, 0), new Vector2(0, 0), new Vector2(run / Cell, rise / Cell), new Vector2(run / Cell, 0), new Vector2(0, 0));    // right wall (triangle)
        }
        Q(new Vector3(-hw, 0, run), new Vector3(hw, 0, run), new Vector3(hw, rise, run), new Vector3(-hw, rise, run), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, rise / Cell), new Vector2(0, rise / Cell));      // back wall
        var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = floorMat;
        // The whole stair body is a solid block of boxes (one per step): you cannot walk, jump or squeeze into it from any side.
        // (A mesh collider is only solid from its front faces, which is how people got inside.)
        int nb = rl.ramp ? 24 : steps;
        for (int i = 0; i < nb; i++)
        {
            float bz0 = run * i / nb, bz1 = run * (i + 1) / nb, bh = rise * (i + 1) / nb;
            var blk = go.AddComponent<BoxCollider>(); blk.size = new Vector3(Cell, bh, bz1 - bz0 + .02f); blk.center = new Vector3(0, bh / 2, (bz0 + bz1) / 2);
        }

        // smooth walking surface (for steps it follows the front edge of the treads) plus a flat patch at the top
        float slope = rise / run, y0r = rl.ramp ? 0f : rs - .02f, tEnd = (rise - .02f - y0r) / slope;
        float ang = Mathf.Atan(slope) * Mathf.Rad2Deg, len2 = Mathf.Sqrt(tEnd * tEnd * (1 + slope * slope));
        var rp = new GameObject("WalkSurface"); rp.transform.SetParent(go.transform, false);
        rp.transform.localPosition = new Vector3(0, y0r + slope * tEnd / 2, tEnd / 2); rp.transform.localRotation = Quaternion.Euler(-ang, 0, 0);
        var bc = rp.AddComponent<BoxCollider>(); bc.size = new Vector3(Cell, .3f, len2); bc.center = new Vector3(0, -.15f, 0);
        var top = new GameObject("TopPatch"); top.transform.SetParent(go.transform, false); top.transform.localPosition = new Vector3(0, rise - .15f - (Mathf.Approximately(rise, UY) ? 0f : .3f), run - .1f);      // roof stairs: the patch sits a little lower so the last step up is small
        var bc2 = top.AddComponent<BoxCollider>(); bc2.size = new Vector3(Cell, .3f, 1.2f);
    }

    // Floor height under p for something walking: follows a staircase or ramp; otherwise the floor it is already standing on.
    public float GroundY(Vector3 p, float currentGround)
    {
        foreach (var rl in links)
        {
            Vector3 rel = p - rl.origin; rel.y = 0;
            float t = Vector3.Dot(rel, rl.dir), lat = Mathf.Abs(Vector3.Dot(rel, rl.right));
            if (lat < Cell / 2 - .3f && t > 0f && t < rl.run) return Mathf.Clamp(UY / rl.run * t + (rl.ramp ? 0f : .2f), 0f, UY);
        }
        return currentGround > UY * .5f ? UY : 0f;
    }

    // Where an enemy should head to reach a player on another floor: the foot of the nearest link, then its top (or the reverse).
    public Vector3 StairGoal(Vector3 from, Vector3 target)
    {
        bool up = target.y > from.y;
        RLink best = null; float bd = float.MaxValue;
        foreach (var rl in links)
        {
            Vector3 rel = from - rl.origin; rel.y = 0;
            float t = Vector3.Dot(rel, rl.dir), lat = Mathf.Abs(Vector3.Dot(rel, rl.right));
            if (lat < Cell / 2 && t > -1f && t < rl.run + 1f) { best = rl; break; }                   // already on one: keep using it
            Vector3 from0 = up ? rl.origin : rl.origin + rl.dir * rl.run;
            float d = (from0 - new Vector3(from.x, from0.y, from.z)).sqrMagnitude;
            if (d < bd) { bd = d; best = rl; }
        }
        if (best == null) return target;
        Vector3 bottom = best.origin - best.dir * (Cell * .5f), top = best.origin + best.dir * (best.run + Cell * .5f);
        Vector3 rel2 = from - best.origin; rel2.y = 0;
        bool onLink = Mathf.Abs(Vector3.Dot(rel2, best.right)) < Cell / 2 && Vector3.Dot(rel2, best.dir) > -1f && Vector3.Dot(rel2, best.dir) < best.run + 1f;
        if (up) return onLink || from.y > UY * .5f ? top : bottom;
        return onLink || from.y < UY * .5f ? bottom : top;
    }
    public bool StairsOn => stairsOn;

    // Test hooks: -stairbot walks up the link and back down logging the height; -stairview N parks the camera for a screenshot; -link N picks which one.
    void StairTestTick(PlayerState ps, ref float hx, ref float vz, ref bool fire, ref float mx, ref float my)
    {
        mx = 0; my = 0; ps.health = 100;
        var rl = links[Mathf.Clamp(testLink, 0, links.Count - 1)];
        float yawTo = Mathf.Atan2(rl.dir.x, rl.dir.z) * Mathf.Rad2Deg;
        Vector3 bottom = rl.origin - rl.dir * (Cell * .5f);
        if (sbState == 0) foreach (var e in enemies) e.gameObject.SetActive(false);
        if (stairView >= 0)
        {
            if (sbState == 0 && Time.time > 1.2f)
            {
                sbState = 1; hx = 0; vz = 0;
                if (stairView == 0) { Teleport(bottom + Vector3.up * 1.1f); yaw = yawTo; pitch = -4; }
                else if (stairView == 1) { Teleport(rl.origin + rl.dir * 3.6f + Vector3.up * 2.5f); yaw = yawTo; pitch = -10; }
                else { Teleport(rl.origin + rl.dir * (rl.run + Cell * .9f) + Vector3.up * (UY + 1.1f)); yaw = yawTo + 180f; pitch = 12; }
            }
            vz = 0; hx = 0; fire = false; return;
        }
        fire = false; hx = 0; vz = 1;
        if (Time.frameCount % 120 == 0) { string near = ""; foreach (var cl in Physics.OverlapSphere(ps.pos + rl.dir * .5f * (sbState == 2 ? -1 : 1), .75f, ~0, QueryTriggerInteraction.Ignore)) near += cl.name + "/" + (cl.transform.parent ? cl.transform.parent.name : "-") + ";"; string hit = "none"; if (Physics.SphereCast(ps.pos, .35f, rl.dir * (sbState == 2 ? -1 : 1), out var hh, 3f, ~0, QueryTriggerInteraction.Ignore)) hit = hh.collider.name + " d=" + hh.distance.ToString("0.00") + " n=" + hh.normal + " par=" + (hh.collider.transform.parent ? hh.collider.transform.parent.name : "-"); Debug.Log($"[Quaker] sb pos={ps.pos} st={sbState} hit={hit} ts={Time.timeScale} near={near} dt={Time.deltaTime:0.0000} fc={Time.frameCount} vz={vz} yaw={yaw} fwd={cc.transform.forward} grounded={cc.isGrounded} cce={cc.enabled}"); }
        if (sbState == 0) { Teleport(bottom + Vector3.up * 1.1f); yaw = yawTo; sbState = 1; sbStart = Time.time; Debug.Log("[Quaker] stairbot start ramp=" + rl.ramp); }
        else if (sbState == 1) { yaw = yawTo; if (ps.pos.y > UY + .8f) { Debug.Log($"[Quaker] LINK UP OK y={ps.pos.y:0.00}"); sbState = 2; } }
        else if (sbState == 2) { yaw = yawTo + 180f; if (ps.pos.y < 1.6f) { Debug.Log($"[Quaker] LINK DOWN OK y={ps.pos.y:0.00}"); Application.Quit(); } }
        if (Time.time - sbStart > 40f && sbState != 3) { sbState = 3; Debug.Log($"[Quaker] LINK FAIL y={ps.pos.y:0.00}"); Application.Quit(); }
    }
}
