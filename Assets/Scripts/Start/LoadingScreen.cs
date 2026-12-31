using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Covers the screen while the next scene loads in the background, then fades out.
public class LoadingScreen : MonoBehaviour
{
    const float MinSeconds = 0.8f, FadeSeconds = 0.3f;    // shown at least this long, so it never just flashes

    static readonly string[] Tips =
    {
        "Ask for the next hit before the swing ends to keep the combo going.",
        "Imps shrug off fire, but ice hits them hard.",
        "Guards wear metal: lightning goes right through it.",
        "Brutes cannot be stunned. Slow them down with ice.",
        "Hold a direction with the magic button to cast a different spell.",
        "Unspent stat points are waiting in the pause menu.",
    };

    static LoadingScreen instance;
    public static bool Busy => instance != null;

    string place, tip;
    Texture portrait;
    float progress, alpha = 1f;
    Action onLoaded;

    // onLoaded runs once the scene is awake and before its first Start.
    public static void Load(string scene, string place, Action onLoaded)
    {
        if (Busy) return;
        GameState.Push();                       // the scene we leave stays frozen
        var go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LoadingScreen>();
        instance.place = place; instance.onLoaded = onLoaded;
        instance.tip = Tips[UnityEngine.Random.Range(0, Tips.Length)];
        instance.portrait = Resources.Load<Texture2D>("Portraits/Anya/determined");
        instance.StartCoroutine(instance.Run(scene));
    }

    IEnumerator Run(string scene)
    {
        yield return null;                      // be on screen before the work starts
        float start = Time.unscaledTime;
        var op = SceneManager.LoadSceneAsync(scene);
        if (op == null)
        {
            Debug.LogError("LoadingScreen: scene " + scene + " is not in the build settings.");
            GameState.Pop();
            Destroy(gameObject);
            yield break;
        }
        op.allowSceneActivation = false;
        while (op.progress < 0.9f || Time.unscaledTime - start < MinSeconds)
        {
            progress = Mathf.Min(op.progress / 0.9f, (Time.unscaledTime - start) / MinSeconds);
            yield return null;
        }
        progress = 1f;
        SceneManager.sceneLoaded += Loaded;
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        portrait = null;
        yield return Resources.UnloadUnusedAssets();    // the scene we left, and the painted layers a stage does not use
        while (alpha > 0f) { alpha -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / FadeSeconds; yield return null; }
        Destroy(gameObject);
    }

    void Loaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= Loaded;
        GameState.ClearLocks();
        onLoaded?.Invoke();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= Loaded;
        if (instance == this) instance = null;
    }

    void OnGUI()
    {
        GUI.depth = -100;                       // above every other OnGUI
        var v = Ui.Begin();
        float a = Mathf.Clamp01(alpha);
        Color Fade(Color c) { c.a *= a; return c; }

        Ui.Fill(v, Fade(new Color(0.05f, 0.045f, 0.09f)));
        if (portrait != null) GUI.DrawTexture(new Rect(v.width - 470f, v.height - 512f, 400f, 512f), portrait);
        Ui.Fill(new Rect(0f, v.height - 6f, v.width, 6f), Fade(new Color(0.12f, 0.12f, 0.18f)));
        Ui.Fill(new Rect(0f, v.height - 6f, v.width * progress, 6f), Fade(Ui.Gold));
        if (!string.IsNullOrEmpty(place)) Ui.Label(new Rect(70f, v.height - 210f, 700f, 60f), place, 46, Fade(Ui.Gold), TextAnchor.MiddleLeft, true);
        Ui.Label(new Rect(70f, v.height - 142f, 700f, 28f), "Loading...  " + Mathf.RoundToInt(progress * 100f) + "%", 20, Fade(Ui.Text));
        Ui.Label(new Rect(70f, v.height - 100f, 700f, 26f), tip, 16, Fade(Ui.Dim));
    }
}
