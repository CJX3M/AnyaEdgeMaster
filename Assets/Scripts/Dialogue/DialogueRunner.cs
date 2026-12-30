using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Looks up portrait sprites in Resources/Portraits/<Name>/<mood>.png. Missing ones fall back to the neutral sprite,
// and finally to a drawn placeholder face, so the system works before any art exists.
public static class Portraits
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string name, string mood)
    {
        var s = Load(name, mood);
        return s != null ? s : Load(name, "neutral");
    }

    static Sprite Load(string name, string mood)
    {
        string key = name + "/" + mood;
        if (!cache.TryGetValue(key, out var s))
        {
            s = Resources.Load<Sprite>("Portraits/" + name + "/" + mood);
            cache[key] = s;
        }
        return s;
    }
}

// Visual-novel style conversations: up to three portraits, a text box at the bottom, optional choices.
// Pauses the game while it runs. Drawn with IMGUI so it needs no prefabs.
public class DialogueRunner : MonoBehaviour
{
    public static DialogueRunner Instance { get; private set; }

    // Raised for events the runner does not know (@quest, @cutscene, ...).
    public static event Action<string, string[]> CustomEvent;

    public float charsPerSecond = 45f;
    public bool Active => script != null;

    class Actor { public string name, mood = "neutral", pos; }

    DialogueScript script;
    DialogueNode line;
    int index, selected;
    string speaker, fullText = "";
    float shown;
    readonly List<Actor> actors = new List<Actor>();
    Action afterClose;

    GUIStyle textStyle, nameStyle, choiceStyle, hintStyle;
    Texture2D white;

    void Awake() { Instance = this; }

    // ---------------------------------------------------------------- flow

    public void Play(string resourceName, string startLabel = null)
    {
        var asset = Resources.Load<TextAsset>("Dialogue/" + resourceName);
        if (asset == null) { Debug.LogWarning("Dialogue not found: Resources/Dialogue/" + resourceName + ".txt"); return; }
        PlayText(asset.text, startLabel);
    }

    public void PlayText(string text, string startLabel = null)
    {
        if (Active) return;
        script = DialogueScript.Parse(text);
        actors.Clear();
        index = 0;
        if (startLabel != null && !script.labels.TryGetValue(startLabel, out index)) index = 0;
        GameState.Push();
        Step();
    }

    void Close()
    {
        script = null; line = null;
        actors.Clear();
        GameState.Pop();
        var after = afterClose; afterClose = null;
        after?.Invoke();
    }

    // Runs nodes until one needs the player (a line of text or a choice).
    void Step()
    {
        int guard = 0;
        while (script != null && guard++ < 1000)
        {
            if (index < 0 || index >= script.nodes.Count) { Close(); return; }
            var n = script.nodes[index];
            switch (n.kind)
            {
                case DialogueNode.Kind.Say:
                    line = n; speaker = n.speaker;
                    SetActor(n.speaker, n.mood, n.pos);
                    fullText = n.text; shown = 0; return;
                case DialogueNode.Kind.Narrate:
                    line = n; speaker = null;
                    fullText = n.text; shown = 0; return;
                case DialogueNode.Kind.Choice:
                    line = n; selected = 0;
                    fullText = n.text; shown = 0; return;
                case DialogueNode.Kind.Jump:
                    if (!GoTo(n.label)) { Close(); return; }
                    continue;
                case DialogueNode.Kind.If:
                    if (GameState.HasFlag(n.flag) != n.negate) { if (!GoTo(n.label)) { Close(); return; } }
                    else index++;
                    continue;
                case DialogueNode.Kind.Event:
                    Exec(n); index++;
                    continue;
                case DialogueNode.Kind.End:
                    Close(); return;
            }
        }
    }

    bool GoTo(string label)
    {
        if (label != null && script.labels.TryGetValue(label, out int target)) { index = target; return true; }
        Debug.LogWarning("Dialogue: unknown label '" + label + "'");
        return false;
    }

    void Advance()
    {
        if (script == null || line == null) return;
        if (shown < fullText.Length) { shown = fullText.Length; return; }
        if (line.kind == DialogueNode.Kind.Choice) return; // needs a selection
        index++;
        Step();
    }

    void Choose(int i)
    {
        if (line == null || line.kind != DialogueNode.Kind.Choice || i < 0 || i >= line.options.Count) return;
        var opt = line.options[i];
        if (opt.label == null) index++;
        else if (!GoTo(opt.label)) { Close(); return; }
        Step();
    }

    // ---------------------------------------------------------------- stage

    void SetActor(string name, string mood, string pos)
    {
        var a = actors.Find(x => x.name == name);
        if (a == null)
        {
            a = new Actor { name = name, pos = pos ?? FreeSlot() };
            actors.Add(a);
        }
        else if (pos != null) a.pos = pos;
        if (mood != null) a.mood = mood;
    }

    string FreeSlot()
    {
        foreach (var p in new[] { "left", "right", "center" })
            if (!actors.Exists(x => x.pos == p)) return p;
        return "center";
    }

    // ---------------------------------------------------------------- events

    void Exec(DialogueNode n)
    {
        var a = n.args;
        switch (n.cmd)
        {
            case "give":
            case "take":
            {
                int sign = n.cmd == "give" ? 1 : -1;
                var inv = FindFirstObjectByType<Inventory>();
                if (inv == null || a.Length < 2) break;
                if (a[0] == "gold" && int.TryParse(a[1], out int gold))
                {
                    inv.AddGold(sign * gold);
                    CombatLog.Add((sign > 0 ? "Received " : "Paid ") + gold + " gold");
                }
                else if (a[0] == "item")
                {
                    int count = 1;
                    if (a.Length > 2) int.TryParse(a[2], out count);
                    var def = ItemDatabase.Get(a[1]);
                    if (def == null) { Debug.LogWarning("Dialogue: unknown item " + a[1]); break; }
                    if (sign > 0) { inv.Add(a[1], count); CombatLog.Add("Received " + def.name + " x" + count); }
                    else inv.Remove(a[1], count);
                }
                break;
            }
            case "flag": if (a.Length > 0) GameState.SetFlag(a[0]); break;
            case "unflag": if (a.Length > 0) GameState.SetFlag(a[0], false); break;
            case "xp":
            {
                var stats = FindFirstObjectByType<CharacterStats>();
                if (stats != null && a.Length > 0 && int.TryParse(a[0], out int xp)) stats.AddXp(xp);
                break;
            }
            case "heal":
            {
                var hp = FindFirstObjectByType<PlayerController>();
                if (hp != null) { var h = hp.GetComponent<Health>(); h.hp = h.maxHp; var c = hp.GetComponent<CombatController>(); c.mp = c.MaxMp; }
                break;
            }
            case "shop":
            {
                var stock = a;
                afterClose = () => { if (GameMenu.Instance != null) GameMenu.Instance.OpenShop(stock); };
                break;
            }
            case "exit":
                if (a.Length > 0) actors.RemoveAll(x => x.name == a[0]);
                break;
            case "mood":
                if (a.Length > 1) { var m = actors.Find(x => x.name == a[0]); if (m != null) m.mood = a[1].ToLower(); }
                break;
            default:
                CustomEvent?.Invoke(n.cmd, a);
                break;
        }
    }

    // ---------------------------------------------------------------- input

    void Update()
    {
        if (!Active || line == null) return;
        if (shown < fullText.Length) shown += charsPerSecond * Time.unscaledDeltaTime;

        var k = Keyboard.current;
        var g = Gamepad.current;
        bool confirm = (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.jKey.wasPressedThisFrame || k.zKey.wasPressedThisFrame))
                       || (g != null && g.buttonSouth.wasPressedThisFrame);

        if (line.kind == DialogueNode.Kind.Choice)
        {
            int count = line.options.Count;
            bool up = (k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) || (g != null && g.dpad.up.wasPressedThisFrame);
            bool down = (k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) || (g != null && g.dpad.down.wasPressedThisFrame);
            if (up) selected = (selected - 1 + count) % count;
            if (down) selected = (selected + 1) % count;
            if (confirm)
            {
                if (shown < fullText.Length) shown = fullText.Length;
                else Choose(selected);
            }
        }
        else
        {
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (confirm || click) Advance();
        }
    }

    // ---------------------------------------------------------------- drawing

    void Setup()
    {
        if (white == null) white = Texture2D.whiteTexture;
        if (textStyle != null) return;
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, normal = { textColor = Color.white } };
        nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        choiceStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(1f, 1f, 1f, 0.7f) } };
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    static Color NameColor(string name) => Color.HSVToRGB(Mathf.Abs(name.GetHashCode() % 360) / 360f, 0.5f, 1f);

    void OnGUI()
    {
        if (!Active || line == null) return;
        Setup();
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;
        GUI.depth = -10;

        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));

        // portraits
        const float pw = 250f, ph = 320f;
        float boxTop = H - 200f;
        foreach (var a in actors)
        {
            float x = a.pos == "left" ? 70f : a.pos == "right" ? W - pw - 70f : (W - pw) * 0.5f;
            DrawPortrait(new Rect(x, boxTop - ph + 20f, pw, ph), a, a.name == speaker);
        }

        // text box
        var box = new Rect(40f, boxTop, W - 80f, 170f);
        Fill(box, new Color(0.05f, 0.06f, 0.12f, 0.92f));
        Fill(new Rect(box.x, box.y, box.width, 3f), new Color(0.9f, 0.75f, 0.3f));

        if (!string.IsNullOrEmpty(speaker))
        {
            var tag = new Rect(box.x + 30f, box.y - 22f, 220f, 40f);
            Fill(tag, new Color(0.05f, 0.06f, 0.12f, 0.95f));
            nameStyle.normal.textColor = NameColor(speaker);
            GUI.Label(tag, speaker, nameStyle);
        }

        int visible = Mathf.Min(fullText.Length, Mathf.FloorToInt(shown));
        GUI.Label(new Rect(box.x + 30f, box.y + 24f, box.width - 60f, box.height - 40f), fullText.Substring(0, visible), textStyle);

        bool done = shown >= fullText.Length;
        if (done && line.kind != DialogueNode.Kind.Choice && Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f)
            GUI.Label(new Rect(box.xMax - 80f, box.yMax - 34f, 60f, 26f), "▼", hintStyle);

        if (line.kind == DialogueNode.Kind.Choice && done) DrawChoices(W, boxTop);
    }

    void DrawChoices(float W, float boxTop)
    {
        float bw = 640f, bh = 52f, gap = 10f;
        int n = line.options.Count;
        float total = n * bh + (n - 1) * gap;
        float x = (W - bw) * 0.5f, y = boxTop - total - 40f;
        Fill(new Rect(x - 16f, y - 16f, bw + 32f, total + 32f), new Color(0.05f, 0.06f, 0.12f, 0.85f));
        var prev = GUI.backgroundColor;
        for (int i = 0; i < n; i++)
        {
            GUI.backgroundColor = i == selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.55f, 0.6f, 0.8f);
            var r = new Rect(x, y + i * (bh + gap), bw, bh);
            if (r.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseMove) selected = i;
            if (GUI.Button(r, (i + 1) + ".  " + line.options[i].text, choiceStyle)) { Choose(i); break; }
        }
        GUI.backgroundColor = prev;
    }

    void DrawPortrait(Rect r, Actor a, bool active)
    {
        float dim = active ? 1f : 0.55f;
        var sprite = Portraits.Get(a.name, a.mood);
        if (sprite != null)
        {
            var tex = sprite.texture;
            var tr = sprite.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            float aspect = tr.width / tr.height;
            float h = r.height, w = h * aspect;
            if (w > r.width) { w = r.width; h = w / aspect; }
            GUI.color = new Color(dim, dim, dim, 1f);
            GUI.DrawTextureWithTexCoords(new Rect(r.center.x - w * 0.5f, r.yMax - h, w, h), tex, uv);
            GUI.color = Color.white;
            return;
        }
        DrawPlaceholder(r, a, dim, active);
    }

    // A simple drawn face whose eyes, brows and mouth follow the mood, so expressions are visible without art.
    void DrawPlaceholder(Rect r, Actor a, float dim, bool active)
    {
        Color Dim(Color c) => new Color(c.r * dim, c.g * dim, c.b * dim, 1f);
        Color hue = Color.HSVToRGB(Mathf.Abs(a.name.GetHashCode() % 360) / 360f, 0.5f, 0.8f);
        Color skin = new Color(0.96f, 0.8f, 0.66f), dark = new Color(0.12f, 0.1f, 0.15f);

        float bob = active ? Mathf.Sin(Time.unscaledTime * 6f) * 2f : 0f;
        var body = new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.58f + bob, r.width * 0.76f, r.height * 0.42f);
        Fill(body, Dim(hue * 0.75f));
        var head = new Rect(r.x + r.width * 0.2f, r.y + r.height * 0.12f + bob, r.width * 0.6f, r.width * 0.6f);
        Fill(new Rect(head.x - 8f, head.y - 12f, head.width + 16f, head.height * 0.55f), Dim(hue * 0.6f)); // hair
        Fill(head, Dim(skin));

        float ex1 = head.x + head.width * 0.3f, ex2 = head.x + head.width * 0.7f, ey = head.y + head.height * 0.45f;
        float my = head.y + head.height * 0.78f, mx = head.center.x;
        string mood = (a.mood ?? "neutral").ToLower();
        bool happy = mood == "happy" || mood == "joy" || mood == "smile" || mood == "laugh";
        bool sad = mood == "sad" || mood == "cry" || mood == "tired";
        bool surprised = mood == "surprised" || mood == "shock" || mood == "shocked";
        bool angry = mood == "angry" || mood == "mad";
        bool worried = mood == "worried" || mood == "scared" || mood == "nervous";
        bool blush = mood == "embarrassed" || mood == "blush" || mood == "shy";

        // eyes
        float ew = surprised ? 24f : 16f, eh = happy ? 6f : surprised ? 30f : 20f;
        Fill(new Rect(ex1 - ew * 0.5f, ey - eh * 0.5f, ew, eh), Dim(dark));
        Fill(new Rect(ex2 - ew * 0.5f, ey - eh * 0.5f, ew, eh), Dim(dark));

        // brows
        float tilt = angry ? 22f : (sad || worried) ? -22f : 0f;
        var saved = GUI.matrix;
        DrawBrow(ex1, ey - 24f, tilt, dark, dim);
        DrawBrow(ex2, ey - 24f, -tilt, dark, dim);
        GUI.matrix = saved;

        // mouth
        if (surprised) Fill(new Rect(mx - 11f, my - 4f, 22f, 28f), Dim(dark));
        else if (happy)
        {
            Fill(new Rect(mx - 22f, my, 44f, 7f), Dim(dark));
            Fill(new Rect(mx - 26f, my - 8f, 7f, 10f), Dim(dark));
            Fill(new Rect(mx + 19f, my - 8f, 7f, 10f), Dim(dark));
        }
        else if (sad || worried)
        {
            Fill(new Rect(mx - 16f, my + 4f, 32f, 6f), Dim(dark));
            Fill(new Rect(mx - 20f, my + 8f, 6f, 9f), Dim(dark));
            Fill(new Rect(mx + 14f, my + 8f, 6f, 9f), Dim(dark));
        }
        else if (angry) Fill(new Rect(mx - 18f, my + 2f, 36f, 7f), Dim(new Color(0.5f, 0.1f, 0.1f)));
        else Fill(new Rect(mx - 14f, my + 2f, 28f, 5f), Dim(dark));

        if (blush)
        {
            Fill(new Rect(ex1 - 18f, ey + 18f, 26f, 14f), Dim(new Color(1f, 0.55f, 0.6f)));
            Fill(new Rect(ex2 - 8f, ey + 18f, 26f, 14f), Dim(new Color(1f, 0.55f, 0.6f)));
        }

        // name plate
        nameStyle.normal.textColor = Dim(Color.white);
        GUI.Label(new Rect(body.x, body.y + 10f, body.width, 30f), a.name, nameStyle);
        nameStyle.normal.textColor = Color.white;
        var moodStyle = new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
        GUI.Label(new Rect(body.x, body.y + 38f, body.width, 22f), "[" + mood + "]", moodStyle);
    }

    void DrawBrow(float cx, float cy, float angle, Color dark, float dim)
    {
        GUIUtility.RotateAroundPivot(angle, new Vector2(cx, cy));
        Fill(new Rect(cx - 15f, cy - 3f, 30f, 6f), new Color(dark.r * dim, dark.g * dim, dark.b * dim, 1f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.height / 720f, Screen.height / 720f, 1f));
    }
}
