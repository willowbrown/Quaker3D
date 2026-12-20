using System.Collections.Generic;
using UnityEngine;

// Player settings (saved between runs).
public static class QuakerSettings
{
    public static float master = .8f, effects = 1f, music = .4f, fov = 80f, sens = 2.2f, aim = .5f;
    public static bool fullscreen, vsync;
    public static int quality = -1, resW, resH;
    static List<Vector2Int> resList;

    public static List<Vector2Int> Resolutions()
    {
        if (resList != null) return resList;
        resList = new List<Vector2Int>();
        foreach (var r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (r.width >= 800 && r.height >= 600 && !resList.Contains(v)) resList.Add(v);
        }
        var cur = new Vector2Int(Screen.width, Screen.height);
        if (!resList.Contains(cur)) resList.Add(cur);
        resList.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return resList;
    }

    public static void Load()
    {
        master = PlayerPrefs.GetFloat("q_master", .8f); effects = PlayerPrefs.GetFloat("q_fx", 1f); music = PlayerPrefs.GetFloat("q_music", .4f); fov = PlayerPrefs.GetFloat("q_fov", 80f); sens = PlayerPrefs.GetFloat("q_sens3", 2.2f); aim = PlayerPrefs.GetFloat("q_aim", .5f);
        vsync = PlayerPrefs.GetInt("q_vsync", 0) == 1; fullscreen = Screen.fullScreen;
        quality = QualitySettings.GetQualityLevel();
        AudioListener.volume = master;
        if (PlayerPrefs.HasKey("q_w"))                       // only touch the video mode if the player ever chose one
        {
            resW = PlayerPrefs.GetInt("q_w"); resH = PlayerPrefs.GetInt("q_h"); fullscreen = PlayerPrefs.GetInt("q_full", 1) == 1;
            ApplyResolution();
        }
        if (PlayerPrefs.HasKey("q_quality")) { quality = Mathf.Clamp(PlayerPrefs.GetInt("q_quality"), 0, QualitySettings.names.Length - 1); QualitySettings.SetQualityLevel(quality, true); }
        if (PlayerPrefs.HasKey("q_vsync")) QualitySettings.vSyncCount = vsync ? 1 : 0;
    }

    public static void ApplyResolution()
    {
#if UNITY_ANDROID
        return;                                       // the tablet build picks its own render size at start
#endif
        if (resW <= 0) { resW = Screen.width; resH = Screen.height; }
        Screen.SetResolution(resW, resH, fullscreen ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed);
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("q_master", master); PlayerPrefs.SetFloat("q_fx", effects); PlayerPrefs.SetFloat("q_music", music); PlayerPrefs.SetFloat("q_fov", fov); PlayerPrefs.SetFloat("q_sens3", sens); PlayerPrefs.SetFloat("q_aim", aim);
        PlayerPrefs.SetInt("q_vsync", vsync ? 1 : 0); PlayerPrefs.SetInt("q_quality", quality);
        if (resW > 0) { PlayerPrefs.SetInt("q_w", resW); PlayerPrefs.SetInt("q_h", resH); PlayerPrefs.SetInt("q_full", fullscreen ? 1 : 0); }
        PlayerPrefs.Save();
    }
}

// Sound effects, synthesised in code (no audio files).
public static class Sfx
{
    public const int Shot0 = 0, Explosion = 6, Hurt = 7, Death = 8, Pickup = 9, Flame = 10, Chainsaw = 11, Minigun = 12, Zap = 13, Whisper = 14, Creak = 15, Chains = 16, Moan = 17, Scratch = 18, Thump = 19, Howl = 20, Heartbeat = 21, Count = 22;
    const int Rate = 22050;
    static AudioClip[] clips;

    static AudioClip Gen(string name, float dur, System.Func<float, float> f)
    {
        int n = (int)(dur * Rate); var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
        var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
    }

    // noise generator, optionally low-pass filtered (a small = muffled rumble, a = 1 = hiss)
    static System.Func<float> Noise(int seed, float a)
    {
        var r = new System.Random(seed); float y = 0;
        return () => { float x = (float)r.NextDouble() * 2f - 1f; y += a * (x - y); return y; };
    }
    static float Sin(float hz, float t) { return Mathf.Sin(2 * Mathf.PI * hz * t); }
    static float Saw(float hz, float t) { float p = hz * t; return 2f * (p - Mathf.Floor(p + .5f)); }

    static void Build()
    {
        clips = new AudioClip[Count];
        var n0 = Noise(1, 1f); clips[0] = Gen("pistol", .18f, t => n0() * Mathf.Exp(-t * 28) * .9f + Sin(140, t) * Mathf.Exp(-t * 30) * .8f);
        var n1 = Noise(2, .9f); clips[1] = Gen("shotgun", .4f, t => n1() * Mathf.Exp(-t * 9) + Sin(90, t) * Mathf.Exp(-t * 14) * .9f);
        var n2 = Noise(3, 1f); clips[2] = Gen("mg", .1f, t => n2() * Mathf.Exp(-t * 40) * .8f + Sin(180, t) * Mathf.Exp(-t * 50) * .5f);
        var n3 = Noise(4, .2f); clips[3] = Gen("rocket", .5f, t => n3() * 3f * Mathf.Min(t * 30, 1f) * Mathf.Exp(-t * 4) + Sin(60, t) * Mathf.Exp(-t * 6) * .6f);
        var n4 = Noise(5, 1f); float ph4 = 0; clips[4] = Gen("plasma", .22f, t => { ph4 += 2 * Mathf.PI * Mathf.Lerp(1400, 250, t / .22f) / Rate; return Mathf.Sin(ph4) * Mathf.Exp(-t * 10) * .7f + n4() * .15f * Mathf.Exp(-t * 20); });
        var n5 = Noise(6, 1f); float ph5 = 0; clips[5] = Gen("rail", .6f, t => { ph5 += 2 * Mathf.PI * (120 + 2000 * Mathf.Exp(-t * 7)) / Rate; return Mathf.Sin(ph5) * Mathf.Exp(-t * 5) * .7f + n5() * .6f * Mathf.Exp(-t * 30); });
        var n6 = Noise(7, .08f); clips[6] = Gen("explosion", 1f, t => n6() * 9f * Mathf.Exp(-t * 3.2f) + Sin(45, t) * Mathf.Exp(-t * 4) * .8f);
        var n7 = Noise(8, 1f); clips[7] = Gen("hurt", .28f, t => Saw(Mathf.Lerp(190, 90, t / .28f), t) * Mathf.Exp(-t * 9) * .6f + n7() * .15f * Mathf.Exp(-t * 20));
        var n8 = Noise(9, .2f); clips[8] = Gen("death", .55f, t => n8() * 4f * Mathf.Exp(-t * 5) + Saw(Mathf.Lerp(240, 60, t / .55f), t) * Mathf.Exp(-t * 6) * .5f);
        var n10 = Noise(11, .35f); clips[10] = Gen("flame", .25f, t => n10() * 3.2f * Mathf.Min(t * 40f, 1f) * Mathf.Exp(-t * 7f) + Sin(70, t) * Mathf.Exp(-t * 9f) * .4f);
        var n11 = Noise(12, .6f); clips[11] = Gen("saw", .14f, t => (Saw(88, t) * .55f + Saw(176, t) * .25f + n11() * .5f) * Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 6f));
        var n12 = Noise(13, .9f); clips[12] = Gen("minigun", .08f, t => n12() * Mathf.Exp(-t * 55) * .85f + Sin(95, t) * Mathf.Exp(-t * 45) * .7f);
        var n13 = Noise(14, 1f); clips[13] = Gen("zap", .2f, t => n13() * Mathf.Exp(-t * 22) * .8f + Saw(310 + 120 * Mathf.Sin(t * 90f), t) * Mathf.Exp(-t * 11) * .45f + Sin(55, t) * Mathf.Exp(-t * 8) * .4f);
        clips[9] = Gen("pickup", .22f, t => (t < .11f ? Sin(660, t) : Sin(990, t)) * Mathf.Exp(-(t % .11f) * 18) * .5f);
        QuakerEerie.Fill(clips);
    }

    public static void Play(int id, Vector3 pos, float vol = 1f)
    {
        if (clips == null) Build();
        if (id < 0 || id >= clips.Length) return;
        float v = Mathf.Clamp01(vol * QuakerSettings.effects);
        if (v <= 0.001f) return;
        AudioSource.PlayClipAtPoint(clips[id], pos, v);
    }
}
