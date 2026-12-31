using System;
using UnityEngine;

// Player RPG stats. STR: to-hit and damage. DEX: armor class. INT: spell to-hit, spell damage, MP.
public class CharacterStats : MonoBehaviour, IDefender
{
    public const int PointsPerLevel = 4;
    public const int MaxWeaponDice = 8;

    public int level = 1;
    public int xp;
    public int strength = 10, dexterity = 10, intelligence = 10;
    public int unspentPoints = PointsPerLevel;
    [Range(1, MaxWeaponDice)] public int weaponDice = 1; // each die is a d6
    public int armorBonus = 2;

    public event Action Changed;
    public event Action<int> LeveledUp;

    public int StrMod => Dice.Modifier(strength);
    public int DexMod => Dice.Modifier(dexterity);
    public int IntMod => Dice.Modifier(intelligence);
    public int ArmorClass => 10 + DexMod + armorBonus;
    public int MaxHp => 20 + level * 6;
    public int MaxMp => Mathf.Max(10, 20 + (intelligence - 10) * 3);
    public int XpToNext => 50 * level;

    public bool Spend(int stat)
    {
        if (unspentPoints <= 0) return false;
        if (stat == 0) strength++; else if (stat == 1) dexterity++; else intelligence++;
        unspentPoints--;
        Changed?.Invoke();
        return true;
    }

    public void AddXp(int amount)
    {
        xp += amount;
        while (xp >= XpToNext)
        {
            xp -= XpToNext;
            level++;
            unspentPoints += PointsPerLevel;
            CombatLog.Add("Level up! Now level " + level + " (+" + PointsPerLevel + " stat points)");
            LeveledUp?.Invoke(level);
        }
        Changed?.Invoke();
    }

    // Begins the game at this level, with every point still to be assigned.
    public void StartAt(int newLevel)
    {
        level = Mathf.Max(1, newLevel); xp = 0;
        unspentPoints = PointsPerLevel * level;
        LeveledUp?.Invoke(level);
        Changed?.Invoke();
    }

    public void SetWeaponDice(int dice)
    {
        weaponDice = Mathf.Clamp(dice, 1, MaxWeaponDice);
        Changed?.Invoke();
    }

    public int weaponIndex, armorIndex;
    public string WeaponName => Gear.Weapons[weaponIndex].name;
    public string ArmorName => Gear.Armors[armorIndex].name;

    public bool EquipWeapon(int i)
    {
        if (i < 0 || i >= Gear.Weapons.Length || Gear.Weapons[i].minLevel > level) return false;
        weaponIndex = i;
        weaponDice = Gear.Weapons[i].dice;
        Changed?.Invoke();
        return true;
    }

    public bool EquipArmor(int i)
    {
        if (i < 0 || i >= Gear.Armors.Length || Gear.Armors[i].minLevel > level) return false;
        armorIndex = i;
        armorBonus = Gear.Armors[i].ac;
        Changed?.Invoke();
        return true;
    }

    // Applies a batch of stat points (STR, DEX, INT) in one go. Returns false if there are not enough points.
    public bool SpendMany(int str, int dex, int intel)
    {
        int total = str + dex + intel;
        if (total <= 0 || total > unspentPoints) return false;
        strength += str; dexterity += dex; intelligence += intel;
        unspentPoints -= total;
        Changed?.Invoke();
        return true;
    }
}
