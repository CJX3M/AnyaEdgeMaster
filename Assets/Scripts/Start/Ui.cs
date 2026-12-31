using UnityEngine;

// Small IMGUI kit shared by the title, debug and loading screens. Flat rectangles, one reused style, no assets.
// Everything is laid out on a virtual screen of at least 1280 x 720 that is scaled to fit the real one.
public static class Ui
{
    public static readonly Color Gold = new Color(0.95f, 0.78f, 0.35f), Text = new Color(0.94f, 0.93f, 0.9f), Dim = new Color(0.62f, 0.62f, 0.68f);
    static readonly Color Normal = new Color(0.17f, 0.18f, 0.28f, 0.95f), Hover = new Color(0.27f, 0.29f, 0.44f, 0.98f), Off = new Color(0.11f, 0.11f, 0.15f, 0.9f);

    static GUIStyle style;

    // Call first in every OnGUI. Returns the virtual screen.
    public static Rect Begin()
    {
        float s = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        return new Rect(0f, 0f, Screen.width / s, Screen.height / s);
    }

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
    }

    public static void Label(Rect r, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
    {
        if (style == null) style = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0) };
        style.fontSize = size; style.alignment = align; style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.normal.textColor = c;
        GUI.Label(r, text, style);
    }

    public static bool Button(Rect r, string text, bool enabled = true, bool selected = false, int size = 15)
    {
        bool over = enabled && r.Contains(Event.current.mousePosition);
        Fill(r, selected ? Gold : !enabled ? Off : over ? Hover : Normal);
        Label(r, text, size, selected ? new Color(0.1f, 0.08f, 0.05f) : enabled ? Text : Dim, TextAnchor.MiddleCenter, selected);
        if (!enabled) return false;
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    // "- value +" on one line. Returns the change asked for (-1, 0, 1).
    public static int Stepper(Rect r, string value, bool less, bool more)
    {
        int d = 0;
        if (Button(new Rect(r.x, r.y, r.height, r.height), "-", less)) d = -1;
        if (Button(new Rect(r.xMax - r.height, r.y, r.height, r.height), "+", more)) d = 1;
        Label(new Rect(r.x + r.height, r.y, r.width - 2f * r.height, r.height), value, 15, Text, TextAnchor.MiddleCenter);
        return d;
    }
}
