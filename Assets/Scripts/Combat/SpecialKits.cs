using UnityEngine;

public enum Element { Fire, Ice, Lightning }

// The four special-button moves (neutral, up, down, forward) for each element. At the start of the real game the
// player picks one element; here E cycles them so all can be tested.
[RequireComponent(typeof(CombatController))]
public class SpecialKits : MonoBehaviour
{
    [System.Serializable]
    public class Kit
    {
        public Element element;
        public MoveData neutral, up, down, forward;
    }

    public Kit[] kits;
    public int index;

    CombatController combat;
    public Kit Current => kits[index];

    void Awake()
    {
        combat = GetComponent<CombatController>();
        Apply();
    }

    public void Cycle() => Select((index + 1) % kits.Length);

    public void Select(int kit)
    {
        index = Mathf.Clamp(kit, 0, kits.Length - 1);
        Apply();
    }

    void Apply()
    {
        var k = kits[index];
        combat.special = k.neutral; combat.specialUp = k.up; combat.specialDown = k.down; combat.specialForward = k.forward;
    }
}
