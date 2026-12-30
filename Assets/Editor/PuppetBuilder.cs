using UnityEngine;

// Builds a placeholder bone-rigged puppet out of colored blocks. Pivot is at the feet.
public static class PuppetBuilder
{
    public struct Palette { public Color skin, cloth, trim, legs, weapon; }

    public static readonly Palette Squire = new Palette
    {
        skin = new Color(0.95f, 0.78f, 0.62f), cloth = new Color(0.25f, 0.45f, 0.9f), trim = new Color(0.8f, 0.8f, 0.85f),
        legs = new Color(0.35f, 0.25f, 0.2f), weapon = new Color(0.85f, 0.9f, 1f)
    };
    public static readonly Palette Grunt = new Palette
    {
        skin = new Color(0.8f, 0.6f, 0.45f), cloth = new Color(0.75f, 0.25f, 0.2f), trim = new Color(0.4f, 0.2f, 0.15f),
        legs = new Color(0.3f, 0.22f, 0.18f), weapon = new Color(0.45f, 0.3f, 0.15f)
    };
    public static readonly Palette Brute = new Palette
    {
        skin = new Color(0.65f, 0.5f, 0.4f), cloth = new Color(0.35f, 0.35f, 0.4f), trim = new Color(0.2f, 0.2f, 0.25f),
        legs = new Color(0.25f, 0.25f, 0.28f), weapon = new Color(0.6f, 0.6f, 0.65f)
    };

    public static PuppetRig Attach(GameObject root, Sprite sq, Palette c, bool bigWeapon)
    {
        var list = new System.Collections.Generic.List<SpriteRenderer>();
        var legL = Pivot("LegBack", root.transform, new Vector3(-0.15f, 0.8f, 0));
        var legR = Pivot("LegFront", root.transform, new Vector3(0.15f, 0.8f, 0));
        Part(legL, sq, new Vector2(0, -0.4f), new Vector2(0.25f, 0.8f), c.legs, 0, list);
        Part(legR, sq, new Vector2(0, -0.4f), new Vector2(0.25f, 0.8f), c.legs, 1, list);

        var torso = Pivot("Torso", root.transform, new Vector3(0, 0.8f, 0));
        Part(torso, sq, new Vector2(0, 0.35f), new Vector2(0.6f, 0.7f), c.cloth, 2, list);
        Part(torso, sq, new Vector2(0, 0.05f), new Vector2(0.62f, 0.1f), c.trim, 3, list);

        var head = Pivot("Head", root.transform, new Vector3(0, 1.75f, 0));
        Part(head, sq, Vector2.zero, new Vector2(0.4f, 0.4f), c.skin, 4, list);
        Part(head, sq, new Vector2(0.1f, 0.12f), new Vector2(0.24f, 0.06f), c.trim, 5, list);

        var arm = Pivot("Arm", torso, new Vector3(0.05f, 0.62f, 0));
        Part(arm, sq, new Vector2(0.3f, 0), new Vector2(0.6f, 0.15f), c.skin, 6, list);
        float w = bigWeapon ? 0.28f : 0.1f, len = bigWeapon ? 1.0f : 0.95f;
        Part(arm, sq, new Vector2(0.6f + len * 0.5f, 0), new Vector2(len, w), c.weapon, 7, list);
        Part(arm, sq, new Vector2(0.6f, 0), new Vector2(0.08f, 0.3f), c.trim, 8, list); // guard

        var rig = root.AddComponent<PuppetRig>();
        rig.torso = torso; rig.head = head; rig.legL = legL; rig.legR = legR; rig.armPivot = arm;
        rig.renderers = list.ToArray();
        return rig;
    }

    static Transform Pivot(string name, Transform parent, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    static void Part(Transform parent, Sprite sq, Vector2 pos, Vector2 size, Color col, int order, System.Collections.Generic.List<SpriteRenderer> list)
    {
        var go = new GameObject("Part");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sq; sr.color = col; sr.sortingOrder = 10 + order;
        list.Add(sr);
    }
}
