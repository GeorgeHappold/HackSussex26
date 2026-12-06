using UnityEngine;

// Surfboard controller that rides SimpleWater waves.
// Controls: A/D steer, W/S faster/slower, Left Shift drift.
// Air time: riding fast over a sharp crest launches you, because the wave
// drops away faster than gravity can pull you down.
[RequireComponent(typeof(Rigidbody))]
public class SurfboardController : MonoBehaviour
{
    [Header("Water")]
    public SimpleWater water;
    public float waterHeight = 0f;
    public float rideHeight = 0.05f;
    public float boardHalfLength = 0.9f;
    public float tiltSmoothing = 6f;
    public float maxFollowSpeed = 15f;  // caps how hard the board corrects back onto the surface
    [Tooltip("The board ignores waves shorter than this, so small chop doesn't bounce it around")]
    public float rideMinWavelength = 10f;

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

    [Header("Air time")]
    public float gravity = 25f;
    [Tooltip("You only launch off a crest if you were rising at least this fast (stops tiny hops)")]
    public float minLaunchSpeed = 3f;
    [Tooltip("Higher = the board sticks to the water more and only launches off big, fast crests")]
    public float stickiness = 2f;
    [Tooltip("After landing, you can't launch again for this many seconds")]
    public float landingCooldown = 0.4f;
    [Tooltip("Multiplies your upward speed when you leave a crest. 1 = pure physics")]
    public float launchBoost = 1.1f;
    [Tooltip("Extra gravity while falling, for snappier landings")]
    public float fallMultiplier = 1.5f;
    [Tooltip("How quickly the board levels out in the air")]
    public float airTiltSmoothing = 2f;

    [Header("Jump (only while the Jump power-up is active)")]
    public float jumpForce = 10f;

    // Set every frame by PlayerPowerUps
    public bool JumpUnlocked { get; set; }
    public float SpeedMultiplier { get; set; } = 1f;

    public bool IsAirborne => !grounded;
    // Called on landing with how hard you hit (use for splash, camera shake, score...)
    public System.Action<float> Landed;

    Rigidbody rb;
    float heading;
    float speed;
    bool isDrifting;
    float driftTime;
    bool grounded = true;
    float currentLean;
    Vector3 surfaceNormal = Vector3.up;
    float lastRideY;   // surface height under the board last step
    float rideVy;      // how fast the surface under the board was moving up/down last step
    float rideTime;    // seconds since we last landed
    bool jumpPressed;

    float SurfaceY(Vector3 p) => water != null ? water.GetHeight(p, rideMinWavelength) : waterHeight;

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
        lastRideY = SurfaceY(rb.position) + rideHeight;
    }

    void Update()
    {
        // Read the key here (FixedUpdate can miss a single key press)
        if (JumpUnlocked && Input.GetKeyDown(KeyCode.Space)) jumpPressed = true;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float steer = Input.GetAxis("Horizontal");
        float throttle = Input.GetAxis("Vertical");
        bool driftHeld = Input.GetKey(KeyCode.LeftShift);

        Vector3 velocity = GetVelocity();

        // --- Where is the wave under us, and how fast is it moving up/down?
        // This includes our own forward speed: going fast up a wave face = big upward speed.
        float rideY = SurfaceY(rb.position) + rideHeight;
        float surfaceVy = (rideY - lastRideY) / dt;
        lastRideY = rideY;

        // --- Landing
        if (!grounded && rb.position.y <= rideY)
        {
            grounded = true;
            Landed?.Invoke(surfaceVy - velocity.y);
            velocity.y = surfaceVy;
            rideVy = surfaceVy; // so we don't instantly re-launch from old data
            rideTime = 0f;
        }
        if (grounded) rideTime += dt;

        // --- Speed
        float targetSpeed = normalSpeed;
        if (throttle > 0.1f) targetSpeed = fastSpeed;
        if (throttle < -0.1f) targetSpeed = slowSpeed;
        targetSpeed *= SpeedMultiplier;   // Speed Boost power-up
        targetSpeed *= DifficultyManager.PlayerSpeedMultiplier;   // gets faster the longer you survive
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

        // --- Up/down: ride the wave, launch off crests, jump, or fall
        float upward = velocity.y;
        if (grounded)
        {
            // Over a crest the surface drops away. If it drops faster than
            // gravity can pull us down, we leave the water.
            bool surfaceFallsAway = surfaceVy < rideVy - gravity * stickiness * dt;

            if (jumpPressed && JumpUnlocked)
            {
                // Jump power-up: pop off the water (adds to the wave's own upward motion)
                grounded = false;
                upward = Mathf.Max(surfaceVy, 0f) + jumpForce;
            }
            else if (rideVy > minLaunchSpeed && surfaceFallsAway && rideTime > landingCooldown)
            {
                grounded = false;
                upward = rideVy * launchBoost;
            }
            else
            {
                // Move with the surface, plus a small correction to stay exactly on it
                float correction = Mathf.Clamp((rideY - rb.position.y) / dt, -maxFollowSpeed, maxFollowSpeed);
                upward = surfaceVy + correction;
            }
        }
        else
        {
            float g = upward < 0f ? gravity * fallMultiplier : gravity;
            upward -= g * dt;
        }
        rideVy = surfaceVy;
        jumpPressed = false;

        SetVelocity(forward * speed + right * sideways + Vector3.up * upward);

        // --- Tilt to match the wave (smoothed), level out slowly in the air
        Vector3 targetNormal = (grounded && water != null)
            ? water.GetNormal(rb.position, boardHalfLength, rideMinWavelength)
            : Vector3.up;
        float tiltRate = grounded ? tiltSmoothing : airTiltSmoothing;
        surfaceNormal = Vector3.Slerp(surfaceNormal, targetNormal, Smooth(tiltRate, dt));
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