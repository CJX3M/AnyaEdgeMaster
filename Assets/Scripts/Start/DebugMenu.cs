using UnityEngine;

// Debug start: where to begin, and with what level, gear, moves, spells, enemies and items. Opened from the title.
public class DebugMenu
{
    static readonly string[] SpellKeys = { "K", "Up + K", "Down + K", "Fwd + K" };

    readonly StartCatalog catalog = StartCatalog.Load();
    StartConfig c;

    public DebugMenu() { c = StartConfig.Saved(catalog); }

    public void Save() => c.Save();

    public void Begin() { c.Save(); GameLaunch.Begin(c); }

    // Returns false when the menu should close.
    public bool Draw(Rect v)
    {
        Ui.Fill(v, new Color(0.03f, 0.03f, 0.06f, 0.88f));
        float x = (v.width - 1240f) * 0.5f, y = (v.height - 700f) * 0.5f;

        Ui.Label(new Rect(x, y, 300f, 30f), "DEBUG START", 24, Ui.Gold, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < Stage.All.Length; i++)
        {
            var s = Stage.All[i];
            if (Ui.Button(new Rect(x + i * 312f, y + 42f, 304f, 48f), s.label + (s.placeholder ? "  (placeholder)" : ""), true, c.stage == s.id, 18)) c.SetStage(s.id);
        }

        Character(new Rect(x, y + 108f, 400f, 520f));
        Magic(new Rect(x + 420f, y + 108f, 400f, 260f));
        Enemies(new Rect(x + 420f, y + 376f, 400f, 250f));
        Items(new Rect(x + 840f, y + 108f, 400f, 520f));

        float by = y + 648f;
        bool open = !Ui.Button(new Rect(x, by, 200f, 48f), "Back  (Esc)", true, false, 17);
        if (Ui.Button(new Rect(x + 216f, by, 200f, 48f), "Reset", true, false, 17)) c = StartConfig.Default(catalog);
        if (Ui.Button(new Rect(x + 840f, by, 400f, 48f), "START  (Enter)", true, true, 20)) Begin();
        return open;
    }

    static void Title(float x, float y, string text) => Ui.Label(new Rect(x, y, 390f, 22f), text, 15, Ui.Gold, TextAnchor.MiddleLeft, true);

    void Character(Rect p)
    {
        Title(p.x, p.y, "LEVEL");
        int d = 0;
        if (Ui.Button(new Rect(p.x, p.y + 28f, 60f, 40f), "-5", c.level > 1)) d = -5;
        if (Ui.Button(new Rect(p.x + 66f, p.y + 28f, 60f, 40f), "-1", c.level > 1)) d = -1;
        if (Ui.Button(new Rect(p.x + 274f, p.y + 28f, 60f, 40f), "+1", c.level < StartConfig.MaxLevel)) d = 1;
        if (Ui.Button(new Rect(p.x + 340f, p.y + 28f, 60f, 40f), "+5", c.level < StartConfig.MaxLevel)) d = 5;
        Ui.Label(new Rect(p.x + 126f, p.y + 28f, 148f, 40f), c.level.ToString(), 28, Ui.Text, TextAnchor.MiddleCenter, true);
        if (d != 0) c.SetLevel(c.level + d, catalog);
        Ui.Label(new Rect(p.x, p.y + 74f, 400f, 20f), CharacterStats.PointsPerLevel * c.level + " stat points to spend in the pause menu", 13, Ui.Dim);

        Title(p.x, p.y + 112f, "WEAPON");
        c.weapon = Choice(new Rect(p.x, p.y + 140f, 400f, 40f), c.weapon, Gear.Weapons.Length, i => Gear.Weapons[i].minLevel, i => Gear.Weapons[i].name + "  (" + Gear.Weapons[i].dice + "d6)");
        Title(p.x, p.y + 200f, "ARMOR");
        c.armor = Choice(new Rect(p.x, p.y + 228f, 400f, 40f), c.armor, Gear.Armors.Length, i => Gear.Armors[i].minLevel, i => Gear.Armors[i].name + "  (AC +" + Gear.Armors[i].ac + ")");

        Title(p.x, p.y + 290f, "SWORD COMBO");
        Ui.Label(new Rect(p.x + 140f, p.y + 290f, 260f, 22f), "click a slot to change it", 13, Ui.Dim, TextAnchor.MiddleRight);
        int slots = ComboLoadout.SlotsAt(c.level);
        for (int i = 0; i < ComboLoadout.MaxSlots; i++)
        {
            var r = new Rect(p.x + i % 3 * 136f, p.y + 318f + i / 3 * 62f, 128f, 54f);
            string name = "(empty)";
            foreach (var m in catalog.swordMoves) if (m.name == c.combo[i]) name = m.displayName;
            if (Ui.Button(r, i < slots ? (i + 1) + ". " + name : "Level " + ComboLoadout.SlotLevel(i), i < slots, false, 13)) c.CycleCombo(i, catalog);
        }
    }

    // "< name >" over a list whose entries unlock with the level.
    int Choice(Rect r, int index, int count, System.Func<int, int> minLevel, System.Func<int, string> text)
    {
        bool more = index + 1 < count && minLevel(index + 1) <= c.level;
        if (Ui.Button(new Rect(r.x, r.y, r.height, r.height), "<", index > 0)) index--;
        else if (Ui.Button(new Rect(r.xMax - r.height, r.y, r.height, r.height), ">", more)) index++;
        Ui.Label(new Rect(r.x + r.height, r.y, r.width - 2f * r.height, r.height), text(index), 16, Ui.Text, TextAnchor.MiddleCenter);
        return index;
    }

    void Magic(Rect p)
    {
        Title(p.x, p.y, "MAGIC");
        Ui.Label(new Rect(p.x + 60f, p.y, 340f, 22f), "top: starting element, below: spells on / off", 13, Ui.Dim, TextAnchor.MiddleRight);
        for (int k = 0; k < catalog.kits.Length; k++)
        {
            var kit = catalog.kits[k];
            float x = p.x + 62f + k * 114f;
            if (Ui.Button(new Rect(x, p.y + 28f, 108f, 36f), kit.element.ToString(), true, c.element == k)) c.element = k;
            var spells = new[] { kit.neutral, kit.up, kit.down, kit.forward };
            for (int s = 0; s < spells.Length; s++)
            {
                if (k == 0) Ui.Label(new Rect(p.x, p.y + 72f + s * 42f, 60f, 36f), SpellKeys[s], 12, Ui.Dim);
                var m = spells[s]; if (m == null) continue;
                var r = new Rect(x, p.y + 72f + s * 42f, 108f, 36f);
                bool locked = m.requiredLevel > c.level, on = c.HasSpell(m);
                if (Ui.Button(r, locked ? "Level " + m.requiredLevel : on ? m.displayName : "off", !locked, false, 12)) c.ToggleSpell(m);
                if (on) Ui.Fill(new Rect(r.x, r.y, 4f, r.height), Ui.Gold);
            }
        }
    }

    void Enemies(Rect p)
    {
        Title(p.x, p.y, "ENEMIES");
        for (int i = 0; i < StartConfig.EnemyNames.Length; i++)
        {
            string id = StartConfig.EnemyNames[i];
            int n = StartConfig.Get(c.enemies, id);
            int d = Row(p, i, id, n, 0, StartConfig.MaxPerEnemy);
            if (d != 0) { StartConfig.Set(c.enemies, id, n + d); c.ownEnemies = true; }
        }
        int lv = Row(p, StartConfig.EnemyNames.Length, "Enemy level", c.enemyLevel, 1, StartConfig.MaxLevel);
        if (lv != 0) { c.enemyLevel += lv; c.ownEnemyLevel = true; }
    }

    void Items(Rect p)
    {
        Title(p.x, p.y, "ITEMS");
        c.gold = Mathf.Clamp(c.gold + 100 * Row(p, 0, "Gold", c.gold, 0, 99900), 0, 99900);
        int i = 1;
        foreach (var d in ItemDatabase.All)
        {
            int n = StartConfig.Get(c.items, d.id), change = Row(p, i++, d.name, n, 0, StartConfig.MaxPerItem);
            if (change != 0) StartConfig.Set(c.items, d.id, n + change);
        }
    }

    static int Row(Rect p, int i, string name, int value, int min, int max)
    {
        float y = p.y + 28f + i * 37f;
        Ui.Label(new Rect(p.x, y, 220f, 32f), name, 15, value > 0 ? Ui.Text : Ui.Dim);
        return Ui.Stepper(new Rect(p.x + 230f, y, 170f, 32f), value.ToString(), value > min, value < max);
    }
}
