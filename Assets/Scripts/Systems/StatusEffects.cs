using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum StatusType { Poison, Burn, Stun, Slow }

// Implemented by anything that resists elements or is immune to statuses (see EnemyAI).
public interface IResist
{
    float ElementMultiplier(Element e);   // damage multiplier for elemental moves: 0.5 resists, 1.5 is weak to it
    bool ImmuneTo(StatusType t);
}

// Timed status effects on the player and on enemies.
//   Poison / Burn : lose HP every second. Burn from fire magic lasts 10+ seconds; its damage per tick comes from the spell.
//   Stun          : cannot act or move (lightning magic immobilises enemies for a moment).
//   Slow          : moves and attacks more slowly (ice magic chills enemies).
// The affected character is tinted and sheds small particles of the status colour.
[RequireComponent(typeof(Health))]
public class StatusEffects : MonoBehaviour
{
    class Active
    {
        public StatusType type;
        public float left, tick;
        public int power;
    }

    public const float SlowMultiplier = 0.6f;

    readonly List<Active> active = new List<Active>();
    Health health;
    float fxTimer;

    public bool Stunned => Has(StatusType.Stun);
    public float SpeedMultiplier => Has(StatusType.Slow) ? SlowMultiplier : 1f;
    public int Count => active.Count;

    void Awake() { health = GetComponent<Health>(); }

    public bool Has(StatusType t)
    {
        foreach (var a in active) if (a.type == t) return true;
        return false;
    }

    // power = damage per tick for Poison / Burn (0 uses the default).
    public void Apply(StatusType t, float seconds, int power = 0)
    {
        if (health.Dead) return;
        foreach (var a in active)
            if (a.type == t)
            {
                a.left = Mathf.Max(a.left, seconds);
                a.power = Mathf.Max(a.power, power);
                return;
            }
        active.Add(new Active { type = t, left = seconds, power = power });
        CombatLog.Add(Label(t) + "!");
        DamagePopups.Spawn(transform.position + Vector3.up * HeadHeight, Label(t), ColorOf(t));
    }

    public bool Cure(StatusType t) => active.RemoveAll(a => a.type == t) > 0;

    public bool CureAll()
    {
        bool any = active.Count > 0;
        active.Clear();
        return any;
    }

    public string Describe()
    {
        if (active.Count == 0) return "";
        var sb = new StringBuilder();
        foreach (var a in active) sb.Append(Label(a.type)).Append(' ').Append(Mathf.CeilToInt(a.left)).Append("s   ");
        return sb.ToString();
    }

    // Colour to tint the character with while a status is active (burn > stun > slow > poison).
    public bool TryTint(out Color c)
    {
        c = Color.white;
        if (Has(StatusType.Burn)) c = ColorOf(StatusType.Burn);
        else if (Has(StatusType.Stun)) c = ColorOf(StatusType.Stun);
        else if (Has(StatusType.Slow)) c = ColorOf(StatusType.Slow);
        else if (Has(StatusType.Poison)) c = ColorOf(StatusType.Poison);
        else return false;
        return true;
    }

    float HeadHeight => 2.2f * Mathf.Abs(transform.lossyScale.y);

    void Update()
    {
        if (health.Dead) { active.Clear(); return; }
        float dt = Time.deltaTime; // scaled time: statuses freeze while a menu is open

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var a = active[i];
            a.left -= dt;
            if (a.type == StatusType.Poison || a.type == StatusType.Burn)
            {
                a.tick += dt;
                while (a.tick >= 1f)
                {
                    a.tick -= 1f;
                    int dmg = a.power > 0 ? a.power : (a.type == StatusType.Poison ? 2 : 3);
                    health.Drain(dmg);
                    DamagePopups.Spawn(transform.position + Vector3.up * (HeadHeight - 0.3f), "-" + dmg, ColorOf(a.type), 0.8f);
                    if (health.Dead) return;
                }
            }
            if (a.left <= 0f) active.RemoveAt(i);
        }

        EmitParticles(dt);
    }

    void EmitParticles(float dt)
    {
        if (active.Count == 0) return;
        fxTimer -= dt;
        if (fxTimer > 0f) return;
        fxTimer = 0.09f;
        float h = Mathf.Abs(transform.lossyScale.y);
        Vector3 basePos = transform.position;
        foreach (var a in active)
        {
            switch (a.type)
            {
                case StatusType.Burn:      // flames licking up the body
                    HitFx.Trail(basePos + Vector3.up * Random.Range(0.2f, 1.7f) * h + Vector3.right * Random.Range(-0.3f, 0.3f), ColorOf(a.type));
                    break;
                case StatusType.Slow:      // ice crystals drifting off
                    if (Random.value < 0.5f) HitFx.Trail(basePos + Vector3.up * Random.Range(0.2f, 1.7f) * h + Vector3.right * Random.Range(-0.35f, 0.35f), ColorOf(a.type));
                    break;
                case StatusType.Stun:      // sparks crackling around the head
                    HitFx.Trail(basePos + Vector3.up * Random.Range(1.2f, 1.9f) * h + Vector3.right * Random.Range(-0.45f, 0.45f), ColorOf(a.type));
                    break;
                case StatusType.Poison:
                    if (Random.value < 0.3f) HitFx.Trail(basePos + Vector3.up * Random.Range(0.3f, 1.5f) * h, ColorOf(a.type));
                    break;
            }
        }
    }

    public static string Label(StatusType t)
    {
        switch (t)
        {
            case StatusType.Poison: return "POISON";
            case StatusType.Burn: return "BURN";
            case StatusType.Stun: return "STUN";
            default: return "CHILLED";
        }
    }

    public static Color ColorOf(StatusType t)
    {
        switch (t)
        {
            case StatusType.Poison: return new Color(0.55f, 0.9f, 0.35f);
            case StatusType.Burn: return new Color(1f, 0.55f, 0.15f);
            case StatusType.Stun: return new Color(1f, 0.95f, 0.4f);
            default: return new Color(0.6f, 0.85f, 1f);
        }
    }
}
