using UnityEngine;

// What the debug menu can offer before any level is loaded (Resources/StartCatalog.asset).
// Squire > Build Test Scene fills it with the same moves and spells it gives to the player.
public class StartCatalog : ScriptableObject
{
    public MoveData[] swordMoves = new MoveData[0];
    public SpecialKits.Kit[] kits = new SpecialKits.Kit[0];

    public static StartCatalog Load()
    {
        var c = Resources.Load<StartCatalog>("StartCatalog");
        if (c == null) { Debug.LogError("StartCatalog: Resources/StartCatalog.asset is missing (run Squire > Build Test Scene)."); c = CreateInstance<StartCatalog>(); }
        return c;
    }
}
