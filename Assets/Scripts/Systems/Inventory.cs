using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// Gold, items and four quick slots. Quick slots are used live during combat (keys 1-4, or d-pad);
// the pause menu manages them and uses items without a cooldown.
[RequireComponent(typeof(Health), typeof(CombatController))]
public class Inventory : MonoBehaviour
{
    public const int QuickSlotCount = 4;

    public int gold = 200;
    public string[] quickSlots = new string[QuickSlotCount];
    public float quickCooldown = 0.6f;

    public event Action Changed;

    readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    float lastQuick = -10f;
    Health health;
    CombatController combat;
    StatusEffects status;

    public float CooldownFraction => Mathf.Clamp01(1f - (Time.time - lastQuick) / quickCooldown);

    void Awake()
    {
        health = GetComponent<Health>();
        combat = GetComponent<CombatController>();
        status = GetComponent<StatusEffects>();
        if (counts.Count == 0)
        {
            StartWith(StartItems, gold);
        }
    }

    // What a new game begins with.
    public static readonly Dictionary<string, int> StartItems = new Dictionary<string, int>
    {
        { "health_potion_small", 3 }, { "mana_potion", 1 }, { "antidote", 2 }, { "burn_salve", 1 }
    };

    // Replaces the whole pack; the first consumables go to the quick slots.
    public void StartWith(Dictionary<string, int> items, int startGold)
    {
        counts.Clear();
        gold = Mathf.Max(0, startGold);
        foreach (var kv in items) Add(kv.Key, kv.Value);
        var usable = items.Keys.Where(id => Count(id) > 0 && ItemDatabase.Get(id).type == ItemType.Consumable).ToList();
        for (int i = 0; i < QuickSlotCount; i++) quickSlots[i] = i < usable.Count ? usable[i] : null;
        Changed?.Invoke();
    }

    public int Count(string id) => counts.TryGetValue(id, out var n) ? n : 0;

    public IEnumerable<KeyValuePair<string, int>> Items() =>
        counts.Where(kv => kv.Value > 0).OrderBy(kv => ItemDatabase.Get(kv.Key)?.name);

    public void Add(string id, int n = 1)
    {
        if (ItemDatabase.Get(id) == null || n <= 0) return;
        counts[id] = Count(id) + n;
        Changed?.Invoke();
    }

    public bool Remove(string id, int n = 1)
    {
        if (Count(id) < n) return false;
        counts[id] = Count(id) - n;
        Changed?.Invoke();
        return true;
    }

    public void AddGold(int amount)
    {
        gold = Mathf.Max(0, gold + amount);
        Changed?.Invoke();
    }

    public bool TryBuy(string id)
    {
        var d = ItemDatabase.Get(id);
        if (d == null || gold < d.price) return false;
        gold -= d.price;
        Add(id, 1);
        return true;
    }

    public bool TrySell(string id)
    {
        var d = ItemDatabase.Get(id);
        if (d == null || !Remove(id, 1)) return false;
        AddGold(d.SellPrice);
        return true;
    }

    public void AssignQuick(int slot, string id)
    {
        if (slot < 0 || slot >= QuickSlotCount) return;
        quickSlots[slot] = id;
        Changed?.Invoke();
    }

    public void ClearQuick(int slot) => AssignQuick(slot, null);

    // Applies the item to the player. Returns false (and keeps the item) when it would do nothing.
    public bool Use(string id)
    {
        var d = ItemDatabase.Get(id);
        if (d == null || d.type != ItemType.Consumable || Count(id) <= 0) return false;

        int healed = Mathf.Min(d.healHp, health.maxHp - health.hp);
        float mpGain = Mathf.Min(d.healMp, combat.MaxMp - combat.mp);
        bool cured = false;
        if (status != null)
        {
            if (d.curesAll) cured = status.CureAll();
            foreach (var t in d.cures) cured |= status.Cure(t);
        }

        if (healed <= 0 && mpGain <= 0f && !cured)
        {
            CombatLog.Add(d.name + ": no effect right now.");
            return false;
        }

        health.hp += healed;
        combat.mp += mpGain;
        Remove(id, 1);
        var at = transform.position + Vector3.up * 2f;
        if (healed > 0) DamagePopups.Spawn(at, "+" + healed, new Color(0.4f, 1f, 0.5f));
        if (mpGain > 0f) DamagePopups.Spawn(at + Vector3.up * 0.4f, "+" + Mathf.RoundToInt(mpGain) + " MP", new Color(0.45f, 0.7f, 1f));
        if (cured) DamagePopups.Spawn(at + Vector3.up * 0.8f, "CURED", new Color(1f, 1f, 0.7f));
        CombatLog.Add("Used " + d.name);
        return true;
    }

    public bool UseQuick(int slot)
    {
        if (slot < 0 || slot >= QuickSlotCount || Time.time - lastQuick < quickCooldown) return false;
        if (!Use(quickSlots[slot])) return false;
        lastQuick = Time.time;
        return true;
    }

    void Update()
    {
        if (GameState.Paused || health.Dead) return;
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.digit1Key.wasPressedThisFrame) UseQuick(0);
            if (k.digit2Key.wasPressedThisFrame) UseQuick(1);
            if (k.digit3Key.wasPressedThisFrame) UseQuick(2);
            if (k.digit4Key.wasPressedThisFrame) UseQuick(3);
        }
        var g = Gamepad.current;
        if (g != null)
        {
            if (g.dpad.left.wasPressedThisFrame) UseQuick(0);
            if (g.dpad.up.wasPressedThisFrame) UseQuick(1);
            if (g.dpad.right.wasPressedThisFrame) UseQuick(2);
            if (g.dpad.down.wasPressedThisFrame) UseQuick(3);
        }
    }
}
