using UnityEngine;
using UnityEngine.InputSystem;

// A character the player can talk to with F when standing close. Plays Resources/Dialogue/<dialogueResource>.txt.
public class Npc : MonoBehaviour
{
    public string npcName = "Mira";
    public string dialogueResource = "merchant";
    public float radius = 2.2f;

    Transform player;
    bool inRange;
    GUIStyle style;

    void Update()
    {
        if (player == null)
        {
            var p = FindFirstObjectByType<PlayerController>();
            if (p == null) return;
            player = p.transform;
        }
        inRange = !GameState.Paused && Mathf.Abs(player.position.x - transform.position.x) < radius;

        var k = Keyboard.current;
        if (inRange && k != null && k.fKey.wasPressedThisFrame && DialogueRunner.Instance != null && !DialogueRunner.Instance.Active)
            DialogueRunner.Instance.Play(dialogueResource);
    }

    void OnGUI()
    {
        if (!inRange || Camera.main == null) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        var sp = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.6f);
        var r = new Rect(sp.x - 100f, Screen.height - sp.y - 14f, 200f, 28f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), "F: Talk to " + npcName, style);
        style.normal.textColor = Color.white;
        GUI.Label(r, "F: Talk to " + npcName, style);
    }
}
