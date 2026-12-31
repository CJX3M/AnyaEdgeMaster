using UnityEngine;

public enum Stance { High, Mid, Low, Forward }

public enum SpecialVfx { None, Pillar, Nova }

[CreateAssetMenu(menuName = "Squire/Move")]
public class MoveData : ScriptableObject
{
    public string displayName;
    public string animTrigger;
    public Stance entry, exit;
    [Header("Frames (60 fps)")]
    public int startupFrames = 4;
    public int activeFrames = 3;
    public int recoveryFrames = 8;
    [Tooltip("Recovery frame at which the next hit of the combo takes over, if it was asked for by then; otherwise she recovers and the combo is over. -1 = the next hit waits for the whole recovery")]
    public int chainFrame = -1;
    [Header("Hit")]
    [Tooltip("Active frame in which it hits: the one where the blade reaches the enemy (0 = as soon as the active frames start)")]
    public int hitFrame = 0;
    public Vector2 knockback = new Vector2(3f, 0f);
    public Vector2 hitboxOffset = new Vector2(1f, 0.8f);
    public Vector2 hitboxSize = new Vector2(1.6f, 1.2f);
    public float stepForward = 0.6f;
    [Tooltip("Sword moves: extra damage dice added on top of the weapon dice (usually 0)")]
    public int bonusDice = 0;
    [Header("Special / magic (uses INT instead of STR)")]
    public float mpCost;
    public int magicDice = 2; // d6 each
    public GameObject projectilePrefab;
    [Tooltip("Imbued sword skill: attack roll and damage use STR + weapon dice, plus magicDice as the elemental bonus")]
    public bool weaponBased;
    public SpecialVfx vfx;
    public Color vfxColor = Color.white;
    [Header("Element and status (magic only)")]
    public bool hasElement;
    public Element element;
    public bool inflictsStatus;
    public StatusType status = StatusType.Burn;
    [Range(0f, 1f)] public float statusChance = 1f;
    public float statusSeconds = 10f;
    [Tooltip("Burn / poison damage per second")] public int statusPower = 2;
    [Header("Progression")]
    public int requiredLevel = 1;
    [Tooltip("Moves that chain from this one with no penalty")]
    public MoveData[] goodFollowUps = new MoveData[0];

    public bool IsMagic => mpCost > 0f;
    public int TotalFrames => startupFrames + activeFrames + recoveryFrames;
    public int ChainedFrames => chainFrame >= 0 ? startupFrames + activeFrames + Mathf.Min(chainFrame, recoveryFrames) : TotalFrames;   // when another hit follows

    // Extra startup frames when chaining this move into next.
    public int TransitionPenalty(MoveData next)
    {
        if (next == null) return 0;
        foreach (var m in goodFollowUps) if (m == next) return 0;
        return exit == next.entry ? 2 : 8;
    }
}
