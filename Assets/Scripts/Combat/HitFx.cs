using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Floating combat numbers (drawn by DebugHud).
public static class DamagePopups
{
    public const float Life = 0.9f;

    public struct Popup
    {
        public Vector3 world;
        public string text;
        public Color color;
        public float born, size;
    }

    public static readonly List<Popup> Active = new List<Popup>();

    public static void Spawn(Vector3 world, string text, Color color, float size = 1f)
    {
        Active.Add(new Popup { world = world, text = text, color = color, born = Time.unscaledTime, size = size });
    }

    public static void Prune() => Active.RemoveAll(p => Time.unscaledTime - p.born > Life);
}

// Hit sparks, special-move effects, hit-stop and screen shake. Everything is built from one white square at runtime.
public class HitFx : MonoBehaviour
{
    static HitFx instance;
    static Sprite square;
    bool stopping;

    static HitFx Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("HitFx").AddComponent<HitFx>();
            return instance;
        }
    }

    static Sprite Square
    {
        get
        {
            if (square == null)
            {
                var tex = new Texture2D(2, 2);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                square = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f); // 1 world unit
            }
            return square;
        }
    }

    void OnDestroy()
    {
        if (stopping) Time.timeScale = 1f;
        if (instance == this) instance = null;
    }

    // Impact on a target: crossed flash, sparks, a short freeze and a camera kick.
    public static void Hit(Vector3 pos, Color color, bool strong)
    {
        Particle(pos, Vector2.zero, Color.white, new Vector2(strong ? 1.1f : 0.8f, 0.14f), Vector2.zero, 0.12f, 0f, 0f);
        Particle(pos, Vector2.zero, Color.white, new Vector2(0.14f, strong ? 1.1f : 0.8f), Vector2.zero, 0.12f, 0f, 0f);
        int n = strong ? 12 : 7;
        for (int i = 0; i < n; i++)
        {
            float a = Random.value * Mathf.PI * 2f, sp = Random.Range(3f, 7.5f), s = Random.Range(0.1f, 0.22f);
            Particle(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, color, new Vector2(s, s), Vector2.zero, Random.Range(0.28f, 0.45f), 14f, Random.Range(-500f, 500f));
        }
        HitStop(strong ? 0.07f : 0.04f);
        CameraFollow.Shake(strong ? 0.22f : 0.08f, 0.15f);
    }

    // Column of energy rising from the ground (up-specials).
    public static void Pillar(Vector3 groundPos, Color color, float height)
    {
        var c = new Color(color.r, color.g, color.b, 0.85f);
        Particle(groundPos + Vector3.up * height * 0.5f, Vector2.zero, c, new Vector2(1f, height), new Vector2(0.1f, height), 0.38f, 0f, 0f);
        Particle(groundPos + Vector3.up * height * 0.5f, Vector2.zero, Color.white, new Vector2(0.35f, height), new Vector2(0.05f, height), 0.3f, 0f, 0f);
        for (int i = 0; i < 12; i++)
            Particle(groundPos + new Vector3(Random.Range(-0.5f, 0.5f), 0f, 0f), new Vector2(Random.Range(-1f, 1f), Random.Range(4f, 9f)), color,
                     new Vector2(0.16f, 0.16f), Vector2.zero, Random.Range(0.3f, 0.5f), 4f, 200f);
        CameraFollow.Shake(0.18f, 0.2f);
    }

    // Expanding ring around the caster (down-specials).
    public static void Nova(Vector3 center, Color color, float radius)
    {
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * Mathf.PI * 2f;
            Particle(center, new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * (radius / 0.3f), color, new Vector2(0.34f, 0.34f), Vector2.zero, 0.3f, 0f, 300f);
        }
        Particle(new Vector3(center.x, center.y - 0.9f, center.z), Vector2.zero, new Color(color.r, color.g, color.b, 0.7f),
                 new Vector2(0.5f, 0.2f), new Vector2(radius * 2f, 0.04f), 0.28f, 0f, 0f);
        CameraFollow.Shake(0.15f, 0.18f);
    }

    // Power gathering in the hand that casts (k = 0..1, how charged it is): a glow that grows and sparks drawn to it.
    public static void Gather(Vector3 hand, Color color, float k)
    {
        float s = Mathf.Lerp(0.08f, 0.24f, k);
        Particle(hand, Vector2.zero, new Color(color.r, color.g, color.b, 0.6f), new Vector2(s, s), new Vector2(s * 0.4f, s * 0.4f), 0.08f, 0f, 400f);
        Vector2 d = Random.insideUnitCircle.normalized * Random.Range(0.35f, 0.6f);
        Particle(hand + (Vector3)d, -d / 0.16f, color, new Vector2(0.09f, 0.09f), new Vector2(0.03f, 0.03f), 0.16f, 0f, 0f);
    }

    // The hand lets it go.
    public static void Release(Vector3 hand, Color color)
    {
        Particle(hand, Vector2.zero, Color.white, new Vector2(0.3f, 0.3f), Vector2.zero, 0.12f, 0f, 300f);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            Particle(hand, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.6f, color, new Vector2(0.13f, 0.13f), Vector2.zero, 0.2f, 0f, 300f);
        }
    }

    public static void Trail(Vector3 pos, Color color)
    {
        float s = Random.Range(0.1f, 0.22f);
        Particle(pos + (Vector3)Random.insideUnitCircle * 0.12f, new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.2f, 1.2f)), color,
                 new Vector2(s, s), Vector2.zero, 0.25f, 0f, Random.Range(-300f, 300f));
    }

    static void Particle(Vector3 pos, Vector2 vel, Color color, Vector2 s0, Vector2 s1, float life, float gravity, float spin)
    {
        var go = new GameObject("fx");
        go.transform.position = pos; go.transform.localScale = new Vector3(s0.x, s0.y, 1f);     // or it would be a 1 x 1 square until its first Update
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Square; sr.color = color; sr.sortingOrder = 500;
        var p = go.AddComponent<FxParticle>();
        p.vel = vel; p.s0 = s0; p.s1 = s1; p.life = life; p.gravity = gravity; p.spin = spin; p.sr = sr; p.baseColor = color;
    }

    public static void HitStop(float seconds)
    {
        var fx = Instance;
        if (!fx.stopping) fx.StartCoroutine(fx.Freeze(seconds));
    }

    IEnumerator Freeze(float seconds)
    {
        stopping = true;
        if (!GameState.Paused) Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = GameState.Paused ? 0f : 1f;
        stopping = false;
    }
}

// One short-lived square; uses unscaled time so effects keep moving during the hit freeze.
public class FxParticle : MonoBehaviour
{
    public Vector2 vel, s0, s1;
    public float life, gravity, spin;
    public SpriteRenderer sr;
    public Color baseColor;
    float t;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        float k = Mathf.Clamp01(t / life);
        vel.y -= gravity * dt;
        transform.position += (Vector3)(vel * dt);
        transform.rotation = Quaternion.Euler(0, 0, transform.eulerAngles.z + spin * dt);
        var s = Vector2.Lerp(s0, s1, k);
        transform.localScale = new Vector3(s.x, s.y, 1f);
        var c = baseColor; c.a = baseColor.a * (1f - k * k);
        sr.color = c;
        if (t >= life) Destroy(gameObject);
    }
}
