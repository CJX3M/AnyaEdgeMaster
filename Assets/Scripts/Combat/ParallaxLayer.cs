using UnityEngine;

// factor 1 = sticks to the camera (sky), 0 = fixed in the world (ground).
public class ParallaxLayer : MonoBehaviour
{
    public float factor = 0.5f;
    Vector3 start;
    Transform cam;

    void Start() { start = transform.position; cam = Camera.main ? Camera.main.transform : null; }

    void LateUpdate()
    {
        if (cam == null) return;
        transform.position = new Vector3(start.x + cam.position.x * factor, start.y, start.z);
    }
}
