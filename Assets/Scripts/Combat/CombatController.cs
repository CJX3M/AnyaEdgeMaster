using System.Collections.Generic;
using UnityEngine;

// Frame-based combat state machine, ticked from PlayerController.FixedUpdate at 60 fps.
// Hit resolution uses D&D rules: d20 + modifier vs target AC, damage dice + modifier.
// If the first attack of a combo hits a target, the rest of that combo auto-hits it.
[RequireComponent(typeof(ComboLoadout), typeof(Rigidbody2D), typeof(CharacterStats))]
public class CombatController : MonoBehaviour
{
    public enum Phase { Idle, Startup, Active, Recovery }

    public MoveData special, specialUp, specialDown, specialForward;
    public float mp = 20f, mpRegenPerSec = 2f;
    public int bufferFrames = 12;
    public int comboResetFrames = 30;
    public int lateAttackFrames = 20; // an attack asked for too late to chain is kept this long and starts the combo again once she is on guard
    public Animator animator; // optional; fires move.animTrigger

    public Phase phase { get; private set; } = Phase.Idle;
    public MoveData current { get; private set; }
    public MoveData chainedFrom { get; private set; }     // the move that 'current' cut short at its chainFrame; null = it started on its own
    public int ComboIndex => comboIndex;
    public bool Busy => phase != Phase.Idle;
    public int facing = 1;
    public float MaxMp => stats.MaxMp;
    public float PhaseProgress => Mathf.Clamp01(frame / (float)Mathf.Max(1, phaseLength));

    ComboLoadout loadout;
    CharacterStats stats;
    Health self;
    Rigidbody2D rb;
    AnyaRig rig;
    int frame, phaseLength, comboIndex, idleFrames;
    int bufferedSpecial;
    // One queued attack at most. It waits for the current move to finish (or to reach its chainFrame), and is only accepted
    // while the running move can be followed by another combo hit (chainOpen).
    bool queuedAttack, chainOpen;
    Vector2 queuedDir, heldDir, lateDir;
    int lateAttack;                       // frames left of the attack asked for while no combo hit could follow
    bool hitDone;
    readonly HashSet<Health> comboLocked = new HashSet<Health>(); // targets already hit by this combo's first attack

    void Awake()
    {
        loadout = GetComponent<ComboLoadout>(); stats = GetComponent<CharacterStats>();
        self = GetComponent<Health>(); rb = GetComponent<Rigidbody2D>(); rig = GetComponent<AnyaRig>();
        mp = stats.MaxMp;
    }

    public void Tick(InputState input)
    {
        if (input.attack)
        {
            if (phase == Phase.Idle || chainOpen) { queuedAttack = true; queuedDir = input.move; }
            else { lateAttack = lateAttackFrames + 1; lateDir = input.move; }
        }
        if (input.special) bufferedSpecial = bufferFrames;
        heldDir = input.move;
        mp = Mathf.Min(MaxMp, mp + mpRegenPerSec * Time.fixedDeltaTime);

        if (phase == Phase.Idle)
        {
            if (++idleFrames > comboResetFrames) ResetCombo();
            if (!TryStartSpecial())
            {
                if (!queuedAttack && lateAttack > 0) { queuedAttack = true; queuedDir = lateDir; ResetCombo(); }
                TryStartAttack(false);
            }
        }
        else Advance();

        if (bufferedSpecial > 0) bufferedSpecial--;
        if (lateAttack > 0) lateAttack--;
    }

    public void Interrupt()
    {
        phase = Phase.Idle; current = null; bufferedSpecial = 0; lateAttack = 0; ResetCombo(); DropQueue();
    }

    // Back to the first combo slot. Does not touch the queued attack: while idle this runs every frame.
    void ResetCombo() { comboIndex = 0; comboLocked.Clear(); }

    void DropQueue() { queuedAttack = false; chainOpen = false; }

    void Advance()
    {
        frame++;
        if (phase == Phase.Startup && frame >= phaseLength)
        {
            SetPhase(Phase.Active, current.activeFrames);
            hitDone = false;
        }
        if (phase == Phase.Active)
        {
            if (!hitDone && frame >= Mathf.Min(current.hitFrame, phaseLength - 1)) { DoHit(); hitDone = true; }
            if (frame >= phaseLength) SetPhase(Phase.Recovery, current.recoveryFrames);
        }
        else if (phase == Phase.Recovery)
        {
            // Magic can still cancel the recovery; a queued attack starts at the chainFrame of the move, or once it has fully finished.
            if (TryStartSpecial()) return;
            if (chainOpen && current.chainFrame >= 0 && frame >= current.chainFrame)
            {
                var from = current;
                if (queuedAttack && TryStartAttack(true)) { chainedFrom = from; return; }
                DropQueue(); ResetCombo(); // too late for the next hit: she recovers and the combo starts over
            }
            if (frame >= phaseLength)
            {
                // The affinity penalty is added as extra startup of the chained move.
                if (queuedAttack && TryStartAttack(true)) return;
                phase = Phase.Idle; idleFrames = 0; current = null;
                DropQueue(); // combo over: drop anything still queued
            }
        }
    }

    bool TryStartSpecial()
    {
        if (bufferedSpecial <= 0) return false;
        var m = PickSpecial();
        if (m == null || mp < m.mpCost) return false;
        mp -= m.mpCost; bufferedSpecial = 0; ResetCombo(); DropQueue();
        Begin(m, 0);
        return true;
    }

    bool TryStartAttack(bool chaining)
    {
        if (!queuedAttack) return false;
        queuedAttack = false;

        MoveData m; int penalty = 0; bool open = false;
        var strong = StrongFor(queuedDir);
        if (strong != null) { m = strong; ResetCombo(); }
        else
        {
            if (comboIndex >= loadout.unlockedSlots || loadout.combo[comboIndex] == null) ResetCombo();
            m = loadout.combo[comboIndex];
            if (m == null) return false;
            if (chaining && comboIndex > 0) penalty = loadout.combo[comboIndex - 1].TransitionPenalty(m);
            comboIndex++;
            open = comboIndex < loadout.unlockedSlots && loadout.combo[comboIndex] != null; // is there a next hit to queue?
        }
        Begin(m, penalty);
        chainOpen = open;
        return true;
    }

    MoveData StrongFor(Vector2 d)
    {
        if (d.y > 0.5f) return loadout.strongUp;
        if (d.y < -0.5f) return loadout.strongDown;
        if (Mathf.Abs(d.x) > 0.5f && (int)Mathf.Sign(d.x) == facing) return loadout.strongForward;
        return null;
    }

    MoveData PickSpecial()
    {
        var d = heldDir;
        if (d.y > 0.5f && specialUp) return specialUp;
        if (d.y < -0.5f && specialDown) return specialDown;
        if (Mathf.Abs(d.x) > 0.5f && (int)Mathf.Sign(d.x) == facing && specialForward) return specialForward;
        return special;
    }

    void Begin(MoveData m, int penalty)
    {
        current = m; chainedFrom = null; lateAttack = 0;
        SetPhase(Phase.Startup, m.startupFrames + penalty);
        if (animator && !string.IsNullOrEmpty(m.animTrigger)) animator.SetTrigger(m.animTrigger);
        float stepSpeed = m.stepForward * 60f / Mathf.Max(1, m.TotalFrames);
        rb.linearVelocity = new Vector2(facing * stepSpeed, rb.linearVelocity.y);
    }

    void SetPhase(Phase p, int len) { phase = p; phaseLength = Mathf.Max(1, len); frame = 0; }

    // Where a move hits. With the sword, the front edge goes as far as the equipped weapon reaches.
    void HitBox(MoveData move, int dir, out Vector2 center, out Vector2 size)
    {
        float reach = stats != null && (!move.IsMagic || move.weaponBased) ? Gear.Weapons[stats.weaponIndex].reach : 0f;
        center = (Vector2)transform.position + new Vector2(dir * (move.hitboxOffset.x + reach * 0.5f), move.hitboxOffset.y);
        size = move.hitboxSize + new Vector2(reach, 0f);
    }

    void DoHit()
    {
        var move = current;
        int dir = facing;
        HitBox(move, dir, out var center, out var size);
        bool firstOfCombo = comboIndex <= 1;

        if (move.vfx == SpecialVfx.Pillar) HitFx.Pillar(new Vector3(center.x, transform.position.y, 0f), move.vfxColor, move.hitboxSize.y);
        else if (move.vfx == SpecialVfx.Nova) HitFx.Nova(transform.position + Vector3.up, move.vfxColor, move.hitboxSize.x * 0.5f);

        // Magic cast with the hand comes out of it; the sword slashes and everything else use the offset of the move.
        Vector2 origin = center;
        if (move.IsMagic && rig != null && rig.CastPoint(out var palm)) { origin = palm; HitFx.Release(palm, move.vfxColor); }

        var struck = new HashSet<Health>();          // shared by the blade and its projectile: each enemy takes the move once
        if (move.projectilePrefab)
        {
            var go = Instantiate(move.projectilePrefab, origin, Quaternion.identity);
            var proj = go.GetComponent<Projectile>();
            if (proj) proj.Launch(dir, self.team, h => { if (!struck.Add(h)) return false; ResolveAttack(h, move, dir, firstOfCombo); return true; });
            if (!move.weaponBased) return; // imbued sword skills also swing the blade
        }
        var found = Physics2D.OverlapBoxAll(center, size, 0f);
        for (int i = 0; i < found.Length; i++)
        {
            var h = found[i].GetComponentInParent<Health>();
            if (h == null || h.team == self.team || h.Dead || !struck.Add(h)) continue;
            ResolveAttack(h, move, dir, firstOfCombo);
        }
    }

    void ResolveAttack(Health target, MoveData move, int dir, bool firstOfCombo)
    {
        var defender = target.GetComponentInParent<IDefender>();
        int ac = defender != null ? defender.ArmorClass : 10;
        bool useStr = !move.IsMagic || move.weaponBased;
        int mod = useStr ? stats.StrMod : stats.IntMod;
        string name = string.IsNullOrEmpty(move.displayName) ? move.name : move.displayName;

        bool hit;
        string rollText;
        if (!move.IsMagic && !firstOfCombo && comboLocked.Contains(target))
        {
            hit = true; rollText = "combo follow-up auto-hit";
        }
        else
        {
            int roll = Dice.Roll(20);
            int total = roll + mod;
            hit = roll == 20 || (roll != 1 && total >= ac);
            rollText = "d20=" + roll + " " + (mod >= 0 ? "+" : "") + mod + " = " + total + " vs AC " + ac;
        }

        if (!hit)
        {
            CombatLog.Add(name + " MISS (" + rollText + ")");
            DamagePopups.Spawn(target.transform.position + Vector3.up * 1.9f, "MISS", new Color(0.8f, 0.85f, 0.95f));
            if (firstOfCombo) comboLocked.Remove(target);
            return;
        }

        int dice = move.IsMagic && !move.weaponBased
            ? move.magicDice
            : Mathf.Clamp(stats.weaponDice + move.bonusDice, 1, CharacterStats.MaxWeaponDice) + (move.weaponBased ? move.magicDice : 0);
        int dmg = Mathf.Max(1, Dice.RollMany(dice, 6) + mod);
        var resist = target.GetComponentInParent<IResist>();
        string note = "";
        if (move.hasElement && resist != null)
        {
            float mult = resist.ElementMultiplier(move.element);
            if (!Mathf.Approximately(mult, 1f))
            {
                dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * mult));
                note = mult > 1f ? " WEAK!" : " resisted";
            }
        }
        if (!move.IsMagic && firstOfCombo) comboLocked.Add(target);
        CombatLog.Add(name + " HIT (" + rollText + ") for " + dmg + " [" + dice + "d6" + (mod >= 0 ? "+" : "") + mod + "]");
        Color fxColor = move.IsMagic ? move.vfxColor : new Color(1f, 0.93f, 0.7f);
        Vector3 at = target.transform.position + Vector3.up * 1.1f;
        bool strong = move.IsMagic || dmg >= 12;
        HitFx.Hit(at, fxColor, strong);
        DamagePopups.Spawn(at + Vector3.up * 0.8f, dmg + note, move.IsMagic ? fxColor : Color.white, strong ? 1.4f : 1f);
        target.Apply(new HitInfo
        {
            damage = dmg,
            knockback = new Vector2(move.knockback.x * dir, move.knockback.y),
            source = gameObject
        });

        if (!target.Dead && move.inflictsStatus && Random.value < move.statusChance)
        {
            var fx = target.GetComponentInParent<StatusEffects>();
            if (fx != null)
            {
                if (resist != null && resist.ImmuneTo(move.status))
                    DamagePopups.Spawn(at + Vector3.up * 1.4f, "IMMUNE", new Color(0.8f, 0.8f, 0.85f));
                else
                    fx.Apply(move.status, move.statusSeconds, move.statusPower);
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        if (current == null) return;
        Gizmos.color = Color.red;
        HitBox(current, facing, out var center, out var size);
        Gizmos.DrawWireCube(center, size);
    }
}
