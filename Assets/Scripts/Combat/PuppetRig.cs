using UnityEngine;

// Code-driven bone rig: poses the arm+sword from the combat phase so move timing is visible.
// Works with placeholder blocks now; later assign your own sprite parts to the same transforms.
public class PuppetRig : MonoBehaviour
{
    public Transform torso, head, legL, legR, armPivot;
    public SpriteRenderer[] renderers;

    CombatController combat;
    EnemyAI enemy;
    Health health;
    Rigidbody2D rb;
    Vector3 torsoPos, headPos;
    Color[] baseColors;
    float flash, t;
    Sprite sparkSprite;

    // Sword angle in degrees: 0 = forward, positive = up.
    static float StanceAngle(Stance s)
    {
        switch (s)
        {
            case Stance.High: return 135f;
            case Stance.Mid: return 25f;
            case Stance.Low: return -70f;
            default: return 0f; // Forward (thrust)
        }
    }

    void Awake()
    {
        combat = GetComponent<CombatController>();
        enemy = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();
        torsoPos = torso.localPosition; headPos = head.localPosition;
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
        if (renderers.Length > 0) sparkSprite = renderers[0].sprite;
        health.Damaged += OnDamaged;
    }

    void OnDamaged(HitInfo h)
    {
        flash = 0.15f;
        var go = new GameObject("HitSpark");
        go.transform.position = transform.position + Vector3.up * 1.2f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sparkSprite; sr.color = new Color(1f, 0.85f, 0.3f); sr.sortingOrder = 20;
        go.AddComponent<Spark>();
    }

    void Update()
    {
        t += Time.deltaTime;
        float sword = 35f, lean = 0f;

        if (combat != null) PosePlayer(ref sword, ref lean);
        else if (enemy != null) { sword = enemy.SwordAngle; lean = sword < 0f ? -10f : 0f; }

        armPivot.localRotation = Quaternion.Euler(0, 0, sword);

        float speed = rb ? Mathf.Abs(rb.linearVelocity.x) : 0f;
        float walk = Mathf.Min(1f, speed / 3f);
        float swing = Mathf.Sin(t * 12f) * 28f * walk;
        legL.localRotation = Quaternion.Euler(0, 0, swing);
        legR.localRotation = Quaternion.Euler(0, 0, -swing);
        float bob = Mathf.Sin(t * 3f) * 0.02f + Mathf.Abs(Mathf.Sin(t * 12f)) * 0.06f * walk;
        torso.localPosition = torsoPos + Vector3.up * bob;
        head.localPosition = headPos + Vector3.up * bob;
        torso.localRotation = Quaternion.Euler(0, 0, lean);
        if (health.Dead) torso.localRotation = Quaternion.Euler(0, 0, -80f);

        flash = Mathf.Max(0f, flash - Time.deltaTime);
        float f = flash / 0.15f;
        for (int i = 0; i < renderers.Length; i++) renderers[i].color = Color.Lerp(baseColors[i], Color.white, f);
    }

    void PosePlayer(ref float sword, ref float lean)
    {
        const float rest = 35f;
        var m = combat.current;
        if (m == null || combat.phase == CombatController.Phase.Idle) { sword = rest; return; }
        float p = combat.PhaseProgress;
        float entry = StanceAngle(m.entry), exit = StanceAngle(m.exit);
        switch (combat.phase)
        {
            case CombatController.Phase.Startup:
                sword = Mathf.Lerp(rest, entry, p); break;                 // wind-up (longer when the chain has poor affinity)
            case CombatController.Phase.Active:
                sword = Mathf.Lerp(entry, exit, p); lean = -14f; break;     // the swing
            case CombatController.Phase.Recovery:
                sword = Mathf.Lerp(exit, rest, p); lean = -6f * (1f - p); break;
        }
    }
}

public class Spark : MonoBehaviour
{
    float life;
    void Update()
    {
        life += Time.deltaTime;
        float s = Mathf.Lerp(0.2f, 0.7f, life / 0.15f);
        transform.localScale = new Vector3(s, s, 1);
        transform.Rotate(0, 0, 360f * Time.deltaTime * 3f);
        if (life > 0.15f) Destroy(gameObject);
    }
}
