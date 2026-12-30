using System;
using UnityEngine;

public struct HitInfo
{
    public int damage;
    public Vector2 knockback; // x already signed by attacker facing
    public GameObject source;
}

public class Health : MonoBehaviour
{
    public int team; // 0 = player, 1 = enemies
    public int maxHp = 100;
    public int hp;
    public int hitstunFrames = 18;
    public event Action<HitInfo> Damaged;
    public event Action Died;
    public bool Dead => hp <= 0;

    void Awake() => hp = maxHp;

    public void SetMax(int max, bool refill)
    {
        maxHp = max;
        hp = refill ? max : Mathf.Min(hp, max);
    }

    // Damage over time (poison, burn): no hitstun, no knockback.
    public void Drain(int amount)
    {
        if (Dead) return;
        hp = Mathf.Max(0, hp - amount);
        if (hp <= 0) Died?.Invoke();
    }

    public void Apply(HitInfo h)
    {
        if (Dead) return;
        hp = Mathf.Max(0, hp - h.damage);
        Damaged?.Invoke(h);
        if (hp <= 0) Died?.Invoke();
    }
}
