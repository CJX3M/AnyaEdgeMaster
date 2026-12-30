using UnityEngine;

// One enemy. Melee enemies chase and swing; ranged enemies keep their distance and throw things.
// Magic statuses work on enemies: stun freezes them in place, slow stretches their movement and attack timers.
[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class EnemyAI : MonoBehaviour, IDefender, IResist
{
    public Transform target;
    public string enemyName = "Grunt";
    public int armorClass = 11;
    public int attackBonus = 2;
    public int damageDice = 1, damageBonus = 1; // damageDice x d6 + damageBonus
    public float speed = 2.5f, attackRange = 1.3f;
    public int windupFrames = 30, cooldownFrames = 60;
    public int xpReward = 25;
    public int goldReward = 10;
    [Range(0f, 1f)] public float treasureChance = 0.15f;

    [Header("Status attack (what this enemy can inflict on the player)")]
    public bool inflictsStatus;
    public StatusType inflicts = StatusType.Poison;
    [Range(0f, 1f)] public float statusChance = 0.3f;
    public float statusSeconds = 6f;

    [Header("Ranged")]
    public bool ranged;
    public GameObject projectilePrefab;
    public float preferredRange = 5f; // a ranged enemy tries to stay about this far away

    [Header("Elemental damage multipliers (0.5 resists, 1.5 is weak) and status immunities")]
    public float fireMultiplier = 1f;
    public float iceMultiplier = 1f;
    public float lightningMultiplier = 1f;
    public bool immuneBurn, immuneSlow, immuneStun, immunePoison;

    public int ArmorClass => armorClass;
    public float SwordAngle { get; private set; } = 30f;
    public float AttackProgress { get; private set; } = -1f; // 0..1 through the attack, -1 when not attacking

    public float ElementMultiplier(Element e)
    {
        switch (e)
        {
            case Element.Fire: return fireMultiplier;
            case Element.Ice: return iceMultiplier;
            default: return lightningMultiplier;
        }
    }

    public bool ImmuneTo(StatusType t)
    {
        switch (t)
        {
            case StatusType.Burn: return immuneBurn;
            case StatusType.Slow: return immuneSlow;
            case StatusType.Stun: return immuneStun;
            default: return immunePoison;
        }
    }

    Rigidbody2D rb; Health health; StatusEffects status;
    int stun, timer, strikeHold;
    bool winding;
    float tickAcc;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>(); health = GetComponent<Health>(); status = GetComponent<StatusEffects>();
        health.team = 1;
        health.Damaged += h =>
        {
            stun = health.hitstunFrames; winding = false; timer = cooldownFrames / 2;
            rb.linearVelocity = h.knockback;
        };
        health.Died += () =>
        {
            CombatLog.Add(enemyName + " defeated (+" + xpReward + " XP)");
            if (target)
            {
                var s = target.GetComponent<CharacterStats>(); if (s) s.AddXp(xpReward);
                var inv = target.GetComponent<Inventory>();
                if (inv != null)
                {
                    inv.AddGold(goldReward);
                    DamagePopups.Spawn(transform.position + Vector3.up * 2.4f, "+" + goldReward + "g", new Color(1f, 0.85f, 0.3f));
                    if (Random.value < treasureChance)
                    {
                        string id = ItemDatabase.Treasures[Random.Range(0, ItemDatabase.Treasures.Length)];
                        inv.Add(id, 1);
                        CombatLog.Add("Found " + ItemDatabase.Get(id).name + "!");
                    }
                }
            }
            Destroy(gameObject, 0.3f);
        };
    }

    void FixedUpdate()
    {
        if (health.Dead || target == null) return;
        if (strikeHold > 0) { if (--strikeHold == 0) SwordAngle = 30f; }
        if (strikeHold > 0) AttackProgress = 0.55f + 0.45f * (1f - strikeHold / 10f);
        else if (!winding) AttackProgress = -1f;
        if (stun > 0) { stun--; SwordAngle = 60f; return; }

        // Stun: rooted and cannot attack. Slow: movement and every attack timer run at a fraction of the speed.
        if (status != null && status.Stunned)
        {
            winding = false; AttackProgress = -1f;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        float rate = status != null ? status.SpeedMultiplier : 1f;
        tickAcc += rate;
        int steps = (int)tickAcc;
        tickAcc -= steps;

        float dx = target.position.x - transform.position.x;
        int dir = dx >= 0 ? 1 : -1;
        float dist = Mathf.Abs(dx);
        var s0 = transform.localScale; transform.localScale = new Vector3(Mathf.Abs(s0.x) * dir, s0.y, s0.z);

        if (winding)
        {
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            float prog = 1f - timer / (float)Mathf.Max(1, windupFrames);
            SwordAngle = Mathf.Lerp(30f, 135f, prog);
            AttackProgress = 0.5f * prog;
            timer -= steps;
            if (timer <= 0)
            {
                if (ranged) Shoot(dir); else Strike(dir);
                winding = false; timer = cooldownFrames; SwordAngle = -60f; strikeHold = 10; AttackProgress = 0.55f;
            }
            return;
        }
        timer = Mathf.Max(0, timer - steps);

        if (ranged)
        {
            float move = 0f;
            if (dist < preferredRange - 1f) move = -dir;            // too close: back away
            else if (dist > preferredRange + 1.5f) move = dir;      // too far: close in
            rb.linearVelocity = new Vector2(move * speed * rate, rb.linearVelocity.y);
            if (dist <= attackRange && timer <= 0) { winding = true; timer = windupFrames; }
            return;
        }

        if (dist > attackRange) rb.linearVelocity = new Vector2(dir * speed * rate, rb.linearVelocity.y);
        else
        {
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            if (timer <= 0) { winding = true; timer = windupFrames; }
        }
    }

    void Strike(int dir)
    {
        var hits = Physics2D.OverlapBoxAll((Vector2)transform.position + new Vector2(dir * 0.9f, 0.8f), new Vector2(1.4f, 1.2f), 0f);
        foreach (var c in hits)
        {
            var h = c.GetComponentInParent<Health>();
            if (h == null || h.team == health.team || h.Dead) continue;
            TryHit(h, dir);
            return;
        }
    }

    void Shoot(int dir)
    {
        if (projectilePrefab == null) return;
        var sc = transform.localScale;
        var go = Instantiate(projectilePrefab, transform.position + new Vector3(dir * 0.7f * Mathf.Abs(sc.x), 1.1f * Mathf.Abs(sc.y), 0f), Quaternion.identity);
        var proj = go.GetComponent<Projectile>();
        if (proj != null) proj.Launch(dir, health.team, h => { TryHit(h, dir); return true; });
    }

    // d20 + attack bonus vs the target's armor class, then damage dice + bonus.
    void TryHit(Health h, int dir)
    {
        var def = h.GetComponentInParent<IDefender>();
        int ac = def != null ? def.ArmorClass : 10;
        int roll = Dice.Roll(20), total = roll + attackBonus;
        bool hit = roll == 20 || (roll != 1 && total >= ac);
        if (!hit)
        {
            DamagePopups.Spawn(h.transform.position + Vector3.up * 1.9f, "MISS", new Color(0.8f, 0.85f, 0.95f));
            CombatLog.Add(enemyName + " misses (d20=" + roll + "+" + attackBonus + " = " + total + " vs AC " + ac + ")");
            return;
        }
        int dmg = Mathf.Max(1, Dice.RollMany(damageDice, 6) + damageBonus);
        CombatLog.Add(enemyName + " hits you (d20=" + roll + "+" + attackBonus + " = " + total + " vs AC " + ac + ") for " + dmg);
        Vector3 at = h.transform.position + Vector3.up * 1.1f;
        HitFx.Hit(at, new Color(1f, 0.35f, 0.3f), dmg >= 8);
        DamagePopups.Spawn(at + Vector3.up * 0.8f, dmg.ToString(), new Color(1f, 0.35f, 0.3f), dmg >= 8 ? 1.4f : 1f);
        h.Apply(new HitInfo { damage = dmg, knockback = new Vector2(dir * 4f, 2f), source = gameObject });
        if (inflictsStatus && Random.value < statusChance)
        {
            var fx = h.GetComponent<StatusEffects>();
            if (fx != null) fx.Apply(inflicts, statusSeconds);
        }
    }
}
