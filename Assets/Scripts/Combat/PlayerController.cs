using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CombatController), typeof(Health))]
[RequireComponent(typeof(CharacterStats), typeof(ComboLoadout))]
public class PlayerController : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float cityMoveSpeed = 1.5f; // Anya only: relaxed walk while no enemy is near (see AnyaRig.InCombat)

    Rigidbody2D rb; CombatController combat; Health health; CharacterStats stats; ComboLoadout loadout; StatusEffects status; AnyaRig anya;
    int hitstunLeft;
    InputState latched;

    void Awake()
    {
        Time.fixedDeltaTime = 1f / 60f;
        rb = GetComponent<Rigidbody2D>(); combat = GetComponent<CombatController>();
        health = GetComponent<Health>(); stats = GetComponent<CharacterStats>(); loadout = GetComponent<ComboLoadout>();
        status = GetComponent<StatusEffects>(); anya = GetComponent<AnyaRig>();
        health.team = 0;
        health.SetMax(stats.MaxHp, true);
        stats.LeveledUp += lvl => { loadout.LevelUp(lvl); health.SetMax(stats.MaxHp, true); };
        stats.Changed += () => health.SetMax(stats.MaxHp, false);
        health.Damaged += OnDamaged;
        health.Died += () => CombatLog.Add("The squire has fallen...");
    }

    void Update()
    {
        // Menus and dialogue pause the game: swallow input so nothing is queued meanwhile.
        if (GameState.Paused) { latched = default; return; }
        var s = GameInput.Read();
        latched.move = s.move;
        latched.attack |= s.attack; latched.special |= s.special;
    }

    void FixedUpdate()
    {
        var input = latched;
        latched.attack = latched.special = false;
        if (health.Dead) { rb.linearVelocity = Vector2.zero; return; }
        if (hitstunLeft > 0) { hitstunLeft--; return; }
        if (status != null && status.Stunned)
        {
            combat.Interrupt();
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        combat.Tick(input);
        if (!combat.Busy)
        {
            float speed = (anya != null && !anya.InCombat ? cityMoveSpeed : moveSpeed) * (status != null ? status.SpeedMultiplier : 1f);
            if (Mathf.Abs(input.move.x) > 0.1f) combat.facing = input.move.x > 0 ? 1 : -1;
            rb.linearVelocity = new Vector2(input.move.x * speed, rb.linearVelocity.y);
        }
        else if (anya != null && anya.MoveStep(out float dx))
            rb.linearVelocity = new Vector2(combat.facing * dx / Time.fixedDeltaTime, rb.linearVelocity.y);   // the feet decide how far she goes
        else rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.85f, rb.linearVelocity.y);
        var s0 = transform.localScale; transform.localScale = new Vector3(Mathf.Abs(s0.x) * combat.facing, s0.y, s0.z);
    }

    void OnDamaged(HitInfo h)
    {
        hitstunLeft = health.hitstunFrames;
        combat.Interrupt();
        rb.linearVelocity = h.knockback;
    }
}
