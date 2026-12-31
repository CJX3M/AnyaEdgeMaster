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

    public void LevelUp(int newLevel) =>
        unlockedSlots = Mathf.Clamp(FirstSlots + newLevel / 3, FirstSlots, MaxSlots);
}
