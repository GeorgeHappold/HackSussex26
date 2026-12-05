using UnityEngine;

// Surfboard controller that rides SimpleWater waves.
// Controls: A/D steer, W/S faster/slower, Left Shift drift, Space jump.
[RequireComponent(typeof(Rigidbody))]
public class SurfboardController : MonoBehaviour
{
    [Header("Water")]
    public SimpleWater water;
    public float waterHeight = 0f;
    public float rideHeight = 0.05f;
    public float boardHalfLength = 0.9f;
    public float tiltSmoothing = 6f;
    public float maxFollowSpeed = 15f;  // caps how fast the board snaps up/down to the wave

    [Header("Speed")]
    public float normalSpeed = 15f;
    public float fastSpeed = 25f;
    public float slowSpeed = 6f;
    public float acceleration = 8f;

    [Header("Steering")]
    public float turnSpeed = 90f;
    public float grip = 6f;
    public float leanAngle = 15f;
    public float driftLeanAngle = 30f;
    public float leanSmoothing = 6f;    // higher = snappier lean, lower = smoother

    [Header("Drift")]
    public float driftStartSteer = 0.5f; // steer this hard to start a drift
    public float driftEndSteer = 0.15f;  // drift only ends when you steer less than this
    public float driftGrip = 1f;
    public float driftTurnBonus = 1.5f;
    public float driftBoost = 8f;

    [Header("Jump")]
    public float jumpForce = 10f;
    public float gravity = 25f;

    Rigidbody rb;
    float heading;
    float speed;
    bool isDrifting;
    float driftTime;
    bool jumpPressed;
    bool grounded;
    float currentLean;
    Vector3 surfaceNormal = Vector3.up;

    float SurfaceY(Vector3 p) => water != null ? water.GetHeight(p) : waterHeight;

    // Frame-rate independent smoothing factor (always between 0 and 1)
    static float Smooth(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        heading = transform.eulerAngles.y;
        speed = normalSpeed;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) jumpPressed = true;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float steer = Input.GetAxis("Horizontal");
        float throttle = Input.GetAxis("Vertical");
        bool driftHeld = Input.GetKey(KeyCode.LeftShift);

        Vector3 velocity = GetVelocity();

        // --- Where is the wave under us right now?
        float rideY = SurfaceY(rb.position) + rideHeight;
        grounded = rb.position.y <= rideY + 0.05f;

        // --- Speed
        float targetSpeed = normalSpeed;
        if (throttle > 0.1f) targetSpeed = fastSpeed;
        if (throttle < -0.1f) targetSpeed = slowSpeed;
        speed = Mathf.MoveTowards(speed, targetSpeed, acceleration * dt);

        // --- Drift: hard steer to start, only stops when you nearly let go (no flickering)
        float absSteer = Mathf.Abs(steer);
        bool keepDrifting = isDrifting
            ? driftHeld && absSteer > driftEndSteer
            : driftHeld && absSteer > driftStartSteer && grounded;

        if (keepDrifting)
        {
            isDrifting = true;
            driftTime += dt;
        }
        else if (isDrifting)
        {
            if (driftTime > 0.5f) speed += driftBoost;
            isDrifting = false;
            driftTime = 0f;
        }

        // --- Steering
        float turn = turnSpeed * (isDrifting ? driftTurnBonus : 1f);
        heading += steer * turn * dt;
        Quaternion rotation = Quaternion.Euler(0f, heading, 0f);
        Vector3 forward = rotation * Vector3.forward;
        Vector3 right = rotation * Vector3.right;

        // --- Sideways slide
        float sideways = Vector3.Dot(velocity, right);
        float currentGrip = isDrifting ? driftGrip : grip;
        sideways = Mathf.Lerp(sideways, 0f, Smooth(currentGrip, dt));

        // --- Up/down: ride the wave, jump, or fall
        float upward = velocity.y;
        if (grounded)
        {
            if (jumpPressed) upward = jumpForce;
            else upward = Mathf.Clamp((rideY - rb.position.y) / dt, -maxFollowSpeed, maxFollowSpeed);
        }
        else
        {
            upward -= gravity * dt;
        }
        jumpPressed = false;

        SetVelocity(forward * speed + right * sideways + Vector3.up * upward);

        // --- Tilt to match the wave (smoothed)
        Vector3 targetNormal = (grounded && water != null)
            ? water.GetNormal(rb.position, boardHalfLength)
            : Vector3.up;
        surfaceNormal = Vector3.Slerp(surfaceNormal, targetNormal, Smooth(tiltSmoothing, dt));
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, surfaceNormal);

        // --- Lean into turns (smoothed, never snaps)
        float targetLean = grounded ? -steer * (isDrifting ? driftLeanAngle : leanAngle) : 0f;
        currentLean = Mathf.Lerp(currentLean, targetLean, Smooth(leanSmoothing, dt));

        rb.MoveRotation(tilt * rotation * Quaternion.Euler(0f, 0f, currentLean));
    }

    Vector3 GetVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    void SetVelocity(Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}