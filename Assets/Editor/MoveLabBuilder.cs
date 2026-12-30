using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Squire > Build Move Lab. Creates Assets/Scenes/MoveLab.unity (run Build Test Scene once first so the move assets exist).
public static class MoveLabBuilder
{
    [MenuItem("Squire/Build Move Lab")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Scenes");
        AssetDatabase.ImportAsset("Assets/Resources/Anya", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 2.6f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.65f, 0.72f);
        camGo.transform.position = new Vector3(0f, 1.2f, -10f);

        var anya = new GameObject("Anya");
        anya.transform.position = Vector3.zero;
        var rig = anya.AddComponent<AnyaRig>();

        var lab = new GameObject("MoveLab").AddComponent<MoveLab>();
        lab.rig = rig;

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MoveLab.unity");
        Debug.Log("Move Lab built: Assets/Scenes/MoveLab.unity. Press Play.");
    }
}
