using UnityEngine;

public class ComboLoadout : MonoBehaviour
{
    public const int MaxSlots = 6, FirstSlots = 3;       // she starts with a combo of three hits
    public MoveData[] combo = new MoveData[MaxSlots];
    public MoveData strongUp, strongDown, strongForward;
    public int unlockedSlots = FirstSlots;
    public MoveData[] knownMoves; // every sword move the player can assign in the combo menu

    public int TotalFrames()
    {
        int total = 0;
        for (int i = 0; i < unlockedSlots; i++)
        {
            var m = combo[i]; if (m == null) break;
            var next = i + 1 < unlockedSlots ? combo[i + 1] : null;
            total += next != null ? m.ChainedFrames + m.TransitionPenalty(next) : m.TotalFrames;
        }
        return total;
    }

    // Level at which combo slot i (from 0) opens; 0 = from the start.
    public static int SlotLevel(int i) => Mathf.Max(0, 3 * (i + 1 - FirstSlots));

    public static int SlotsAt(int level) => Mathf.Clamp(FirstSlots + level / 3, FirstSlots, MaxSlots);

    public void LevelUp(int newLevel) => unlockedSlots = SlotsAt(newLevel);
}
