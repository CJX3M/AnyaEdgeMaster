using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smooth = 6f;

    static float shakeAmp, shakeLeft;
    Vector3 basePos;

    public static void Shake(float amplitude, float duration)
    {
        if (amplitude >= shakeAmp * (shakeLeft > 0f ? 1f : 0f)) { shakeAmp = amplitude; shakeLeft = duration; }
    }

    void Start()
    {
        basePos = transform.position;
        if (target == null) { var p = FindFirstObjectByType<PlayerController>(); if (p) target = p.transform; }
    }

    void LateUpdate()
    {
        if (target != null) basePos.x = Mathf.Lerp(basePos.x, target.position.x, smooth * Time.unscaledDeltaTime);

        Vector3 offset = Vector3.zero;
        if (shakeLeft > 0f)
        {
            shakeLeft -= Time.unscaledDeltaTime;
            offset = (Vector3)(Random.insideUnitCircle * shakeAmp);
            if (shakeLeft <= 0f) shakeAmp = 0f;
        }
        transform.position = basePos + offset;
    }
}
