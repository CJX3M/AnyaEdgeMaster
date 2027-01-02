using System;
using System.Collections.Generic;
using UnityEngine;

// Anya's bone rig built at runtime from JSON (bones + sprite parts) and animated with poses.
//  - walking / idle play looping clips, one set for the city (relaxed, sword in its sheath) and one for combat (on guard, sword drawn)
//  - every sword move blends: previous pose -> windup (startup frames) -> strike (active frames) -> exit stance (recovery)
//    so a move with bad affinity to the previous one visibly has farther to travel, and its longer startup shows it
//  - hits, stun and death have their own clips
// The base images show Anya from the side; other views are swapped in per part (see SwapKey).
public class AnyaRig : MonoBehaviour
{
    public int sortingBase = 10;
    public float walkSpeedReference = 6f; // movement speed at which a walk clip without a stride plays at normal speed

    [Header("City / combat")]
    public float combatRange = 9f;        // a living enemy this close puts Anya on guard
    public float combatLinger = 3f;       // seconds on guard after the last threat, attack or hit
    public bool InCombat { get; private set; }
    float combatUntil = -1f, nextThreatScan;

    class PoseArr
    {
        public float[] a; public Vector2[] off; public float rx, ry;       // off: how far each joint is from its place
        public PoseArr(int n) { a = new float[n]; off = new Vector2[n]; }
        public void Set(PoseArr o) { Array.Copy(o.a, a, a.Length); Array.Copy(o.off, off, off.Length); rx = o.rx; ry = o.ry; }
        // By default every bone takes the SHORT way between two angles. With raw = true the numbers are blended as they are,
        // so a swing can go the long way round (or spin): the strike poses are written with the sweep direction already in them.
        public static void Lerp(PoseArr x, PoseArr y, float t, PoseArr o, bool raw = false)
        {
            for (int i = 0; i < o.a.Length; i++) o.a[i] = raw ? Mathf.Lerp(x.a[i], y.a[i], t) : x.a[i] + Mathf.DeltaAngle(x.a[i], y.a[i]) * t;
            for (int i = 0; i < o.off.Length; i++) o.off[i] = Vector2.Lerp(x.off[i], y.off[i], t);
            o.rx = Mathf.Lerp(x.rx, y.rx, t); o.ry = Mathf.Lerp(x.ry, y.ry, t);
        }
    }

    RigFile rig;
    AnimFile anim;
    float unit;
    Transform[] bones;
    int[] parent;
    Vector3[] setupPos;
    readonly Dictionary<string, Vector3[]> viewPos = new Dictionary<string, Vector3[]>();   // joint positions of the views that move them
    float[] absRest;
    readonly Dictionary<string, int> boneIndex = new Dictionary<string, int>();
    readonly Dictionary<string, PoseArr> poses = new Dictionary<string, PoseArr>();
    readonly Dictionary<string, ClipData> clips = new Dictionary<string, ClipData>();
    readonly Dictionary<string, MoveAnimData> moves = new Dictionary<string, MoveAnimData>();
    readonly Dictionary<string, string> stances = new Dictionary<string, string>();

    PoseArr current, from, scratch, scratch2;
    TrailRenderer trail;
    CombatController combat;
    Health health;
    Rigidbody2D rb;
    StatusEffects status;

    // One drawn part: its renderer, the images it can show per view, and (for hair / skirt) a small pendulum simulation.
    class PartRt
    {
        public string name, sprite;
        public Transform tr, img;
        public SpriteRenderer sr;
        public float baseAngle;
        public int baseOrder;
        public readonly Dictionary<string, Sprite> views = new Dictionary<string, Sprite>();
        public readonly Dictionary<string, Sprite> faces = new Dictionary<string, Sprite>();   // "view/face"
        public readonly Dictionary<string, int> orders = new Dictionary<string, int>();
        public string view = "", mode;
        public bool head;                        // moves with the neck
        public bool swordArm;                    // sword, sword hand and its arm
        public Placement home;
        public readonly Dictionary<string, Placement> places = new Dictionary<string, Placement>();
        public ClothRt cloth;
        // secondary motion
        public bool secondary; public float k, c, maxAngle, len;
        public Vector3 fp; public Vector3 x, v, lastRest; public bool simInit;
    }
    // Where a part and its image sit on the bone.
    struct Placement { public Vector3 pos, scale, img, freeEnd; public float angle, px, py, sw, sh; }
    string baseView = "front";
    readonly List<PartRt> partList = new List<PartRt>();
    SwapKey[] curSwaps; float curSwapV;
    FaceKey[] curFaces;
    const string HeadPart = "cabeza";
    readonly Dictionary<SwapKey[], SwapKey[]> sortedSwaps = new Dictionary<SwapKey[], SwapKey[]>();
    static readonly string[] DefaultViewNames = { "side", "back" };

    // sword smear (a fading crescent between the blade tip and a point on the blade)
    struct SmearSample { public Vector3 tip, root; public float time; }
    readonly List<SmearSample> smear = new List<SmearSample>();
    Transform swordTip, swordRoot;
    Mesh smearMesh; GameObject smearGo; MeshRenderer smearRenderer;
    Color smearColor = new Color(0.9f, 0.95f, 1f);
    float smearLife = 0.2f, smearPos = 1f;      // smearPos: how far into the move (0..3) the smear has been sampled
    Vector3 smearBody;                       // where her body was at that moment
    float bladeRootFrac = 0.45f;
    Vector3 bladePivot, bladeTipLocal;

    CombatController.Phase lastPhase;
    MoveData lastMove;
    float idleTime, walkTime, hurtLeft, deathTime;
    bool built;

    const float HurtLength = 0.4f;

    // ------------------------------------------------------------------ build

    void Awake()
    {
        combat = GetComponent<CombatController>();
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();
        status = GetComponent<StatusEffects>();

        var rigAsset = Resources.Load<TextAsset>("Anya/anya_rig");
        var animAsset = Resources.Load<TextAsset>("Anya/anya_anim");
        if (rigAsset == null || animAsset == null)
        {
            Debug.LogError("AnyaRig: Resources/Anya/anya_rig.json or anya_anim.json is missing (run tools/anya/build_painted.py).");
            enabled = false;
            return;
        }
        rig = JsonUtility.FromJson<RigFile>(rigAsset.text);
        anim = JsonUtility.FromJson<AnimFile>(animAsset.text);
        unit = rig.unit;
        if (!string.IsNullOrEmpty(rig.baseView)) baseView = rig.baseView;

        BuildBones();
        BuildParts();
        stats = GetComponent<CharacterStats>();
        if (stats != null) { stats.Changed += ShowWeapon; ShowWeapon(); }
        BuildPoses();

        foreach (var c in anim.clips) clips[c.name] = c;
        foreach (var m in anim.moves) moves[m.move] = m;
        foreach (var s in anim.stances) stances[s.stance] = s.pose;

        int n = bones.Length;
        current = new PoseArr(n); from = new PoseArr(n); scratch = new PoseArr(n); scratch2 = new PoseArr(n);
        current.Set(poses["idle_a"]);
        Apply(current);

        if (health != null)
        {
            health.Damaged += _ => { hurtLeft = HurtLength; combatUntil = Time.time + combatLinger; };
            health.Died += () => deathTime = 0f;
        }
        built = true;
    }

    void BuildBones()
    {
        var root = new GameObject("AnyaRig").transform;
        root.SetParent(transform, false);
        root.localScale = Vector3.one * rig.rigScale;

        int n = rig.bones.Length;
        bones = new Transform[n]; parent = new int[n]; setupPos = new Vector3[n]; absRest = new float[n];
        for (int i = 0; i < n; i++)
        {
            var b = rig.bones[i];
            boneIndex[b.name] = i;
            parent[i] = string.IsNullOrEmpty(b.parent) ? -1 : boneIndex[b.parent];
            var go = new GameObject(b.name);
            go.transform.SetParent(parent[i] < 0 ? root : bones[parent[i]], false);
            setupPos[i] = new Vector3(b.x * unit, b.y * unit, 0f);
            go.transform.localPosition = setupPos[i];
            absRest[i] = (parent[i] < 0 ? 0f : absRest[parent[i]]) + b.angle;
            bones[i] = go.transform;
        }
        if (rig.viewBones != null)
            foreach (var vb in rig.viewBones)
            {
                if (!boneIndex.TryGetValue(vb.bone, out int i) || i == 0) continue;     // bone 0 is moved by the poses
                if (!viewPos.TryGetValue(vb.view, out var pos)) viewPos[vb.view] = pos = (Vector3[])setupPos.Clone();
                pos[i] = new Vector3(vb.x * unit, vb.y * unit, 0f);
            }
    }

    void BuildParts()
    {
        foreach (var p in rig.parts)
        {
            var sprite = Resources.Load<Sprite>(p.sprite == "sword" ? "Anya/sword" : "Anya/Parts/" + p.sprite);
            if (sprite == null) { Debug.LogWarning("AnyaRig: missing sprite " + p.sprite); continue; }

            // The part sits at its pivot point; the image is offset so that the pivot lands on that point.
            var go = new GameObject(p.name).transform;
            go.SetParent(bones[boneIndex[p.bone]], false);
            go.localPosition = new Vector3(p.x * unit, p.y * unit, 0f);
            go.localRotation = Quaternion.Euler(0f, 0f, p.angle);
            go.localScale = new Vector3(p.sx, p.sy, 1f);

            float sw = p.w * unit, sh = p.h * unit;
            var img = new GameObject("img").transform;
            img.SetParent(go, false);
            img.localPosition = new Vector3((0.5f - p.px) * sw, (0.5f - p.py) * sh, 0f);
            var sr = img.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = p.tint != null && p.tint.Length >= 3 ? new Color(p.tint[0], p.tint[1], p.tint[2], 1f) : Color.white;
            sr.sortingOrder = sortingBase + p.order;

            var rt = new PartRt { name = p.name, sprite = p.sprite, tr = go, img = img, sr = sr, baseAngle = p.angle, baseOrder = sr.sortingOrder };
            rt.mode = p.mode;
            rt.head = p.bone == "neck";
            rt.swordArm = p.bone == "armN" || p.bone == "foreN" || p.bone == "handN";
            rt.home = Place(p.x, p.y, p.angle, p.sx, p.sy, p.px, p.py, p.w, p.h);
            rt.views[baseView] = sprite;
            if (p.sprite != "sword")
                foreach (var vn in rig.viewNames != null && rig.viewNames.Length > 0 ? rig.viewNames : DefaultViewNames)
                {
                    var alt = Resources.Load<Sprite>("Anya/Parts/" + p.sprite + "__" + vn);
                    if (alt == null) continue;
                    var vp = rig.views == null ? null : Array.Find(rig.views, q => q.part == p.name && q.view == vn);
                    if (vp != null) rt.places[vn] = Place(vp.x, vp.y, vp.angle, vp.sx, vp.sy, vp.px, vp.py, vp.w, vp.h);
                    else if (Mathf.Abs(alt.rect.width - sprite.rect.width) > 1f || Mathf.Abs(alt.rect.height - sprite.rect.height) > 1f)
                        Debug.LogWarning("AnyaRig: " + p.sprite + "__" + vn + " is " + alt.rect.size + " but the base image is " + sprite.rect.size + ". Use the same canvas size and pivot, or add the view to \"views\" in anya_rig.json, so the part does not jump.");
                    rt.views[vn] = alt;
                }
            if (p.name == HeadPart && rig.faceNames != null)
                foreach (var vn in new List<string>(rt.views.Keys))
                    foreach (var fn in rig.faceNames)
                    {
                        var mood = Resources.Load<Sprite>("Anya/Parts/" + p.sprite + (vn == baseView ? "" : "__" + vn) + "__" + fn);
                        if (mood != null) rt.faces[vn + "/" + fn] = mood;   // same canvas as the head of that view
                    }
            if (rig.viewOrders != null)
                foreach (var vo in rig.viewOrders) if (vo.part == p.name) rt.orders[vo.view] = sortingBase + vo.order;
            var cloth = rig.cloths == null ? null : Array.Find(rig.cloths, q => q.part == p.name);
            if (cloth != null) BuildCloth(rt, cloth); else SetupSecondary(rt, p);
            partList.Add(rt);

            if (p.name == rig.swordPart)
            {
                swordRt = rt;
                foreach (var z in new[] { "cerca", "lejos" })
                {
                    var alt = Resources.Load<Sprite>("Anya/Parts/" + p.sprite + "__z_" + z);
                    if (alt != null) rt.faces[z] = alt;      // same canvas as the sword
                }
                BuildTrail(img, sw, sh, p);
            }
        }
    }

    Placement Place(float x, float y, float angle, float sx, float sy, float px, float py, float w, float h)
    {
        float sw = w * unit, sh = h * unit;
        return new Placement
        {
            px = px, py = py, sw = sw, sh = sh,
            pos = new Vector3(x * unit, y * unit, 0f), scale = new Vector3(sx, sy, 1f), angle = angle,
            img = new Vector3((0.5f - px) * sw, (0.5f - py) * sh, 0f),
            freeEnd = new Vector3((0.5f - px) * sw, -py * sh, 0f)   // bottom centre of the image, measured from the pivot
        };
    }

    // ---- the sword she has equipped, in her hand and in its scabbard

    CharacterStats stats;
    SwordFile swordFile;
    string shownSword = "";                   // folder in Resources/Anya/Swords; empty = the sword of the rig file (Recruit Sword)
    static readonly string[] SwordSides = { "", "cerca", "lejos" };

    void ShowWeapon()
    {
        if (swordFile == null)
        {
            var json = Resources.Load<TextAsset>("Anya/anya_swords");
            swordFile = json != null ? JsonUtility.FromJson<SwordFile>(json.text) : new SwordFile();
            if (swordFile.swords == null) swordFile.swords = new SwordData[0];
        }
        // a weapon without drawings yet (Commander's Edge) looks like the one of the rank before
        SwordData data = null;
        for (int i = Mathf.Min(stats.weaponIndex, Gear.Weapons.Length - 1); i > 0 && data == null; i--)
            data = Array.Find(swordFile.swords, q => q.weapon == Gear.Weapons[i].name);
        WearSword(data);
    }

    void WearSword(SwordData data)
    {
        string folder = data != null ? data.folder : "";
        if (folder == shownSword || swordRt == null) return;
        string path = data != null ? "Anya/Swords/" + folder + "/" : "Anya/Parts/";
        foreach (var part in partList)
        {
            bool held = part == swordRt;
            if (!held && !part.sprite.StartsWith("vaina_")) continue;
            var p = Array.Find(rig.parts, q => q.name == part.name);
            var box = data == null ? new ImageBoxData { w = p.w, h = p.h, px = p.px, py = p.py } : held ? data.held : data.sheath;
            foreach (var side in held ? SwordSides : new[] { "" })
            {
                var sprite = Resources.Load<Sprite>(path + part.sprite + (side == "" ? "" : "__z_" + side));
                if (sprite == null) { Debug.LogWarning("AnyaRig: missing " + path + part.sprite + " " + side); continue; }
                var set = side == "" ? part.views : part.faces; string key = side == "" ? baseView : side;
                set[key] = sprite;
            }
            part.home = Place(p.x, p.y, p.angle, p.sx, p.sy, box.px, box.py, box.w, box.h);
            part.img.localPosition = part.home.img;
            part.sr.sprite = part.views[baseView];
            if (part.secondary) { part.fp = part.home.freeEnd; part.simInit = false; }
            if (!held) continue;
            bladePivot = new Vector3((box.px - 0.5f) * part.home.sw, (box.py - 0.5f) * part.home.sh, 0f);
            bladeTipLocal = new Vector3(((data != null ? data.tipX : rig.swordTipX) - 0.5f) * part.home.sw, ((data != null ? data.tipY : rig.swordTipY) - 0.5f) * part.home.sh, 0f);
            swordTip.localPosition = bladeTipLocal;
            SetBladeRoot(bladeRootFrac);
            bladeCurve = null; stab.Clear();
            if (data != null && data.curve != null && data.curve.Length >= 4)
            {
                bladeCurve = new Vector3[data.curve.Length / 2];
                for (int i = 0; i < bladeCurve.Length; i++) bladeCurve[i] = new Vector3((data.curve[i * 2] - 0.5f) * part.home.sw, (data.curve[i * 2 + 1] - 0.5f) * part.home.sh, 0f);
            }
            ClearSmear();
            if (trail != null) trail.Clear();
        }
        shownSword = folder;
        Resources.UnloadUnusedAssets();      // only the sword in use stays in memory
    }

    void BuildTrail(Transform img, float sw, float sh, RigPartData p)
    {
        var tip = new GameObject("swordTip").transform;
        tip.SetParent(img, false);
        // the painted sword points down in its image, so the tip comes from the rig file
        bool known = rig.swordTipX != 0f || rig.swordTipY != 0f;
        tip.localPosition = known ? new Vector3((rig.swordTipX - 0.5f) * sw, (rig.swordTipY - 0.5f) * sh, 0f)
                                  : new Vector3(0.5f * sw * 0.98f, (p.py - 0.5f) * sh, 0f);

        swordTip = tip;
        swordRoot = new GameObject("swordRoot").transform;
        swordRoot.SetParent(img, false);
        bladePivot = new Vector3((p.px - 0.5f) * sw, (p.py - 0.5f) * sh, 0f);
        bladeTipLocal = tip.localPosition;
        SetBladeRoot(bladeRootFrac);
        smearGo = new GameObject("AnyaSwordSmear");
        smearMesh = new Mesh { name = "smear" };
        smearMesh.MarkDynamic();
        smearGo.AddComponent<MeshFilter>().sharedMesh = smearMesh;
        var mr = smearGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        mr.sortingOrder = sortingBase + p.order + 4;
        smearRenderer = mr;

        trail = tip.gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.16f;
        trail.minVertexDistance = 0.02f;
        trail.widthMultiplier = 0.18f;
        trail.numCapVertices = 2;
        trail.emitting = false;
        trail.sortingOrder = sortingBase + p.order + 5;
        trail.material = new Material(Shader.Find("Sprites/Default"));
        trail.widthCurve = SwingWidth;
        SetTrailColor(new Color(0.9f, 0.95f, 1f));
    }

    static readonly AnimationCurve SwingWidth = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
    // A thrust: pointed at the tip of the blade, widest just behind it and thinner and thinner towards the back.
    static readonly AnimationCurve ThrustWidth = new AnimationCurve(new Keyframe(0f, 0f, 0f, 6f), new Keyframe(0.18f, 1f, 0f, 0f), new Keyframe(1f, 0f, -1.2f, 0f));
    bool thrustTrail;

    void SetTrailColor(Color c)
    {
        if (trail == null) return;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
    }

    void BuildPoses()
    {
        foreach (var p in anim.poses)
        {
            var pa = new PoseArr(bones.Length) { rx = p.rx, ry = p.ry };
            Array.Copy(absRest, pa.a, pa.a.Length);
            foreach (var b in p.bones) if (boneIndex.TryGetValue(b.b, out int i)) { pa.a[i] = b.a; pa.off[i] = new Vector2(b.x, b.y); }
            poses[p.name] = pa;
        }
    }

    void OnDestroy()
    {
        if (stats != null) stats.Changed -= ShowWeapon;
        if (smearGo != null) Destroy(smearGo);
        foreach (var part in partList) if (part.cloth != null) Destroy(part.cloth.mesh);
    }

    // ------------------------------------------------------------------ pose -> transforms

    void Apply(PoseArr p)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            float local = p.a[i] - (parent[i] < 0 ? 0f : p.a[parent[i]]);
            bones[i].localRotation = Quaternion.Euler(0f, 0f, local);
        }
        bones[0].localPosition = setupPos[0] + new Vector3(p.rx, p.ry, 0f) * unit;
    }

    public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }

    // Evaluates a clip into 'o'. Looping clips wrap, one-shot clips hold their last key.
    void EvalClip(string name, float time, PoseArr o)
    {
        var c = clips[name];
        float t = c.loop ? Mathf.Repeat(time, c.length) : Mathf.Min(time, c.length);
        var keys = c.keys;
        int k = 0;
        while (k < keys.Length - 2 && t >= keys[k + 1].t) k++;
        var k0 = keys[k]; var k1 = keys[Mathf.Min(k + 1, keys.Length - 1)];
        float span = k1.t - k0.t;
        float f = span <= 0f ? 1f : (t - k0.t) / span;
        if (!c.linear) f = Smooth(f);
        PoseArr.Lerp(poses[k0.pose], poses[k1.pose], f, o);
        curSwaps = c.swaps; curSwapV = t; curFaces = c.faces;
    }

    // ------------------------------------------------------------------ state

    void Update()
    {
        if (!built || LabMode) return;
        float dt = Time.deltaTime;
        curSwaps = null; curSwapV = 0f; curFaces = null;
        keyed = false;
        UpdateMode();
        if (health != null && health.Dead)
        {
            deathTime += dt;
            EvalClip("Death", deathTime, scratch);
            Smoothly(scratch, dt, 30f);
            Apply(current);
            SetTrail(false);
            return;
        }

        if (hurtLeft > 0f)
        {
            hurtLeft -= dt;
            EvalClip("Hurt", HurtLength - hurtLeft, scratch);
            Smoothly(scratch, dt, 40f);
            Apply(current);
            SetTrail(false);
            lastPhase = CombatController.Phase.Idle; lastMove = null;
            return;
        }

        if (status != null && status.Stunned)
        {
            idleTime += dt;
            EvalClip("Stunned", idleTime, scratch);
            Smoothly(scratch, dt, 12f);
            Apply(current);
            SetTrail(false);
            return;
        }

        if (combat != null && combat.Busy && combat.current != null)
        {
            CombatPose(dt);
        }
        else
        {
            lastPhase = CombatController.Phase.Idle; lastMove = null;
            SetTrail(false);
            float speed = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
            string clip = ModeClip(speed > 0.3f ? "Walk" : "Idle");
            if (speed > RunFrom && clip == "CombatWalk" && clips.ContainsKey("CombatRun")) clip = "CombatRun";
            bool back = clipFrame != Time.frameCount - 1; clipFrame = Time.frameCount;     // back from a move, a hit...
            if (clip != shownClip || back)
            {
                if (speed > 0.3f && (!walking || back || clip == "CombatRun")) walkTime = 0f;     // they begin with a foot already lifting
                stopping = walking && !back && speed <= 0.3f; if (stopping) BeginStop(clip);
                shownClip = clip; clipAge = 0f; walking = speed > 0.3f;
            }
            clipAge += dt;
            if (walking)
            {
                string walk = clip;
                float stride = clips[walk].stride * Mathf.Abs(transform.lossyScale.x);
                walkTime += dt * (stride > 0f ? speed * clips[walk].length / stride : Mathf.Clamp(speed / walkSpeedReference, 0.5f, 1.5f));
                EvalClip(walk, walkTime, scratch);
            }
            else
            {
                idleTime += dt;
                EvalClip(clip, idleTime, scratch);
            }
            if (stopping && !walking && clipAge < StopTime) { StopStep(scratch, clipAge); Apply(current); return; }
            // Blend from what she was doing, then follow the clip exactly: if the pose always ran late, the feet would slide on landing.
            Smoothly(scratch, dt, 14f, Smooth(clipAge / 0.3f));
        }

        Apply(current);
    }

    // On guard while there is something to fight: a living enemy nearby, an attack in progress or a recent hit.
    void UpdateMode()
    {
        if (health != null && health.Dead) return;   // stays as she fell, sword in hand
        if (combat != null && combat.Busy) combatUntil = Time.time + combatLinger;
        if (Time.time >= nextThreatScan)
        {
            nextThreatScan = Time.time + 0.25f;
            foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            {
                if (Mathf.Abs(e.transform.position.x - transform.position.x) > combatRange) continue;
                var h = e.GetComponent<Health>();
                if (h != null && h.Dead) continue;
                combatUntil = Time.time + combatLinger;
                break;
            }
        }
        InCombat = Time.time < combatUntil;
    }

    string shownClip; float clipAge; int clipFrame = -1; bool walking;            // the walk or idle on show, and for how long

    const float RunFrom = 2f;                     // on guard she runs from this speed on

    // Stopping in the middle of a stride: she brings one foot home and then the other, instead of dragging both.
    const float StopTime = 0.36f, StopFoot = 0.2f;
    static readonly string[][] Legs = { new[] { "thighN", "shinN", "footN" }, new[] { "thighF", "shinF", "footF" } };
    bool stopping; PoseArr stopFrom; readonly float[] stopLift = new float[2]; int stopFirst;

    void BeginStop(string idle)
    {
        if (stopFrom == null) stopFrom = new PoseArr(bones.Length);
        stopFrom.Set(current);
        var home = poses[clips[idle].keys[0].pose];
        for (int l = 0; l < 2; l++)
        {
            int foot = boneIndex[Legs[l][2]];
            stopLift[l] = Mathf.Clamp01(Mathf.Abs(BoneX(foot, stopFrom, setupPos) - BoneX(foot, home, setupPos)) / 0.3f);
        }
        stopFirst = stopLift[0] >= stopLift[1] ? 0 : 1;
    }

    void StopStep(PoseArr target, float t)
    {
        PoseArr.Lerp(stopFrom, target, Smooth(t / StopTime), current);
        for (int l = 0; l < 2; l++)
        {
            float p = Mathf.Clamp01((l == stopFirst ? t : t - (StopTime - StopFoot)) / StopFoot), lift = Mathf.Sin(Mathf.PI * p) * stopLift[l];
            for (int k = 0; k < 3; k++)
            {
                int b = boneIndex[Legs[l][k]];
                current.a[b] = stopFrom.a[b] + Mathf.DeltaAngle(stopFrom.a[b], target.a[b]) * Smooth(p) + lift * (k == 0 ? 20f : k == 1 ? -30f : -10f);
            }
        }
    }

    string ModeClip(string clip) => InCombat && clips.ContainsKey("Combat" + clip) ? "Combat" + clip : clip;

    void Smoothly(PoseArr target, float dt, float rate, float least = 0f)
    {
        PoseArr.Lerp(current, target, Mathf.Max(least, 1f - Mathf.Exp(-rate * dt)), scratch2);
        current.Set(scratch2);
    }

    void CombatPose(float dt)
    {
        var move = combat.current;
        var phase = combat.phase;
        idleTime = 0f;                                       // afterwards the guard starts from the pose in which the moves end
        moves.TryGetValue(move.name, out var ma);

        // A new phase or move starts: remember the pose we are leaving, and set up the trail.
        if (phase != lastPhase || move != lastMove)
        {
            if (phase == CombatController.Phase.Startup) from.Set(current);
            if (move != lastMove)
            {
                float width = ma != null ? ma.trail : 1f;
                trail?.Clear(); stab.Clear();
                ClearSmear();
                thrustTrail = ma != null && ma.line;
                if (trail != null) { trail.widthCurve = thrustTrail ? ThrustWidth : SwingWidth; trail.widthMultiplier = (thrustTrail ? 0.085f : 0.18f) * width; }
                smearColor = move.IsMagic ? move.vfxColor : new Color(0.9f, 0.95f, 1f);
                SetTrailColor(smearColor);
                SetBladeRoot(Mathf.Lerp(0.8f, 0.2f, Mathf.Clamp01(width / 1.4f)));
            }
            lastPhase = phase; lastMove = move;
            if (phase == CombatController.Phase.Startup) smearPos = 1f;
        }

        GetMovePoses(move, out var windup, out var strike, out var exit);
        if (BackToGuard(ma)) exit = poses["combat_idle_a"];
        float p = combat.PhaseProgress;

        // The sword smear is sampled finer than the frame rate, so a 3-frame swing still draws a smooth arc. She also moves during the frame:
        // each sample is taken from the point between her last position and this one, or the arc would break into one piece per frame.
        bool casts = ma != null && !string.IsNullOrEmpty(ma.castBone);
        bool thrust = ma != null && ma.line;
        float pos = PhaseStart(phase) + p;
        if (phase != CombatController.Phase.Startup && smearPos < 2.3f && swordTip != null && !casts && !thrust)
        {
            float to = Mathf.Min(pos, 2.3f);
            int n = Mathf.Clamp(Mathf.CeilToInt((to - smearPos) * 40f), 1, 16);
            slideShoulders = true;                                   // no step in the arc where the drawing changes
            for (int k = 1; k <= n; k++)
            {
                float f = k / (float)n, q = Mathf.Lerp(smearPos, to, f);
                bool active = q < 2f;
                EvalCombat(active ? CombatController.Phase.Active : CombatController.Phase.Recovery, active ? q - 1f : q - 2f, windup, strike, exit, ma, scratch);
                Apply(scratch);
                AddSmear(Time.time - dt * (1f - f), Vector3.Lerp(smearBody, transform.position, f) - transform.position);
            }
            slideShoulders = false; smearPos = Mathf.Max(smearPos, to);
        }
        smearBody = transform.position;

        EvalCombat(phase, p, windup, strike, exit, ma, current);
        if (casts && phase == CombatController.Phase.Startup && Time.time >= nextGather)
        {
            nextGather = Time.time + 0.02f; Apply(current);
            HitFx.Gather(Palm(boneIndex[ma.castBone]), move.vfxColor, p);
        }
        // The trail takes one point per frame, which draws corners in a fast swing: moves made of keys only leave the smear, except thrusts (a straight line).
        SetTrail((!IsKeyed(ma) || ma.line) && (phase == CombatController.Phase.Active || (phase == CombatController.Phase.Recovery && p < 0.3f)));

        // Sprite swaps: position on the move's own timeline (Startup = 0..1, Active = 1..2, Recovery = 2..3).
        SetSwaps(ma, PhaseStart(phase) + p);
    }

    static int PhaseStart(CombatController.Phase phase) => phase == CombatController.Phase.Startup ? 0 : phase == CombatController.Phase.Active ? 1 : 2;

    // Magic is drawn from the side: in its recovery she goes back to the guard, and turns to it once the arm is down.
    const float GuardTurn = 0.6f;
    SwapKey[] guardSwaps;
    bool BackToGuard(MoveAnimData ma) => !LabMode && !IsKeyed(ma) && combat != null && combat.current != null && combat.current.IsMagic
        && anim.guard != null && !string.IsNullOrEmpty(anim.guard.view) && poses.ContainsKey("combat_idle_a");

    // Views and faces of a move at 'pos' (0..3).
    void SetSwaps(MoveAnimData ma, float pos)
    {
        curSwapV = pos;
        curSwaps = ma != null ? ma.swaps : null;
        curFaces = ma != null && ma.faces != null && ma.faces.Length > 0 ? ma.faces : anim.moveFaces;
        if (BackToGuard(ma) && (curSwaps == null || curSwaps.Length == 0))
        {
            if (guardSwaps == null) { var l = new List<SwapKey>(); AddViews(l, Guard(), 2f + GuardTurn); guardSwaps = l.ToArray(); }
            curSwaps = guardSwaps;
        }
        if (!IsKeyed(ma)) return;
        var km = Keyed(ma, LabMode ? null : ChainKey());
        if (curSwaps == null || curSwaps.Length == 0) curSwaps = km.swaps;
        if (km.faces != null) curFaces = km.faces;
    }

    // The pose of a sword move at one moment: blend between the key poses plus the body feel
    // (pull back, lunge, lean, follow-through) from the move's data.
    void EvalCombat(CombatController.Phase phase, float p, PoseArr windup, PoseArr strike, PoseArr exit, MoveAnimData ma, PoseArr o)
    {
        if (IsKeyed(ma)) { EvalKeyed(Keyed(ma, ChainKey()), PhaseStart(phase) + p, from, exit, o); return; }
        float lunge = ma != null ? ma.lunge : 0f, lean = ma != null ? ma.lean : 0f, follow = ma != null ? ma.follow : 0f;
        float shift, tilt; // forward body shift, torso lean (+ = back)
        switch (phase)
        {
            case CombatController.Phase.Startup:
                PoseArr.Lerp(from, windup, Smooth(p), o);                                  // wind-up (longer when affinity is poor)
                shift = -lunge * 0.6f * Smooth(p); tilt = lean * 0.6f * Smooth(p); break;
            case CombatController.Phase.Active:
                PoseArr.Lerp(windup, strike, EaseOut(p), o, true);                          // the swing keeps its direction (cw / ccw / spin)
                shift = Mathf.Lerp(-lunge * 0.6f, lunge, EaseOut(p)); tilt = Mathf.Lerp(lean * 0.6f, -lean, EaseOut(p)); break;
            default:
            {
                // recovery: starts by carrying on past the strike a little, then settles into the exit stance
                float r = Smooth(p) - follow * Mathf.Sin(Mathf.PI * Mathf.Min(p / 0.4f, 1f));
                PoseArr.Lerp(strike, exit, r, o);
                shift = lunge * (1f - Smooth(p)); tilt = -lean * (1f - Smooth(p)); break;
            }
        }
        o.rx += shift;
        o.a[0] += tilt; // spine and neck lean; the arms keep their own angles, so the sword path is untouched
        int neck = boneIndex["neck"];
        o.a[neck] += tilt * 0.5f;
    }

    void GetMovePoses(MoveData move, out PoseArr windup, out PoseArr strike, out PoseArr exit)
    {
        exit = poses[stances[move.exit.ToString()]];
        if (moves.TryGetValue(move.name, out var ma) && !string.IsNullOrEmpty(ma.windup) && !string.IsNullOrEmpty(ma.strike) && poses.ContainsKey(ma.windup) && poses.ContainsKey(ma.strike))
        {
            windup = poses[ma.windup]; strike = poses[ma.strike];
            return;
        }
        // Unknown move: wind up in its entry stance and strike into its exit stance.
        windup = poses[stances[move.entry.ToString()]];
        strike = exit;
    }

    // ------------------------------------------------------------------ moves made of keyframes (MoveAnimData.keys)

    class KeyedMove
    {
        public MoveKeyData[] keys; public float[] pos; public PoseArr[] pose; public Vector3[][] joints;
        public SwapKey[] swaps; public FaceKey[] faces; public bool steps; public PoseArr start;   // start: only when it follows another hit
        public readonly Dictionary<PoseArr, float[]> travel = new Dictionary<PoseArr, float[]>();   // per exit stance
    }
    readonly Dictionary<MoveAnimData, KeyedMove> keyedMoves = new Dictionary<MoveAnimData, KeyedMove>();
    readonly Dictionary<(MoveAnimData, MoveKeyData), KeyedMove> chainedMoves = new Dictionary<(MoveAnimData, MoveKeyData), KeyedMove>();   // same, starting from a key of another move
    PartRt swordRt;
    bool keyed, keyedShown;                                  // the pose of this frame comes from a keyed move / it changed joints or sword
    float bladeLen = 1f; string bladeTip = ""; bool armBehind, headFront;
    Vector3[] mixJoints, mixTravel; bool slideShoulders;
    const int TravelSteps = 90;

    static bool IsKeyed(MoveAnimData ma) => ma != null && ma.keys != null && ma.keys.Length > 0;
    static float Blade(MoveKeyData k) => k.blade > 0f ? k.blade : 1f;

    // Parts that turn with the head and with the body.
    string[] headParts, bodyParts;
    string[] HeadParts { get { SplitParts(); return headParts; } }
    string[] BodyParts { get { SplitParts(); return bodyParts; } }
    void SplitParts()
    {
        if (headParts != null) return;
        var h = new List<string>(); var b = new List<string>();
        foreach (var p in rig.parts) (p.bone == "neck" ? h : b).Add(p.name);
        headParts = h.ToArray(); bodyParts = b.ToArray();
    }

    const string LeftHand = "mano_puno_lejos";

    // The drawings one key asks for: body, head, the parts that stay in side view and the left hand. No part is in two of the lists.
    void AddViews(List<SwapKey> swaps, MoveKeyData k, float t)
    {
        string view = string.IsNullOrEmpty(k.view) ? baseView : k.view;
        bool some = k.sideParts != null && k.sideParts.Length > 0, hand = !string.IsNullOrEmpty(k.leftHand);
        var body = some || hand ? Array.FindAll(BodyParts, p => !(some && Array.IndexOf(k.sideParts, p) >= 0) && !(hand && p == LeftHand)) : BodyParts;
        if (hand) swaps.Add(new SwapKey { t = t, view = k.leftHand, only = new[] { LeftHand } });
        swaps.Add(new SwapKey { t = t, view = view, only = body });
        swaps.Add(new SwapKey { t = t, view = string.IsNullOrEmpty(k.headView) ? view : k.headView, only = HeadParts });
        if (some) swaps.Add(new SwapKey { t = t, view = baseView, only = Array.FindAll(BodyParts, p => Array.IndexOf(k.sideParts, p) >= 0 && !(hand && p == LeftHand)) });
    }

    // The combat stance as a key: what she looks like before the first key and after the last one.
    MoveKeyData Guard() => anim.guard == null ? new MoveKeyData() : new MoveKeyData { view = anim.guard.view, headView = anim.guard.headView, sideParts = anim.guard.sideParts };

    // The key of the previous hit that the current move starts from (see MoveData.chainFrame); null = it starts from a stance.
    MoveKeyData ChainKey()
    {
        var prev = combat != null ? combat.chainedFrom : null;
        if (prev == null || !moves.TryGetValue(prev.name, out var ma) || !IsKeyed(ma)) return null;
        var km = Keyed(ma); float pos = 2f + prev.chainFrame / (float)Mathf.Max(1, prev.recoveryFrames); MoveKeyData key = null;
        for (int i = 1; i < km.keys.Length && km.pos[i] <= pos + 0.001f; i++) if (km.pose[i] != null) key = km.keys[i];
        return key;
    }

    // entry: the key of another move this one starts from, so the drawing, joints and sword of that key do not jump.
    KeyedMove Keyed(MoveAnimData ma, MoveKeyData entry = null)
    {
        KeyedMove km;
        if (entry == null ? keyedMoves.TryGetValue(ma, out km) : chainedMoves.TryGetValue((ma, entry), out km)) return km;
        var list = new List<MoveKeyData>();
        foreach (var k in ma.keys)
            if (poses.ContainsKey(k.pose ?? "")) list.Add(k); else Debug.LogWarning("AnyaRig: " + ma.move + " uses the unknown pose " + k.pose);
        list.Sort((a, b) => KeyTime(a.phase, a.t).CompareTo(KeyTime(b.phase, b.t)));
        bool ownEnd = list.Count > 0 && KeyTime(list[list.Count - 1].phase, list[list.Count - 1].t) > 2.999f;
        int n = list.Count + (ownEnd ? 1 : 2);               // plus the pose it starts from and, if the keys do not reach the end, the exit stance
        km = new KeyedMove { keys = new MoveKeyData[n], pos = new float[n], pose = new PoseArr[n], joints = new Vector3[n][] };
        bool anyFace = false;
        for (int i = 0; i < n; i++)
        {
            bool inner = i > 0 && i <= list.Count;
            var k = inner ? list[i - 1] : i == 0 && entry != null ? entry : Guard();
            if (!inner && i > 0 && list.Count > 0) k.plant = list[list.Count - 1].plant;    // she stands up over the same foot
            km.keys[i] = k; km.pos[i] = i == 0 ? 0f : inner ? KeyTime(k.phase, k.t) : 3f;
            if (inner) km.pose[i] = poses[k.pose];
            km.joints[i] = !string.IsNullOrEmpty(k.view) && viewPos.TryGetValue(k.view, out var j) ? j : setupPos;
            if (i > 0 || entry == null) { anyFace |= !string.IsNullOrEmpty(k.face); km.steps |= !string.IsNullOrEmpty(k.plant); }
        }
        var swaps = new List<SwapKey>(); var faces = new FaceKey[n - 1];
        AddViews(swaps, km.keys[0], 0f);
        for (int i = 1; i < n; i++)
        {
            float half = Half(km, i - 1);
            AddViews(swaps, km.keys[i], half);
            faces[i - 1] = new FaceKey { t = i == 1 ? 0f : half, face = km.keys[i].face };
        }
        km.swaps = swaps.ToArray();
        if (anyFace) km.faces = faces;
        km.start = entry != null ? poses[entry.pose] : null;
        if (entry == null) keyedMoves[ma] = km; else chainedMoves[(ma, entry)] = km;
        return km;
    }

    // Segment of the move at 'pos' and how far it is into it, already eased.
    static int Segment(KeyedMove km, float pos, out float f)
    {
        int i = 0;
        while (i < km.pos.Length - 2 && pos >= km.pos[i + 1]) i++;
        float span = km.pos[i + 1] - km.pos[i];
        f = span <= 0f ? 1f : Mathf.Clamp01((pos - km.pos[i]) / span);
        switch (km.keys[i + 1].ease)
        {
            case "in": f *= f; break;
            case "out": f = EaseOut(f); break;
            case "linear": break;
            default: f = Smooth(f); break;
        }
        return i;
    }

    static float Half(KeyedMove km, int i) => (km.pos[i] + km.pos[i + 1]) * 0.5f;     // when the drawing changes on the way from key i to the next

    void MixKeyed(KeyedMove km, float pos, PoseArr start, PoseArr exit, PoseArr o, ref Vector3[] joints, out int i, out float f)
    {
        i = Segment(km, pos, out f);
        PoseArr.Lerp(i == 0 ? start : km.pose[i], km.pose[i + 1] ?? exit, f, o, km.keys[i + 1].raw);
        if (joints == null) joints = new Vector3[bones.Length];
        // Hips and legs slide from one view to the next; shoulders and neck jump together with the drawing of the torso, or the arm would leave its socket.
        var drawn = km.joints[pos < Half(km, i) ? i : i + 1]; int hips = boneIndex["hips"];
        for (int b = 0; b < joints.Length; b++) joints[b] = !slideShoulders && parent[b] == 0 && b != hips ? drawn[b] : Vector3.Lerp(km.joints[i][b], km.joints[i + 1][b], f);
    }

    void EvalKeyed(KeyedMove km, float pos, PoseArr start, PoseArr exit, PoseArr o)
    {
        MixKeyed(km, pos, start, exit, o, ref mixJoints, out int i, out float f);
        var a = km.keys[i]; var b = km.keys[i + 1]; var near = f < 0.5f ? a : b;
        keyed = true;
        for (int q = 1; q < bones.Length; q++) bones[q].localPosition = mixJoints[q] + (Vector3)(o.off[q] * unit);
        var drawn = pos < Half(km, i) ? a : b;                    // what goes in front changes together with the drawing
        ShowBlade(Mathf.Lerp(Blade(a), Blade(b), f), near.tip, drawn.armBehind);
        headFront = drawn.headFront;
    }

    void ShowBlade(float len, string tip, bool behind)
    {
        bladeLen = len; bladeTip = tip; armBehind = behind; headFront = false;
        if (swordRt == null) return;
        var axis = bladeTipLocal - bladePivot; var s = swordRt.home.scale;
        if (Mathf.Abs(axis.y) > Mathf.Abs(axis.x)) s.y *= len; else s.x *= len;
        swordRt.tr.localScale = s;
    }

    // Distance (world units, always forward positive) she has covered at 'pos', so that the planted foot keeps its spot.
    float Travel(KeyedMove km, PoseArr exit, float pos)
    {
        if (!km.steps) return 0f;
        if (!km.travel.TryGetValue(exit, out var table))
        {
            table = new float[TravelSteps + 1];
            var start = km.start ?? poses[poses.ContainsKey("combat_idle_a") ? "combat_idle_a" : "idle_a"]; var p = new PoseArr(bones.Length);
            int lastFoot = -1; float lastX = 0f;
            for (int k = 0; k <= TravelSteps; k++)
            {
                MixKeyed(km, 3f * k / TravelSteps, start, exit, p, ref mixTravel, out int i, out _);
                string plant = km.keys[i + 1].plant;
                int foot = !string.IsNullOrEmpty(plant) && boneIndex.TryGetValue(plant, out int fi) ? fi : -1;
                float gone = k > 0 ? table[k - 1] : 0f;
                if (foot >= 0)
                {
                    float x = BoneX(foot, p, mixTravel);
                    if (foot == lastFoot) gone -= x - lastX;
                    lastX = x;
                }
                lastFoot = foot; table[k] = gone;
            }
            km.travel[exit] = table;
        }
        float at = Mathf.Clamp01(pos / 3f) * TravelSteps; int n = Mathf.Min((int)at, TravelSteps - 1);
        return Mathf.Lerp(table[n], table[n + 1], at - n) * rig.rigScale * Mathf.Abs(transform.lossyScale.x);
    }

    float BoneX(int bone, PoseArr p, Vector3[] joints)
    {
        float x = 0f;
        for (int b = bone; parent[b] >= 0; b = parent[b])
        {
            float r = p.a[parent[b]] * Mathf.Deg2Rad;
            var j = (Vector2)joints[b] + p.off[b] * unit;
            x += j.x * Mathf.Cos(r) - j.y * Mathf.Sin(r);
        }
        return x + setupPos[0].x + p.rx * unit;
    }

    float nextGather;
    Vector3 Palm(int hand) => bones[hand].TransformPoint(new Vector3(0.24f, -0.1f, 0f));   // just in front of the open hand

    // Where the magic being cast comes out: the palm of the hand at the start of the active frames. False = the move is not cast with a hand.
    public bool CastPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (!built || combat == null || combat.current == null || !moves.TryGetValue(combat.current.name, out var ma) || !IsKeyed(ma)
            || string.IsNullOrEmpty(ma.castBone) || !boneIndex.TryGetValue(ma.castBone, out int hand)) return false;
        EvalKeyed(Keyed(ma, ChainKey()), 1f, from, poses[stances[combat.current.exit.ToString()]], scratch);
        Apply(scratch); point = Palm(hand);                  // the next Update puts her back in the pose of the frame
        return true;
    }

    MoveData stepMove; float stepPos, stepDone;

    // For PlayerController, once per physics step: how far the current move carries her in this step. False = the move has no planted foot.
    public bool MoveStep(out float dx)
    {
        dx = 0f;
        if (!built || combat == null || combat.current == null || !moves.TryGetValue(combat.current.name, out var ma) || !IsKeyed(ma)) { stepMove = null; return false; }
        var km = Keyed(ma, ChainKey());
        if (!km.steps) { stepMove = null; return false; }
        float pos = PhaseStart(combat.phase) + combat.PhaseProgress;
        if (stepMove != combat.current || pos < stepPos) stepDone = 0f;
        float now = Travel(km, poses[stances[combat.current.exit.ToString()]], pos);
        dx = now - stepDone;
        stepMove = combat.current; stepPos = pos; stepDone = now;
        return true;
    }

    void SetTrail(bool on)
    {
        stabbing = on && thrustTrail && bladeCurve != null;
        if (trail != null) trail.emitting = on && !stabbing;
    }

    // ------------------------------------------------------------------ sprite swaps (views)

    SwapKey[] Sorted(SwapKey[] keys)
    {
        if (sortedSwaps.TryGetValue(keys, out var sorted)) return sorted;
        sorted = (SwapKey[])keys.Clone();
        Array.Sort(sorted, (a, b) => SwapTime(a).CompareTo(SwapTime(b)));
        sortedSwaps[keys] = sorted;
        return sorted;
    }

    static float SwapTime(SwapKey k) => KeyTime(k.phase, k.t);
    static float KeyTime(string phase, float t)
    {
        if (string.IsNullOrEmpty(phase)) return t;                 // clips: seconds
        int ph = phase == "Active" ? 1 : phase == "Recovery" ? 2 : 0; // moves: phase + progress
        return ph + t;
    }

    // The expression the face keys have reached; empty = the normal face.
    string CurrentFace()
    {
        if (LabMode && LabFace != null) return LabFace;
        string face = ""; float best = float.NegativeInfinity;
        if (curFaces != null)
            foreach (var k in curFaces)
            {
                float t = KeyTime(k.phase, k.t);
                if (t <= curSwapV && t >= best) { best = t; face = k.face; }
            }
        return face;
    }

    // Shows, for every part, the image of the view the swap keys have reached (keys only matter up to 'v').
    void ApplyViews()
    {
        bool fixedView = LabMode && !string.IsNullOrEmpty(LabView);
        foreach (var part in partList) part.view = fixedView ? LabView : baseView;
        if (curSwaps != null && !fixedView)
            foreach (var key in Sorted(curSwaps))
            {
                if (SwapTime(key) > curSwapV) break;
                foreach (var part in partList)
                    if (key.only == null || key.only.Length == 0 || Array.IndexOf(key.only, part.name) >= 0 || Array.IndexOf(key.only, part.sprite) >= 0)
                        part.view = key.view;
            }
        ApplyJoints();
        string face = CurrentFace();
        foreach (var part in partList)
        {
            if (!part.views.TryGetValue(part.view, out var spr)) spr = part.views[baseView];   // no image for that view: keep the base one
            if (part.name == HeadPart && !string.IsNullOrEmpty(face) && part.faces.TryGetValue(part.view + "/" + face, out var mood)) spr = mood;
            if (part == swordRt && !string.IsNullOrEmpty(bladeTip) && part.faces.TryGetValue(bladeTip, out var turned)) spr = turned;
            if (part.sr.sprite != spr) part.sr.sprite = spr;
            int order = part.orders.TryGetValue(part.view, out var o) ? o : part.baseOrder;
            if (headFront && part.head) order += 110;
            if (armBehind && part.swordArm) order = Behind(part.baseOrder);
            if (part.sr.sortingOrder != order) part.sr.sortingOrder = order;
            bool show = string.IsNullOrEmpty(part.mode) || part.mode == (InCombat || LabMode ? "combat" : "city");
            if (part.cloth != null)
            {
                part.cloth.renderer.enabled = show; part.cloth.renderer.sortingOrder = order;
                show = false;                                // the mesh is drawn instead of the sprite
            }
            if (part.sr.enabled != show) part.sr.enabled = show;
            if (part.places.Count > 0)
            {
                if (!part.places.TryGetValue(part.view, out var pl)) pl = part.home;
                part.tr.localPosition = pl.pos; part.tr.localScale = pl.scale; part.img.localPosition = pl.img;
                part.baseAngle = pl.angle; part.fp = pl.freeEnd;
                if (!part.secondary) part.tr.localRotation = Quaternion.Euler(0f, 0f, pl.angle);
            }
        }
    }

    // Draw order of the sword arm behind the body: above the far arm (30), below the scabbard (40), same order among its parts.
    int Behind(int order) => sortingBase + 31 + Mathf.Clamp((order - sortingBase - 230) / 10, 0, 8);

    // Shoulders, neck and hips follow the view of the torso.
    void ApplyJoints()
    {
        if (keyed) keyedShown = true;
        else if (keyedShown) { keyedShown = false; ShowBlade(1f, "", false); }
        if (swordRt != null && smearRenderer != null)
        {
            int o = armBehind ? Behind(swordRt.baseOrder) : swordRt.baseOrder + 4;
            smearRenderer.sortingOrder = o; if (trail != null) trail.sortingOrder = thrustTrail ? swordRt.baseOrder - 1 : armBehind ? o : o + 1;     // a thrust runs along the blade: under it
        }
        if (keyed) return;                                   // EvalKeyed already placed them
        var torso = partList.Find(q => q.name == "torso");
        if (torso == null || !torso.views.ContainsKey(torso.view) || !viewPos.TryGetValue(torso.view, out var pos)) pos = setupPos;
        for (int i = 1; i < bones.Length; i++) bones[i].localPosition = pos[i] + (Vector3)(current.off[i] * unit);
    }

    // ------------------------------------------------------------------ secondary motion (hair, skirt)

    // Hair and skirt parts hang from their pivot like a pendulum: the free end lags behind the body and springs back.
    void SetupSecondary(PartRt rt, RigPartData p)
    {
        if (p.springK <= 0f) return;
        rt.secondary = true; rt.k = p.springK; rt.c = p.springC; rt.maxAngle = p.springMax;
        rt.fp = rt.home.freeEnd;
    }

    void UpdateSecondary(float dt)
    {
        if (dt <= 0f) return;
        dt = Mathf.Min(dt, 1f / 30f);
        const int sub = 2;
        float h = dt / sub;
        foreach (var part in partList)
        {
            if (!part.secondary) continue;
            part.tr.localRotation = Quaternion.Euler(0f, 0f, part.baseAngle);          // rest pose, then measure
            Vector3 pivot = part.tr.position, rest = part.tr.TransformPoint(part.fp);
            float len = (rest - pivot).magnitude;
            if (len < 1e-4f) continue;
            if (!part.simInit || (part.x - rest).magnitude > len * 2.5f) { part.x = rest; part.v = Vector3.zero; part.lastRest = rest; part.simInit = true; }
            // Damp against the rest point's own velocity: walking at a steady speed leaves no offset, only accelerations lag.
            Vector3 restVel = (rest - part.lastRest) / dt;
            part.lastRest = rest;
            for (int i = 0; i < sub; i++)
            {
                Vector3 a = (rest - part.x) * part.k + (restVel - part.v) * part.c;
                part.v += a * h;
                part.x += part.v * h;
                Vector3 d = part.x - pivot;                                           // stay a fixed distance from the pivot
                if (d.sqrMagnitude > 1e-8f) part.x = pivot + d.normalized * len;
            }
            float world = Vector2.SignedAngle(rest - pivot, part.x - pivot);
            float mirror = Mathf.Sign(part.tr.lossyScale.x * part.tr.lossyScale.y);   // a flipped character turns rotations around
            float local = Mathf.Clamp(world * mirror, -part.maxAngle, part.maxAngle);
            part.tr.localRotation = Quaternion.Euler(0f, 0f, part.baseAngle + local);
        }
    }

    // ------------------------------------------------------------------ cloth (overskirt, skirt)

    // A part drawn as a mesh: ClothSim moves a few points, the mesh follows them with a smooth curve.
    class ClothRt
    {
        public ClothSim sim; public Mesh mesh; public MeshRenderer renderer; public Transform tr;
        public Vector3[] verts; public Vector2[] uv; public Color32[] colors;
        public Sprite sprite; public Color color; public bool flipped; public MaterialPropertyBlock block;
    }
    const int ClothSmooth = 3;            // drawn rows per control row
    static Material clothMaterial;

    void BuildCloth(PartRt part, ClothData data)
    {
        var c = part.cloth = new ClothRt { sim = new ClothSim(data), block = new MaterialPropertyBlock() };
        int cols = c.sim.cols, rows = (c.sim.rows - 1) * ClothSmooth + 2;       // plus the edge above the waist, which stays rigid
        c.verts = new Vector3[rows * cols]; c.uv = new Vector2[rows * cols]; c.colors = new Color32[rows * cols];
        var tris = new int[(rows - 1) * (cols - 1) * 6];
        for (int r = 0, t = 0; r < rows - 1; r++)
            for (int k = 0; k < cols - 1; k++)
            {
                int i = r * cols + k;
                tris[t++] = i; tris[t++] = i + 1; tris[t++] = i + cols; tris[t++] = i + cols; tris[t++] = i + 1; tris[t++] = i + cols + 1;
            }
        var go = new GameObject(part.name + "_cloth"); go.layer = gameObject.layer;
        c.tr = go.transform; c.tr.SetParent(bones[0].parent, false);
        c.mesh = new Mesh { name = part.name }; c.mesh.MarkDynamic();
        c.mesh.vertices = c.verts; c.mesh.triangles = tris;
        go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
        c.renderer = go.AddComponent<MeshRenderer>();
        if (clothMaterial == null) clothMaterial = new Material(Shader.Find("Sprites/Default"));
        c.renderer.sharedMaterial = clothMaterial;
        c.renderer.sortingLayerID = part.sr.sortingLayerID; c.renderer.sortingOrder = part.baseOrder;
        part.sr.enabled = false;
    }

    void UpdateCloth(float dt)
    {
        foreach (var part in partList)
        {
            var c = part.cloth; if (c == null) continue;
            var sim = c.sim; int cols = sim.cols, rows = sim.rows;
            if (!part.places.TryGetValue(part.view, out var pl)) pl = part.home;
            bool flipped = transform.lossyScale.x < 0f, turned = c.flipped != flipped && c.sprite != null;
            if (c.sprite != part.sr.sprite || c.color != part.sr.color) { if (c.sprite != null) sim.Rebase(false); ClothImage(c, part, pl); }
            if (turned) sim.Rebase(true);
            c.flipped = flipped;

            // where the drawing has the points now
            var m = part.tr.localToWorldMatrix;
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                    sim.rest[r * cols + k] = m.MultiplyPoint3x4(new Vector3((k / (float)(cols - 1) - pl.px) * pl.sw, -pl.py * pl.sh * r / (rows - 1), 0f));
            sim.PushByLegs(BonePos("thighN"), BonePos("shinN"), BonePos("footN"), BonePos("thighF"), BonePos("shinF"), BonePos("footF"),
                           0.055f * Mathf.Abs(transform.lossyScale.x));
            sim.Step(dt);

            // draw: a curve through the points of each column
            var toLocal = c.tr.worldToLocalMatrix; float z = part.tr.position.z;
            float above = (1f - pl.py) * pl.sh * (part.tr.TransformVector(Vector3.up)).magnitude;
            int drawn = (rows - 1) * ClothSmooth + 1;
            for (int k = 0; k < cols; k++)
            {
                for (int q = 0; q < drawn; q++)
                {
                    int r = Mathf.Min(q / ClothSmooth, rows - 2); float f = q / (float)ClothSmooth - r;
                    Vector2 b = sim.x[r * cols + k], d = sim.x[(r + 1) * cols + k];
                    Vector2 a = r > 0 ? sim.x[(r - 1) * cols + k] : 2f * b - d, e = r + 2 < rows ? sim.x[(r + 2) * cols + k] : 2f * d - b;
                    Vector2 p = 0.5f * (2f * b + (d - a) * f + (2f * a - 5f * b + 4f * d - e) * (f * f) + (3f * b - a - 3f * d + e) * (f * f * f));
                    c.verts[(q + 1) * cols + k] = toLocal.MultiplyPoint3x4(new Vector3(p.x, p.y, z));
                }
                Vector2 waist = sim.x[k], up = (waist - sim.x[cols + k]).normalized * above;
                c.verts[k] = toLocal.MultiplyPoint3x4(new Vector3(waist.x + up.x, waist.y + up.y, z));
            }
            c.mesh.vertices = c.verts;
            c.mesh.RecalculateBounds();
        }
    }

    Vector2 BonePos(string bone) => boneIndex.TryGetValue(bone, out int i) ? (Vector2)bones[i].position : (Vector2)bones[0].position;

    // Another drawing (view) on the same mesh.
    void ClothImage(ClothRt c, PartRt part, Placement pl)
    {
        c.sprite = part.sr.sprite; c.color = part.sr.color;
        var tex = c.sprite.texture; var box = c.sprite.textureRect;
        int cols = c.sim.cols, rows = c.verts.Length / cols;
        for (int r = 0; r < rows; r++)
        {
            float v = r == 0 ? 1f : pl.py * (1f - (r - 1) / (float)(rows - 2));
            for (int k = 0; k < cols; k++)
            {
                c.uv[r * cols + k] = new Vector2((box.x + box.width * k / (cols - 1)) / tex.width, (box.y + box.height * v) / tex.height);
                c.colors[r * cols + k] = c.color;
            }
        }
        c.mesh.uv = c.uv; c.mesh.colors32 = c.colors;
        c.block.SetTexture("_MainTex", tex); c.renderer.SetPropertyBlock(c.block);
    }

    // ------------------------------------------------------------------ sword smear

    void SetBladeRoot(float frac)
    {
        bladeRootFrac = frac;
        if (swordRoot != null) swordRoot.localPosition = Vector3.Lerp(bladePivot, bladeTipLocal, frac);
    }

    void ClearSmear() { smear.Clear(); if (smearMesh != null) smearMesh.Clear(); }

    void AddSmear(float time, Vector3 shift)
    {
        var tip = swordTip.position + shift; var root = swordRoot.position + shift;
        if (smear.Count > 0 && (smear[smear.Count - 1].tip - tip).sqrMagnitude < 1e-6f) return;
        smear.Add(new SmearSample { tip = tip, root = root, time = time });
    }

    void UpdateSmearMesh()
    {
        if (smearMesh == null) return;
        float now = Time.time;
        smear.RemoveAll(sm => now - sm.time > smearLife);
        if (smear.Count < 2) { if (smearMesh.vertexCount > 0) smearMesh.Clear(); return; }
        int n = smear.Count;
        var verts = new Vector3[n * 2]; var cols = new Color[n * 2]; var tris = new int[(n - 1) * 6];
        for (int i = 0; i < n; i++)
        {
            var sm = smear[i];
            float a = Mathf.Pow(1f - Mathf.Clamp01((now - sm.time) / smearLife), 1.6f);
            verts[i * 2] = sm.tip; verts[i * 2 + 1] = sm.root;
            cols[i * 2] = new Color(smearColor.r, smearColor.g, smearColor.b, 0.8f * a);
            cols[i * 2 + 1] = new Color(smearColor.r, smearColor.g, smearColor.b, 0.05f * a);
        }
        for (int i = 0; i < n - 1; i++)
        {
            int t = i * 6, v = i * 2;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2; tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
        }
        smearMesh.Clear();
        smearMesh.vertices = verts; smearMesh.colors = cols; smearMesh.triangles = tris;
        smearMesh.RecalculateBounds();
    }

    // ---- thrust with a curved blade: a straight line from the tip would show beside the blade like a second one,
    // so the line follows the curve down to the guard and goes on from there along the path of the guard.

    Vector3[] bladeCurve;                     // tip to guard, in the sword image; null = straight blade, which uses the trail
    struct StabSample { public Vector3 tip, guard; public float time; }
    readonly List<StabSample> stab = new List<StabSample>();
    readonly List<Vector3> stabPath = new List<Vector3>();
    bool stabbing;
    LineRenderer stabLine;

    void UpdateStab()
    {
        if (bladeCurve == null || trail == null) { if (stabLine != null) stabLine.enabled = false; return; }
        var img = swordRt.img; float now = Time.time;
        if (stabbing) stab.Add(new StabSample { tip = img.TransformPoint(bladeCurve[0]), guard = img.TransformPoint(bladeCurve[bladeCurve.Length - 1]), time = now });
        stab.RemoveAll(q => now - q.time > trail.time);
        float left = 0f;                                         // as long as the way the tip has made, like the trail of a straight blade
        for (int i = 1; i < stab.Count; i++) left += (stab[i].tip - stab[i - 1].tip).magnitude;
        if (left < 0.02f) { if (stabLine != null) stabLine.enabled = false; return; }

        if (stabLine == null)
        {
            stabLine = new GameObject("swordStab").AddComponent<LineRenderer>();
            stabLine.transform.SetParent(transform, false);
            stabLine.useWorldSpace = true; stabLine.sharedMaterial = trail.sharedMaterial;
        }
        stabPath.Clear(); stabPath.Add(img.TransformPoint(bladeCurve[0]));
        for (int i = 1; i < bladeCurve.Length && left > 0f; i++) left = StabPoint(img.TransformPoint(bladeCurve[i]), left);
        for (int i = stab.Count - 1; i >= 0 && left > 0f; i--) left = StabPoint(stab[i].guard, left);
        stabLine.enabled = true;
        stabLine.widthCurve = ThrustWidth; stabLine.widthMultiplier = trail.widthMultiplier; stabLine.colorGradient = trail.colorGradient;
        stabLine.sortingOrder = trail.sortingOrder;
        stabLine.positionCount = stabPath.Count;
        for (int i = 0; i < stabPath.Count; i++) stabLine.SetPosition(i, stabPath[i]);
    }

    float StabPoint(Vector3 to, float left)
    {
        var at = stabPath[stabPath.Count - 1]; float d = (to - at).magnitude;
        if (d < 1e-3f) return left;
        stabPath.Add(d > left ? Vector3.Lerp(at, to, left / d) : to);
        return left - d;
    }

    // Everything that sits on top of the animated pose runs after Update.
    void LateUpdate()
    {
        if (!built) return;
        ApplyViews();
        if (LabMode)
        {
            UpdateCloth(Time.deltaTime * LabSpeed);
            foreach (var part in partList) if (part.secondary) { part.tr.localRotation = Quaternion.Euler(0f, 0f, part.baseAngle); part.simInit = false; }
            return;
        }
        UpdateSecondary(Time.deltaTime);
        UpdateCloth(Time.deltaTime);
        UpdateSmearMesh();
        UpdateStab();
    }

    // ------------------------------------------------------------------ Move Lab API (used by MoveLab; the game does not call these)

    public bool LabMode;                                        // when true the rig only shows what the lab tells it to
    public float LabSpeed = 1f;                                 // so the cloth moves at the pace of the move being played
    public void LabResetCloth() { foreach (var part in partList) if (part.cloth != null) part.cloth.sim.Reset(); }
    public string LabView;                                      // the view the lab shows; empty = the ones of the move
    public string LabFace;                                      // the expression the lab shows; empty = the normal one, null = the ones of the move
    public string[] LabFaceNames => rig.faceNames ?? new string[0];
    public List<string> LabViewNames                            // the base view, then the others that have at least one image
    {
        get
        {
            var l = new List<string> { baseView };
            var torso = partList.Find(q => q.name == "torso");      // other images are of a single part (a hand)
            if (torso != null) foreach (var v in torso.views.Keys) if (!l.Contains(v)) l.Add(v);
            return l;
        }
    }
    public string[] LabBones { get { var n = new string[bones.Length]; for (int i = 0; i < n.Length; i++) n[i] = rig.bones[i].name; return n; } }
    public IEnumerable<string> LabPoseNames => poses.Keys;
    public IEnumerable<string> LabMoveNames => moves.Keys;
    public bool LabHasPose(string pose) => poses.ContainsKey(pose);
    public string LabStancePose(string stance) => stances[stance];
    public bool LabMoveAnim(string move, out string windup, out string strike)
    {
        windup = strike = null;
        if (!moves.TryGetValue(move, out var m)) return false;
        windup = m.windup; strike = m.strike;
        return true;
    }
    public float LabGetAngle(string pose, int bone) => poses[pose].a[bone];
    public void LabSetAngle(string pose, int bone, float value) { poses[pose].a[bone] = value; }
    public Vector2 LabGetRoot(string pose) => new Vector2(poses[pose].rx, poses[pose].ry);
    public void LabSetRoot(string pose, Vector2 v) { poses[pose].rx = v.x; poses[pose].ry = v.y; }

    // Shows the blend of two poses (t = 0 is a, t = 1 is b).
    public void LabShow(string a, string b, float t, bool raw = false)
    {
        curSwaps = null; curFaces = null; keyed = keyedShown = false; LabStep(0f);
        ShowBlade(1f, "", false);
        PoseArr.Lerp(poses[a], poses[b], t, current, raw);
        Apply(current);
    }

    void LabStep(float x) { var r = bones[0].parent; r.localPosition = new Vector3(x / Mathf.Max(1e-4f, Mathf.Abs(transform.lossyScale.x)), 0f, 0f); }

    public MoveKeyData[] LabKeys(string move) => moves.TryGetValue(move, out var m) && IsKeyed(m) ? m.keys : null;

    // Views and faces of a move at pos (0..3), for the moves shown with LabShow.
    public void LabMoveTime(string move, float pos) { if (moves.TryGetValue(move, out var m)) SetSwaps(m, pos); }

    // Shows a move made of keyframes at pos (0..3), with the ground it covers.
    public void LabShowKeyed(string move, string start, string exit, float pos)
    {
        var km = Keyed(moves[move]);
        EvalKeyed(km, pos, poses[start], poses[exit], current);
        Apply(current); SetSwaps(moves[move], pos); LabStep(Travel(km, poses[exit], pos));
    }
    SwapKey[] labSwaps; MoveKeyData labKeyShown;
    public void LabShowKey(string move, int key)
    {
        var m = moves[move]; var k = m.keys[key];
        LabShow(k.pose, k.pose, 0f);
        if (labKeyShown != k) { var l = new List<SwapKey>(); AddViews(l, k, 0f); labSwaps = l.ToArray(); labKeyShown = k; }
        curSwapV = 0f; curSwaps = labSwaps;
        curFaces = new[] { new FaceKey { face = k.face } };
        ShowBlade(Blade(k), k.tip, k.armBehind); headFront = k.headFront;
    }
    // Editing a pose changes how far the keyed moves travel.
    public void LabPosesChanged() { foreach (var km in keyedMoves.Values) km.travel.Clear(); foreach (var km in chainedMoves.Values) km.travel.Clear(); }

    public void LabTrail(bool on, Color color, float widthScale)
    {
        if (trail == null) return;
        if (on && !trail.emitting) trail.Clear();
        trail.widthMultiplier = 0.3f * widthScale;
        SetTrailColor(color);
        trail.emitting = on;
    }

    // Serialises every pose back into the animation JSON (same format the game reads).
    public string LabExportJson()
    {
        foreach (var pd in anim.poses)
        {
            var pa = poses[pd.name];
            pd.rx = pa.rx; pd.ry = pa.ry;
            foreach (var b in pd.bones) b.a = pa.a[boneIndex[b.b]];
        }
        return JsonUtility.ToJson(anim, true);
    }

    // Replaces the poses with the ones in a JSON text (used to discard unsaved edits).
    public void LabReload(string json)
    {
        anim = JsonUtility.FromJson<AnimFile>(json);
        poses.Clear(); clips.Clear(); moves.Clear(); stances.Clear(); keyedMoves.Clear(); chainedMoves.Clear();
        BuildPoses();
        foreach (var c in anim.clips) clips[c.name] = c;
        foreach (var m in anim.moves) moves[m.move] = m;
        foreach (var st in anim.stances) stances[st.stance] = st.pose;
    }
}
