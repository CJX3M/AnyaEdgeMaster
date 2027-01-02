using System.Collections.Generic;

public enum ItemType { Consumable, Treasure }

public class ItemDef
{
    public string id, name, description;
    public ItemType type;
    public int price;                       // buy price; sells for full price (treasure) or half (consumable)
    public int healHp, healMp;
    public StatusType[] cures = new StatusType[0];
    public bool curesAll;

    public int SellPrice => type == ItemType.Treasure ? price : price / 2;
}

// All items live in code so the game needs no asset setup. Add a line here to add an item.
public static class ItemDatabase
{
    static readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();

    public static readonly string[] Treasures = { "old_coin", "silver_cup", "ruby" };

    static ItemDatabase()
    {
        Add(new ItemDef { id = "health_potion_small", name = "Small Health Potion", description = "Restores 30 HP.", price = 25, healHp = 30 });
        Add(new ItemDef { id = "health_potion", name = "Health Potion", description = "Restores 70 HP.", price = 60, healHp = 70 });
        Add(new ItemDef { id = "mana_potion", name = "Mana Potion", description = "Restores 25 MP.", price = 40, healMp = 25 });
        Add(new ItemDef { id = "antidote", name = "Antidote", description = "Cures poison.", price = 20, cures = new[] { StatusType.Poison } });
        Add(new ItemDef { id = "burn_salve", name = "Burn Salve", description = "Cures burns.", price = 20, cures = new[] { StatusType.Burn } });
        Add(new ItemDef { id = "smelling_salts", name = "Smelling Salts", description = "Wakes you up from a stun.", price = 30, cures = new[] { StatusType.Stun } });
        Add(new ItemDef { id = "panacea", name = "Panacea", description = "Restores 20 HP and cures every status effect.", price = 120, healHp = 20, curesAll = true });

        Add(new ItemDef { id = "old_coin", name = "Old Coin", description = "Worn but valuable to a collector.", type = ItemType.Treasure, price = 15 });
        Add(new ItemDef { id = "silver_cup", name = "Silver Cup", description = "Engraved with a noble crest.", type = ItemType.Treasure, price = 80 });
        Add(new ItemDef { id = "ruby", name = "Ruby", description = "A small, flawless gem.", type = ItemType.Treasure, price = 150 });
    }

    static void Add(ItemDef d) { items[d.id] = d; }

    public static ItemDef Get(string id) => id != null && items.TryGetValue(id, out var d) ? d : null;
    public static IEnumerable<ItemDef> All => items.Values;
}

// Guild armory: better gear is issued as the squire ranks up.
public static class Gear
{
    public struct Weapon { public string name; public int dice; public int minLevel; public float reach; }
    public struct Armor { public string name; public int ac; public int minLevel; }

    // Weapon damage is N d6 + STR modifier, capped at 8 dice.
    // reach: how much further than the Recruit Sword it hits, in world units; the same as the drawn blade is longer (see build_swords.py).
    public static readonly Weapon[] Weapons =
    {
        new Weapon { name = "Recruit Sword", dice = 1, minLevel = 1 },
        new Weapon { name = "Guard Sword", dice = 2, minLevel = 3, reach = 0.03f },
        new Weapon { name = "Sergeant's Blade", dice = 3, minLevel = 6, reach = 0.06f },
        new Weapon { name = "Lieutenant's Saber", dice = 4, minLevel = 9, reach = 0.09f },
        new Weapon { name = "Captain's Claymore", dice = 5, minLevel = 12, reach = 0.13f },
        new Weapon { name = "Commander's Edge", dice = 6, minLevel = 16, reach = 0.16f },
        new Weapon { name = "Marshal's Blade", dice = 7, minLevel = 20, reach = 0.19f },
        new Weapon { name = "Royal Guard Greatsword", dice = 8, minLevel = 25, reach = 0.23f },
    };

    // AC = 10 + DEX modifier + armor bonus.
    public static readonly Armor[] Armors =
    {
        new Armor { name = "Leather Jerkin", ac = 2, minLevel = 1 },
        new Armor { name = "Chain Vest", ac = 4, minLevel = 4 },
        new Armor { name = "Guard Plate", ac = 6, minLevel = 8 },
        new Armor { name = "Knight Plate", ac = 8, minLevel = 14 },
    };
}
