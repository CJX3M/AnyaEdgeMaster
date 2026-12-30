using System;
using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    public float speed = 10f, life = 2f, radius = 0.4f;
    public bool pierce; // keep flying after a hit, but hit each target only once
    public Color trailColor = Color.white;

    int dir, team;
    Func<Health, bool> onHit; // returns true if the projectile should be consumed
    readonly HashSet<Health> alreadyHit = new HashSet<Health>();
    float trailTimer;

    public void Launch(int facing, int ownerTeam, Func<Health, bool> hitCallback)
    {
        dir = facing; team = ownerTeam; onHit = hitCallback;
        var s0 = transform.localScale; transform.localScale = new Vector3(Mathf.Abs(s0.x) * facing, s0.y, s0.z);
        Destroy(gameObject, life);
    }

    void Update()
    {
        transform.position += Vector3.right * dir * speed * Time.deltaTime;

        trailTimer -= Time.deltaTime;
        if (trailTimer <= 0f) { HitFx.Trail(transform.position, trailColor); trailTimer = 0.03f; }

        foreach (var c in Physics2D.OverlapCircleAll(transform.position, radius))
        {
            var h = c.GetComponentInParent<Health>();
            if (h == null || h.team == team || h.Dead || !alreadyHit.Add(h)) continue;
            bool consume = onHit(h);
            if (consume && !pierce) { Destroy(gameObject); return; }
        }
    }
}
