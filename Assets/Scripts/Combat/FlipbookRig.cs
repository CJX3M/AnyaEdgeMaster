using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class FlipClip
{
    public string name;
    public Sprite[] frames;
    public float fps = 12f;
    public bool loop = true;
}

// Frame-by-frame sprite animation driven by game state. Attack clips are scrubbed by the move's own
// startup / active / recovery phases, so the visible contact lines up with the real hit frames.
public class FlipbookRig : MonoBehaviour
{
    public SpriteRenderer sr;
    public FlipClip[] clips;
    public Color tint = Color.white;
    [Header("Where the hit lands inside an attack clip (0..1)")]
    public float startupEnd = 0.40f;
    public float activeEnd = 0.55f;

    CombatController combat;
    EnemyAI enemy;
    Health health;
    Rigidbody2D rb;
    StatusEffects status;
    readonly Dictionary<string, FlipClip> map = new Dictionary<string, FlipClip>();
    string current;
    float time, flash;

    void Awake()
    {
        combat = GetComponent<CombatController>();
        enemy = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();
        status = GetComponent<StatusEffects>();
        foreach (var c in clips) map[c.name] = c;
        health.Damaged += _ => flash = 0.15f;
    }

    void Update()
    {
        string want = "Idle";
        float scrub = -1f;

        if (health.Dead) want = "Die";
        else if (combat != null && combat.phase != CombatController.Phase.Idle && combat.current != null)
        {
            want = string.IsNullOrEmpty(combat.current.animTrigger) ? "Attack" : combat.current.animTrigger;
            float p = combat.PhaseProgress;
            switch (combat.phase)
            {
                case CombatController.Phase.Startup: scrub = p * startupEnd; break;
                case CombatController.Phase.Active: scrub = Mathf.Lerp(startupEnd, activeEnd, p); break;
                default: scrub = Mathf.Lerp(activeEnd, 1f, p); break;
            }
        }
        else if (enemy != null && enemy.AttackProgress >= 0f) { want = "Attack"; scrub = enemy.AttackProgress; }
        else if (rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.3f) want = "Walk";

        if (!map.TryGetValue(want, out var clip)) return;
        if (want != current) { current = want; time = 0f; }
        time += Time.deltaTime;

        int n = clip.frames.Length, idx;
        if (scrub >= 0f) idx = Mathf.Clamp(Mathf.FloorToInt(scrub * n), 0, n - 1);
        else if (clip.loop) idx = Mathf.FloorToInt(time * clip.fps) % n;
        else idx = Mathf.Min(n - 1, Mathf.FloorToInt(time * clip.fps));
        sr.sprite = clip.frames[idx];

        flash = Mathf.Max(0f, flash - Time.deltaTime);
        Color baseColor = tint;
        if (status != null && status.TryTint(out var statusColor)) baseColor = Color.Lerp(tint, statusColor, 0.45f);
        sr.color = Color.Lerp(baseColor, Color.white, flash / 0.15f);
    }
}
