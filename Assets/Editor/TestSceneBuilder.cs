using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Squire > Build Test Scene. Creates the 8 starter moves, a fire bolt prefab and a flat arena with a player and enemies.
public static class TestSceneBuilder
{
    const string MovesDir = "Assets/Data/Moves";

    [MenuItem("Squire/Build Test Scene")]
    public static void Build()
    {
        Directory.CreateDirectory(MovesDir);
        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/Art/Placeholder");
        Directory.CreateDirectory("Assets/Prefabs");

        // Re-run the sprite importer so character frames get Single mode, pixels-per-unit and the feet pivot.
        AssetDatabase.ImportAsset("Assets/Art/Characters", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/Art/Backgrounds", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/Resources/Anya", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        var sprite = MakeSquareSprite();

        // name, entry, exit, startup, active, recovery, knockbackX, step, hitbox width
        var slashUp = Move("SlashUp", "Slash Up", Stance.Low, Stance.High, 5, 3, 9, 2f, 0.5f, 1.7f);
        var slashDown = Move("SlashDown", "Slash Down", Stance.High, Stance.Low, 16, 7, 22, 2f, 0.5f, 1.7f);
        var pierce = Move("Pierce", "Pierce", Stance.Low, Stance.Forward, 11, 6, 24, 3f, 0.9f, 2.2f);
        var horizontal = Move("SlashHorizontal", "Horizontal Slash", Stance.Mid, Stance.Mid, 8, 7, 22, 2.5f, 0.5f, 2.0f);
        var spin = Move("Spin", "Spin Slash", Stance.Mid, Stance.Mid, 8, 6, 14, 3f, 0.2f, 2.6f);
        var overhead = Move("Overhead", "Overhead Smash", Stance.High, Stance.Low, 12, 4, 18, 5f, 0.4f, 1.8f);
        var uppercut = Move("Uppercut", "Rising Slash", Stance.Low, Stance.High, 7, 4, 14, 2f, 0.4f, 1.6f);
        var sweep = Move("Sweep", "Low Sweep", Stance.Low, Stance.Mid, 8, 4, 14, 3f, 0.5f, 2.2f);

        // Affinity: smooth chains with no transition penalty.
        slashUp.goodFollowUps = new[] { slashDown, uppercut };
        slashDown.goodFollowUps = new[] { pierce, horizontal };
        slashDown.hitFrame = horizontal.hitFrame = 3;   // when the blade gets there
        pierce.hitFrame = 2;
        slashDown.chainFrame = horizontal.chainFrame = 6;   // the next hit comes out of the end of the swing (see AnyaRig.ChainKey)
        pierce.goodFollowUps = new[] { horizontal, slashUp };
        horizontal.goodFollowUps = new[] { pierce, spin, slashUp };
        spin.goodFollowUps = new[] { overhead, sweep };
        sweep.goodFollowUps = new[] { slashUp };
        uppercut.goodFollowUps = new[] { overhead };
        overhead.goodFollowUps = new MoveData[0];
        foreach (var m in new[] { slashUp, slashDown, pierce, horizontal, spin, overhead, uppercut, sweep }) EditorUtility.SetDirty(m);

        // Magic: four specials per element (K, Up+K, Down+K, Forward+K). Forward is an imbued sword skill.
        var fireC = new Color(1f, 0.45f, 0.1f);
        var iceC = new Color(0.55f, 0.85f, 1f);
        var litC = new Color(1f, 0.95f, 0.3f);
        var kitFire = new SpecialKits.Kit
        {
            element = Element.Fire,
            neutral = Spell("FireBolt", "Fire Bolt", 10, 2, 16, 8, 2, fireC, new Vector2(0.8f, 1f), new Vector2(1f, 1f), SpecialVfx.None, MakeProjectile("FireBolt", sprite, fireC, new Vector2(0.5f, 0.3f), 10f, false, 2f)),
            up = Spell("FlamePillar", "Flame Pillar", 14, 4, 20, 14, 3, fireC, new Vector2(2.4f, 1.8f), new Vector2(1.4f, 3.6f), SpecialVfx.Pillar, null),
            down = Spell("FireWave", "Fire Wave", 12, 2, 18, 12, 2, fireC, new Vector2(0.8f, 0.5f), new Vector2(1f, 1f), SpecialVfx.None, MakeProjectile("FireWave", sprite, fireC, new Vector2(0.5f, 0.8f), 7f, true, 1.6f)),
            forward = Spell("BlazingSlash", "Blazing Slash", 8, 3, 16, 10, 1, fireC, new Vector2(1.3f, 1f), new Vector2(2.2f, 1.6f), SpecialVfx.None, MakeProjectile("BlazingSlashShot", sprite, fireC, new Vector2(0.4f, 0.25f), 12f, false, 1.5f), true)
        };
        var kitIce = new SpecialKits.Kit
        {
            element = Element.Ice,
            neutral = Spell("IceShard", "Ice Shard", 8, 2, 14, 6, 2, iceC, new Vector2(0.8f, 1f), new Vector2(1f, 1f), SpecialVfx.None, MakeProjectile("IceShard", sprite, iceC, new Vector2(0.6f, 0.18f), 14f, false, 2f)),
            up = Spell("IceSpike", "Ice Spike", 14, 4, 20, 14, 3, iceC, new Vector2(2.2f, 1.8f), new Vector2(1f, 3.6f), SpecialVfx.Pillar, null),
            down = Spell("FrostNova", "Frost Nova", 12, 3, 22, 16, 3, iceC, new Vector2(0f, 1f), new Vector2(5.2f, 2.4f), SpecialVfx.Nova, null),
            forward = Spell("FrozenSlash", "Frozen Slash", 8, 3, 16, 10, 1, iceC, new Vector2(1.3f, 1f), new Vector2(2.2f, 1.6f), SpecialVfx.None, MakeProjectile("FrozenSlashShot", sprite, iceC, new Vector2(0.4f, 0.25f), 12f, false, 1.5f), true)
        };
        var kitLightning = new SpecialKits.Kit
        {
            element = Element.Lightning,
            neutral = Spell("LightningBolt", "Lightning Bolt", 6, 2, 12, 5, 2, litC, new Vector2(0.8f, 1f), new Vector2(1f, 1f), SpecialVfx.None, MakeProjectile("LightningBolt", sprite, litC, new Vector2(0.8f, 0.12f), 18f, true, 1.2f)),
            up = Spell("ThunderStrike", "Thunder Strike", 16, 3, 22, 18, 4, litC, new Vector2(3f, 1.8f), new Vector2(1.6f, 3.6f), SpecialVfx.Pillar, null),
            down = Spell("StaticNova", "Static Nova", 8, 3, 16, 10, 2, litC, new Vector2(0f, 1f), new Vector2(4f, 2f), SpecialVfx.Nova, null),
            forward = Spell("ThunderSlash", "Thunder Slash", 8, 3, 16, 10, 1, litC, new Vector2(1.3f, 1f), new Vector2(2.2f, 1.6f), SpecialVfx.None, MakeProjectile("ThunderSlashShot", sprite, litC, new Vector2(0.4f, 0.25f), 12f, false, 1.5f), true)
        };

        // Elements and statuses: fire burns for 10+ seconds, ice chills (slows), lightning stuns (immobilises).
        Infuse(kitFire.neutral, Element.Fire, StatusType.Burn, 1f, 10f, 2);
        Infuse(kitFire.up, Element.Fire, StatusType.Burn, 1f, 12f, 3);
        Infuse(kitFire.down, Element.Fire, StatusType.Burn, 1f, 10f, 2);
        Infuse(kitFire.forward, Element.Fire, StatusType.Burn, 1f, 10f, 2);
        Infuse(kitIce.neutral, Element.Ice, StatusType.Slow, 0.6f, 6f, 0);
        Infuse(kitIce.up, Element.Ice, StatusType.Slow, 0.8f, 8f, 0);
        Infuse(kitIce.down, Element.Ice, StatusType.Slow, 1f, 8f, 0);
        Infuse(kitIce.forward, Element.Ice, StatusType.Slow, 0.6f, 6f, 0);
        Infuse(kitLightning.neutral, Element.Lightning, StatusType.Stun, 0.35f, 1.5f, 0);
        Infuse(kitLightning.up, Element.Lightning, StatusType.Stun, 0.7f, 2.5f, 0);
        Infuse(kitLightning.down, Element.Lightning, StatusType.Stun, 0.5f, 2f, 0);
        Infuse(kitLightning.forward, Element.Lightning, StatusType.Stun, 0.35f, 1.5f, 0);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 5f; cam.backgroundColor = new Color(0.1f, 0.08f, 0.15f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        camGo.transform.position = new Vector3(0, 3f, -10);
        camGo.AddComponent<CameraFollow>();

        BuildBackgroundImages("Hills", sprite);

        var player = new GameObject("Squire");
        player.transform.position = new Vector3(0, 0.05f, 0);
        var rb = player.AddComponent<Rigidbody2D>(); rb.freezeRotation = true; rb.gravityScale = 3f;
        var col = player.AddComponent<BoxCollider2D>(); col.size = new Vector2(0.9f, 1.8f); col.offset = new Vector2(0, 0.9f);
        player.AddComponent<AnyaRig>();
        var health = player.AddComponent<Health>();
        var stats = player.AddComponent<CharacterStats>();
        var loadout = player.AddComponent<ComboLoadout>();
        // Only the moves that have their final animation. The rest come back here one by one: slashUp, spin, overhead in the
        // combo; uppercut, sweep and overhead as strongUp, strongDown and strongForward; and all of them in knownMoves.
        loadout.combo = new MoveData[ComboLoadout.MaxSlots]; loadout.combo[0] = slashDown; loadout.combo[1] = horizontal; loadout.combo[2] = pierce;
        // Moves can be assigned in the combo menu once the squire reaches their level.
        slashUp.requiredLevel = 1; slashDown.requiredLevel = 1; pierce.requiredLevel = 1;
        horizontal.requiredLevel = 1; uppercut.requiredLevel = 3; spin.requiredLevel = 4;
        overhead.requiredLevel = 5; sweep.requiredLevel = 6;
        foreach (var km in new[] { slashUp, slashDown, pierce, horizontal, uppercut, spin, overhead, sweep }) EditorUtility.SetDirty(km);
        loadout.knownMoves = new[] { slashDown, horizontal, pierce };
        var combat = player.AddComponent<CombatController>();
        player.AddComponent<PlayerController>();
        var kits = player.AddComponent<SpecialKits>();
        kits.kits = new[] { kitFire, kitIce, kitLightning };
        var statusFx = player.AddComponent<StatusEffects>();
        var inventory = player.AddComponent<Inventory>();

        rockPrefab = MakeProjectile("Rock", sprite, new Color(0.72f, 0.66f, 0.55f), new Vector2(0.28f, 0.28f), 7f, false, 2.5f);
        var gruntPrefab = EnemyPrefab("Grunt", sprite, 11, 2, 1, 1, 25, 1f, new Color(1f, 0.55f, 0.55f));
        var brutePrefab = EnemyPrefab("Brute", sprite, 13, 4, 2, 2, 60, 1.3f, new Color(0.6f, 0.6f, 0.8f));
        var slingerPrefab = EnemyPrefab("Slinger", sprite, 10, 2, 1, 0, 18, 0.85f, new Color(0.65f, 1f, 0.65f));
        var impPrefab = EnemyPrefab("Imp", sprite, 13, 3, 1, 0, 14, 0.7f, new Color(1f, 0.6f, 0.25f));
        var guardPrefab = EnemyPrefab("Guard", sprite, 15, 4, 2, 2, 45, 1.15f, new Color(0.68f, 0.74f, 0.88f));
        var spawner = new GameObject("EnemySpawner").AddComponent<EnemySpawner>();
        spawner.target = player.transform;
        spawner.entries = new[]
        {
            new EnemySpawner.Entry { prefab = gruntPrefab, offset = 6f },
            new EnemySpawner.Entry { prefab = impPrefab, offset = 9f },
            new EnemySpawner.Entry { prefab = slingerPrefab, offset = 12f },
            new EnemySpawner.Entry { prefab = brutePrefab, offset = 15f },
            new EnemySpawner.Entry { prefab = guardPrefab, offset = 18f },
            new EnemySpawner.Entry { prefab = gruntPrefab, offset = -9f },
            new EnemySpawner.Entry { prefab = impPrefab, offset = -12f },
        };

        var hud = new GameObject("HUD").AddComponent<DebugHud>();
        hud.playerHealth = health; hud.stats = stats; hud.combat = combat; hud.loadout = loadout; hud.kits = kits; hud.spawner = spawner;
        hud.inventory = inventory; hud.status = statusFx;

        var menu = new GameObject("GameMenu").AddComponent<GameMenu>();
        menu.stats = stats; menu.loadout = loadout; menu.inventory = inventory; menu.health = health; menu.combat = combat; menu.kits = kits;
        new GameObject("DialogueRunner").AddComponent<DialogueRunner>();

        MakeNpc("Mira", "merchant", -3f, new Color(0.35f, 0.7f, 0.45f), sprite, false);
        MakeNpc("Orin", "captain", -6f, new Color(0.7f, 0.3f, 0.3f), sprite, false);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Arena.unity");

        // The debug menu of the title screen offers the same moves and spells the player has here.
        const string catalogPath = "Assets/Resources/StartCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<StartCatalog>(catalogPath);
        if (catalog == null) { catalog = ScriptableObject.CreateInstance<StartCatalog>(); AssetDatabase.CreateAsset(catalog, catalogPath); }
        catalog.swordMoves = loadout.knownMoves; catalog.kits = kits.kits;
        EditorUtility.SetDirty(catalog);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Title.unity", true), new EditorBuildSettingsScene("Assets/Scenes/Arena.unity", true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Squire test scene built: Assets/Scenes/Arena.unity");
    }

    static MoveData Move(string file, string label, Stance entry, Stance exit, int startup, int active, int recovery, float kb, float step, float width)
    {
        string path = MovesDir + "/" + file + ".asset";
        var m = AssetDatabase.LoadAssetAtPath<MoveData>(path);
        if (m == null) { m = ScriptableObject.CreateInstance<MoveData>(); AssetDatabase.CreateAsset(m, path); }
        m.displayName = label;
        m.animTrigger = (file == "SlashDown" || file == "SlashHorizontal" || file == "Overhead" || file == "Sweep" || file == "FireBolt") ? "Attack2" : "Attack";
        m.entry = entry; m.exit = exit;
        m.startupFrames = startup; m.activeFrames = active; m.recoveryFrames = recovery;
        m.knockback = new Vector2(kb * 0.4f, 1f); m.stepForward = step;
        m.hitboxSize = new Vector2(width, 1.6f); m.hitboxOffset = new Vector2(width * 0.5f + 0.2f, 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject rockPrefab;

    static void Infuse(MoveData m, Element element, StatusType status, float chance, float seconds, int power)
    {
        m.hasElement = true; m.element = element;
        m.inflictsStatus = true; m.status = status; m.statusChance = chance; m.statusSeconds = seconds; m.statusPower = power;
        EditorUtility.SetDirty(m);
    }

    // Per-type stats. Elemental multipliers: below 1 resists, above 1 is weak. Immunities block that status entirely.
    static void ConfigureEnemy(string name, EnemyAI ai)
    {
        switch (name)
        {
            case "Grunt":
                ai.goldReward = 10; ai.xpReward = 25;
                ai.inflictsStatus = true; ai.inflicts = StatusType.Poison; ai.statusChance = 0.3f; ai.statusSeconds = 6f;
                break;
            case "Brute":      // big and hard to stop: immune to stun
                ai.goldReward = 35; ai.xpReward = 60; ai.immuneStun = true;
                ai.inflictsStatus = true; ai.inflicts = StatusType.Stun; ai.statusChance = 0.25f; ai.statusSeconds = 1.5f;
                break;
            case "Slinger":    // ranged: keeps its distance and throws rocks
                ai.ranged = true; ai.projectilePrefab = rockPrefab; ai.attackRange = 8f; ai.preferredRange = 5.5f; ai.speed = 2.2f;
                ai.windupFrames = 38; ai.cooldownFrames = 80; ai.goldReward = 14; ai.xpReward = 32;
                break;
            case "Imp":        // fast and fragile, born of fire: immune to burn, weak to ice, burns the player
                ai.speed = 4.6f; ai.attackRange = 1.1f; ai.windupFrames = 16; ai.cooldownFrames = 36;
                ai.goldReward = 12; ai.xpReward = 30;
                ai.fireMultiplier = 0.5f; ai.iceMultiplier = 1.5f; ai.immuneBurn = true;
                ai.inflictsStatus = true; ai.inflicts = StatusType.Burn; ai.statusChance = 0.3f; ai.statusSeconds = 4f;
                break;
            case "Guard":      // armoured and slow: metal conducts lightning, and ice cannot chill it
                ai.speed = 1.8f; ai.windupFrames = 50; ai.cooldownFrames = 90; ai.goldReward = 40; ai.xpReward = 70;
                ai.lightningMultiplier = 1.5f; ai.fireMultiplier = 0.75f; ai.immuneSlow = true;
                break;
        }
    }

    static MoveData Spell(string file, string label, int startup, int active, int recovery, float mp, int dice, Color color,
                          Vector2 hitOffset, Vector2 hitSize, SpecialVfx vfx, GameObject projectile, bool weaponBased = false)
    {
        var m = Move(file, label, Stance.Mid, Stance.Mid, startup, active, recovery, 1.5f, 0f, 1f);
        m.animTrigger = "Attack2";
        m.mpCost = mp; m.magicDice = dice; m.vfxColor = color; m.vfx = vfx;
        m.hitboxOffset = hitOffset; m.hitboxSize = hitSize;
        m.projectilePrefab = projectile; m.weaponBased = weaponBased;
        m.knockback = new Vector2(vfx == SpecialVfx.None ? 2f : 4f, 3f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject MakeProjectile(string name, Sprite sprite, Color color, Vector2 size, float speed, bool pierce, float life)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = color; sr.sortingOrder = 500;
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        var p = go.AddComponent<Projectile>();
        p.speed = speed; p.pierce = pierce; p.life = life; p.trailColor = color;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject Rect(string name, Sprite sprite, Transform parent, Vector2 pos, Vector2 size, Color color, int order)
    {
        var go = new GameObject(name);
        if (parent) go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = color; sr.sortingOrder = order;
        go.transform.localPosition = pos; go.transform.localScale = new Vector3(size.x, size.y, 1);
        return go;
    }

    static Transform Layer(string name, float factor)
    {
        var go = new GameObject(name);
        go.AddComponent<ParallaxLayer>().factor = factor;
        return go.transform;
    }

    struct BgLayer { public string file; public float factor; public int order; }
    static BgLayer L(string file, float factor, int order) => new BgLayer { file = file, factor = factor, order = order };

    // Parallax from the downloaded layer images. Falls back to the code-drawn street if they are not imported yet.
    static void BuildBackgroundImages(string set, Sprite fallback)
    {
        BgLayer[] layers = new[] { L("sky", 1f, -100), L("clouds", 0.9f, -99), L("background_hills", 0.7f, -90), L("middle_part", 0.45f, -80), L("foreground", 0f, -20) };
        var sprites = layers.Select(l => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/" + set + "/" + l.file + ".png")).ToArray();
        if (sprites.Any(sp => sp == null))
        {
            Debug.LogWarning("Background images for " + set + " are not imported yet; using the code-drawn street instead.");
            BuildBackground(fallback);
            return;
        }
        float w = sprites[0].bounds.size.x; // one screen width in world units
        for (int i = 0; i < layers.Length; i++)
        {
            var parent = Layer(set + "_" + layers[i].file, layers[i].factor);
            parent.position = new Vector3(0, 3, 0);
            int copies = layers[i].factor >= 1f ? 3 : 9; // repeat side by side so the layer never runs out
            for (int c = 0; c < copies; c++)
            {
                var go = new GameObject("tile" + c);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3((c - copies / 2) * w, 0, 0);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprites[i]; sr.sortingOrder = layers[i].order;
            }
        }
        // Invisible floor for physics: the top edge sits at world y = 0.
        var ground = new GameObject("Ground");
        ground.transform.position = new Vector3(0, -2f, 0);
        ground.AddComponent<BoxCollider2D>().size = new Vector2(400, 4);
    }

    // Dusk town street: sky, far skyline, near houses with lit windows, cobbled ground.
    static void BuildBackground(Sprite sq)
    {
        var sky = Layer("Sky", 1f);
        Rect("SkyTop", sq, sky, new Vector2(0, 9), new Vector2(60, 8), new Color(0.25f, 0.2f, 0.45f), -100);
        Rect("SkyMid", sq, sky, new Vector2(0, 5), new Vector2(60, 5), new Color(0.75f, 0.4f, 0.4f), -99);
        Rect("SkyLow", sq, sky, new Vector2(0, 2.2f), new Vector2(60, 3), new Color(0.98f, 0.7f, 0.4f), -98);
        Rect("Moon", sq, sky, new Vector2(6, 7), new Vector2(1.2f, 1.2f), new Color(1f, 0.95f, 0.8f), -97);

        var far = Layer("FarSkyline", 0.7f);
        for (int i = -20; i < 40; i++)
        {
            float h = 2.5f + Mathf.Abs(Mathf.Sin(i * 1.7f)) * 3f;
            Rect("Tower" + i, sq, far, new Vector2(i * 2.2f, h / 2f), new Vector2(1.8f, h), new Color(0.35f, 0.25f, 0.4f), -50);
        }

        var near = Layer("NearHouses", 0.4f);
        for (int i = -10; i < 20; i++)
        {
            float h = 3f + Mathf.Abs(Mathf.Cos(i * 2.3f)) * 2f;
            float x = i * 4.2f;
            Rect("House" + i, sq, near, new Vector2(x, h / 2f), new Vector2(3.6f, h), new Color(0.3f, 0.2f, 0.22f), -30);
            Rect("Roof" + i, sq, near, new Vector2(x, h + 0.35f), new Vector2(4f, 0.7f), new Color(0.2f, 0.12f, 0.15f), -29);
            Rect("Window" + i, sq, near, new Vector2(x - 0.8f, h * 0.6f), new Vector2(0.6f, 0.8f), new Color(1f, 0.85f, 0.4f), -28);
            Rect("Door" + i, sq, near, new Vector2(x + 0.8f, 0.9f), new Vector2(0.9f, 1.8f), new Color(0.25f, 0.15f, 0.1f), -28);
        }

        var ground = Rect("Ground", sq, null, new Vector2(0, -2f), new Vector2(200, 4), new Color(0.35f, 0.28f, 0.25f), -10);
        ground.AddComponent<BoxCollider2D>();
        Rect("GroundTop", sq, ground.transform.parent, new Vector2(0, -0.1f), new Vector2(200, 0.2f), new Color(0.5f, 0.42f, 0.35f), -9);
    }

    static GameObject EnemyPrefab(string name, Sprite sprite, int ac, int atk, int dice, int bonus, int hp, float scale, Color tint)
    {
        var go = new GameObject(name);
        go.transform.localScale = new Vector3(-scale, scale, 1);
        var rb = go.AddComponent<Rigidbody2D>(); rb.freezeRotation = true; rb.gravityScale = 3f;
        var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(0.9f, 1.8f); col.offset = new Vector2(0, 0.9f);
        var h = go.AddComponent<Health>(); h.maxHp = hp; h.hp = hp;
        go.AddComponent<StatusEffects>();
        var ai = go.AddComponent<EnemyAI>();
        ai.enemyName = name; ai.armorClass = ac; ai.attackBonus = atk; ai.damageDice = dice; ai.damageBonus = bonus;
        ConfigureEnemy(name, ai);
        FlipbookBuilder.Attach(go, "Knight", tint);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

    // Simple block-built townsperson with a talk trigger. Swap for real art later.
    static void MakeNpc(string npcName, string dialogue, float x, Color cloth, Sprite sq, bool faceRight)
    {
        var root = new GameObject("NPC " + npcName);
        root.transform.position = new Vector3(x, 0.05f, 0f);
        root.transform.localScale = new Vector3(faceRight ? 1f : -1f, 1f, 1f);
        Rect("legs", sq, root.transform, new Vector2(0, 0.3f), new Vector2(0.5f, 0.6f), Shade(cloth, 0.55f), 5);
        Rect("body", sq, root.transform, new Vector2(0, 0.95f), new Vector2(0.75f, 0.8f), cloth, 6);
        Rect("head", sq, root.transform, new Vector2(0, 1.6f), new Vector2(0.5f, 0.5f), new Color(0.96f, 0.8f, 0.66f), 7);
        Rect("hair", sq, root.transform, new Vector2(0, 1.82f), new Vector2(0.58f, 0.2f), Shade(cloth, 0.4f), 8);
        var npc = root.AddComponent<Npc>();
        npc.npcName = npcName; npc.dialogueResource = dialogue;
    }

    static Sprite MakeSquareSprite()
    {
        string path = "Assets/Art/Placeholder/square.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(4, 4);
            var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }
        // Always (re)apply import settings: it must be a single sprite or LoadAssetAtPath<Sprite> returns null.
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 4;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new System.Exception("Could not load sprite at " + path);
        return sprite;
    }
}
