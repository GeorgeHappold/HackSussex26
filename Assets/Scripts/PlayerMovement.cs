using UnityEngine;

// Surfboard controller that rides SimpleWater waves.
// Controls: A/D steer, W/S faster/slower, Left Shift drift, Space jump.
[RequireComponent(typeof(Rigidbody))]
public class SurfboardController : MonoBehaviour
{
    [Header("Water")]
    public SimpleWater water;           // drag your water Plane here
    public float waterHeight = 0f;      // only used if no water is assigned
    public float rideHeight = 1f;       // how high the capsule's centre sits above the water
    public float tiltSmoothing = 8f;    // how fast the board tilts to match the wave

    [Header("Speed")]
    public float normalSpeed = 15f;
    public float fastSpeed = 25f;
    public float slowSpeed = 6f;
    public float acceleration = 8f;

    [Header("Steering")]
    public float turnSpeed = 90f;
    public float grip = 6f;

    [Header("Drift")]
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
    Vector3 surfaceNormal = Vector3.up;

    float SurfaceY(Vector3 p) => water != null ? water.GetHeight(p) : waterHeight;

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

        // --- Drift
        if (grounded && driftHeld && Mathf.Abs(steer) > 0.3f)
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
        sideways = Mathf.Lerp(sideways, 0f, currentGrip * dt);

        // --- Up/down: ride the wave, jump, or fall
        float upward = velocity.y;
        if (grounded)
        {
            if (jumpPressed) upward = jumpForce;
            else upward = (rideY - rb.position.y) / dt;   // follow the wave surface
        }
        else
        {
            upward -= gravity * dt;
        }
        jumpPressed = false;

        SetVelocity(forward * speed + right * sideways + Vector3.up * upward);

        // --- Tilt to match the wave, plus lean into turns
        Vector3 targetNormal = (grounded && water != null) ? water.GetNormal(rb.position) : Vector3.up;
        surfaceNormal = Vector3.Slerp(surfaceNormal, targetNormal, tiltSmoothing * dt);
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, surfaceNormal);

        float lean = grounded ? -steer * (isDrifting ? 30f : 15f) : 0f;
        rb.MoveRotation(tilt * rotation * Quaternion.Euler(0f, 0f, lean));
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