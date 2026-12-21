using UnityEngine;

// What a person looks like: male or female, skin, hair, eyes and a set of face sliders (each 0..100, 50 is average).
// Saved with the settings, sent to other players as a short text, and made up at random for bots.
public class QuakerLook
{
    public const int NF = 10;
    public static readonly string[] FaceNames = { "Eye size", "Eye spacing", "Brow height", "Nose size", "Lip fullness", "Mouth width", "Chin length", "Jaw width", "Forehead height", "Cheek fullness" };
    public static readonly string[] HairStyles = { "Buzz cut", "Short", "Side part", "Long", "Ponytail", "Bun" };
    public static readonly string[] HairNames = { "Black", "Dark brown", "Brown", "Auburn", "Blonde", "Ginger", "Grey", "White" };
    public static readonly string[] EyeNames = { "Brown", "Dark", "Blue", "Green", "Grey", "Hazel" };
    static readonly Color[] HairCols = { new Color(.04f, .035f, .03f), new Color(.16f, .09f, .05f), new Color(.3f, .19f, .09f), new Color(.38f, .13f, .07f), new Color(.8f, .65f, .32f), new Color(.7f, .3f, .1f), new Color(.5f, .5f, .52f), new Color(.88f, .88f, .86f) };
    static readonly Color[] EyeCols = { new Color(.3f, .17f, .08f), new Color(.1f, .06f, .04f), new Color(.2f, .45f, .85f), new Color(.2f, .6f, .3f), new Color(.5f, .55f, .6f), new Color(.5f, .38f, .12f) };

    public int female, skin = 30, hairStyle = 1, hairCol = 1, eyeCol = 0;
    public int[] f = new int[NF];
    public QuakerLook() { for (int i = 0; i < NF; i++) f[i] = 50; }

    public Color SkinColor => skin < 50 ? Color.Lerp(new Color(.96f, .8f, .68f), new Color(.72f, .5f, .35f), skin / 50f) : Color.Lerp(new Color(.72f, .5f, .35f), new Color(.24f, .14f, .09f), (skin - 50) / 50f);
    public Color HairColor => HairCols[Mathf.Clamp(hairCol, 0, HairCols.Length - 1)];
    public Color EyeColor => EyeCols[Mathf.Clamp(eyeCol, 0, EyeCols.Length - 1)];
    public Color LipColor => Color.Lerp(SkinColor, female == 1 ? new Color(.75f, .22f, .26f) : new Color(.6f, .3f, .28f), female == 1 ? .55f : .3f);
    public float F(int i) => (f[i] - 50) / 50f;                      // -1..1

    public string ToStr() { var s = female + "," + skin + "," + hairStyle + "," + hairCol + "," + eyeCol; for (int i = 0; i < NF; i++) s += "," + f[i]; return s; }
    public static QuakerLook Parse(string s)
    {
        var l = new QuakerLook(); if (string.IsNullOrEmpty(s)) return l;
        var p = s.Split(',');
        int G(int i, int d, int max) { int v; return i < p.Length && int.TryParse(p[i], out v) ? Mathf.Clamp(v, 0, max) : d; }
        l.female = G(0, 0, 1); l.skin = G(1, 30, 100); l.hairStyle = G(2, 1, HairStyles.Length - 1); l.hairCol = G(3, 1, HairCols.Length - 1); l.eyeCol = G(4, 0, EyeCols.Length - 1);
        for (int i = 0; i < NF; i++) l.f[i] = G(5 + i, 50, 100);
        return l;
    }
    public static QuakerLook Random(int seed, int female = -1)
    {
        var st = UnityEngine.Random.state; UnityEngine.Random.InitState(seed * 7919 + 13);
        var l = new QuakerLook();
        l.female = female >= 0 ? female : UnityEngine.Random.value < .5f ? 1 : 0;
        l.skin = UnityEngine.Random.Range(0, 101); l.hairCol = UnityEngine.Random.Range(0, HairCols.Length); l.eyeCol = UnityEngine.Random.Range(0, EyeCols.Length);
        l.hairStyle = l.female == 1 ? UnityEngine.Random.Range(1, HairStyles.Length) : UnityEngine.Random.Range(0, 3);
        for (int i = 0; i < NF; i++) l.f[i] = Mathf.Clamp(Mathf.RoundToInt(50 + (UnityEngine.Random.value + UnityEngine.Random.value - 1f) * 55f), 0, 100);
        UnityEngine.Random.state = st;
        return l;
    }

    static QuakerLook mine;
    public static QuakerLook Mine { get { if (mine == null) mine = Parse(PlayerPrefs.GetString("q_look", "")); return mine; } }
    public static void SaveMine() { PlayerPrefs.SetString("q_look", Mine.ToStr()); PlayerPrefs.Save(); }
}
