using UnityEngine;
using UnityEngine.InputSystem;

public struct InputState
{
    public Vector2 move;
    public bool attack, special, jump, dodge;
}

// Keyboard: arrows/WASD, J attack, K special, Space jump, L dodge. Gamepad: stick, West/North/South/East.
public static class GameInput
{
    public static InputState Read()
    {
        var s = new InputState();
        var k = Keyboard.current;
        var g = Gamepad.current;
        if (k != null)
        {
            s.move.x = (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0);
            s.move.y = (k.upArrowKey.isPressed || k.wKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed || k.sKey.isPressed ? 1 : 0);
            s.attack |= k.jKey.wasPressedThisFrame;
            s.special |= k.kKey.wasPressedThisFrame;
            s.jump |= k.spaceKey.wasPressedThisFrame;
            s.dodge |= k.lKey.wasPressedThisFrame;
        }
        if (g != null)
        {
            var stick = g.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.2f) s.move = stick;
            s.attack |= g.buttonWest.wasPressedThisFrame;
            s.special |= g.buttonNorth.wasPressedThisFrame;
            s.jump |= g.buttonSouth.wasPressedThisFrame;
            s.dodge |= g.buttonEast.wasPressedThisFrame;
        }
        return s;
    }
}
