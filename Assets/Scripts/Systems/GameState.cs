using System.Collections.Generic;
using UnityEngine;

// Global pause (menu, shop and dialogue each hold one lock) and story flags set by dialogue scripts.
public static class GameState
{
    static int locks;
    static readonly HashSet<string> flags = new HashSet<string>();

    public static bool Paused => locks > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reset()
    {
        ClearLocks();
        ClearFlags();
    }

    // For a new scene: whoever held a lock is gone with the old one.
    public static void ClearLocks() { locks = 0; Time.timeScale = 1f; }
    public static void ClearFlags() => flags.Clear();

    public static void Push() { locks++; Time.timeScale = 0f; }

    public static void Pop()
    {
        locks = Mathf.Max(0, locks - 1);
        if (locks == 0) Time.timeScale = 1f;
    }

    public static bool HasFlag(string flag) => flags.Contains(flag);
    public static void SetFlag(string flag, bool on = true) { if (on) flags.Add(flag); else flags.Remove(flag); }
}
