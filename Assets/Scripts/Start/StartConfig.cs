using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Everything chosen in the debug menu. Saved between sessions; the level sets the best gear and what is locked.
[Serializable]
public class StartConfig
{
    [Serializable] public class Count { public string id; public int n; }

    public const int MaxLevel = 30, MaxPerEnemy = 5, MaxPerItem = 99;
    public static readonly string[] EnemyNames = { "Grunt", "Imp", "Slinger", "Brute", "Guard" };   // prefab names in EnemySpawner

    const string Key = "debugStart";

    public bool custom;                         // false = New Game: the level starts just as the scene defines it
    public string stage = "city";
    public int level = 1, weapon, armor, element;
    public string[] combo = new string[ComboLoadout.MaxSlots];      // MoveData asset names; "" = empty
    public List<string> spellsOff = new List<string>();
    public List<Count> enemies = new List<Count>(), items = new List<Count>();
    public int enemyLevel = 1, gold = 200;
    public bool ownEnemies, ownEnemyLevel;      // changed by hand: no longer follow the stage / the level

    public static StartConfig Default(StartCatalog catalog)
    {
        var c = new StartConfig { custom = true };
        for (int i = 0; i < c.combo.Length; i++) c.combo[i] = i < ComboLoadout.FirstSlots && i < catalog.swordMoves.Length ? catalog.swordMoves[i].name : "";
        foreach (var kv in Inventory.StartItems) Set(c.items, kv.Key, kv.Value);
        c.SetStage("city");
        return c;
    }

    public static StartConfig Saved(StartCatalog catalog)
    {
        var c = Default(catalog);
        try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key, "{}"), c); }
        catch (ArgumentException) { return Default(catalog); }
        if (c.combo == null || c.combo.Length != ComboLoadout.MaxSlots) return Default(catalog);
        c.custom = true; c.element = Mathf.Clamp(c.element, 0, Mathf.Max(0, catalog.kits.Length - 1));
        int weapon = c.weapon, armor = c.armor;
        c.SetLevel(c.level, catalog);
        c.weapon = Mathf.Clamp(weapon, 0, c.weapon); c.armor = Mathf.Clamp(armor, 0, c.armor);
        return c;
    }

    public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }

    public static int Get(List<Count> list, string id) { var c = list.Find(q => q.id == id); return c != null ? c.n : 0; }

    public static void Set(List<Count> list, string id, int n)
    {
        var c = list.Find(q => q.id == id);
        if (c == null) list.Add(c = new Count { id = id });
        c.n = n;
    }

    public void SetStage(string id)
    {
        stage = id;
        if (ownEnemies) return;
        var suggested = Stage.Get(id).enemies;
        foreach (var e in EnemyNames) Set(enemies, e, suggested.TryGetValue(e, out var n) ? n : 0);
    }

    public void SetLevel(int value, StartCatalog catalog)
    {
        level = Mathf.Clamp(value, 1, MaxLevel);
        weapon = Array.FindLastIndex(Gear.Weapons, w => w.minLevel <= level);
        armor = Array.FindLastIndex(Gear.Armors, a => a.minLevel <= level);
        if (!ownEnemyLevel) enemyLevel = level;
        for (int i = 0; i < combo.Length; i++) if (!catalog.swordMoves.Any(m => m.name == combo[i] && m.requiredLevel <= level)) combo[i] = "";
    }

    // The next choice for a combo slot: every sword move of her level, then empty.
    public void CycleCombo(int slot, StartCatalog catalog)
    {
        var names = catalog.swordMoves.Where(m => m.requiredLevel <= level).Select(m => m.name).ToList();
        names.Add("");
        combo[slot] = names[(names.IndexOf(combo[slot]) + 1) % names.Count];
    }

    public bool HasSpell(MoveData m) => m != null && m.requiredLevel <= level && !spellsOff.Contains(m.name);

    public void ToggleSpell(MoveData m) { if (!spellsOff.Remove(m.name)) spellsOff.Add(m.name); }
}
