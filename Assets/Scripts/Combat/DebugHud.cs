using UnityEngine;
using UnityEngine.InputSystem;

// Test HUD drawn with IMGUI so it needs no extra assets: bars, stats, combo chain, specials, popups and test tools.
// Keys: 1/2/3 spend stat points, E element, R respawn enemies, H heal, F1 +50 XP, F2 weapon die, F4 level up, F3 restart.
public class DebugHud : MonoBehaviour
{
    public Health playerHealth;
    public CharacterStats stats;
    public CombatController combat;
    public ComboLoadout loadout;
    public SpecialKits kits;
    public EnemySpawner spawner;
    public Inventory inventory;
    public StatusEffects status;

    const float RefHeight = 720f;
    GUIStyle label, small, popup;
    Texture2D white;

    void Update()
    {
        var k = Keyboard.current; if (k == null || stats == null) return;
        if (GameState.Paused) return; // menus and dialogue own the keyboard
        if (k.eKey.wasPressedThisFrame) kits.Cycle();
        if (k.rKey.wasPressedThisFrame) spawner.Respawn();
        if (k.hKey.wasPressedThisFrame) Heal();
        if (k.f1Key.wasPressedThisFrame) stats.AddXp(50);
        if (k.f4Key.wasPressedThisFrame) LevelUp();
        if (k.f3Key.wasPressedThisFrame && playerHealth.Dead) GameLaunch.Restart();
        DamagePopups.Prune();
    }

    void Heal() { playerHealth.hp = playerHealth.maxHp; combat.mp = combat.MaxMp; }
    void LevelUp() => stats.AddXp(stats.XpToNext - stats.xp);

    void Setup()
    {
        if (white == null) white = Texture2D.whiteTexture;
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        small = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Normal };
        popup = new GUIStyle(label) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    void Bar(Rect r, float frac, Color c, string text)
    {
        Fill(r, new Color(0, 0, 0, 0.65f));
        Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(frac), r.height - 4), c);
        if (!string.IsNullOrEmpty(text)) GUI.Label(new Rect(r.x + 6, r.y - 1, r.width, r.height), text, small);
    }

    void Text(Rect r, string t, GUIStyle style, Color c)
    {
        var s = new GUIStyle(style);
        s.normal.textColor = Color.black; GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, s);
        s.normal.textColor = c; GUI.Label(r, t, s);
    }

    void OnGUI()
    {
        if (stats == null) return;
        Setup();
        float s = Screen.height / RefHeight;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = RefHeight;

        // --- player panel
        Fill(new Rect(10, 10, 330, 150), new Color(0.05f, 0.05f, 0.1f, 0.6f));
        Text(new Rect(20, 14, 300, 24), "SQUIRE  Lv " + stats.level, label, Color.white);
        Bar(new Rect(20, 40, 300, 20), (float)playerHealth.hp / playerHealth.maxHp, new Color(0.85f, 0.2f, 0.2f), "HP " + playerHealth.hp + "/" + playerHealth.maxHp);
        Bar(new Rect(20, 64, 300, 20), combat.mp / combat.MaxMp, new Color(0.25f, 0.5f, 0.95f), "MP " + Mathf.FloorToInt(combat.mp) + "/" + Mathf.FloorToInt(combat.MaxMp));
        Bar(new Rect(20, 88, 300, 12), (float)stats.xp / stats.XpToNext, new Color(0.95f, 0.8f, 0.2f), null);
        GUI.Label(new Rect(326, 84, 80, 18), "XP", small);
        StatRow(20, 106, "STR", stats.strength, stats.StrMod, 0);
        StatRow(125, 106, "DEX", stats.dexterity, stats.DexMod, 1);
        StatRow(230, 106, "INT", stats.intelligence, stats.IntMod, 2);
        GUI.Label(new Rect(20, 130, 320, 20), "AC " + stats.ArmorClass + "   Weapon " + stats.weaponDice + "d6" +
                  "   Gold " + inventory.gold + (stats.unspentPoints > 0 ? "   ! " + stats.unspentPoints + " points: Esc" : ""), small);

        // --- combo chain: slots, current move highlighted, colored link = affinity to the next move
        float x0 = W * 0.5f - 6 * 62f * 0.5f, y0 = H - 92;
        GUI.Label(new Rect(x0, y0 - 20, 400, 20), "COMBO  (" + loadout.TotalFrames() + " frames)", small);
        for (int i = 0; i < ComboLoadout.MaxSlots; i++)
        {
            var m = loadout.combo[i];
            bool unlocked = i < loadout.unlockedSlots;
            var r = new Rect(x0 + i * 62f, y0, 56, 44);
            Fill(r, !unlocked ? new Color(0.15f, 0.15f, 0.15f, 0.7f) : (m != null && m == combat.current ? new Color(0.95f, 0.8f, 0.25f, 0.95f) : new Color(0.1f, 0.12f, 0.2f, 0.8f)));
            if (!unlocked) { GUI.Label(new Rect(r.x + 14, r.y + 12, 40, 20), "Lv" + ComboLoadout.SlotLevel(i), small); continue; }
            if (m != null)
            {
                var st = new GUIStyle(small) { wordWrap = true, alignment = TextAnchor.MiddleCenter };
                st.normal.textColor = m == combat.current ? Color.black : Color.white;
                GUI.Label(r, m.displayName, st);
            }
            if (i + 1 < loadout.unlockedSlots && m != null && loadout.combo[i + 1] != null)
            {
                int p = m.TransitionPenalty(loadout.combo[i + 1]);
                Fill(new Rect(r.xMax, y0 + 18, 6, 8), p == 0 ? new Color(0.3f, 0.9f, 0.3f) : p <= 2 ? new Color(0.95f, 0.85f, 0.2f) : new Color(0.9f, 0.25f, 0.25f));
            }
        }

        // --- specials of the current element
        var kit = kits.Current;
        float sy = H - 150;
        GUI.Label(new Rect(10, sy - 4, 300, 20), "MAGIC: " + kit.element + "  (E to change)", small);
        SpecialLine(10, sy + 14, "K", kit.neutral);
        SpecialLine(10, sy + 30, "Up+K", kit.up);
        SpecialLine(10, sy + 46, "Down+K", kit.down);
        SpecialLine(10, sy + 62, "Fwd+K", kit.forward);

        // --- test tools
        float bx = W - 250, by = 10;
        Fill(new Rect(bx - 6, by - 4, 246, 250), new Color(0.05f, 0.05f, 0.1f, 0.6f));
        GUI.Label(new Rect(bx, by, 240, 20), "TEST TOOLS", small);
        if (GUI.Button(new Rect(bx, by + 22, 234, 26), "Respawn enemies (R)")) spawner.Respawn();
        GUI.Label(new Rect(bx, by + 54, 120, 22), "Enemy level " + spawner.enemyLevel, small);
        if (GUI.Button(new Rect(bx + 120, by + 52, 52, 24), "-")) { spawner.ChangeLevel(-1); spawner.Respawn(); }
        if (GUI.Button(new Rect(bx + 182, by + 52, 52, 24), "+")) { spawner.ChangeLevel(1); spawner.Respawn(); }
        spawner.autoRespawn = GUI.Toggle(new Rect(bx, by + 82, 234, 22), spawner.autoRespawn, " Auto respawn when all dead");
        if (GUI.Button(new Rect(bx, by + 108, 114, 26), "Heal (H)")) Heal();
        if (GUI.Button(new Rect(bx + 120, by + 108, 114, 26), "Level up (F4)")) LevelUp();
        if (GUI.Button(new Rect(bx, by + 140, 114, 26), "+50 XP (F1)")) stats.AddXp(50);
        if (GUI.Button(new Rect(bx + 120, by + 140, 114, 26), "+100 gold")) inventory.AddGold(100);
        if (GUI.Button(new Rect(bx, by + 172, 234, 26), "Element: " + kit.element + " (E)")) kits.Cycle();
        GUI.Label(new Rect(bx, by + 204, 240, 60), string.Join(System.Environment.NewLine, new[]
        {
            "Move: arrows/WASD   J attack   K magic",
            "Up/Down/Fwd + J = strong attack",
            "1-4 items   F talk   Esc menu"
        }), small);

        // --- quick item slots (keys 1-4) and status effects
        for (int i = 0; i < Inventory.QuickSlotCount; i++)
        {
            var def = ItemDatabase.Get(inventory.quickSlots[i]);
            var r = new Rect(10 + i * 158, H - 52, 152, 42);
            Fill(r, new Color(0.05f, 0.05f, 0.1f, 0.7f));
            string text = def != null ? def.name + "  x" + inventory.Count(def.id) : "(empty)";
            bool have = def != null && inventory.Count(def.id) > 0;
            var st = new GUIStyle(small) { wordWrap = true };
            st.normal.textColor = have ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            GUI.Label(new Rect(r.x + 6, r.y + 3, r.width - 8, r.height - 4), "[" + (i + 1) + "] " + text, st);
            float cd = inventory.CooldownFraction;
            if (cd > 0f) Fill(new Rect(r.x, r.yMax - 4, r.width * cd, 4), new Color(0.95f, 0.8f, 0.3f));
        }
        string effects = status != null ? status.Describe() : "";
        if (effects.Length > 0)
        {
            var es = new GUIStyle(label) { fontSize = 16 };
            Text(new Rect(10, 166, 320, 22), effects, es, new Color(1f, 0.85f, 0.4f));
        }

        // --- combat log
        var log = string.Join("\n", CombatLog.Lines);
        GUI.Label(new Rect(10, H - 290, 700, 120), log, small);

        if (playerHealth.Dead && !LoadingScreen.Busy)
        {
            Text(new Rect(W * 0.5f - 200, H * 0.4f, 400, 60), "DEFEATED", popup, new Color(1f, 0.4f, 0.4f));
            if (GUI.Button(new Rect(W * 0.5f - 165, H * 0.4f + 64, 160, 40), "Try again (F3)")) GameLaunch.Restart();
            if (GUI.Button(new Rect(W * 0.5f + 5, H * 0.4f + 64, 160, 40), "Title screen")) GameLaunch.ToTitle();
        }

        DrawWorld(s);
    }

    void StatRow(float x, float y, string name, int score, int mod, int index)
    {
        GUI.Label(new Rect(x, y, 110, 20), name + " " + score + " (" + (mod >= 0 ? "+" : "") + mod + ")", small);
    }

    void SpecialLine(float x, float y, string key, MoveData m)
    {
        if (m == null) return;
        bool afford = combat.mp >= m.mpCost;
        var st = new GUIStyle(small);
        st.normal.textColor = afford ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        GUI.Label(new Rect(x, y, 320, 18), key + ": " + m.displayName + " (" + Mathf.RoundToInt(m.mpCost) + " MP)", st);
    }

    // Enemy bars and floating numbers follow world positions.
    void DrawWorld(float s)
    {
        var cam = Camera.main; if (cam == null) return;

        foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            var h = e.GetComponent<Health>();
            if (h.Dead) continue;
            var sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up * 2.1f * Mathf.Abs(e.transform.localScale.y));
            float x = sp.x / s, y = (Screen.height - sp.y) / s;
            GUI.Label(new Rect(x - 50, y - 20, 140, 18), e.enemyName, small);
            Bar(new Rect(x - 36, y - 2, 72, 9), (float)h.hp / h.maxHp, new Color(0.85f, 0.25f, 0.25f), null);
            var fx = e.GetComponent<StatusEffects>();
            if (fx != null && fx.Count > 0) GUI.Label(new Rect(x - 50, y + 8, 180, 18), fx.Describe(), small);
        }

        foreach (var p in DamagePopups.Active)
        {
            float age = Time.unscaledTime - p.born;
            var sp = cam.WorldToScreenPoint(p.world + Vector3.up * age * 1.3f);
            var c = p.color; c.a = Mathf.Clamp01(1f - Mathf.Max(0f, age - 0.55f) / (DamagePopups.Life - 0.55f));
            var st = new GUIStyle(popup) { fontSize = Mathf.RoundToInt(24 * p.size) };
            Text(new Rect(sp.x / s - 60, (Screen.height - sp.y) / s - 20, 120, 40), p.text, st, c);
        }
    }
}
