using UnityEngine;

// Weapon handling: selection, firing rules (host-authoritative), pickups and effects.
public partial class QuakerGame
{
    int cur;                       // weapon in hand (local only)
    ushort lastOwned = 1;
    GunView gun;

    void ResetLoadout(PlayerState p)
    {
        p.owned = 1;
        for (int i = 0; i < Weapons.Count; i++) p.ammos[i] = 0;
        p.ammos[0] = 200;
    }

    void WeaponInput(PlayerState ps)
    {
        for (int k = 0; k < Weapons.Count; k++)
            if (Input.GetKeyDown(k < 9 ? KeyCode.Alpha1 + k : KeyCode.Alpha0) && ((ps.owned >> k) & 1) != 0) SelectWeapon(k);
        float sc = Input.mouseScrollDelta.y;
        if (QuakerPad.Down(PadAct.NextGun)) sc = 1f; else if (QuakerPad.Down(PadAct.PrevGun)) sc = -1f;
        if (sc != 0)
        {
            int dir = sc > 0 ? 1 : -1;
            for (int i = 1; i < Weapons.Count; i++)
            {
                int k = ((cur + dir * i) % Weapons.Count + Weapons.Count) % Weapons.Count;
                if (((ps.owned >> k) & 1) != 0) { SelectWeapon(k); break; }
            }
        }
        if (ps.owned != lastOwned)
        {
            int gained = ps.owned & ~lastOwned;
            for (int k = Weapons.Count - 1; k >= 0; k--) if (((gained >> k) & 1) != 0) { if (k > cur) SelectWeapon(k); break; }
            lastOwned = ps.owned;
        }
        if (((ps.owned >> cur) & 1) == 0) SelectWeapon(0);
    }

    void SelectWeapon(int k) { cur = k; if (gun) gun.Show(k); }

    // ---------------------------------------------------------------- host: firing
    static Vector3 Spread(Vector3 dir, float deg)
    {
        if (deg <= 0) return dir;
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(deg * Mathf.Deg2Rad);
        return (Quaternion.LookRotation(dir) * new Vector3(r.x, r.y, 1)).normalized;
    }

    void HostFire(int id, Vector3 dir, int w)
    {
        if (!players.TryGetValue(id, out var p) || w < 0 || w >= Weapons.Count) return;
        var def = Weapons.All[w];
        if (!p.alive || p.cloak || phase != Phase.Playing || ((p.owned >> w) & 1) == 0 || (p.ammos[w] <= 0 && def.kind != 4)) return;
        if (Time.time - p.lastFire < def.rate * 0.85f || dir.sqrMagnitude < 0.5f) return;
        p.stealth = false; dir.Normalize(); p.lastFire = Time.time; if (def.kind != 4) p.ammos[w]--;

        Physics.SyncTransforms();
        Vector3 from = p.pos + Vector3.up * EyeY[Mathf.Clamp(p.stance, 0, 2)];      // shots leave from the eye: low when sitting or prone
        if (def.kind == 3 || def.kind == 4) { ConeBlast(p, from, dir, def, w); return; }
        if (def.kind == 5) { Lightning(p, from, dir, def, w); return; }
        for (int i = 0; i < def.pellets; i++) FireRay(p, from, Spread(dir, def.spread), def, w);
    }

    void FireRay(PlayerState p, Vector3 from, Vector3 dir, WeaponDef def, int w)
    {
        Vector3 to = from + dir * 120f; bool hit = false;
        var hits = Physics.RaycastAll(from, dir, 120f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            int dmg = Random.Range(def.dmgMin, def.dmgMax + 1);
            var av = h.collider.GetComponentInParent<PlayerAvatar>();
            if (av != null)
            {
                if (!CanHurt(p, av.id)) continue;
                hit = true; to = h.point; ApplyDamage(av.id, Scale(p, dmg), p.id);
                if (def.kind == 2) continue;          // the railgun pierces
                break;
            }
            var e = h.collider.GetComponentInParent<Enemy>();
            if (e != null)
            {
                hit = true; to = h.point; e.Damage(dmg, p.id);
                if (def.kind == 2) continue;
                break;
            }
            to = h.point; break;                      // a wall
        }
        if (def.kind == 1) Explode(to, p.id, def);
        BroadcastShot(p.id, from, to, hit, w);
    }

    // Lightning: hits the first thing in line, then arcs on to the nearest enemies around it (each arc a little weaker).
    void Lightning(PlayerState p, Vector3 from, Vector3 dir, WeaponDef def, int w)
    {
        Vector3 to = from + dir * 40f; bool hit = false; Enemy firstE = null; int firstP = -1;
        var hits = Physics.RaycastAll(from, dir, 40f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            var av = h.collider.GetComponentInParent<PlayerAvatar>();
            if (av != null) { if (!CanHurt(p, av.id)) continue; hit = true; to = h.point; firstP = av.id; break; }
            var e = h.collider.GetComponentInParent<Enemy>();
            if (e != null) { if (e.dead) continue; hit = true; to = h.point; firstE = e; break; }
            to = h.point; break;
        }
        int dmg = Random.Range(def.dmgMin, def.dmgMax + 1);
        if (firstE != null) firstE.Damage(dmg, p.id); else if (firstP >= 0) ApplyDamage(firstP, dmg, p.id);
        BroadcastShot(p.id, from, to, hit, w);
        if (!hit) return;
        var used = new System.Collections.Generic.HashSet<Enemy>(); if (firstE != null) used.Add(firstE);
        Vector3 cur = to;
        for (int arc = 0; arc < 3; arc++)
        {
            Enemy best = null; float bd = def.splashRadius;
            foreach (var e in enemies.ToArray())
            {
                if (e.dead || used.Contains(e)) continue;
                Vector3 c = e.transform.position + Vector3.up * 1f; float d = Vector3.Distance(cur, c);
                if (d >= bd) continue;
                if (!Physics.Linecast(cur, c, out var lh, ~0, QueryTriggerInteraction.Ignore) || lh.collider.GetComponentInParent<Enemy>() == e) { best = e; bd = d; }
            }
            if (best == null) break;
            used.Add(best); Vector3 tp = best.transform.position + Vector3.up * 1f;
            best.Damage(Mathf.Max(1, Mathf.RoundToInt(dmg * .6f)), p.id);
            BroadcastShot(-1, cur, tp, true, w);
            cur = tp;
        }
    }

    // The flamethrower: everything inside a narrow cone in front of you, with a clear line of sight, takes a tick of fire damage.
    void ConeBlast(PlayerState p, Vector3 from, Vector3 dir, WeaponDef def, int w)
    {
        float range = def.splashRadius; bool any = false;
        if (Physics.Raycast(from, dir, out var wall, range, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<Enemy>() == null && wall.collider.GetComponentInParent<PlayerAvatar>() == null) range = wall.distance;
        bool Reaches(Vector3 target, out float dist)
        {
            Vector3 v = target - from; dist = Vector3.Dot(v, dir);
            if (dist < 0f || dist > range + 1f) return false;
            float side = (v - dir * dist).magnitude;
            return side < (def.kind == 4 ? .75f : .9f + dist * .2f);
        }
        bool Clear(Vector3 target)
        {
            return !Physics.Linecast(from, target, out var h, ~0, QueryTriggerInteraction.Ignore) || h.collider.GetComponentInParent<Enemy>() != null || h.collider.GetComponentInParent<PlayerAvatar>() != null;
        }
        foreach (var e in enemies.ToArray())
        {
            if (e.dead || !Reaches(e.transform.position, out _) || !Clear(e.transform.position)) continue;
            e.Damage(Random.Range(def.dmgMin, def.dmgMax + 1), p.id); any = true;
        }
        if (mode != GameMode.Coop)
            foreach (var q in new System.Collections.Generic.List<PlayerState>(players.Values))
            {
                if (!CanHurt(p, q.id) || !q.alive || !Reaches(q.pos, out _) || !Clear(q.pos)) continue;
                ApplyDamage(q.id, Random.Range(def.dmgMin, def.dmgMax + 1), p.id); any = true;
            }
        BroadcastShot(p.id, from, from + dir * range, any, w);
    }

    const float KillRadius = 2.5f;      // about 8 feet: anyone this close to a rocket blast, in any direction, dies
    void Explode(Vector3 pt, int shooter, WeaponDef def)
    {
        foreach (var e in enemies.ToArray())
        {
            if (e.dead) continue;
            float d = Vector3.Distance(e.transform.position, pt);
            if (d < def.splashRadius) e.Damage(!e.boss && d < KillRadius ? 99999 : Mathf.Max(1, Mathf.RoundToInt(def.splashDmg * (1f - d / def.splashRadius))), shooter);      // a rocket landing right next to you kills (bosses just take the blast)
        }
        if (mode != GameMode.Coop && players.TryGetValue(shooter, out var sh))
        {
            bool bomber = mode == GameMode.Team && sh.cls == 3;                  // the Bomber's rockets have a bigger, stronger blast
            float rad = def.splashRadius * (bomber ? 1.5f : 1f), sd = def.splashDmg * (bomber ? 1.25f : 1f);
            foreach (var q in new System.Collections.Generic.List<PlayerState>(players.Values))
            {
                if (!CanHurt(sh, q.id) || !q.alive) continue;
                float d = Vector3.Distance(q.Body, pt);
                if (d < rad) ApplyDamage(q.id, d < KillRadius * (rad / def.splashRadius) ? 99999 : Mathf.Max(1, Mathf.RoundToInt(sd * (1f - d / rad))), shooter);      // close to the blast: dead
            }
        }
    }

    // ---------------------------------------------------------------- pickups
    void GiveWeapon(PlayerState p, int w)
    {
        p.owned |= (ushort)(1 << w);
        p.ammos[w] = Mathf.Min(Weapons.All[w].maxAmmo, p.ammos[w] + Mathf.Max(Weapons.All[w].pickupAmmo, Weapons.All[w].kind == 4 ? 1 : 10));
    }

    void GiveAmmoBox(PlayerState p)
    {
        for (int w = 0; w < Weapons.Count; w++)
            if (((p.owned >> w) & 1) != 0) p.ammos[w] = Mathf.Min(Weapons.All[w].maxAmmo, p.ammos[w] + Weapons.All[w].boxAmmo);
    }

    // A better armor replaces the one you wear; the same or a worse one only tops it up.
    bool GiveArmor(PlayerState p, int tier)
    {
        var def = Armors.All[tier];
        if (tier > p.armorTier) { p.armorTier = tier; p.armor = Mathf.Max(p.armor, def.points); return true; }
        int cap = Armors.All[p.armorTier].points;
        if (p.armor >= cap) return false;
        p.armor = Mathf.Min(cap, p.armor + def.points / 2);
        return true;
    }

    void SpawnArmorPickup(Vector3 pos, int tier)
    {
        var g = new GameObject("Pickup " + Armors.All[tier].name);
        g.transform.SetParent(levelRoot.transform);
        g.transform.position = pos + Vector3.up * 1.1f;
        var model = ArmorModels.Build(this, tier, g.transform);
        model.localScale = Vector3.one * 1.5f;
        var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(halo.GetComponent<Collider>());
        halo.transform.SetParent(g.transform, false); halo.transform.localScale = Vector3.one * .22f;
        halo.transform.localPosition = new Vector3(0, -.6f, 0);
        halo.GetComponent<Renderer>().sharedMaterial = Glow(Armors.All[tier].color);
        var pk = g.AddComponent<Pickup>(); pk.armorTier = tier;
        pickups.Add(pk);
    }

    void SpawnWeaponPickup(Vector3 pos, int w)
    {
        var col = Weapons.All[w].color;
        var g = new GameObject("Pickup " + Weapons.All[w].name);
        g.transform.SetParent(levelRoot.transform);
        g.transform.position = pos + Vector3.up * 1.05f;
        var model = WeaponModels.Build(this, w, g.transform);
        float[] cz = { .16f, .36f, .4f, .3f, .25f, .4f, .4f, .3f, .45f, .4f };
        model.localScale = Vector3.one * 1.9f; model.localPosition = new Vector3(0, 0, -cz[w] * 1.9f);
        // glowing ring on the floor and a coloured light so the gun stands out in the dark
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.SetParent(levelRoot.transform); ring.transform.position = new Vector3(pos.x, pos.y + .025f, pos.z); ring.transform.localScale = new Vector3(1.2f, .012f, 1.2f);
        ring.GetComponent<Renderer>().sharedMaterial = Glow(col * .8f);
        var lg = new GameObject("PickupLight"); lg.transform.SetParent(g.transform, false); lg.transform.localPosition = new Vector3(0, .25f, 0);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 6; l.intensity = 1.4f; l.color = Color.Lerp(col, Color.white, .3f);
        var pk = g.AddComponent<Pickup>(); pk.weapon = w; pk.ring = ring;
        pickups.Add(pk);
    }

    // ---------------------------------------------------------------- effects
    float lastZapSfx; Material[] zapMats;
    void SpawnBolt(Vector3 from, Vector3 to, bool hit, int shooter, int w)
    {
        if (zapMats == null) zapMats = new[] { Glow(new Color(.35f, .55f, 1f)), Glow(new Color(.9f, .95f, 1f)) };
        Vector3 start = from;
        if (shooter >= 0)
        {
            start = from + (to - from).normalized * .6f + Vector3.down * .25f;
            if (shooter == localId && gun != null) start = gun.Muzzle(w);
            else if (players.TryGetValue(shooter, out var sp) && sp.avatar != null && sp.avatar.rig != null && sp.avatar.rig.armR != null) { sp.avatar.rig.lastShot = Time.time; start = sp.avatar.rig.muzzle != null ? sp.avatar.rig.muzzle.position : sp.avatar.rig.armR.TransformPoint(new Vector3(0, -1.22f, 0)); }
            if (Time.time - lastZapSfx > .12f) { lastZapSfx = Time.time; Sfx.Play(Sfx.Zap, from); }
        }
        Vector3 d = to - start; float len = d.magnitude; if (len < .05f) return; Vector3 dir = d / len;
        int n = Mathf.Clamp(Mathf.RoundToInt(len / 1.1f), 3, 40);
        Vector3 prev = start;
        for (int i = 1; i <= n; i++)
        {
            Vector3 pt = start + dir * (len * i / n);
            if (i < n) pt += Vector3.Cross(dir, Random.onUnitSphere).normalized * Random.Range(.05f, .3f);
            Vector3 seg = pt - prev; float sl = seg.magnitude; if (sl > .001f)
                for (int layer = 0; layer < 2; layer++)
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cube); DestroyImmediate(c.GetComponent<Collider>());
                    c.transform.position = (prev + pt) / 2; c.transform.rotation = Quaternion.LookRotation(seg);
                    float th = layer == 0 ? .075f : .025f; c.transform.localScale = new Vector3(th, th, sl);
                    c.GetComponent<Renderer>().sharedMaterial = zapMats[layer]; c.AddComponent<FxFade>().life = .07f;
                }
            prev = pt;
        }
        var l = new GameObject("ZapLight").AddComponent<Light>(); l.transform.position = to; l.color = new Color(.5f, .7f, 1f); l.range = 8; l.intensity = 2.5f; Destroy(l.gameObject, .06f);
        if (hit) BloodBurst(to, dir, 10, 4f);
    }
    float lastSawSfx;
    void SpawnSawFx(Vector3 from, Vector3 to, bool hit, int shooter)
    {
        if (Time.time - lastSawSfx > .09f) { lastSawSfx = Time.time; Sfx.Play(Sfx.Chainsaw, from, hit ? 1f : .6f); }
        Vector3 d = to - from; if (d.sqrMagnitude < .01f) return; d.Normalize();
        if (hit) BloodBurst(to, -d, 34, 6f);
        else { EnsureFlameJet(); for (int i = 0; i < 3; i++) { var ep = new ParticleSystem.EmitParams(); ep.position = to; ep.velocity = (-d + Random.insideUnitSphere * .8f) * Random.Range(2f, 5f); ep.startLifetime = Random.Range(.2f, .45f); ep.startSize = .04f; ep.startColor = new Color(1f, .85f, .4f, 1f); flameJet.Emit(ep, 1); } }
    }
    Material[] flameMats;
    void SpawnFlames(Vector3 from, Vector3 to, int shooter, int w)
    {
        if (flameMats == null) flameMats = new[] { Glow(new Color(1f, .7f, .25f)), Glow(new Color(.95f, .45f, .08f)), Glow(new Color(.7f, .16f, .03f)), Solid(new Color(.1f, .08f, .08f)) };
        Vector3 d = to - from; float len = d.magnitude; if (len < .1f) return; Vector3 dir = d / len;
        if (Time.time - lastFlameSfx > .18f) { lastFlameSfx = Time.time; Sfx.Play(Sfx.Flame, from, .7f); }
        Vector3 start = from + dir * .6f + Vector3.down * .25f;
        if (shooter == localId && gun != null) start = gun.Muzzle(w);
        else if (players.TryGetValue(shooter, out var sp) && sp.avatar != null && sp.avatar.rig != null && sp.avatar.rig.armR != null) { sp.avatar.rig.lastShot = Time.time; start = sp.avatar.rig.muzzle != null ? sp.avatar.rig.muzzle.position : sp.avatar.rig.armR.TransformPoint(new Vector3(0, -1.22f, 0)); }
        EnsureFlameJet();
        for (int i = 0; i < 6; i++)
        {
            float speed = Random.Range(12f, 18f);
            var ep = new ParticleSystem.EmitParams();
            ep.position = start + Random.insideUnitSphere * .05f;
            ep.velocity = (dir + Random.insideUnitSphere * .1f).normalized * speed;
            ep.startLifetime = Mathf.Clamp(len / speed * 1.05f, .3f, .9f);
            ep.startSize = Random.Range(.45f, .8f); ep.rotation = Random.Range(0f, 360f);
            flameJet.Emit(ep, 1);
        }
        if (Random.value < .5f)
        {
            var ep = new ParticleSystem.EmitParams(); ep.position = start; ep.velocity = (dir + Random.insideUnitSphere * .3f).normalized * Random.Range(6f, 14f);
            ep.startLifetime = Random.Range(.6f, 1.1f); ep.startSize = Random.Range(.03f, .06f); ep.startColor = new Color(1f, .7f, .2f, 1f);
            flameJet.Emit(ep, 1);
        }        if (Time.time - lastFlameLight > .05f)
        {
            lastFlameLight = Time.time;
            var l = new GameObject("FlameLight").AddComponent<Light>(); l.transform.position = start + dir * Mathf.Min(len, 4f); l.color = new Color(1f, .55f, .2f); l.range = 10; l.intensity = 2.2f; Destroy(l.gameObject, .08f);
        }
    }
    float lastFlameSfx, lastFlameLight; ParticleSystem flameJet;
    // one world-space particle system that every flamethrower shot emits into: soft additive puffs that swell and cool as they fly
    void EnsureFlameJet()
    {
        if (flameJet != null) return;
        if (fireMat == null) { fireMat = ParticleMat(true); smokeMat = ParticleMat(false); }
        var ps = NewPS(null, "FlameJet", fireMat); flameJet = ps; flameJet.transform.SetParent(null);
        var m = ps.main; m.loop = false; m.playOnAwake = false; m.maxParticles = 600; m.startColor = Color.white; m.gravityModifier = -.12f; m.startSpeed = 0f;
        var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, .95f, .7f), 0f), new GradientColorKey(new Color(1f, .62f, .15f), .25f), new GradientColorKey(new Color(.9f, .22f, .04f), .6f), new GradientColorKey(new Color(.3f, .05f, .02f), 1f) },
                  new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.5f, 1.2f), new Keyframe(1, 1.9f)));
        var nz = ps.noise; nz.enabled = true; nz.strength = 1.2f; nz.frequency = .8f; nz.scrollSpeed = 1.5f;
        var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = .08f; lim.limit = 3f;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        ps.Play();
    }

    public void SpawnShotFx(Vector3 from, Vector3 to, bool hit, int w, int shooter)
    {
        if (w == GrenadeW) { SpawnGrenadeFx(from, to, shooter); return; }
        var def = Weapons.All[Mathf.Clamp(w, 0, Weapons.Count - 1)];
        Vector3 d = to - from; float len = d.magnitude; if (len < 0.01f) return;
        if (def.kind == 3) { SpawnFlames(from, to, shooter, w); return; }
        if (def.kind == 4) { SpawnSawFx(from, to, hit, shooter); return; }
        if (def.kind == 5) { SpawnBolt(from, to, hit, shooter, w); return; }
        if (shooter == -1 && w == 3) ShakeCam(to, len < .1f ? .45f : .08f);      // the boss stomping or hurling fire
        Sfx.Play(w == 8 ? Sfx.Minigun : Sfx.Shot0 + Mathf.Clamp(w, 0, Weapons.Count - 1), from);
        if (def.kind == 1) { Sfx.Play(Sfx.Explosion, to); BlastPush(to, shooter, def); }
        // shots leave the end of the barrel: your own gun model, or the rifle of the soldier who fired
        Vector3 start = from + d / len * 0.6f + Vector3.down * 0.25f;
        if (shooter == localId && gun != null) start = gun.Muzzle(w);
        else if (players.TryGetValue(shooter, out var sp) && sp.avatar != null && sp.avatar.rig != null && sp.avatar.rig.armR != null)
            { sp.avatar.rig.lastShot = Time.time; start = sp.avatar.rig.muzzle != null ? sp.avatar.rig.muzzle.position : sp.avatar.rig.armR.TransformPoint(new Vector3(0, -1.22f, 0)); }
        Vector3 dd = to - start;
        var flare = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(flare.GetComponent<Collider>());
        flare.transform.position = start; flare.transform.localScale = Vector3.one * (def.kind == 1 ? .35f : w == 1 ? .28f : .16f);
        flare.GetComponent<Renderer>().sharedMaterial = Glow(def.color);
        var ff = flare.AddComponent<FxFade>(); ff.life = .06f; ff.explode = true;
        float thick = w == 5 ? .09f : w == 4 ? .07f : w == 3 ? .06f : w == 1 ? .015f : .03f;
        float life = w == 5 ? .45f : w == 4 ? .1f : w == 3 ? .25f : .07f;
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(t.GetComponent<Collider>());
        t.transform.position = (start + to) / 2; t.transform.rotation = Quaternion.LookRotation(dd);
        t.transform.localScale = new Vector3(thick, thick, dd.magnitude);
        t.GetComponent<Renderer>().sharedMaterial = (w == 4 || w == 5) ? Glow(def.color) : Solid(def.color);
        t.AddComponent<FxFade>().life = life;

        if (def.kind == 1)    // explosion
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(s.GetComponent<Collider>());
                    float bs = mode == GameMode.Team && players.TryGetValue(shooter, out var bp) && bp.cls == 3 ? 1.5f : 1f;      // the Bomber's blast is bigger
            s.transform.position = to; s.transform.localScale = Vector3.one * def.splashRadius * 1.2f * bs;
            s.GetComponent<Renderer>().sharedMaterial = Glow(new Color(1f, .55f, .15f));
            var fx = s.AddComponent<FxFade>(); fx.life = .35f; fx.explode = true;
            // the real blast zones: a red ball where it kills outright, and a flat orange shockwave out to where it still hurts
            var kz = GameObject.CreatePrimitive(PrimitiveType.Sphere); DestroyImmediate(kz.GetComponent<Collider>());
            kz.transform.position = to; kz.transform.localScale = Vector3.one * KillRadius * 2f * bs;
            kz.GetComponent<Renderer>().sharedMaterial = Glow(new Color(1f, .15f, .05f));
            var kf = kz.AddComponent<FxFade>(); kf.life = .3f; kf.explode = true;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.position = to; ring.transform.localScale = new Vector3(def.splashRadius * 2f * bs, .04f, def.splashRadius * 2f * bs);
            ring.GetComponent<Renderer>().sharedMaterial = Glow(new Color(1f, .6f, .2f));
            var rf = ring.AddComponent<FxFade>(); rf.life = .45f; rf.explode = true;
            var l = new GameObject("Boom").AddComponent<Light>(); l.transform.position = to; l.color = new Color(1f, .6f, .2f); l.range = 14; l.intensity = 4;
            Destroy(l.gameObject, .2f);
        }
        else
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(s.GetComponent<Collider>());
            s.transform.position = to; s.transform.localScale = Vector3.one * (hit ? .3f : .14f);
            s.GetComponent<Renderer>().sharedMaterial = hit ? Solid(new Color(.9f, .1f, .05f)) : (w >= 4 ? Glow(def.color) : Solid(new Color(.6f, .6f, .6f)));
            Destroy(s, hit ? .18f : (w >= 4 ? .25f : 1.5f));
        }
        if (hit) BloodBurst(to, d / len, w == 1 ? 5 : w == 5 ? 30 : w == 3 ? 24 : 16, w == 5 ? 7f : 5f);
    }
}
