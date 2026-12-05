using UnityEngine;

public class SurfCamera : MonoBehaviour
{
    public Transform target;            // drag your Player here
    public float distance = 6f;         // how far behind
    public float height = 2.5f;         // how high above
    public float lookHeight = 1.2f;     // aims at the surfer's chest, not his feet
    public float followSmoothing = 10f; // position smoothing
    public float turnSmoothing = 4f;    // how quickly the camera swings round when you turn

    [Header("Stay above the water")]
    public SimpleWater water;           // found automatically if left empty
    public float surfaceMargin = 1f;    // minimum height above the wave right under the camera

    float yaw;
    Camera cam;

    void Start()
    {
        if (target) yaw = target.eulerAngles.y;
        if (water == null) water = FindFirstObjectByType<SimpleWater>();
        cam = GetComponent<Camera>();
    }

    void LateUpdate()   // runs after the player has moved, so no jitter
    {
        if (!target) return;

        // Use only the heading: ignore lean and wave tilt
        Vector3 flatForward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (flatForward.sqrMagnitude > 0.001f)
        {
            float targetYaw = Quaternion.LookRotation(flatForward).eulerAngles.y;
            yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-turnSmoothing * Time.deltaTime));
        }

        Vector3 desired = target.position + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, height, -distance);
        Vector3 pos = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-followSmoothing * Time.deltaTime));

        // Never let the camera (or the bottom of its view) go under the wave beneath it
        if (water != null)
        {
            float nearClip = cam != null ? cam.nearClipPlane : 0.3f;
            float minY = water.GetHeight(pos) + surfaceMargin + nearClip;
            if (pos.y < minY) pos.y = minY;
        }
        transform.position = pos;
        transform.LookAt(target.position + Vector3.up * lookHeight);
    }
}