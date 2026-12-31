using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// Pause menu (Esc / Tab / Start) and shop. Tabs: Status (assign level-up points, guild gear),
// Combo (assign sword moves to the combo chain and the strong-attack slots), Items (use items, set quick slots).
// IMGUI, mouse driven. The game is paused while it is open.
public class GameMenu : MonoBehaviour
{
    public static GameMenu Instance { get; private set; }

    public CharacterStats stats;
    public ComboLoadout loadout;
    public Inventory inventory;
    public Health health;
    public CombatController combat;
    public SpecialKits kits;

    bool open, shop;
    int tab, selSlot, selQuick;
    readonly int[] pending = new int[3]; // STR, DEX, INT points chosen but not confirmed yet
    string[] shopStock = new string[0];
    Vector2 scrollA, scrollB;
    string toast; float toastUntil;

    GUIStyle label, small, big, button, slotButton;
    Texture2D white;

    static readonly string[] TabNames = { "Status", "Combo", "Items" };
    static readonly string[] SlotNames = { "1", "2", "3", "4", "5", "6", "Up+Atk", "Down+Atk", "Fwd+Atk" };

    void Awake() { Instance = this; }

    // ---------------------------------------------------------------- open / close

    void Update()
    {
        var k = Keyboard.current; var g = Gamepad.current;
        bool toggle = (k != null && (k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame))
                      || (g != null && g.startButton.wasPressedThisFrame);
        if (!toggle) return;
        if (open || shop) CloseAll();
        else if (!GameState.Paused && !health.Dead) Open();
    }

    void Open()
    {
        open = true; tab = 0; selSlot = 0; selQuick = 0;
        System.Array.Clear(pending, 0, 3);
        GameState.Push();
    }

    public void OpenShop(string[] stock)
    {
        if (open || shop) return;
        shopStock = stock != null && stock.Length > 0 ? stock : ItemDatabase.All.Where(i => i.type == ItemType.Consumable).Select(i => i.id).ToArray();
        shop = true; scrollA = scrollB = Vector2.zero;
        GameState.Push();
    }

    void CloseAll()
    {
        if (!open && !shop) return;
        open = shop = false;
        System.Array.Clear(pending, 0, 3);
        GameState.Pop();
    }

    // ---------------------------------------------------------------- drawing helpers

    void Setup()
    {
        if (white == null) white = Texture2D.whiteTexture;
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Color.white } };
        small = new GUIStyle(label) { fontSize = 13 };
        big = new GUIStyle(label) { fontSize = 22, fontStyle = FontStyle.Bold };
        button = new GUIStyle(GUI.skin.button) { fontSize = 15 };
        slotButton = new GUIStyle(GUI.skin.button) { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleCenter };
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    static Color AffinityColor(int penalty) =>
        penalty == 0 ? new Color(0.3f, 0.9f, 0.3f) : penalty <= 2 ? new Color(0.95f, 0.85f, 0.2f) : new Color(0.9f, 0.25f, 0.25f);

    static string AffinityText(int penalty) =>
        penalty == 0 ? "smooth" : penalty <= 2 ? "+" + penalty + "f" : "slow +" + penalty + "f";

    void Toast(string text) { toast = text; toastUntil = Time.unscaledTime + 2f; }

    // ---------------------------------------------------------------- main draw

    void OnGUI()
    {
        if (!open && !shop) return;
        Setup();
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s;
        GUI.depth = -5;

        Fill(new Rect(0, 0, W, 720f), new Color(0, 0, 0, 0.65f));
        var panel = new Rect((W - 1080f) * 0.5f, 30f, 1080f, 660f);
        Fill(panel, new Color(0.07f, 0.08f, 0.14f, 0.97f));
        Fill(new Rect(panel.x, panel.y, panel.width, 3f), new Color(0.9f, 0.75f, 0.3f));

        if (shop) DrawShop(panel);
        else
        {
            for (int i = 0; i < TabNames.Length; i++)
            {
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = tab == i ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.65f, 0.85f);
                if (GUI.Button(new Rect(panel.x + 20f + i * 130f, panel.y + 14f, 120f, 36f), TabNames[i], button)) { tab = i; System.Array.Clear(pending, 0, 3); }
                GUI.backgroundColor = prev;
            }
            GUI.Label(new Rect(panel.xMax - 330f, panel.y + 18f, 310f, 30f), "Gold: " + inventory.gold + "      Esc: close", label);

            if (GUI.Button(new Rect(panel.xMax - 490f, panel.y + 14f, 140f, 36f), "Title screen", button)) { CloseAll(); GameLaunch.ToTitle(); return; }

            if (tab == 0) DrawStatus(panel);
            else if (tab == 1) DrawCombo(panel);
            else DrawItems(panel);
        }

        if (Time.unscaledTime < toastUntil)
        {
            Fill(new Rect(W * 0.5f - 200f, 640f, 400f, 34f), new Color(0, 0, 0, 0.85f));
            GUI.Label(new Rect(W * 0.5f - 190f, 644f, 380f, 28f), toast, label);
        }
    }

    // ---------------------------------------------------------------- Status tab

    void DrawStatus(Rect p)
    {
        int free = stats.unspentPoints - (pending[0] + pending[1] + pending[2]);
        int str = stats.strength + pending[0], dex = stats.dexterity + pending[1], intel = stats.intelligence + pending[2];

        GUILayout.BeginArea(new Rect(p.x + 30f, p.y + 70f, 480f, p.height - 90f));
        GUILayout.Label("Level " + stats.level + "     XP " + stats.xp + " / " + stats.XpToNext, big);
        GUILayout.Space(6f);
        var prevColor = label.normal.textColor;
        label.normal.textColor = free > 0 ? new Color(1f, 0.9f, 0.3f) : Color.white;
        GUILayout.Label("Points to assign: " + free + "   (" + CharacterStats.PointsPerLevel + " per level)", label);
        label.normal.textColor = prevColor;
        GUILayout.Space(8f);

        StatRow("STRENGTH", str, 0, free, "To-hit and weapon damage");
        StatRow("DEXTERITY", dex, 1, free, "Armor class: harder to hit");
        StatRow("INTELLIGENCE", intel, 2, free, "Spell to-hit, spell damage and MP");

        GUILayout.Space(10f);
        GUILayout.BeginHorizontal();
        GUI.enabled = pending[0] + pending[1] + pending[2] > 0;
        if (GUILayout.Button("Confirm", button, GUILayout.Height(32f), GUILayout.Width(130f)))
        {
            stats.SpendMany(pending[0], pending[1], pending[2]);
            System.Array.Clear(pending, 0, 3);
            Toast("Stats updated");
        }
        if (GUILayout.Button("Reset", button, GUILayout.Height(32f), GUILayout.Width(130f))) System.Array.Clear(pending, 0, 3);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.Space(16f);
        int hitBonus = Dice.Modifier(str), ac = 10 + Dice.Modifier(dex) + stats.armorBonus;
        int maxMp = Mathf.Max(10, 20 + (intel - 10) * 3);
        GUILayout.Label("Max HP " + stats.MaxHp + "     Max MP " + maxMp, label);
        GUILayout.Label("Armor class " + ac + "     Attack roll d20 " + (hitBonus >= 0 ? "+" : "") + hitBonus, label);
        GUILayout.Label("Weapon damage " + stats.weaponDice + "d6 " + (hitBonus >= 0 ? "+" : "") + hitBonus + "     Combo slots " + loadout.unlockedSlots + "/6", label);
        GUILayout.EndArea();

        // guild armory
        GUILayout.BeginArea(new Rect(p.x + 540f, p.y + 70f, 510f, p.height - 90f));
        GUILayout.Label("Guild armory", big);
        GUILayout.Label("Weapons (damage dice, issued by rank)", small);
        for (int i = 0; i < Gear.Weapons.Length; i++)
        {
            var w = Gear.Weapons[i];
            bool locked = w.minLevel > stats.level, equipped = stats.weaponIndex == i;
            GUILayout.BeginHorizontal();
            GUILayout.Label((equipped ? "▶ " : "   ") + w.name + "  (" + w.dice + "d6)", locked ? small : label, GUILayout.Width(330f));
            GUI.enabled = !locked && !equipped;
            if (GUILayout.Button(locked ? "Lv " + w.minLevel : equipped ? "Equipped" : "Equip", button, GUILayout.Width(110f)))
                stats.EquipWeapon(i);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(10f);
        GUILayout.Label("Armor", small);
        for (int i = 0; i < Gear.Armors.Length; i++)
        {
            var a = Gear.Armors[i];
            bool locked = a.minLevel > stats.level, equipped = stats.armorIndex == i;
            GUILayout.BeginHorizontal();
            GUILayout.Label((equipped ? "▶ " : "   ") + a.name + "  (AC +" + a.ac + ")", locked ? small : label, GUILayout.Width(330f));
            GUI.enabled = !locked && !equipped;
            if (GUILayout.Button(locked ? "Lv " + a.minLevel : equipped ? "Equipped" : "Equip", button, GUILayout.Width(110f)))
                stats.EquipArmor(i);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
        GUILayout.EndArea();
    }

    void StatRow(string name, int value, int index, int free, string hint)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name + "  " + value + "  (" + (Dice.Modifier(value) >= 0 ? "+" : "") + Dice.Modifier(value) + ")" + (pending[index] > 0 ? "   +" + pending[index] : ""), label, GUILayout.Width(300f));
        GUI.enabled = pending[index] > 0;
        if (GUILayout.Button("-", button, GUILayout.Width(36f), GUILayout.Height(28f))) pending[index]--;
        GUI.enabled = free > 0;
        if (GUILayout.Button("+", button, GUILayout.Width(36f), GUILayout.Height(28f))) pending[index]++;
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.Label(hint, small);
        GUILayout.Space(4f);
    }

    // ---------------------------------------------------------------- Combo tab

    MoveData GetSlot(int i)
    {
        if (i < 6) return loadout.combo[i];
        return i == 6 ? loadout.strongUp : i == 7 ? loadout.strongDown : loadout.strongForward;
    }

    void SetSlot(int i, MoveData m)
    {
        if (i < 6) loadout.combo[i] = m;
        else if (i == 6) loadout.strongUp = m;
        else if (i == 7) loadout.strongDown = m;
        else loadout.strongForward = m;
    }

    void DrawCombo(Rect p)
    {
        float x = p.x + 30f, y = p.y + 100f;
        GUI.Label(new Rect(x, y - 30f, 700f, 26f), "COMBO CHAIN  -  " + loadout.TotalFrames() + " frames in total", big);

        for (int i = 0; i < ComboLoadout.MaxSlots; i++)
        {
            var r = new Rect(x + i * 118f, y, 100f, 70f);
            if (i >= loadout.unlockedSlots)
            {
                Fill(r, new Color(0.15f, 0.15f, 0.18f, 0.9f));
                GUI.Label(new Rect(r.x + 10f, r.y + 22f, 90f, 30f), "Level " + ComboLoadout.SlotLevel(i), small);
                continue;
            }
            SlotButton(r, i);
            var m = loadout.combo[i];
            if (i + 1 < loadout.unlockedSlots && m != null && loadout.combo[i + 1] != null)
            {
                int pen = m.TransitionPenalty(loadout.combo[i + 1]);
                Fill(new Rect(r.xMax + 2f, r.y + 26f, 14f, 16f), AffinityColor(pen));
            }
        }

        float y2 = y + 120f;
        GUI.Label(new Rect(x, y2 - 30f, 700f, 26f), "STRONG ATTACKS  (hold a direction + attack)", big);
        for (int i = 0; i < 3; i++) SlotButton(new Rect(x + i * 118f, y2, 100f, 70f), 6 + i);

        // slot actions
        var cur = GetSlot(selSlot);
        GUI.Label(new Rect(x + 380f, y2 - 4f, 330f, 24f), "Selected: " + SlotNames[selSlot] + (cur != null ? "  -  " + cur.displayName : "  -  empty"), label);
        GUI.enabled = cur != null;
        if (GUI.Button(new Rect(x + 380f, y2 + 28f, 150f, 30f), "Clear slot", button)) SetSlot(selSlot, null);
        GUI.enabled = true;

        // legend + specials
        GUI.Label(new Rect(x + 740f, y2 - 4f, 300f, 24f), "Link colour = affinity between neighbours:", small);
        Fill(new Rect(x + 740f, y2 + 24f, 14f, 14f), AffinityColor(0)); GUI.Label(new Rect(x + 758f, y2 + 20f, 80f, 22f), "smooth", small);
        Fill(new Rect(x + 820f, y2 + 24f, 14f, 14f), AffinityColor(2)); GUI.Label(new Rect(x + 838f, y2 + 20f, 80f, 22f), "+2 frames", small);
        Fill(new Rect(x + 920f, y2 + 24f, 14f, 14f), AffinityColor(8)); GUI.Label(new Rect(x + 938f, y2 + 20f, 90f, 22f), "+8 frames", small);

        // known moves
        float ly = y2 + 90f;
        GUI.Label(new Rect(x, ly - 28f, 700f, 26f), "SWORD MOVES  -  click one to put it in the selected slot", big);
        var list = new Rect(x, ly + 2f, p.width - 60f, p.yMax - ly - 20f);
        GUILayout.BeginArea(list);
        scrollA = GUILayout.BeginScrollView(scrollA);
        var prevMove = selSlot >= 1 && selSlot < 6 ? loadout.combo[selSlot - 1] : null;
        var nextMove = selSlot < 5 ? loadout.combo[selSlot + 1] : null;
        if (loadout.knownMoves != null)
        {
            foreach (var m in loadout.knownMoves)
            {
                if (m == null) continue;
                bool locked = m.requiredLevel > stats.level;
                GUILayout.BeginHorizontal();
                GUILayout.Label(m.displayName, locked ? small : label, GUILayout.Width(190f));
                GUILayout.Label(m.entry + " > " + m.exit, small, GUILayout.Width(130f));
                GUILayout.Label("S" + m.startupFrames + " A" + m.activeFrames + " R" + m.recoveryFrames + "  (" + m.TotalFrames + "f)", small, GUILayout.Width(170f));
                string aff = "";
                if (selSlot < 6)
                {
                    if (prevMove != null) aff += "after " + prevMove.displayName + ": " + AffinityText(prevMove.TransitionPenalty(m)) + "   ";
                    if (nextMove != null && selSlot + 1 < loadout.unlockedSlots) aff += "before " + nextMove.displayName + ": " + AffinityText(m.TransitionPenalty(nextMove));
                }
                GUILayout.Label(aff, small, GUILayout.Width(380f));
                GUI.enabled = !locked && (selSlot >= 6 || selSlot < loadout.unlockedSlots);
                if (GUILayout.Button(locked ? "Lv " + m.requiredLevel : "Assign", button, GUILayout.Width(90f))) SetSlot(selSlot, m);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void SlotButton(Rect r, int i)
    {
        var m = GetSlot(i);
        var prev = GUI.backgroundColor;
        GUI.backgroundColor = selSlot == i ? new Color(1f, 0.85f, 0.3f) : new Color(0.55f, 0.6f, 0.85f);
        if (GUI.Button(r, (m != null ? m.displayName : "(empty)") + "\n[" + SlotNames[i] + "]", slotButton)) selSlot = i;
        GUI.backgroundColor = prev;
    }

    // ---------------------------------------------------------------- Items tab

    void DrawItems(Rect p)
    {
        float x = p.x + 30f, y = p.y + 100f;
        GUI.Label(new Rect(x, y - 30f, 800f, 26f), "QUICK SLOTS  -  usable during combat (keys 1-4 / d-pad)", big);
        for (int i = 0; i < Inventory.QuickSlotCount; i++)
        {
            var def = ItemDatabase.Get(inventory.quickSlots[i]);
            string text = "[" + (i + 1) + "]  " + (def != null ? def.name + "  x" + inventory.Count(def.id) : "(empty)");
            var prev = GUI.backgroundColor;
            GUI.backgroundColor = selQuick == i ? new Color(1f, 0.85f, 0.3f) : new Color(0.55f, 0.6f, 0.85f);
            if (GUI.Button(new Rect(x + i * 255f, y, 245f, 54f), text, slotButton)) selQuick = i;
            GUI.backgroundColor = prev;
        }
        GUI.Label(new Rect(x, y + 62f, 700f, 22f), "Selected slot: " + (selQuick + 1) + "  -  press \"Set\" on an item to put it there.", small);
        if (GUI.Button(new Rect(x + 760f, y + 60f, 230f, 28f), "Clear selected slot", button)) inventory.ClearQuick(selQuick);

        float ly = y + 120f;
        GUI.Label(new Rect(x, ly - 28f, 800f, 26f), "INVENTORY", big);
        GUILayout.BeginArea(new Rect(x, ly + 2f, p.width - 60f, p.yMax - ly - 20f));
        scrollA = GUILayout.BeginScrollView(scrollA);
        bool any = false;
        foreach (var kv in inventory.Items().ToList())
        {
            var d = ItemDatabase.Get(kv.Key);
            if (d == null) continue;
            any = true;
            GUILayout.BeginHorizontal();
            GUILayout.Label(d.name + "  x" + kv.Value, label, GUILayout.Width(260f));
            GUILayout.Label(d.description + (d.type == ItemType.Treasure ? "  (sells for " + d.SellPrice + "g)" : ""), small, GUILayout.Width(500f));
            if (d.type == ItemType.Consumable)
            {
                if (GUILayout.Button("Use", button, GUILayout.Width(70f))) { if (!inventory.Use(d.id)) Toast("It would have no effect"); }
                if (GUILayout.Button("Set", button, GUILayout.Width(70f))) { inventory.AssignQuick(selQuick, d.id); Toast(d.name + " -> slot " + (selQuick + 1)); }
            }
            GUILayout.EndHorizontal();
        }
        if (!any) GUILayout.Label("Your pack is empty.", small);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // ---------------------------------------------------------------- Shop

    void DrawShop(Rect p)
    {
        GUI.Label(new Rect(p.x + 30f, p.y + 14f, 500f, 34f), "SHOP", big);
        GUI.Label(new Rect(p.xMax - 330f, p.y + 18f, 310f, 30f), "Gold: " + inventory.gold + "      Esc: leave", label);

        GUILayout.BeginArea(new Rect(p.x + 30f, p.y + 70f, 500f, p.height - 90f));
        GUILayout.Label("For sale", big);
        scrollA = GUILayout.BeginScrollView(scrollA);
        foreach (var id in shopStock)
        {
            var d = ItemDatabase.Get(id);
            if (d == null) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(d.name + "\n" + d.description, small, GUILayout.Width(300f));
            GUILayout.Label(d.price + "g", label, GUILayout.Width(60f));
            GUI.enabled = inventory.gold >= d.price;
            if (GUILayout.Button("Buy", button, GUILayout.Width(80f), GUILayout.Height(34f)))
            {
                if (inventory.TryBuy(id)) Toast("Bought " + d.name);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUILayout.BeginArea(new Rect(p.x + 560f, p.y + 70f, 490f, p.height - 90f));
        GUILayout.Label("Your items", big);
        if (GUILayout.Button("Sell all treasure", button, GUILayout.Height(30f)))
        {
            int total = 0;
            foreach (var kv in inventory.Items().ToList())
            {
                var d = ItemDatabase.Get(kv.Key);
                if (d == null || d.type != ItemType.Treasure) continue;
                for (int i = 0; i < kv.Value; i++) { inventory.TrySell(kv.Key); total += d.SellPrice; }
            }
            Toast(total > 0 ? "Sold treasure for " + total + "g" : "No treasure to sell");
        }
        scrollB = GUILayout.BeginScrollView(scrollB);
        foreach (var kv in inventory.Items().ToList())
        {
            var d = ItemDatabase.Get(kv.Key);
            if (d == null) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(d.name + "  x" + kv.Value, label, GUILayout.Width(250f));
            GUILayout.Label(d.SellPrice + "g", label, GUILayout.Width(60f));
            if (GUILayout.Button("Sell", button, GUILayout.Width(80f))) { if (inventory.TrySell(kv.Key)) Toast("Sold " + d.name); }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
