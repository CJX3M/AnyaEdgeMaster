using System.Collections.Generic;
using UnityEngine;

// A place the game can start in. Every stage runs in 'scene'; when one gets its own Unity scene, put its name here,
// set backdrop to null and add the scene to the build settings.
public class Stage
{
    public string id, label, scene = "Arena";
    public bool placeholder;                    // drawn with simple shapes until its art exists
    public bool npcs;                           // Mira and Orin are here
    public System.Func<List<BackdropLayer>> backdrop;   // null = keep the background of the scene
    public Color background = Color.black;
    public Dictionary<string, int> enemies = new Dictionary<string, int>();   // what the debug menu suggests

    public static readonly Stage[] All =
    {
        new Stage { id = "city", label = "City", placeholder = true, npcs = true, backdrop = Backdrops.City, background = new Color(0.25f, 0.2f, 0.42f) },
        new Stage { id = "forest", label = "Forest", enemies = { { "Grunt", 2 }, { "Imp", 1 }, { "Slinger", 1 } } },
        new Stage { id = "cave", label = "Cave", placeholder = true, backdrop = Backdrops.Cave, background = new Color(0.05f, 0.06f, 0.1f), enemies = { { "Imp", 3 }, { "Brute", 1 } } },
        new Stage { id = "crypt", label = "Crypt", placeholder = true, backdrop = Backdrops.Crypt, background = new Color(0.05f, 0.07f, 0.07f), enemies = { { "Grunt", 2 }, { "Guard", 2 } } },
    };

    public static Stage Get(string id)
    {
        foreach (var s in All) if (s.id == id) return s;
        return All[0];
    }
}

// One parallax layer: triangles with a colour per corner, painted in the order they were added.
public class BackdropLayer
{
    public readonly float factor;   // same meaning as ParallaxLayer.factor
    public readonly int order;
    public readonly List<Vector3> verts = new List<Vector3>();
    public readonly List<Color> colors = new List<Color>();
    public readonly List<int> tris = new List<int>();

    public BackdropLayer(float factor, int order) { this.factor = factor; this.order = order; }

    public void Tri(float x0, float y0, float x1, float y1, float x2, float y2, Color c)
    {
        int n = verts.Count;
        verts.Add(new Vector3(x0, y0, 0f)); verts.Add(new Vector3(x1, y1, 0f)); verts.Add(new Vector3(x2, y2, 0f));
        for (int i = 0; i < 3; i++) { colors.Add(c); tris.Add(n + i); }
    }

    // x = centre, y = bottom. 'top' gives a vertical gradient.
    public void Box(float x, float y, float w, float h, Color c, Color? top = null)
    {
        int n = verts.Count; float r = w * 0.5f;
        verts.Add(new Vector3(x - r, y, 0f)); verts.Add(new Vector3(x + r, y, 0f)); verts.Add(new Vector3(x + r, y + h, 0f)); verts.Add(new Vector3(x - r, y + h, 0f));
        colors.Add(c); colors.Add(c); colors.Add(top ?? c); colors.Add(top ?? c);
        tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
    }

    // Round shape: a disc, or a glow when it fades to transparent at the rim.
    public void Disc(float x, float y, float rx, float ry, Color c, bool glow = false)
    {
        const int Sides = 20;
        int n = verts.Count;
        var rim = glow ? new Color(c.r, c.g, c.b, 0f) : c;
        verts.Add(new Vector3(x, y, 0f)); colors.Add(c);
        for (int i = 0; i < Sides; i++)
        {
            float a = i * 2f * Mathf.PI / Sides;
            verts.Add(new Vector3(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry, 0f)); colors.Add(rim);
            tris.Add(n); tris.Add(n + 1 + i); tris.Add(n + 1 + (i + 1) % Sides);
        }
    }

    // Point up (h > 0) or hanging down (h < 0) from a base at y.
    public void Spike(float x, float y, float w, float h, Color c, float lean = 0f) => Tri(x - w * 0.5f, y, x + w * 0.5f, y, x + lean, y + h, c);
}

// Placeholder backgrounds. The floor is at y = 0 and the camera sees from about y = -2 to y = 8.
public static class Backdrops
{
    const float Reach = 90f;    // how far from the start the street is dressed, to both sides

    static float Edge(float factor) => Reach * (1f - factor) + 14f;

    // Repeatable 0..1 noise, so a place always looks the same.
    static float Rnd(int i, int seed) { float v = Mathf.Sin(i * 12.9898f + seed * 78.233f) * 43758.5453f; return v - Mathf.Floor(v); }

    static Color C(int rgb, float a = 1f) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

    static void Floor(BackdropLayer l, Color top, Color bottom, Color line)
    {
        float e = Edge(l.factor);
        l.Box(0f, -6f, 2f * e, 6f, bottom, top);
        l.Box(0f, -0.1f, 2f * e, 0.1f, line);
    }

    // Dusk in the town: skyline, houses with lit windows, street lamps and a paved street.
    public static List<BackdropLayer> City()
    {
        var sky = new BackdropLayer(1f, -100);
        sky.Box(0f, 3.5f, 60f, 8f, C(0xE08A6A), C(0x3A2F63));
        sky.Box(0f, -2f, 60f, 5.5f, C(0xF6C27C), C(0xE08A6A));
        sky.Disc(5.5f, 6.2f, 1.6f, 1.6f, C(0xFFF0CF, 0.25f), true); sky.Disc(5.5f, 6.2f, 0.5f, 0.5f, C(0xFFF0CF));

        var far = new BackdropLayer(0.75f, -90);
        float e = Edge(0.75f);
        int i = 0;
        for (float x = -e; x < e; x += 1.9f, i++)
        {
            float h = 2.6f + Rnd(i, 1) * 2.4f, w = 1.5f + Rnd(i, 2) * 0.9f;
            far.Box(x, 0f, w, h, C(0x8A5A70), C(0x6E4A6C));
            if (Rnd(i, 3) > 0.4f) far.Spike(x, h, w * 1.1f, 0.8f + Rnd(i, 4) * 1.4f, C(0x5E3F62));
            else for (int k = -1; k <= 1; k++) far.Box(x + k * w * 0.36f, h, w * 0.2f, 0.25f, C(0x6E4A6C));
        }

        var houses = new BackdropLayer(0.35f, -60);
        e = Edge(0.35f); i = 0;
        int[] walls = { 0x5B4048, 0x4C3B4D, 0x63483F, 0x51414A };
        for (float x = -e; x < e; x += 4.1f, i++)
        {
            float h = 2.9f + Rnd(i, 5) * 1.5f, w = 3.4f;
            var wall = C(walls[(int)(Rnd(i, 6) * 3.99f)]);
            houses.Box(x, 0f, w, h, wall);
            houses.Box(x - w * 0.5f + 0.09f, 0f, 0.18f, h, C(0x33242A)); houses.Box(x + w * 0.5f - 0.09f, 0f, 0.18f, h, C(0x33242A));
            houses.Box(x, h * 0.52f, w, 0.14f, C(0x33242A));
            houses.Box(x + 1f, h, 0.45f, 1.5f, C(0x33242A));
            houses.Spike(x, h, w + 0.8f, 1.5f + Rnd(i, 7) * 0.6f, C(0x3A2432));
            houses.Box(x - 0.8f, 0f, 0.85f, 1.45f, C(0x2A1A18)); houses.Box(x - 0.52f, 0.7f, 0.08f, 0.1f, C(0xD9A84A));
            for (int k = 0; k < 3; k++)
            {
                float wx = k == 0 ? x + 0.75f : x - 0.8f + (k - 1) * 1.6f, wy = k == 0 ? 0.6f : h * 0.52f + 0.4f;
                bool lit = Rnd(i * 3 + k, 8) > 0.3f;
                houses.Box(wx, wy - 0.08f, 0.78f, 0.86f, C(0x33242A));
                houses.Box(wx, wy, 0.62f, 0.7f, lit ? C(0xF2A64A) : C(0x2E2838), lit ? C(0xFFD98A) : C(0x3B3448));
                houses.Box(wx, wy, 0.06f, 0.7f, C(0x33242A));
            }
        }

        var street = new BackdropLayer(0f, -20);
        Floor(street, C(0x5A4A4C), C(0x2A2228), C(0x8A7468));
        e = Edge(0f); i = 0;
        for (int row = 0; row < 3; row++)
            for (float x = -e + row * 0.6f; x < e; x += 1.7f, i++)
                street.Box(x, -0.5f - row * 0.5f, 1.1f + Rnd(i, 9) * 0.4f, 0.12f, C(0x43363B));
        for (float x = -e + 5f; x < e; x += 11f)
        {
            street.Box(x, 0f, 0.12f, 2.9f, C(0x1E181E)); street.Box(x, 0f, 0.4f, 0.2f, C(0x1E181E));
            street.Disc(x, 3.1f, 1.5f, 1.5f, C(0xFFC766, 0.4f), true); street.Box(x, 2.9f, 0.36f, 0.5f, C(0xFFD98A)); street.Spike(x, 3.4f, 0.55f, 0.25f, C(0x1E181E));
        }
        return new List<BackdropLayer> { sky, far, houses, street };
    }

    // Rock on both sides, stalactites and glowing crystals.
    public static List<BackdropLayer> Cave()
    {
        var back = new BackdropLayer(1f, -100);
        back.Box(0f, -2f, 60f, 6f, C(0x26364A), C(0x18222F)); back.Box(0f, 4f, 60f, 8f, C(0x18222F), C(0x0A0E15));

        var far = Rock(0.7f, -90, 11, C(0x1B2634), 2.4f, 2.2f);
        var mid = Rock(0.4f, -70, 21, C(0x131B26), 3.1f, 1.8f);
        float e = Edge(0.4f); int i = 0;
        for (float x = -e; x < e; x += 6.3f, i++)
        {
            var c = Rnd(i, 31) > 0.5f ? 0x5FE0E8 : 0xA77BFF; float bx = x + Rnd(i, 32) * 3f, h = 0.8f + Rnd(i, 33) * 0.7f;
            mid.Disc(bx, h * 0.45f, 2.2f, 1.9f, C(c, 0.3f), true);
            mid.Spike(bx - 0.28f, 0f, 0.4f, h * 0.7f, C(c, 0.75f), -0.25f); mid.Spike(bx + 0.3f, 0f, 0.4f, h * 0.6f, C(c, 0.6f), 0.28f); mid.Spike(bx, 0f, 0.45f, h, C(c));
        }

        var ground = new BackdropLayer(0f, -20);
        Floor(ground, C(0x2B3340), C(0x0C1016), C(0x4A5768));
        e = Edge(0f); i = 0;
        for (float x = -e; x < e; x += 2.7f, i++)
        {
            ground.Box(x + Rnd(i, 34), -0.55f - Rnd(i, 35), 0.8f + Rnd(i, 36), 0.14f, C(0x1D2430));
            if (i % 3 == 0) ground.Spike(x, 0f, 1.1f + Rnd(i, 37), 0.25f + Rnd(i, 38) * 0.3f, C(0x353F4E), 0.2f);
        }
        return new List<BackdropLayer> { back, far, mid, ground };
    }

    static BackdropLayer Rock(float factor, int order, int seed, Color c, float ceiling, float floor)
    {
        var l = new BackdropLayer(factor, order);
        float e = Edge(factor); int i = 0;
        l.Box(0f, 6.4f, 2f * e, 5f, c);
        for (float x = -e; x < e; x += 1.3f, i++)
        {
            l.Spike(x + Rnd(i, seed), 6.5f, 1.4f + Rnd(i, seed + 1) * 1.6f, -(0.5f + Rnd(i, seed + 2) * ceiling), c, (Rnd(i, seed + 3) - 0.5f) * 0.5f);
            l.Spike(x + Rnd(i, seed + 4), 0f, 1.8f + Rnd(i, seed + 5) * 2f, 0.4f + Rnd(i, seed + 6) * floor, c, (Rnd(i, seed + 7) - 0.5f) * 0.8f);
        }
        return l;
    }

    // Vaulted hall: niches with coffins, columns with candles and a slab floor.
    public static List<BackdropLayer> Crypt()
    {
        var back = new BackdropLayer(1f, -100);
        back.Box(0f, -2f, 60f, 14f, C(0x24302E), C(0x0D1312));

        var wall = new BackdropLayer(0.5f, -80);
        float e = Edge(0.5f); int i = 0;
        wall.Box(0f, 0f, 2f * e, 9f, C(0x2C3936), C(0x18211F));
        for (float x = -e; x < e; x += 4.4f, i++)
        {
            wall.Box(x, 0.5f, 2.3f, 2.9f, C(0x121917)); wall.Spike(x, 3.4f, 2.3f, 0.9f, C(0x121917));
            wall.Box(x, 0.3f, 2.7f, 0.22f, C(0x43534E));
            wall.Box(x, 0.52f, 0.95f, 2f, C(0x4E5D57)); wall.Spike(x, 2.52f, 0.95f, 0.4f, C(0x4E5D57));
            wall.Box(x, 1.05f, 0.12f, 1.2f, C(0x2C3936)); wall.Box(x, 1.75f, 0.5f, 0.12f, C(0x2C3936));
        }

        var columns = new BackdropLayer(0.2f, -60);
        e = Edge(0.2f); i = 0;
        for (float x = -e; x < e; x += 7f, i++)
        {
            columns.Tri(x - 3.5f, 8.6f, x + 3.5f, 8.6f, x, 5.6f, C(0x1A2321));
            columns.Box(x, 0f, 0.95f, 6.6f, C(0x3A4844), C(0x222D2A)); columns.Box(x + 0.3f, 0f, 0.18f, 6.6f, C(0x26312E), C(0x18211F));
            columns.Box(x, 0f, 1.4f, 0.4f, C(0x46564F)); columns.Box(x, 6.1f, 1.4f, 0.4f, C(0x2E3B37));
            columns.Disc(x, 2.95f, 1.7f, 1.7f, C(0xFFB648, 0.4f), true); columns.Box(x, 2.4f, 0.5f, 0.09f, C(0x141A18));
            columns.Box(x, 2.49f, 0.14f, 0.32f, C(0xE9E0C8)); columns.Spike(x, 2.81f, 0.13f, 0.28f, C(0xFFC65C));
        }

        var ground = new BackdropLayer(0f, -20);
        Floor(ground, C(0x39443F), C(0x121816), C(0x5D6C64));
        e = Edge(0f);
        for (float x = -e; x < e; x += 2.4f)
        {
            ground.Box(x, -0.75f, 0.06f, 0.65f, C(0x1E2623)); ground.Box(x + 1.2f, -1.6f, 0.06f, 0.8f, C(0x1E2623));
        }
        ground.Box(0f, -0.8f, 2f * e, 0.06f, C(0x1E2623)); ground.Box(0f, -1.65f, 2f * e, 0.06f, C(0x1E2623));
        return new List<BackdropLayer> { back, wall, columns, ground };
    }
}
