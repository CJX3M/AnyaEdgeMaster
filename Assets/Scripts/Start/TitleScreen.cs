using UnityEngine;
using UnityEngine.InputSystem;

// First screen of the game: New Game, Debug Start and Quit, with Anya standing in the city.
// Mouse or touch, arrows + Enter, or gamepad.
public class TitleScreen : MonoBehaviour
{
    static readonly string[] Options = { "New Game", "Debug Start", "Quit" };

    int selected;
    bool stickHeld;
    DebugMenu debug;        // open while not null

    void Start() => StageBackdrop.Show(Stage.Get("city"));

    void Update()
    {
        if (LoadingScreen.Busy) return;
        var k = Keyboard.current; var g = Gamepad.current;
        bool ok = (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                  || (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame));
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);

        if (debug != null)
        {
            if (back) CloseDebug();
            else if (ok) debug.Begin();
            return;
        }

        int move = 0;
        if (k != null) move = (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame ? 1 : 0) - (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame ? 1 : 0);
        if (g != null)
        {
            if (g.dpad.down.wasPressedThisFrame) move = 1;
            if (g.dpad.up.wasPressedThisFrame) move = -1;
            float y = g.leftStick.ReadValue().y;
            if (Mathf.Abs(y) > 0.6f && !stickHeld) move = y > 0f ? -1 : 1;
            stickHeld = Mathf.Abs(y) > (stickHeld ? 0.3f : 0.6f);
        }
        selected = (selected + move + Options.Length) % Options.Length;
        if (ok) Choose(selected);
    }

    void Choose(int option)
    {
        if (option == 0) GameLaunch.NewGame();
        else if (option == 1) debug = new DebugMenu();
        else Application.Quit();
    }

    void CloseDebug() { debug.Save(); debug = null; }

    void OnGUI()
    {
        if (LoadingScreen.Busy) return;
        var v = Ui.Begin();
        if (debug != null) { if (!debug.Draw(v)) CloseDebug(); return; }

        Ui.Fill(new Rect(0f, 0f, 560f, v.height), new Color(0.05f, 0.04f, 0.09f, 0.72f));
        Ui.Label(new Rect(70f, 130f, 480f, 80f), "ANYA'S", 72, Ui.Text, TextAnchor.MiddleLeft, true);
        Ui.Label(new Rect(70f, 206f, 480f, 60f), "EDGE MASTER", 52, Ui.Gold, TextAnchor.MiddleLeft, true);
        Ui.Fill(new Rect(70f, 280f, 390f, 3f), Ui.Gold);

        for (int i = 0; i < Options.Length; i++)
            if (Ui.Button(new Rect(70f, 330f + i * 66f, 300f, 52f), Options[i], true, i == selected, 22)) { selected = i; Choose(i); }

        Ui.Label(new Rect(70f, v.height - 50f, 480f, 24f), "Arrows + Enter, gamepad or mouse", 14, Ui.Dim);
    }
}
