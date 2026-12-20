using System;
using UnityEngine;

// Single-player atmosphere, synthesised in code like every other sound: a slow eerie music loop, random far-off scary sounds from around
// the player (whisper, creak, chains, moan, scratching, a heavy door, a howl) and a heartbeat when health is low.
public static class QuakerEerie
{
    const int Rate = 22050;
    static AudioSource src; static AudioClip loop;
    static float nextSound = -1f, nextBeat;
    static System.Threading.Tasks.Task building; static float[] pcm; static float t0;

    // called every frame: active = a single-player game is running; pos = where the player's ears are
    public static void Tick(bool active, int health, bool alive, Vector3 pos)
    {
        if (!active)
        {
            if (src != null && src.isPlaying) src.Stop();
            nextSound = -1f; return;
        }
        if (src == null)
        {
            var go = new GameObject("EerieMusic"); UnityEngine.Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>(); src.spatialBlend = 0f; src.loop = true; src.playOnAwake = false;
        }
        float vol = Mathf.Clamp01(QuakerSettings.music) * (alive ? 1f : .35f);
        if (vol > .003f && loop == null)
        {
            if (building == null) { t0 = Time.realtimeSinceStartup; building = System.Threading.Tasks.Task.Run(() => { pcm = BuildLoopData(); }); }      // built on a worker thread so the game does not stall
            else if (building.IsCompleted)
            {
                if (pcm == null) { building = null; return; }
                loop = AudioClip.Create("eerie_music", pcm.Length, 1, Rate, false); loop.SetData(pcm, 0); src.clip = loop; pcm = null;
                Debug.Log("Q3 audio: eerie loop built in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms, " + loop.length.ToString("0") + " s long");
            }
        }
        src.volume = vol;
        if (loop != null && vol > .003f && !src.isPlaying) src.Play();
        else if (vol <= .003f && src.isPlaying) src.Pause();

        if (!alive) { nextSound = Time.time + 6f; return; }
        if (health > 0 && health <= 30 && Time.time >= nextBeat)
        {
            float k = 1f - health / 30f; nextBeat = Time.time + Mathf.Lerp(1.05f, .6f, k);
            Sfx.Play(Sfx.Heartbeat, pos, .55f + .35f * k);
        }
        if (nextSound < 0f) nextSound = Time.time + 6f;
        if (Time.time >= nextSound)
        {
            nextSound = Time.time + UnityEngine.Random.Range(8f, 22f);
            float ang = UnityEngine.Random.Range(0f, 2f * Mathf.PI), d = UnityEngine.Random.Range(12f, 30f);
            int pick = Sfx.Whisper + UnityEngine.Random.Range(0, 7); Debug.Log("Q3 audio: eerie sound " + pick);
            Sfx.Play(pick, pos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * d, UnityEngine.Random.Range(.55f, 1f));
        }
    }

    // ------------------------------------------------------------------ the music loop (56 s)
    static float Sn(float hz, float t) { return Mathf.Sin(2f * Mathf.PI * hz * t); }
    static float Saw(float hz, float t) { float p = hz * t; return 2f * (p - Mathf.Floor(p + .5f)); }
    static float Ex(float t, float k) { return Mathf.Exp(-t * k); }
    static float Sweep(float f0, float f1, float t, float dur) { return Mathf.Lerp(f0, f1, t / dur); }

    static float[] BuildLoopData()
    {
        const float Dur = 56f; int n = (int)(Dur * Rate);
        var m = new float[n]; var rnd = new System.Random(909);
        float[][] ch = {
            new[] { 55f, 82.41f, 116.54f, 130.81f }, new[] { 43.65f, 87.31f, 138.59f, 146.83f },
            new[] { 36.71f, 73.42f, 110f, 116.54f }, new[] { 41.2f, 61.74f, 87.31f, 116.54f } };      // chords with a semitone clash in each
        float[] ws = { 4f, 22f, 40f }, wl = { 8f, 9f, 9f }, wa = { 233.08f, 277.18f, 207.65f }, wb = { 246.94f, 293.66f, 220f };      // ghost choirs, a semitone apart
        float[] mb = { 880f, 783.99f, 698.46f, 659.25f, 622.25f, 587.33f, 523.25f, 466.16f };                                         // music box: a falling line
        float chordLen = Dur / 4f, lpA = 0f, br = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, s = 0f;
            int ci = (int)(t / chordLen) % 4, cn = (ci + 1) % 4; float ct = t % chordLen;
            float x = Mathf.Clamp01((ct - (chordLen - 3f)) / 3f), xs = x * x * (3f - 2f * x);
            float cut = .012f + .01f * (1f + Sn(.045f, t)), pad = 0f;
            for (int k = 0; k < 4; k++) pad += (Saw(ch[ci][k] * 1.004f, t) + Saw(ch[ci][k] * .996f, t)) * (1f - xs) + (Saw(ch[cn][k] * 1.004f, t) + Saw(ch[cn][k] * .996f, t)) * xs;
            lpA += cut * (pad - lpA); s += lpA * .3f * (.75f + .25f * Sn(.2f, t));
            float root = ch[ci][0] * (1f - xs) + ch[cn][0] * xs; s += Sn(root, t) * (.2f + .08f * Sn(.07f, t));
            float sh = Mathf.Pow(.5f + .5f * Sn(.05f, t + 3f), 3f); s += (Sn(2093f, t) + Sn(2217f + 3f * Sn(.2f, t), t)) * sh * .018f;      // two glassy tones beating
            br += .004f * ((float)rnd.NextDouble() * 2f - 1f - br); s += br * 40f * (.5f + .5f * Sn(.16f, t)) * .05f;                  // breathing
            float rp = (t + 6f) % 14f;
            if (rp > 10f) { float u = (rp - 10f) / 4f; s += ((float)rnd.NextDouble() * 2f - 1f) * u * u * u * .1f; }                         // reversed swell ...
            else if (rp < 1.6f) s += Sn(Sweep(58f, 28f, rp, .6f), rp) * Ex(rp, 3.2f) * .5f;                                                // ... into a thud
            for (int w = 0; w < 3; w++) if (t >= ws[w] && t < ws[w] + wl[w])
            {
                float u = (t - ws[w]) / wl[w], e = Mathf.Sin(Mathf.PI * u), vb = 1f + .006f * Sn(5.2f, t);
                for (int v = 0; v < 2; v++)
                {
                    float f0 = (v == 1 ? wb[w] : wa[w]) * vb, vv = 0f;
                    for (int k = 1; k <= 8; k++) { float fk = f0 * k; vv += Sn(fk, t) * (Mathf.Exp(-Sq((fk - 800f) / 260f)) + .5f * Mathf.Exp(-Sq((fk - 1250f) / 300f))) / k; }
                    s += vv * e * e * .14f;
                }
            }
            if ((t >= 10f && t < 24f) || (t >= 34f && t < 50f))
            {
                int ni = (int)(t / 1.6f); float nt = t % 1.6f; var nr = new System.Random(ni * 7 + 3);
                if (nr.NextDouble() < .75)
                {
                    float f = mb[nr.Next(0, 8)] * (1f + .012f * Sn(.35f, t)) * (nr.NextDouble() < .2 ? 1.0595f : 1f);       // detuned, with a wrong note now and then
                    s += (Sn(f, t) + .35f * Sn(f * 2.76f, t) * Ex(nt, 8f) + .2f * Sn(f * 5.4f, t) * Ex(nt, 12f)) * Ex(nt, 2.4f) * Mathf.Min(1f, nt * 200f) * .09f;
                }
            }
            m[i] = s;
        }
        var e2 = (float[])m.Clone(); int d1 = (int)(.61f * Rate), d2 = (int)(1.13f * Rate), d3 = (int)(2.1f * Rate);
        for (int i = 0; i < n; i++) { if (i >= d1) e2[i] += m[i - d1] * .34f; if (i >= d2) e2[i] += m[i - d2] * .22f; if (i >= d3) e2[i] += m[i - d3] * .12f; }
        float pk = .001f; for (int i = 0; i < n; i++) pk = Mathf.Max(pk, Mathf.Abs(e2[i]));
        for (int i = 0; i < n; i++) e2[i] = e2[i] / pk * .85f;
        int fade = Rate / 2; for (int i = 0; i < fade; i++) { float g = i / (float)fade; e2[i] *= g; e2[n - 1 - i] *= g; }     // quiet at the seam so the loop is silent there
        return e2;
    }
    static float Sq(float x) { return x * x; }

    // ------------------------------------------------------------------ sound effects, added to the Sfx table
    static float[] Gen(float dur, Func<float, float> f, float room = 0f, float tail = 0f)
    {
        int n0 = (int)(dur * Rate), n = n0 + (int)(tail * Rate); var d = new float[n];
        for (int i = 0; i < n0; i++) d[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
        if (room > 0f)                                                // a small hall: three echoes with the tail fading out
        {
            var w = (float[])d.Clone(); int[] dl = { (int)(.09f * Rate), (int)(.19f * Rate), (int)(.33f * Rate) }; float[] g = { .5f, .33f, .2f };
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) if (i >= dl[k]) w[i] += d[i - dl[k]] * g[k] * room;
            for (int i = 0; i < n; i++) { float fa = i < n0 ? 1f : Mathf.Max(0f, 1f - (float)(i - n0) / Mathf.Max(1, n - n0)); d[i] = Mathf.Clamp(w[i] * fa, -1f, 1f); }
        }
        return d;
    }
    static System.Func<float> Noise(int seed, float a)
    {
        var r = new System.Random(seed); float y = 0;
        return () => { float x = (float)r.NextDouble() * 2f - 1f; y += a * (x - y); return y; };
    }
    static AudioClip Mk(string name, float[] d) { var c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }

    public static void Fill(AudioClip[] clips)
    {
        var nw = Noise(41, .4f); var mw = Noise(42, .06f);
        clips[Sfx.Whisper] = Mk("whisper", Gen(1.7f, t =>
        {
            Func<float, float, float> bump = (c, w) => Mathf.Exp(-Sq((t - c) / w));
            float env = bump(.22f, .12f) * .9f + bump(.67f, .1f) * .7f + bump(1.12f, .14f);
            return (nw() * 1.6f + mw() * 1.2f * (.5f + .5f * Sn(7f, t))) * env * .5f;
        }, .6f, 1.2f));
        var nc = Noise(43, .2f);
        clips[Sfx.Creak] = Mk("creak", Gen(1.5f, t =>
        {
            float slip = Mathf.Max(0f, Sn(9f + 5f * Sn(1.1f, t), t)), f = 260f + 140f * Sn(.9f, t) + 180f * nc(), env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 1.5f));
            return (Saw(f, t) * .4f + Saw(f * 1.505f, t) * .25f + nc() * .2f) * slip * env * .35f;
        }, .5f, 1f));
        var nh = Noise(44, .9f); var rr = new System.Random(45); var tm = new float[9]; float at = .05f; for (int k = 0; k < 9; k++) { tm[k] = at; at += .06f + (float)rr.NextDouble() * .16f; }
        clips[Sfx.Chains] = Mk("chains", Gen(1.9f, t =>
        {
            float s = 0f;
            for (int k = 0; k < 9; k++)
            {
                float u = t - tm[k]; if (u < 0f || u > .5f) continue; float pf = 1f + (k % 3) * .17f;
                s += (Sn(2100f * pf, t) + .7f * Sn(3330f * pf, t) + .5f * Sn(4870f * pf, t) + .3f * Sn(6210f * pf, t)) * Ex(u, 22f + k * 2f) * .18f + nh() * Ex(u, 120f) * .2f;
            }
            return s;
        }, .55f, .9f));
        var nm = Noise(46, .08f);
        clips[Sfx.Moan] = Mk("moan", Gen(3.2f, t =>
        {
            float e = Mathf.Sin(Mathf.PI * t / 3.2f), f0 = 88f - 18f * t / 3.2f + 4f * Sn(5f, t), v = 0f;
            for (int k = 1; k <= 14; k++) { float fk = f0 * k; v += Sn(fk, t) * (Mathf.Exp(-Sq((fk - 650f) / 220f)) + .6f * Mathf.Exp(-Sq((fk - 1050f) / 280f))) / Mathf.Sqrt(k); }
            return (v * .5f + nm() * 2f * Sn(.6f, t)) * e * e * .22f;
        }, .6f, 1.6f));
        var ns = Noise(47, .85f);
        clips[Sfx.Scratch] = Mk("scratch", Gen(1.3f, t =>
        {
            float env = 0f; for (int k = 0; k < 4; k++) { float c = .1f + k * .27f, w = .09f + .02f * k, x = (t - c) / w; env += Mathf.Exp(-x * x); }
            float gate = .5f + .5f * Sn(37f, t) * Sn(53f, t);
            return ns() * env * (.4f + .6f * gate) * .5f;
        }, .3f, .5f));
        var nt = Noise(48, .05f);
        clips[Sfx.Thump] = Mk("thump", Gen(1.1f, t =>
        {
            float a = Sn(Sweep(75f, 32f, t, .35f), t) * Ex(t, 6f), u = t - .33f, b = u > 0f ? Sn(Sweep(60f, 30f, u, .3f), t) * Ex(u, 8f) * .6f : 0f;
            return (a + b) * .9f + nt() * 7f * Ex(t, 9f) * .3f;
        }, .8f, 1.5f));
        var nb = Noise(49, .06f);
        clips[Sfx.Heartbeat] = Mk("heartbeat", Gen(.8f, t =>
        {
            float u = t - .3f;
            return Sn(Sweep(70f, 38f, t, .12f), t) * Ex(t, 14f) * .9f + (u > 0f ? Sn(Sweep(60f, 34f, u, .1f), t) * Ex(u, 16f) * .6f : 0f) + nb() * 4f * Ex(t, 30f) * .2f;
        }));
        var nl = Noise(50, .1f);
        clips[Sfx.Howl] = Mk("howl", Gen(3.6f, t =>
        {
            float k = t / 3.6f, f = 330f + 230f * Sn(.28f, t) * Mathf.Sin(Mathf.PI * k) + 110f * k, env = Mathf.Sin(Mathf.PI * k), vib = 1f + .012f * Sn(5.5f, t), v = 0f;
            for (int h = 1; h <= 6; h++) v += Sn(f * vib * h, t) / (h * h * .6f + 1f);
            return (v * .5f + nl() * .6f) * env * env * .25f;
        }, .8f, 2f));
    }
}
