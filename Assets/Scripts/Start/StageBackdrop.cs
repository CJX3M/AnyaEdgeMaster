using System.Collections.Generic;
using UnityEngine;

// Turns the layers of Backdrops into one mesh each: a whole street costs four draw calls and no textures.
public class StageBackdrop : MonoBehaviour
{
    readonly List<Mesh> meshes = new List<Mesh>();
    Material material;

    // Shows the background of the stage. When it has its own, the painted layers of the scene go away
    // (LoadingScreen frees their textures afterwards).
    public static void Show(Stage stage)
    {
        if (stage.backdrop == null) return;
        foreach (var layer in FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None)) Destroy(layer.gameObject);
        if (Camera.main != null) Camera.main.backgroundColor = stage.background;
        new GameObject("Backdrop " + stage.id).AddComponent<StageBackdrop>().Build(stage.backdrop());
    }

    void Build(List<BackdropLayer> layers)
    {
        material = new Material(Shader.Find("Sprites/Default"));
        foreach (var l in layers)
        {
            var mesh = new Mesh { name = "backdrop" };
            mesh.SetVertices(l.verts); mesh.SetColors(l.colors); mesh.SetTriangles(l.tris, 0);
            mesh.RecalculateBounds();
            meshes.Add(mesh);

            var go = new GameObject("layer " + l.order);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material; mr.sortingOrder = l.order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            go.AddComponent<ParallaxLayer>().factor = l.factor;
        }
    }

    void OnDestroy()
    {
        foreach (var m in meshes) Destroy(m);
        Destroy(material);
    }
}
