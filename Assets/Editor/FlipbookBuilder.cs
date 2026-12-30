using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class FlipbookBuilder
{
    public static FlipbookRig Attach(GameObject root, string character, Color tint)
    {
        var child = new GameObject("Sprite");
        child.transform.SetParent(root.transform, false);
        var sr = child.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 10; sr.color = tint;

        var rig = root.AddComponent<FlipbookRig>();
        rig.sr = sr; rig.tint = tint;
        rig.clips = new[]
        {
            Clip(character, "Idle", 10f, true),
            Clip(character, "Walk", 12f, true),
            Clip(character, "Attack", 12f, false),
            Clip(character, "Attack2", 12f, false),
            Clip(character, "Die", 12f, false),
        };
        sr.sprite = rig.clips[0].frames[0];
        return rig;
    }

    static FlipClip Clip(string character, string anim, float fps, bool loop)
    {
        string folder = "Assets/Art/Characters/" + character;
        var paths = AssetDatabase.FindAssets(character + "-" + anim + "_ t:Sprite", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileName(p).StartsWith(character + "-" + anim + "_"))
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (paths.Length == 0)
            throw new Exception("No sprites found for " + character + " " + anim + " in " + folder +
                                ". Wait for Unity to finish importing, then run the builder again.");
        return new FlipClip
        {
            name = anim, fps = fps, loop = loop,
            frames = paths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray()
        };
    }
}
