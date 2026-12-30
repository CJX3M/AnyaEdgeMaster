using System;
using UnityEngine;

// How a hanging cloth behaves (one per part in anya_rig.json). All values are per second and in world units.
[Serializable]
public class ClothData
{
    public string part;
    public int cols = 3, rows = 6;      // control points; the drawn mesh is finer
    public float kTop = 420f, kHem = 45f; // pull towards the drawn shape, at the waist and at the hem: lower = looser
    public float damping = 5f;          // how fast the swinging dies
    public float drag = 3.5f;           // air resistance: how much the hem trails behind when she moves
    public float inertia = 0.4f;        // 0..1, how much of her own starts and stops the cloth feels
    public float breeze = 0.5f;         // light air movement when she stands still
    public float legs = 0.6f;           // 0..1, how much a leg that sticks out pushes the edge of the cloth
    public float maxOffset = 0.75f;     // furthest a point may leave the drawn shape, as a fraction of its distance to the waist
}

// A small sheet of points hanging from the waist: every point is pulled to where the drawing has it, keeps its distance to its
// neighbours, and lags behind the body. 18 points per cloth, no allocations per frame and no physics engine, so it is cheap on old devices.
public class ClothSim
{
    public readonly int cols, rows;
    public readonly Vector2[] x, rest;  // row by row from the waist down; the caller fills rest every frame
    readonly Vector2[] v, last, before;
    readonly ClothData d;
    bool ready;
    float time;

    public ClothSim(ClothData data)
    {
        d = data; cols = Mathf.Max(2, d.cols); rows = Mathf.Max(3, d.rows);
        int n = cols * rows;
        x = new Vector2[n]; rest = new Vector2[n]; v = new Vector2[n]; last = new Vector2[n]; before = new Vector2[n];
    }

    public void Reset() { ready = false; }

    // The character turned round or changed to another drawing: keeps the swing, on the new shape.
    public void Rebase(bool mirrored)
    {
        rebase = true; mirror ^= mirrored;
    }
    bool rebase, mirror;

    // Moves the edge of the cloth out where a leg would poke through it. a and b are the hip, knee and ankle of each leg.
    public void PushByLegs(Vector2 hipA, Vector2 kneeA, Vector2 footA, Vector2 hipB, Vector2 kneeB, Vector2 footB, float halfWidth)
    {
        var hang = rest[0] - rest[(rows - 1) * cols];
        float push = d.legs * Mathf.Clamp01((hang.y / Mathf.Max(1e-4f, hang.magnitude) - 0.5f) / 0.3f);   // not while she is falling or lying down
        if (push <= 0f) return;
        float hipX = (hipA.x + hipB.x) * 0.5f, middle = 0f;
        for (int c = 0; c < cols; c++) middle += rest[(rows - 1) * cols + c].x / cols;
        float width = Mathf.Abs(rest[(rows - 1) * cols + cols - 1].x - rest[(rows - 1) * cols].x);
        float side = (middle - hipX) / Mathf.Max(1e-4f, width);         // which side of the body it hangs on
        for (int r = 1; r < rows; r++)
        {
            int row = r * cols; float y = rest[row].y;
            float a = LegX(y, hipA, kneeA, footA), b = LegX(y, hipB, kneeB, footB);
            int l = rest[row].x < rest[row + cols - 1].x ? 0 : cols - 1, o = cols - 1 - l;     // left and right end
            float left = side < 0.2f ? Mathf.Min(0f, Mathf.Min(a, b) - halfWidth - rest[row + l].x) : 0f;
            float right = side > -0.2f ? Mathf.Max(0f, Mathf.Max(a, b) + halfWidth - rest[row + o].x) : 0f;
            for (int c = 0; c < cols; c++)
            {
                float t = Mathf.Abs(c - l) / (float)(cols - 1);
                rest[row + c].x += push * (left * (1f - t) + right * t);
            }
        }
    }

    static float LegX(float y, Vector2 hip, Vector2 knee, Vector2 foot)
    {
        if (y >= hip.y) return hip.x;
        if (y >= knee.y) return Mathf.Lerp(hip.x, knee.x, (hip.y - y) / Mathf.Max(1e-4f, hip.y - knee.y));
        return Mathf.Lerp(knee.x, foot.x, (knee.y - y) / Mathf.Max(1e-4f, knee.y - foot.y));
    }

    public void Step(float dt)
    {
        int n = x.Length;
        float reach = (rest[n - 1] - rest[cols - 1]).magnitude;
        if (!ready || (rest[0] - last[0]).sqrMagnitude > reach * reach * 2.25f)     // first frame, or she was moved elsewhere
        {
            Array.Copy(rest, x, n); Array.Copy(rest, last, n); Array.Clear(v, 0, n);
            ready = true; rebase = mirror = false; return;
        }
        if (rebase)
        {
            for (int i = 0; i < n; i++)
            {
                var off = x[i] - last[i]; if (mirror) { off.x = -off.x; v[i].x = -v[i].x; }
                x[i] = rest[i] + off; last[i] = rest[i];
            }
            rebase = mirror = false;
        }
        if (dt <= 0f) return;
        dt = Mathf.Min(dt, 0.1f);
        int sub = Mathf.Clamp(Mathf.CeilToInt(dt * 60f - 0.01f), 1, 6);
        float h = dt / sub;
        Array.Copy(last, before, n);
        var carry = (rest[0] - before[0]) * ((1f - Mathf.Clamp01(d.inertia)) / sub);    // the rest of her movement takes the cloth along
        var carryV = carry / h;
        for (int s = 1; s <= sub; s++)
        {
            time += h;
            float f = s / (float)sub;
            for (int i = 0; i < n; i++)
            {
                var goal = Vector2.Lerp(before[i], rest[i], f);
                int r = i / cols;
                if (r == 0) { x[i] = goal; continue; }
                float t = r / (float)(rows - 1);
                var goalV = (rest[i] - before[i]) / dt - carryV;
                float wave = Mathf.Sin(time * 1.9f - t * 2.2f + (i % cols) * 0.5f) + 0.5f * Mathf.Sin(time * 3.1f - t * 3.4f);
                var a = (goal - x[i]) * Mathf.Lerp(d.kTop, d.kHem, Mathf.Sqrt(t)) + (goalV - v[i]) * d.damping - v[i] * (d.drag * t);
                a.x += wave * d.breeze * t;
                v[i] += a * h;
                x[i] += carry;
                last[i] = x[i];                              // position before the move, to get the speed back after the constraints
                x[i] += v[i] * h;
            }
            for (int it = 0; it < 3; it++)
                for (int r = 1; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int i = r * cols + c;
                        Keep(i - cols, i, r == 1);     // the waist row does not move
                        if (c > 0) Keep(i - 1, i, false);
                    }
            for (int i = cols; i < n; i++)
            {
                var goal = Vector2.Lerp(before[i], rest[i], f);
                float max = d.maxOffset * (rest[i] - rest[i % cols]).magnitude;
                var off = x[i] - goal;
                if (off.sqrMagnitude > max * max) x[i] = goal + off.normalized * max;
                v[i] = (x[i] - last[i]) / h;
            }
        }
        Array.Copy(rest, last, n);
    }

    // Holds two points at the distance they have in the drawing.
    void Keep(int a, int b, bool fixedA)
    {
        var e = x[b] - x[a]; float len = e.magnitude; if (len < 1e-6f) return;
        float want = (rest[b] - rest[a]).magnitude;
        e *= (len - want) / len;
        if (fixedA) x[b] -= e; else { x[a] += e * 0.5f; x[b] -= e * 0.5f; }
    }
}
