using UnityEngine;

// Touch controls for Android tablets, drawn and read here so the rest of the game only asks a few questions:
// left thumb = floating move stick, right thumb = drag to look, plus on-screen buttons that act like controller buttons.
// Everything uses the old Input Manager's touch list and the game's IMGUI, like the rest of the game.
public static class QuakerTouch
{
    public static bool On = Application.isMobilePlatform;      // `-touch` on a desktop shows the controls too (mouse only, for layout checks)
    public static bool Hid;                                     // a mouse or keyboard was used since the last touch: hide the touch controls, read the mouse like on Windows
    public static bool TouchOnly => On && !Hid;
    static float hidAt;
    public static bool Active;                                  // the game sets this each frame: in a level, not in a menu
    public static bool TeamMode;                                // shows the class button
    public static Vector2 Move;                                 // -1..1, x right, y forward
    public static bool Sprint;
    public static float LookSpeed = .14f;                       // degrees of turn per pixel dragged, at 800 px screen height

    struct Btn { public PadAct act; public string label; public float cx, cy, r; public int finger; public bool team; }
    static Btn[] btns;
    static int layoutW, layoutH;
    static readonly bool[] held = new bool[(int)PadAct.Count];
    static int stickFinger = -1, lookFinger = -1;
    static Vector2 stickOrigin, stickPos, lookLast, lookAccum;
    static Texture2D disc, ring;

    static void Layout()
    {
        if (btns != null && layoutW == Screen.width && layoutH == Screen.height) return;
        layoutW = Screen.width; layoutH = Screen.height;
        float s = Screen.height / 800f, W = Screen.width, H = Screen.height;     // y here is from the top, like IMGUI
        Btn B(PadAct a, string t, float x, float y, float r, bool team = false) => new Btn { act = a, label = t, cx = x, cy = y, r = r * s, finger = -1, team = team };
        btns = new[]
        {
            B(PadAct.Fire,       "FIRE",  W - 125 * s, H - 265 * s, 95),
            B(PadAct.Jump,       "JUMP",  W - 300 * s, H - 150 * s, 58),
            B(PadAct.Zoom,       "AIM",   W - 300 * s, H - 290 * s, 46),
            B(PadAct.PrevGun,    "<",     W - 215 * s, H - 470 * s, 44),
            B(PadAct.NextGun,    ">",     W - 95 * s,  H - 470 * s, 44),
            B(PadAct.Sit,        "SIT",   W * .5f - 50 * s, H - 170 * s, 38),
            B(PadAct.Prone,      "PRONE", W * .5f + 50 * s, H - 170 * s, 38),
            B(PadAct.Pause,      "MENU",  55 * s, 120 * s, 40),
            B(PadAct.Map,        "MAP",   145 * s, 120 * s, 40),
            B(PadAct.Scoreboard, "SCORE", 235 * s, 120 * s, 40),
            B(PadAct.ClassMenu,  "CLASS", 325 * s, 120 * s, 40, true),
        };
    }

    // Once a frame, before anything reads the buttons (QuakerPad.Tick calls this).
    public static void Poll()
    {
        if (!On) return;
        if (Input.touchCount > 0) Hid = false;
        else if (Active || Time.unscaledTime - hidAt > .5f)
        {
            bool kb = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift)
                || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
            bool ms = Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > .001f || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.mouseScrollDelta.y != 0;
            if (kb || ms) { Hid = true; hidAt = Time.unscaledTime; }
        }
        if (Hid && Active && Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;      // pointer capture is what gives a mouse its movement
        Layout();
        System.Array.Clear(held, 0, held.Length);
        if (!Active) { stickFinger = lookFinger = -1; Move = Vector2.zero; Sprint = false; for (int i = 0; i < btns.Length; i++) btns[i].finger = -1; lookAccum = Vector2.zero; return; }
        float s = Screen.height / 800f, H = Screen.height;
        for (int t = 0; t < Input.touchCount; t++)
        {
            var tc = Input.GetTouch(t); var p = tc.position; p.y = H - p.y;                                // to IMGUI's y-down
            bool end = tc.phase == TouchPhase.Ended || tc.phase == TouchPhase.Canceled;
            if (tc.phase == TouchPhase.Began)
            {
                int hit = -1;
                for (int i = 0; i < btns.Length; i++)
                {
                    if (btns[i].team && !TeamMode) continue;
                    float dx = p.x - btns[i].cx, dy = p.y - btns[i].cy, rr = btns[i].r * 1.15f;
                    if (dx * dx + dy * dy <= rr * rr) { hit = i; break; }
                }
                if (hit >= 0) btns[hit].finger = tc.fingerId;
                else if (p.x < Screen.width * .42f && stickFinger < 0 && p.y > H * .22f) { stickFinger = tc.fingerId; stickOrigin = stickPos = p; }
                else if (p.x >= Screen.width * .42f && lookFinger < 0) { lookFinger = tc.fingerId; lookLast = p; }
            }
            else if (tc.fingerId == stickFinger) { stickPos = p; if (end) stickFinger = -1; }
            else if (tc.fingerId == lookFinger)
            {
                lookAccum += (p - lookLast) / s; lookLast = p;
                if (end) lookFinger = -1;
            }
            if (end) for (int i = 0; i < btns.Length; i++) if (btns[i].finger == tc.fingerId) btns[i].finger = -1;
        }
        // a finger that vanished without an Ended (app switch) must not leave a button stuck
        for (int i = 0; i < btns.Length; i++)
        {
            if (btns[i].finger < 0) continue;
            bool seen = false; for (int t = 0; t < Input.touchCount; t++) if (Input.GetTouch(t).fingerId == btns[i].finger) seen = true;
            if (!seen) btns[i].finger = -1; else held[(int)btns[i].act] = true;
        }
        if (stickFinger >= 0)
        {
            bool seen = false; for (int t = 0; t < Input.touchCount; t++) if (Input.GetTouch(t).fingerId == stickFinger) seen = true;
            if (!seen) stickFinger = -1;
        }
        if (lookFinger >= 0)
        {
            bool seen = false; for (int t = 0; t < Input.touchCount; t++) if (Input.GetTouch(t).fingerId == lookFinger) seen = true;
            if (!seen) lookFinger = -1;
        }
        if (stickFinger >= 0)
        {
            var d = (stickPos - stickOrigin) / (95f * s); d.y = -d.y;                                      // up on screen = forward
            float m = d.magnitude; Sprint = m > 1.3f;
            if (m < .12f) { Move = Vector2.zero; Sprint = false; } else Move = d / Mathf.Max(1f, m) * Mathf.Min(1f, (m - .12f) / .88f);
        }
        else { Move = Vector2.zero; Sprint = false; }
    }

    public static bool Held(PadAct a) => On && held[(int)a];

    // degrees to turn since the last call (x = yaw, y = pitch, positive pitch = look down)
    public static Vector2 TakeLook()
    {
        var d = lookAccum * LookSpeed * Mathf.Max(.4f, QuakerSettings.sens / 2.2f); lookAccum = Vector2.zero;
        return new Vector2(d.x, d.y);
    }

    static void MakeTextures()
    {
        if (disc != null) return;
        const int N = 128;
        disc = new Texture2D(N, N, TextureFormat.RGBA32, false); ring = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float dx = (x + .5f) / N * 2 - 1, dy = (y + .5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01((1 - r) * N * .5f);                       // soft edge
            disc.SetPixel(x, y, new Color(1, 1, 1, a));
            ring.SetPixel(x, y, new Color(1, 1, 1, Mathf.Min(a, Mathf.Clamp01((r - .88f) * N * .5f))));
        }
        disc.Apply(); ring.Apply();
    }

    static GUIStyle lab; static int labSize;
    public static void Draw()
    {
        if (!On || !Active || Hid) return;
        Layout(); MakeTextures();
        float s = Screen.height / 800f;
        int fs = Mathf.RoundToInt(15 * s);
        if (lab == null || labSize != fs) { lab = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = fs }; labSize = fs; }
        var old = GUI.color;
        if (stickFinger >= 0)
        {
            float R = 95 * s; var o = stickOrigin; var d = Vector2.ClampMagnitude(stickPos - stickOrigin, R);
            GUI.color = new Color(1, 1, 1, .35f); GUI.DrawTexture(new Rect(o.x - R, o.y - R, R * 2, R * 2), ring);
            GUI.color = new Color(1, 1, 1, .45f); GUI.DrawTexture(new Rect(o.x + d.x - 38 * s, o.y + d.y - 38 * s, 76 * s, 76 * s), disc);
        }
        else
        {
            // hint where the stick lives
            float R = 95 * s; float x = Screen.width * .16f, y = Screen.height - 230 * s;
            GUI.color = new Color(1, 1, 1, .14f); GUI.DrawTexture(new Rect(x - R, y - R, R * 2, R * 2), ring);
        }
        for (int i = 0; i < btns.Length; i++)
        {
            var b = btns[i]; if (b.team && !TeamMode) continue;
            bool down = b.finger >= 0;
            GUI.color = b.act == PadAct.Fire ? new Color(1, .25f, .2f, down ? .6f : .3f) : new Color(1, 1, 1, down ? .5f : .2f);
            GUI.DrawTexture(new Rect(b.cx - b.r, b.cy - b.r, b.r * 2, b.r * 2), disc);
            GUI.color = new Color(1, 1, 1, down ? .95f : .6f); GUI.DrawTexture(new Rect(b.cx - b.r, b.cy - b.r, b.r * 2, b.r * 2), ring);
            GUI.color = new Color(1, 1, 1, .9f);
            GUI.Label(new Rect(b.cx - b.r, b.cy - b.r, b.r * 2, b.r * 2), b.label, lab);
        }
        GUI.color = old;
    }
}

// Android does not keep Cursor.lockState, and the game uses it as "playing or in a menu", so on a touch device the game keeps its own copy.
public static class QuakerCursor
{
    static CursorLockMode mine = CursorLockMode.None;
    public static CursorLockMode lockState
    {
        get { return QuakerTouch.On ? mine : Cursor.lockState; }
        set { mine = value; Cursor.lockState = value; }
    }
}
