using UnityEngine;

// Shark that follows the surfer across the SimpleWater surface.
// Moves exactly like SurfboardController: a non-kinematic Rigidbody driven by velocity,
// height from SimpleWater.GetHeight, rotation set with MoveRotation (tilt * heading).
// All steering, floating and tilting is done around the CENTRE of the shark's mesh,
// so it works even if the model is offset from the object's pivot.
[RequireComponent(typeof(Rigidbody))]
public class SharkMovement : MonoBehaviour
{
    [Header("References (found automatically if left empty)")]
    public SimpleWater water;
    public SurfboardController player;
    public float waterHeight = 0f;           // used only if there is no SimpleWater

    [Header("Chasing")]
    [Range(0f, 2f)] public float speedFraction = 0.8f; // fraction of the player's normal speed
    public float fallbackSpeed = 12f;                  // used if no player is found
    public float acceleration = 12f;
    public float turnSpeed = 180f;           // degrees per second
    public float stopDistance = 2.5f;        // stops this close to the player (centre to centre)
    public float maxLeadTime = 1f;           // aims where the player WILL be, up to this many seconds ahead
    [Range(0f, 1f)] public float turnSlowdown = 0.5f; // speed multiplier when the player is directly behind

    [Header("Floating")]
    [Range(0f, 1f)] public float visibleFraction = 1f / 3f; // how much of the body sits above water
    public float extraDepth = 0f;            // fine-tune: positive sinks the shark lower
    public float maxFollowSpeed = 15f;       // caps how fast it moves up/down with the waves (same as board)

    [Header("Angling with the wave")]
    public float bodyHalfLength = 0f;        // nose/tail distance from centre; 0 = measure from the model
    public float tiltStrength = 2f;          // 1 = true wave slope, higher = more dramatic
    public float maxTilt = 35f;              // degrees
    public float tiltSmoothing = 6f;

    [Header("Model")]
    public float modelYawOffset = 0f;        // set to 180 / 90 / -90 if the model swims backwards or sideways

    Rigidbody rb;
    Rigidbody playerRb;
    float heading;                          // direction of travel (degrees, world Y)
    float speed, targetSpeed;
    float pitch, roll;                       // current wave angles (degrees)
    float bodyHeight, halfWidth;
    Vector3 centreOffset;                    // mesh centre relative to pivot, in local space

    float SurfaceY(Vector3 p) => water != null ? water.GetHeight(p) : waterHeight;
    static float Smooth(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

    void Start()
    {
        if (water == null) water = FindFirstObjectByType<SimpleWater>();
        if (player == null) player = FindFirstObjectByType<SurfboardController>();
        if (player != null) playerRb = player.GetComponent<Rigidbody>();

        // Same Rigidbody setup as the surfboard. Clearing constraints matters:
        // Freeze Position Y would stop it following the waves.
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;  // physics can't spin it; we set rotation ourselves
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        heading = transform.eulerAngles.y - modelYawOffset;
        MeasureBody();
        IgnoreWaterCollider();

        targetSpeed = player != null ? player.normalSpeed * speedFraction : fallbackSpeed;
    }

    // Measures the model while it faces straight ahead, so length/width/centre come out right
    // whatever rotation the Spawner gave it.
    void MeasureBody()
    {
        Quaternion saved = transform.rotation;
        transform.rotation = Quaternion.Euler(0f, modelYawOffset, 0f);

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            centreOffset = Quaternion.Inverse(transform.rotation) * (b.center - transform.position);
            bodyHeight = b.size.y;
            halfWidth = Mathf.Max(b.extents.x, 0.25f);
            if (bodyHalfLength <= 0f) bodyHalfLength = Mathf.Max(b.extents.z, 0.5f);
        }
        else
        {
            centreOffset = Vector3.zero;
            bodyHeight = 1f;
            halfWidth = 0.5f;
            if (bodyHalfLength <= 0f) bodyHalfLength = 1f;
        }

        transform.rotation = saved;
    }

    // The shark sits mostly underwater; don't let the water's collider shove it around.
    void IgnoreWaterCollider()
    {
        if (water == null) return;
        Collider[] waterCols = water.GetComponentsInChildren<Collider>();
        Collider[] myCols = GetComponentsInChildren<Collider>();
        foreach (Collider w in waterCols)
            foreach (Collider m in myCols)
                Physics.IgnoreCollision(w, m);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Quaternion currentRot = rb.rotation;
        Vector3 centre = rb.position + currentRot * centreOffset;

        // --- Steer toward where the player is heading (measured from the shark's body centre)
        float wantedSpeed = 0f;
        if (player != null)
        {
            Vector3 playerPos = playerRb != null ? playerRb.position : player.transform.position;
            Vector3 toPlayer = playerPos - centre;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            // Lead the target: aim ahead along the player's velocity so it cuts them off
            // instead of trailing behind. Less lead when close, so it doesn't overshoot.
            Vector3 aim = toPlayer;
            if (playerRb != null && targetSpeed > 0.01f)
            {
                Vector3 playerVel = PlayerVelocity();
                playerVel.y = 0f;
                float lead = Mathf.Min(dist / targetSpeed, maxLeadTime);
                aim += playerVel * lead;
            }

            float angleOff = 0f;
            if (aim.sqrMagnitude > 0.0001f)
            {
                float wantedHeading = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                heading = Mathf.MoveTowardsAngle(heading, wantedHeading, turnSpeed * dt);
                angleOff = Mathf.Abs(Mathf.DeltaAngle(heading, wantedHeading));
            }

            // Ease off while turning hard so it swings round tightly instead of looping wide
            if (dist > stopDistance)
                wantedSpeed = targetSpeed * Mathf.Lerp(1f, turnSlowdown, angleOff / 180f);
        }
        speed = Mathf.MoveTowards(speed, wantedSpeed, acceleration * dt);

        Quaternion yaw = Quaternion.Euler(0f, heading, 0f);
        Vector3 forward = yaw * Vector3.forward;
        Vector3 right = yaw * Vector3.right;

        // --- Up/down: same formula as the board, but aiming the body centre at
        //     (surface - the part that should be underwater)
        float targetCentreY = SurfaceY(centre) + bodyHeight * (visibleFraction - 0.5f) - extraDepth;
        float upward = Mathf.Clamp((targetCentreY - centre.y) / dt, -maxFollowSpeed, maxFollowSpeed);

        // --- Angle with the wave: nose vs tail height (pitch), left vs right (roll)
        float hNose  = SurfaceY(centre + forward * bodyHalfLength);
        float hTail  = SurfaceY(centre - forward * bodyHalfLength);
        float hRight = SurfaceY(centre + right * halfWidth);
        float hLeft  = SurfaceY(centre - right * halfWidth);

        float targetPitch = Mathf.Atan2(hNose - hTail, 2f * bodyHalfLength) * Mathf.Rad2Deg * tiltStrength;
        float targetRoll  = Mathf.Atan2(hRight - hLeft, 2f * halfWidth) * Mathf.Rad2Deg * tiltStrength;
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(targetPitch, -maxTilt, maxTilt), Smooth(tiltSmoothing, dt));
        roll  = Mathf.Lerp(roll,  Mathf.Clamp(targetRoll,  -maxTilt, maxTilt), Smooth(tiltSmoothing, dt));

        // nose up = negative X rotation; right side up = positive Z rotation
        Quaternion newRot = yaw * Quaternion.Euler(-pitch, 0f, roll) * Quaternion.Euler(0f, modelYawOffset, 0f);

        // --- Rotating around an off-centre pivot would swing the body sideways;
        //     move the pivot to cancel that so the shark turns around its own centre.
        Vector3 pivotFix = (currentRot * centreOffset - newRot * centreOffset) / dt;

        SetVelocity(forward * speed + Vector3.up * upward + pivotFix);
        rb.MoveRotation(newRot);
    }

    Vector3 PlayerVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return playerRb.linearVelocity;
#else
        return playerRb.velocity;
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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
        Vector3 c = Application.isPlaying && rb != null ? rb.position + rb.rotation * centreOffset : transform.position;
        Gizmos.DrawWireSphere(c, stopDistance);
    }
}
