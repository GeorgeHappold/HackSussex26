using UnityEngine;

// Second camera for looking around with the mouse.
// Every frame it starts from exactly where the main SurfCamera is, then adds the mouse rotation on top.
// When the mouse is still for a moment it eases back to the main view and hands control back to the main camera.
//
// Setup: GameObject > Create Empty, name it "MouseLookCamera", Add Component > Mouse Look Camera.
// (A Camera is added automatically; it does NOT need an Audio Listener.)
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]   // run after SurfCamera has positioned the main camera
public class MouseLookCamera : MonoBehaviour
{
    [Header("Main camera (found automatically if left empty)")]
    public SurfCamera mainCamera;

    [Header("Mouse")]
    public float sensitivity = 3f;
    public bool invertY = false;
    public bool holdRightMouseToLook = false; // tick to only look around while holding right mouse
    public bool lockCursor = true;            // hides the cursor; press Esc to get it back, click to re-lock

    [Header("Look limits")]
    public float minPitch = -30f;             // how far you can look down (relative to the main view)
    public float maxPitch = 60f;              // how far you can look up
    public bool orbitAroundPlayer = true;     // true: swing around the surfer; false: turn on the spot

    [Header("Stay above the water")]
    public SimpleWater water;                 // found automatically if left empty
    public float surfaceMargin = 1f;          // minimum height above the wave right under the camera

    [Header("Return to main view")]
    public float returnDelay = 1f;            // seconds without mouse movement before it starts returning
    public float returnSpeed = 3f;            // how quickly it eases back

    Camera lookCam, mainCam;
    float yawOffset, pitchOffset;
    float idleTime;
    bool active;

    void Start()
    {
        lookCam = GetComponent<Camera>();
        if (mainCamera == null) mainCamera = FindFirstObjectByType<SurfCamera>();
        if (mainCamera != null) mainCam = mainCamera.GetComponent<Camera>();
        if (water == null) water = FindFirstObjectByType<SimpleWater>();

        // Only one audio listener allowed in the scene; the main camera keeps it.
        AudioListener listener = GetComponent<AudioListener>();
        if (listener != null) listener.enabled = false;

        SetActive(false);
        if (lockCursor) LockCursor(true);
    }

    void Update()
    {
        // Cursor: Esc frees it, clicking in the game locks it again
        if (lockCursor)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
            else if (Input.GetMouseButtonDown(0)) LockCursor(true);
        }
    }

    void LateUpdate()
    {
        if (mainCamera == null || mainCam == null || mainCamera.target == null) return;

        // --- Read the mouse
        bool canLook = !holdRightMouseToLook || Input.GetMouseButton(1);
        if (lockCursor && Cursor.lockState != CursorLockMode.Locked) canLook = false;

        float mx = canLook ? Input.GetAxis("Mouse X") * sensitivity : 0f;
        float my = canLook ? Input.GetAxis("Mouse Y") * sensitivity * (invertY ? -1f : 1f) : 0f;

        if (Mathf.Abs(mx) > 0.01f || Mathf.Abs(my) > 0.01f)
        {
            yawOffset = Mathf.Repeat(yawOffset + mx + 180f, 360f) - 180f; // keep in -180..180
            pitchOffset = Mathf.Clamp(pitchOffset + my, minPitch, maxPitch);
            idleTime = 0f;
            if (!active) SetActive(true);
        }
        else
        {
            idleTime += Time.deltaTime;
        }

        // --- Ease back to the main view after a pause
        if (active && idleTime > returnDelay)
        {
            float t = 1f - Mathf.Exp(-returnSpeed * Time.deltaTime);
            yawOffset = Mathf.Lerp(yawOffset, 0f, t);
            pitchOffset = Mathf.Lerp(pitchOffset, 0f, t);

            if (Mathf.Abs(yawOffset) < 0.1f && Mathf.Abs(pitchOffset) < 0.1f)
            {
                yawOffset = pitchOffset = 0f;
                SetActive(false);   // back on the main camera
            }
        }

        if (!active) return;

        // --- Start from exactly the main camera's position and view
        Transform main = mainCamera.transform;
        Vector3 pivot = mainCamera.target.position + Vector3.up * mainCamera.lookHeight;

        Quaternion yawRot = Quaternion.AngleAxis(yawOffset, Vector3.up);
        Quaternion pitchRot = Quaternion.AngleAxis(-pitchOffset, main.right); // mouse up = look up

        if (orbitAroundPlayer)
        {
            // Swing the camera around the surfer, keeping the same distance, and keep looking at them.
            // Looking up = camera swings lower behind the surfer.
            Vector3 offset = yawRot * pitchRot * (main.position - pivot);
            Vector3 pos = pivot + offset;

            pos = KeepAboveWater(pos);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(pivot - pos, Vector3.up);
        }
        else
        {
            // Stay at the main camera's spot and just turn the "head"
            transform.position = KeepAboveWater(main.position);
            transform.rotation = yawRot * pitchRot * main.rotation;
        }

        // Same lens as the main camera so switching is seamless
        lookCam.fieldOfView = mainCam.fieldOfView;
        lookCam.nearClipPlane = mainCam.nearClipPlane;
        lookCam.farClipPlane = mainCam.farClipPlane;
    }

    // Swaps which camera is drawing. The SurfCamera script keeps running either way,
    // so the main view is always up to date when we switch back.
    void SetActive(bool on)
    {
        active = on;
        lookCam.enabled = on;
        if (mainCam != null) mainCam.enabled = !on;

        if (on && mainCam != null)
        {
            transform.SetPositionAndRotation(mainCam.transform.position, mainCam.transform.rotation);
            lookCam.depth = mainCam.depth + 1;
        }
    }

    // Pushes the camera up so it is always at least surfaceMargin above the wave directly beneath it
    // (and never below the surfer's feet). The near clip plane is added so the bottom of the view stays dry too.
    Vector3 KeepAboveWater(Vector3 pos)
    {
        float minY = mainCamera.target.position.y + surfaceMargin;
        if (water != null)
            minY = Mathf.Max(minY, water.GetHeight(pos) + surfaceMargin + lookCam.nearClipPlane);
        if (pos.y < minY) pos.y = minY;
        return pos;
    }

    static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
