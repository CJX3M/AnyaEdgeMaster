using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Move Lab: play any sword move or special on Anya at any speed, scrub it frame by frame, simulate chaining from another
// move (affinity), and edit the bone angles of its poses with sliders. Saves back into Resources/Anya/anya_anim.json.
// Open it from Unity with  Squire > Build Move Lab.
public class MoveLab : MonoBehaviour
{
    public AnyaRig rig;

    class Entry
    {
        public string name, label;
        public Stance entry, exit;
        public int startup = 6, active = 3, recovery = 12;
        public MoveData data;
    }

    enum Edit { Playback, Windup, Strike, Exit, From }

    readonly List<Entry> entries = new List<Entry>();
    string[] boneNames;
    int sel, prev = -1;
    bool playing = true, loop = true;
    float speed = 0.5f, frame, holdFrames;
    Edit edit = Edit.Playback;
    int editKey;                 // which keyframe, when the move has keys and edit is Windup
    Vector2 scrollMoves, scrollBones;
    string toast; float toastUntil;
    bool dirty;

    GUIStyle label, small, big, button;
    Texture2D white;

    static string AnimPath => Application.dataPath + "/Resources/Anya/anya_anim.json";

    // ---------------------------------------------------------------- setup

    void Start()
    {
        rig.LabMode = true;
        boneNames = rig.LabBones;
        BuildEntries();
        SceneDecor();
        Evaluate();
    }

    void BuildEntries()
    {
        var assets = new Dictionary<string, MoveData>();
#if UNITY_EDITOR
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:MoveData"))
        {
            var m = UnityEditor.AssetDatabase.LoadAssetAtPath<MoveData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (m != null) assets[m.name] = m;
        }
#endif
        foreach (var name in rig.LabMoveNames.OrderBy(n => assets.ContainsKey(n) && assets[n].IsMagic ? 1 : 0).ThenBy(n => assets.ContainsKey(n) ? assets[n].requiredLevel : 99))
        {
            var e = new Entry { name = name, label = name };
            if (assets.TryGetValue(name, out var d))
            {
                e.data = d; e.label = string.IsNullOrEmpty(d.displayName) ? name : d.displayName;
                e.entry = d.entry; e.exit = d.exit; e.startup = d.startupFrames; e.active = d.activeFrames; e.recovery = d.recoveryFrames;
            }
            entries.Add(e);
        }
    }

    void SceneDecor()
    {
        var tex = new Texture2D(2, 2);
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        var sq = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        Line(sq, new Vector2(0, -0.02f), new Vector2(40, 0.04f), new Color(0.3f, 0.32f, 0.38f));      // ground
        Line(sq, new Vector2(0, 1.5f), new Vector2(0.015f, 3.4f), new Color(0.45f, 0.48f, 0.55f));    // centre line
        for (int i = -4; i <= 4; i++)
            Line(sq, new Vector2(i * 0.5f, 0.05f), new Vector2(0.012f, 0.1f), new Color(0.3f, 0.32f, 0.38f)); // 0.5 unit ticks
    }

    void Line(Sprite sq, Vector2 pos, Vector2 size, Color c)
    {
        var go = new GameObject("deco");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sq; sr.color = c; sr.sortingOrder = -10;
        go.transform.position = pos; go.transform.localScale = new Vector3(size.x, size.y, 1f);
    }

    // ---------------------------------------------------------------- playback

    Entry Cur => entries[sel];
    int Penalty => prev >= 0 && entries[prev].data != null && Cur.data != null ? entries[prev].data.TransitionPenalty(Cur.data) : 0;
    int StartupFrames => Cur.startup + Penalty;
    int TotalFrames => StartupFrames + Cur.active + Cur.recovery;

    string FromPose => prev >= 0 ? rig.LabStancePose(entries[prev].exit.ToString()) : rig.LabHasPose("combat_idle_a") ? "combat_idle_a" : "idle_a";
    string ExitPose => rig.LabStancePose(Cur.exit.ToString());

    MoveKeyData[] Keys => rig.LabKeys(Cur.name);   // null for moves made of windup + strike

    string PoseFor(Edit e)
    {
        rig.LabMoveAnim(Cur.name, out var windup, out var strike);
        switch (e)
        {
            case Edit.Windup:
                var keys = Keys;
                return keys != null ? keys[Mathf.Clamp(editKey, 0, keys.Length - 1)].pose : windup;
            case Edit.Strike: return strike;
            case Edit.Exit: return ExitPose;
            default: return FromPose;
        }
    }

    void Update()
    {
        if (entries.Count == 0) return;
        if (playing && edit == Edit.Playback)
        {
            frame += speed * 60f * Time.unscaledDeltaTime;
            if (frame > TotalFrames)
            {
                holdFrames += speed * 60f * Time.unscaledDeltaTime;
                frame = TotalFrames;
                if (holdFrames > 24f) { holdFrames = 0f; if (loop) frame = 0f; else playing = false; }
            }
        }
        rig.LabSpeed = playing ? speed : 1f;
        if (frame < lastFrame - 5f) rig.LabResetCloth();     // back to the start of the move
        lastFrame = frame;
        Evaluate();
    }
    float lastFrame;

    void Evaluate()
    {
        if (!rig.LabMoveAnim(Cur.name, out var windup, out var strike)) return;
        rig.LabTrail(false, Color.white, 1f);

        if (edit != Edit.Playback)
        {
            if (edit == Edit.Windup && Keys != null) { rig.LabShowKey(Cur.name, Mathf.Clamp(editKey, 0, Keys.Length - 1)); return; }
            var pose = PoseFor(edit);
            rig.LabShow(pose, pose, 0f);
            return;
        }

        int s = StartupFrames, a = Cur.active;
        Color tc = Cur.data != null && Cur.data.IsMagic ? Cur.data.vfxColor : new Color(0.9f, 0.95f, 1f);
        float pos = frame < s ? frame / Mathf.Max(1, s) : frame < s + a ? 1f + (frame - s) / Mathf.Max(1, a) : 2f + (frame - s - a) / Mathf.Max(1, Cur.recovery);
        if (Keys != null)
        {
            rig.LabShowKeyed(Cur.name, FromPose, ExitPose, pos);
            if (pos >= 1f && pos < 2.3f) rig.LabTrail(true, tc, 1f);
            return;
        }
        if (frame < s)
            rig.LabShow(FromPose, windup, AnyaRig.Smooth(frame / Mathf.Max(1, s)));
        else if (frame < s + a)
        {
            rig.LabShow(windup, strike, AnyaRig.EaseOut((frame - s) / Mathf.Max(1, a)), true);
            rig.LabTrail(true, tc, 1f);
        }
        else
        {
            float p = (frame - s - a) / Mathf.Max(1, Cur.recovery);
            rig.LabShow(strike, ExitPose, AnyaRig.Smooth(p));
            if (p < 0.3f) rig.LabTrail(true, tc, 1f);
        }
        rig.LabMoveTime(Cur.name, pos);
    }

    // ---------------------------------------------------------------- UI

    void Setup()
    {
        if (white == null) white = Texture2D.whiteTexture;
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white } };
        small = new GUIStyle(label) { fontSize = 12 };
        big = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold };
        button = new GUIStyle(GUI.skin.button) { fontSize = 13 };
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    static Color AffinityColor(int p) => p == 0 ? new Color(0.3f, 0.9f, 0.3f) : p <= 2 ? new Color(0.95f, 0.85f, 0.2f) : new Color(0.9f, 0.25f, 0.25f);

    void OnGUI()
    {
        if (entries.Count == 0) return;
        Setup();
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s;

        DrawMoves();
        DrawEditor(W);
        DrawBottom(W);

        if (Time.unscaledTime < toastUntil)
        {
            Fill(new Rect(W * 0.5f - 220f, 20f, 440f, 32f), new Color(0, 0, 0, 0.85f));
            GUI.Label(new Rect(W * 0.5f - 210f, 25f, 420f, 26f), toast, label);
        }
    }

    void Toast(string t) { toast = t; toastUntil = Time.unscaledTime + 2.5f; }

    // left: move list and chaining
    void DrawMoves()
    {
        Fill(new Rect(10, 10, 270, 600), new Color(0.05f, 0.06f, 0.12f, 0.88f));
        GUI.Label(new Rect(20, 14, 250, 26), "MOVES", big);
        GUILayout.BeginArea(new Rect(18, 44, 256, 330));
        scrollMoves = GUILayout.BeginScrollView(scrollMoves);
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = i == sel ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.65f, 0.85f);
            string tag = e.data != null && e.data.IsMagic ? "  (magic)" : "";
            if (GUILayout.Button(e.label + tag + "\n" + e.entry + " > " + e.exit + "   S" + e.startup + " A" + e.active + " R" + e.recovery, button, GUILayout.Height(40f)))
            {
                sel = i; frame = 0f; holdFrames = 0f;
            }
            GUI.backgroundColor = prevBg;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.Label(new Rect(20, 380, 250, 22), "Chain from (affinity test):", label);
        GUILayout.BeginArea(new Rect(18, 404, 256, 200));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("none", button, GUILayout.Width(52f))) { prev = -1; frame = 0f; }
        if (GUILayout.Button("< prev move", button)) { prev = prev <= 0 ? entries.Count - 1 : prev - 1; frame = 0f; }
        if (GUILayout.Button("next >", button, GUILayout.Width(60f))) { prev = (prev + 1) % entries.Count; frame = 0f; }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        string from = prev >= 0 ? entries[prev].label : "(idle)";
        GUI.Label(new Rect(20, 440, 250, 22), "Coming from: " + from, label);
        if (prev >= 0 && entries[prev].data != null && Cur.data != null)
        {
            int pen = Penalty;
            Fill(new Rect(20, 466, 14, 14), AffinityColor(pen));
            GUI.Label(new Rect(40, 462, 235, 22), pen == 0 ? "smooth link (no penalty)" : "+" + pen + " startup frames", label);
        }

        // which drawing of Anya to look at (only the views that have images) and with which face
        if (viewNames == null)
        {
            viewNames = rig.LabViewNames; viewNames.Insert(0, "auto");          // auto = what the game shows
            faceNames = new List<string>(rig.LabFaceNames); faceNames.InsertRange(0, new[] { "auto", "normal" });
        }
        GUI.Label(new Rect(20, 488, 250, 22), "View:", label);
        int v = Choose(508, viewNames, viewNames.IndexOf(rig.LabView));
        if (v >= 0) rig.LabView = v == 0 ? "" : viewNames[v];
        GUI.Label(new Rect(20, 546, 250, 22), "Face:", label);
        int f = Choose(566, faceNames, rig.LabFace == "" ? 1 : faceNames.IndexOf(rig.LabFace));
        if (f >= 0) rig.LabFace = f == 0 ? null : f == 1 ? "" : faceNames[f];
    }

    // One row of buttons; returns the one clicked, or -1. 'on' below 0 lights the first.
    int Choose(float y, List<string> names, int on)
    {
        int hit = -1; float w = 250f / names.Count;
        for (int i = 0; i < names.Count; i++)
        {
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = i == Mathf.Max(on, 0) ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.65f, 0.85f);
            if (GUI.Button(new Rect(20 + i * w, y, w - 2f, 28f), names[i], button)) hit = i;
            GUI.backgroundColor = prevBg;
        }
        return hit;
    }
    List<string> viewNames, faceNames;

    // right: pose editor with one slider per bone
    void DrawEditor(float W)
    {
        float x = W - 400f;
        Fill(new Rect(x, 10, 390, 600), new Color(0.05f, 0.06f, 0.12f, 0.88f));
        GUI.Label(new Rect(x + 10, 14, 360, 26), "POSE EDITOR", big);

        // a move made of keyframes has one tab per key instead of Windup and Strike
        var titles = new List<string> { "Playback" }; var tabs = new List<Edit> { Edit.Playback };
        int keyCount = Keys != null ? Keys.Length : 0;
        for (int k = 0; k < keyCount; k++) { titles.Add("Key " + (k + 1)); tabs.Add(Edit.Windup); }
        if (keyCount == 0) { titles.Add("Windup"); tabs.Add(Edit.Windup); titles.Add("Strike"); tabs.Add(Edit.Strike); }
        else if (edit == Edit.Strike) edit = Edit.Windup;
        titles.Add("Exit stance"); tabs.Add(Edit.Exit); titles.Add("From pose"); tabs.Add(Edit.From);
        int cur = edit == Edit.Windup && keyCount > 0 ? 1 + Mathf.Clamp(editKey, 0, keyCount - 1) : tabs.IndexOf(edit);
        float tabW = 380f / titles.Count;
        for (int i = 0; i < titles.Count; i++)
        {
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = cur == i ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.65f, 0.85f);
            if (GUI.Button(new Rect(x + 6 + i * tabW, 44f, tabW - 4f, 28f), titles[i], button)) { edit = tabs[i]; editKey = i - 1; if (edit != Edit.Playback) playing = false; }
            GUI.backgroundColor = prevBg;
        }

        if (edit == Edit.Playback)
        {
            GUI.Label(new Rect(x + 12, 84, 365, 120), "Pick Windup, Strike, Exit stance or From pose to edit that pose. " +
                      "The character shows the pose while you drag the sliders.\n\nStance poses are shared by every move that enters or exits that stance.", small);
            return;
        }

        string pose = PoseFor(edit);
        GUI.Label(new Rect(x + 12, 80, 365, 22), "Editing pose: " + pose, label);
        GUILayout.BeginArea(new Rect(x + 8, 104, 376, 440));
        scrollBones = GUILayout.BeginScrollView(scrollBones);
        for (int i = 0; i < boneNames.Length; i++)
        {
            float a = rig.LabGetAngle(pose, i);
            GUILayout.BeginHorizontal();
            GUILayout.Label(boneNames[i], small, GUILayout.Width(62f));
            float na = GUILayout.HorizontalSlider(a, -180f, 540f, GUILayout.Width(200f));
            string txt = GUILayout.TextField(Mathf.Round(na * 10f) / 10f + "", GUILayout.Width(56f));
            if (float.TryParse(txt, out float parsed)) na = parsed;
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(na, a)) { rig.LabSetAngle(pose, i, na); rig.LabPosesChanged(); dirty = true; }
        }
        var root = rig.LabGetRoot(pose);
        GUILayout.Space(6f);
        GUILayout.Label("Body offset (rig px)", small);
        GUILayout.BeginHorizontal();
        GUILayout.Label("x", small, GUILayout.Width(12f));
        float nx = GUILayout.HorizontalSlider(root.x, -80f, 80f, GUILayout.Width(150f));
        GUILayout.Label("y", small, GUILayout.Width(12f));
        float ny = GUILayout.HorizontalSlider(root.y, -80f, 80f, GUILayout.Width(150f));
        GUILayout.EndHorizontal();
        if (!Mathf.Approximately(nx, root.x) || !Mathf.Approximately(ny, root.y)) { rig.LabSetRoot(pose, new Vector2(nx, ny)); rig.LabPosesChanged(); dirty = true; }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.Label(new Rect(x + 12, 548, 365, 50), "Angles are absolute: 0 forward, 90 up, 180 back, 270 down. " +
                  "Values above 360 make a bone spin a full turn.", small);
    }

    // bottom: transport, speed, frame data, save
    void DrawBottom(float W)
    {
        float y = 626f;
        Fill(new Rect(10, y, W - 20f, 84f), new Color(0.05f, 0.06f, 0.12f, 0.88f));

        if (GUI.Button(new Rect(20, y + 8, 70, 28), playing ? "Pause" : "Play", button)) { edit = Edit.Playback; playing = !playing; if (playing && frame >= TotalFrames) frame = 0f; }
        if (GUI.Button(new Rect(96, y + 8, 40, 28), "|<", button)) { edit = Edit.Playback; frame = 0f; playing = false; }
        if (GUI.Button(new Rect(140, y + 8, 40, 28), "<", button)) { edit = Edit.Playback; playing = false; frame = Mathf.Max(0f, Mathf.Floor(frame) - 1f); }
        if (GUI.Button(new Rect(184, y + 8, 40, 28), ">", button)) { edit = Edit.Playback; playing = false; frame = Mathf.Min(TotalFrames, Mathf.Floor(frame) + 1f); }
        loop = GUI.Toggle(new Rect(232, y + 12, 60, 22), loop, " Loop");

        GUI.Label(new Rect(300, y + 10, 80, 22), "Speed", small);
        speed = GUI.HorizontalSlider(new Rect(344, y + 16, 140, 20), speed, 0.05f, 1f);
        GUI.Label(new Rect(490, y + 10, 60, 22), (speed * 100f).ToString("0") + "%", small);

        // timeline with phase colours
        float tx = 20f, tw = W - 40f - 330f, ty = y + 48f;
        int total = Mathf.Max(1, TotalFrames);
        float ws = StartupFrames / (float)total, wa = Cur.active / (float)total;
        Fill(new Rect(tx, ty, tw * ws, 18), new Color(0.35f, 0.5f, 0.9f, 0.9f));
        Fill(new Rect(tx + tw * ws, ty, tw * wa, 18), new Color(0.95f, 0.35f, 0.3f, 0.95f));
        Fill(new Rect(tx + tw * (ws + wa), ty, tw * (1f - ws - wa), 18), new Color(0.35f, 0.7f, 0.45f, 0.9f));
        float nf = GUI.HorizontalSlider(new Rect(tx, ty + 2, tw, 14), frame, 0f, total, GUIStyle.none, GUI.skin.horizontalSliderThumb);
        if (Mathf.Abs(nf - frame) > 0.001f && GUIUtility.hotControl != 0) { frame = nf; edit = Edit.Playback; playing = false; }
        float f = Mathf.Floor(frame);
        string phase = frame < StartupFrames ? "startup" : frame < StartupFrames + Cur.active ? "ACTIVE (hit)" : "recovery";
        GUI.Label(new Rect(tx, ty + 18, tw, 22), "frame " + f + " / " + total + "   -   " + phase +
                  "     (startup " + StartupFrames + (Penalty > 0 ? " incl. +" + Penalty + " affinity" : "") + ", active " + Cur.active + ", recovery " + Cur.recovery + ")", small);

        // save / reload
        float bx = W - 330f;
        GUI.enabled = dirty;
        if (GUI.Button(new Rect(bx, y + 8, 150, 30), dirty ? "Save changes" : "Saved", button)) Save();
        if (GUI.Button(new Rect(bx + 158, y + 8, 150, 30), "Discard changes", button)) Discard();
        GUI.enabled = true;
        GUI.Label(new Rect(bx, y + 44, 320, 36), "Writes Resources/Anya/anya_anim.json", small);
    }

    void Save()
    {
        try
        {
            File.WriteAllText(AnimPath, rig.LabExportJson());
            dirty = false;
            Toast("Saved to anya_anim.json");
        }
        catch (System.Exception e) { Toast("Could not save: " + e.Message); }
    }

    void Discard()
    {
        try
        {
            rig.LabReload(File.ReadAllText(AnimPath));
            dirty = false;
            Toast("Reloaded from anya_anim.json");
        }
        catch (System.Exception e) { Toast("Could not reload: " + e.Message); }
    }
}
