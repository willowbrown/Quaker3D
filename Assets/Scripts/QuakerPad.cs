using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

public enum PadAct { Fire, Zoom, Jump, Sprint, Sit, Prone, NextGun, PrevGun, ClassMenu, Scoreboard, Map, Pause, Click, Count }

// Game controller support on the old Input Manager: ten raw axes (PadAxis1..10, added to the project by QuakerBuild) and
// the joystick buttons, with every action rebindable on the Options > Controller page.
public static class QuakerPad
{
    public static readonly string[] ActNames =
        { "Fire", "Zoom / cloak", "Jump", "Sprint", "Sit", "Lie prone", "Next weapon", "Previous weapon", "Class menu", "Scoreboard (hold)", "Map", "Pause / back", "Menu click" };
    static readonly string[] StickNames = { "Move stick, left-right", "Move stick, up-down", "Look stick, left-right", "Look stick, up-down" };
    const int N = (int)PadAct.Count;

    // a binding is nothing (0), a button (1, idx = button number) or an axis pushed one way (2, idx = axis number 1..10, sign +1/-1)
    public static int[] kind = new int[N], idx = new int[N], sign = new int[N];
    public static int moveX = 1, moveY = 2, lookX = 4, lookY = 5;                    // axis numbers of the two sticks
    public static bool flipY = true, invLook;                                         // flipY: pushing a stick up reads negative (Xbox on Windows)
    public static float deadzone = .2f, lookSpeed = 150f;

    public static bool Present, Fake; public static string Name = "";
    public static int Listening = -1;                                                  // an action index, or 100..103 for a stick axis
    static readonly bool[] held = new bool[N], prev = new bool[N];
    static readonly float[] listenBase = new float[11];
    static readonly string[] axisNames = { "", "PadAxis1", "PadAxis2", "PadAxis3", "PadAxis4", "PadAxis5", "PadAxis6", "PadAxis7", "PadAxis8", "PadAxis9", "PadAxis10" };
    static float nextPoll, curFrac; static bool axesOk = true;

    static QuakerPad() { Defaults(); Load(); }

    // The Xbox layout as Unity reports it on Windows.
    public static void Defaults()
    {
        void B(PadAct a, int k, int i, int s = 1) { kind[(int)a] = k; idx[(int)a] = i; sign[(int)a] = s; }
        B(PadAct.Fire, 2, 10); B(PadAct.Zoom, 2, 9); B(PadAct.Jump, 1, 0); B(PadAct.Sprint, 1, 8); B(PadAct.Sit, 1, 1); B(PadAct.Prone, 1, 9);
        B(PadAct.NextGun, 1, 5); B(PadAct.PrevGun, 1, 4); B(PadAct.ClassMenu, 1, 3); B(PadAct.Scoreboard, 1, 2); B(PadAct.Map, 1, 6); B(PadAct.Pause, 1, 7); B(PadAct.Click, 1, 0);
        moveX = 1; moveY = 2; lookX = 4; lookY = 5; flipY = true; invLook = false; deadzone = .2f; lookSpeed = 150f;
    }

    public static float Raw(int n)
    {
        if (!axesOk || n < 1 || n > 10) return 0f;
        try { return Input.GetAxisRaw(axisNames[n]); } catch { axesOk = false; return 0f; }
    }

    static bool Eval(int a) => kind[a] == 1 ? Input.GetKey(KeyCode.JoystickButton0 + idx[a]) : kind[a] == 2 && Raw(idx[a]) * sign[a] > .5f;

    // Once a frame, before anything reads the controller.
    public static void Tick()
    {
        QuakerTouch.Poll();
        float t = Time.unscaledTime;
        if (t >= nextPoll)
        {
            nextPoll = t + 1f; Name = "";
            foreach (var s in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(s)) { Name = s; break; }
            Present = Name != "" || Fake; if (Fake && Name == "") Name = "Test controller";
        }
        for (int a = 0; a < N; a++) { prev[a] = held[a]; held[a] = (Present && Eval(a)) || QuakerTouch.Held((PadAct)a); }
        if (Listening >= 0) Capture();
    }

    public static bool Held(PadAct a) => held[(int)a];
    public static bool Down(PadAct a) => held[(int)a] && !prev[(int)a];
    public static bool Up(PadAct a) => !held[(int)a] && prev[(int)a];

    static Vector2 Stick(int ax, int ay)
    {
        if (!Present) return Vector2.zero;
        var v = new Vector2(Raw(ax), Raw(ay)); if (flipY) v.y = -v.y;                // y: up is positive from here on
        float m = v.magnitude; if (m < deadzone) return Vector2.zero;
        return v / m * Mathf.Min(1f, (m - deadzone) / (1f - deadzone));
    }
    public static Vector2 Move() => Stick(moveX, moveY);
    // how far to turn this frame, in degrees (x = yaw, y = pitch); the response curve gives fine aim near the centre
    public static Vector2 Look(float dt)
    {
        var v = Stick(lookX, lookY); v *= v.magnitude;
        return new Vector2(v.x * lookSpeed * dt, (invLook ? v.y : -v.y) * lookSpeed * .7f * dt);
    }

    // ---------------------------------------------------------------- the setup page
    public static void StartListen(int what)
    {
        Listening = what; for (int n = 1; n <= 10; n++) listenBase[n] = Raw(n);
    }

    static void Capture()
    {
        if (Listening >= 100)
        {
            int best = 0; float bd = .7f;
            for (int n = 1; n <= 10; n++) { float d = Mathf.Abs(Raw(n) - listenBase[n]); if (d >= bd) { bd = d; best = n; } }
            if (best == 0) return;
            if (Listening == 100) moveX = best; else if (Listening == 101) moveY = best; else if (Listening == 102) lookX = best; else lookY = best;
            Listening = -1; Save(); return;
        }
        for (int b = 0; b < 20; b++)
            if (Input.GetKeyDown(KeyCode.JoystickButton0 + b)) { Bind(Listening, 1, b, 1); return; }
        int ba = 0; float bdist = .7f, bv = 0;
        for (int n = 1; n <= 10; n++) { float d = Raw(n) - listenBase[n]; if (Mathf.Abs(d) >= bdist) { bdist = Mathf.Abs(d); ba = n; bv = d; } }
        if (ba != 0) Bind(Listening, 2, ba, bv > 0 ? 1 : -1);
    }

    static void Bind(int a, int k, int i, int s) { kind[a] = k; idx[a] = i; sign[a] = s; Listening = -1; Save(); }
    public static void Clear(int a) { kind[a] = 0; Save(); }

    public static string BindName(int a)
    {
        if (kind[a] == 0) return "Not set";
        if (kind[a] == 1) return "Button " + idx[a] + (idx[a] < XboxButton.Length ? "  (" + XboxButton[idx[a]] + ")" : "");
        string tr = idx[a] == 9 ? "  (left trigger)" : idx[a] == 10 ? "  (right trigger)" : "";
        return "Axis " + idx[a] + (sign[a] > 0 ? " +" : " -") + tr;
    }
    static readonly string[] XboxButton = { "A", "B", "X", "Y", "left bumper", "right bumper", "Back", "Start", "left stick click", "right stick click" };
    public static string StickName(int w) => StickNames[w - 100];
    public static int StickAxis(int w) => w == 100 ? moveX : w == 101 ? moveY : w == 102 ? lookX : lookY;

    // ---------------------------------------------------------------- saving
    public static void Save()
    {
        var sb = new StringBuilder("1;");
        sb.Append(moveX).Append(',').Append(moveY).Append(',').Append(lookX).Append(',').Append(lookY).Append(';');
        sb.Append(flipY ? 1 : 0).Append(',').Append(invLook ? 1 : 0).Append(',').Append(deadzone.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(lookSpeed.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        for (int a = 0; a < N; a++) sb.Append(kind[a]).Append(',').Append(idx[a]).Append(',').Append(sign[a]).Append(a < N - 1 ? ";" : "");
        PlayerPrefs.SetString("q_pad", sb.ToString()); PlayerPrefs.Save();
    }

    static void Load()
    {
        var s = PlayerPrefs.GetString("q_pad", ""); if (s == "") return;
        try
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture; var p = s.Split(';');
            if (p[0] != "1" || p.Length < 3 + N) return;
            var st = p[1].Split(','); moveX = int.Parse(st[0]); moveY = int.Parse(st[1]); lookX = int.Parse(st[2]); lookY = int.Parse(st[3]);
            var op = p[2].Split(','); flipY = op[0] == "1"; invLook = op[1] == "1"; deadzone = float.Parse(op[2], inv); lookSpeed = float.Parse(op[3], inv);
            for (int a = 0; a < N; a++) { var b = p[3 + a].Split(','); kind[a] = int.Parse(b[0]); idx[a] = int.Parse(b[1]); sign[a] = int.Parse(b[2]); }
        }
        catch { Defaults(); }
    }

    // ---------------------------------------------------------------- driving the menus (Windows)
    // With the mouse cursor free (menus, class menu), the left stick moves it and the Click button clicks.
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
    struct POINT { public int x, y; }
#endif
    public static void MenuCursor(float dt)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (!Present || Fake || Listening >= 0) return;
        var m = Move();
        if (m.sqrMagnitude > 0f)
        {
            curFrac += m.x * 900f * dt; float dy = -m.y * 900f * dt; int ix = (int)curFrac; curFrac -= ix;
            GetCursorPos(out var p); SetCursorPos(p.x + ix, p.y + Mathf.RoundToInt(dy));
        }
        if (Down(PadAct.Click)) mouse_event(0x0002, 0, 0, 0, System.UIntPtr.Zero);
        if (Up(PadAct.Click)) mouse_event(0x0004, 0, 0, 0, System.UIntPtr.Zero);
#endif
    }
}

// Options > Controller: pick up a pad, watch it move, and set every control.
public partial class QuakerGame
{
    Vector2 padScroll;

    void DrawPadSetup()
    {
        if (!QuakerPad.Present)
        {
            GUILayout.Label("No controller found.");
            GUILayout.Label("Plug one in (or switch a wireless one on). It shows up here by itself, and then you can set every button.");
            GUILayout.Space(6);
            GUILayout.Label("In a game the left stick moves, the right stick looks, the right trigger fires. With a menu open the left stick moves the pointer and A clicks (Windows).");
            return;
        }
        GUILayout.Label("Controller:  " + QuakerPad.Name);
        padScroll = GUILayout.BeginScrollView(padScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(Mathf.Min(700f, Screen.height - 20f) - 255f));

        for (int row = 0; row < 2; row++)
        {
            var ax = new StringBuilder(row == 0 ? "Axes 1-5:   " : "Axes 6-10:  ");
            for (int n = 1 + row * 5; n <= 5 + row * 5; n++) ax.Append(n).Append(' ').Append(QuakerPad.Raw(n).ToString("+0.0;-0.0;0.0")).Append("    ");
            GUILayout.Label(ax.ToString());
        }
        var bt = new StringBuilder();
        for (int b = 0; b < 20; b++) if (Input.GetKey(KeyCode.JoystickButton0 + b)) bt.Append(b).Append(' ');
        GUILayout.Label("Buttons held:  " + (bt.Length == 0 ? "none" : bt.ToString()));
        GUILayout.Space(4);

        QuakerPad.deadzone = SliderRow("Stick dead zone", QuakerPad.deadzone, .05f, .5f, "{0:0.00}");
        QuakerPad.lookSpeed = SliderRow("Look speed", QuakerPad.lookSpeed, 60f, 300f, "{0:0}°/s");
        QuakerPad.flipY = GUILayout.Toggle(QuakerPad.flipY, "  Pushing a stick up reads negative (normal for Xbox pads on Windows)");
        QuakerPad.invLook = GUILayout.Toggle(QuakerPad.invLook, "  Invert look (push up to look down)");
        GUILayout.Space(8);

        GUILayout.Label("Sticks  (click, then push the stick the way it should go)");
        for (int w = 100; w <= 103; w++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(QuakerPad.StickName(w), GUILayout.Width(200));
            if (GUILayout.Button(QuakerPad.Listening == w ? "Push the stick..." : "Axis " + QuakerPad.StickAxis(w), GUILayout.Width(220), GUILayout.Height(28))) QuakerPad.StartListen(w);
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(8);

        GUILayout.Label("Buttons  (click one, then press the button or trigger you want)");
        for (int a = 0; a < (int)PadAct.Count; a++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(QuakerPad.ActNames[a], GUILayout.Width(170));
            if (GUILayout.Button(QuakerPad.Listening == a ? "Press a button..." : QuakerPad.BindName(a), GUILayout.Width(235), GUILayout.Height(28))) QuakerPad.StartListen(a);
            if (GUILayout.Button("Clear", GUILayout.Width(56), GUILayout.Height(28))) QuakerPad.Clear(a);
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (QuakerPad.Listening >= 0 && GUILayout.Button("Cancel", GUILayout.Height(32))) QuakerPad.Listening = -1;
        if (GUILayout.Button("Back to the Xbox layout", GUILayout.Height(32))) { QuakerPad.Defaults(); QuakerPad.Save(); QuakerPad.Listening = -1; }
        GUILayout.EndHorizontal();
        if (GUI.changed) QuakerPad.Save();
    }
}
