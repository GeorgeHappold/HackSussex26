using UnityEngine;

// Shark that swims across the SimpleWater surface.
// Up to `maxChasers` sharks chase the surfer; the rest swim in straight lines and bounce off the water's edges.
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
    public float stopDistance = 0.3f;        // stops when its NOSE is this close to the player
    public float maxLeadTime = 1f;           // aims where the player WILL be, up to this many seconds ahead
    [Range(0f, 1f)] public float turnSlowdown = 0.5f; // speed multiplier when the player is directly behind

    [Header("Chasers vs wanderers")]
    public int maxChasers = 5;               // at most this many sharks chase the player; the rest wander
    public float wanderSpeedMultiplier = 1.5f; // wanderers swim this many times faster than chasers
    [Tooltip("Wanderers bounce around inside a square this wide, centred on the player. Keep it small enough to stay out of the fog.")]
    public float wanderAreaSize = 80f;
    public float boundaryMargin = 15f;       // and never closer than this to the edge of the water patch

    [Header("Biting")]
    public float biteRadius = 0.6f;          // how close the nose must get to the player's collider to bite
    public int biteDamage = 1;               // hearts removed per bite
    public float biteCooldown = 1f;          // seconds before this shark can bite again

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
    PlayerHealth playerHealth;
    Collider[] playerColliders;
    float nextBiteTime;
    float heading;                         // direction of travel (degrees, world Y)
    float wanderHeading;                     // straight-line direction while wandering

    // Sharks currently chasing the player (shared by all sharks)
    static readonly System.Collections.Generic.List<SharkMovement> chasers = new System.Collections.Generic.List<SharkMovement>();
    public bool IsChasing => chasers.Contains(this);

    // Clears the list when Play starts, even with domain reload turned off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetChasers() => chasers.Clear();

    // A destroyed/disabled shark frees its chase slot for a wanderer
    void OnDisable() => chasers.Remove(this);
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
        if (player != null)
        {
            playerRb = player.GetComponent<Rigidbody>();
            playerHealth = player.GetComponentInParent<PlayerHealth>();
            if (playerHealth == null) playerHealth = player.GetComponentInChildren<PlayerHealth>();
            if (playerHealth == null) playerHealth = PlayerHealth.FindOrCreate();
            playerColliders = player.GetComponentsInChildren<Collider>();
        }

        // Same Rigidbody setup as the surfboard. Clearing constraints matters:
        // Freeze Position Y would stop it following the waves.
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;  // physics can't spin it; we set rotation ourselves
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        heading = transform.eulerAngles.y - modelYawOffset;
        wanderHeading = heading;   // wanderers keep the random direction the Spawner gave them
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

        // --- Grab a free chase slot if there is one (at most maxChasers sharks chase at once)
        if (!IsChasing && player != null && chasers.Count < maxChasers)
            chasers.Add(this);

        float wantedSpeed;
        float noseDist = float.MaxValue;
        Vector3 playerPos = Vector3.zero;
        if (player != null)
        {
            playerPos = playerRb != null ? playerRb.position : player.transform.position;
            noseDist = DistanceToPlayer(centre + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * bodyHalfLength, playerPos);
        }

        if (IsChasing)
            wantedSpeed = Chase(centre, playerPos, noseDist, dt);
        else
            wantedSpeed = Wander(centre, dt);

        // --- Bite: any shark whose nose touches the player bites (chasing or not)
        if (player != null && noseDist <= biteRadius && Time.time >= nextBiteTime && playerHealth != null)
        {
            if (playerHealth.TakeDamage(biteDamage))
                Debug.Log($"{name} bit the player!");
            nextBiteTime = Time.time + biteCooldown;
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

    // Steer toward where the player is heading. Returns the speed to swim at.
    float Chase(Vector3 centre, Vector3 playerPos, float noseDist, float dt)
    {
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
        if (noseDist <= stopDistance) return 0f;
        return targetSpeed * Mathf.Lerp(1f, turnSlowdown, angleOff / 180f);
    }

    // Swim in a straight line; bounce off the edges of the play area. Returns the speed to swim at.
    // The ocean is endless (the water patch follows the camera and its edge is hidden in fog),
    // so the "edge" is a square around the player, kept inside the water patch.
    float Wander(Vector3 centre, float dt)
    {
        Vector3 dir = Quaternion.Euler(0f, wanderHeading, 0f) * Vector3.forward;

        bool hasArea = false;
        Vector3 c = Vector3.zero;
        float half = float.MaxValue;
        if (player != null)
        {
            c = player.transform.position;
            half = wanderAreaSize * 0.5f;
            hasArea = true;
        }
        if (water != null)
        {
            if (!hasArea) c = water.transform.position;
            half = Mathf.Min(half, water.size * 0.5f - boundaryMargin);
            hasArea = true;
        }

        if (hasArea)
        {
            // Like a ball off a wall: flip the part of the direction that points out of bounds
            if ((centre.x > c.x + half && dir.x > 0f) || (centre.x < c.x - half && dir.x < 0f)) dir.x = -dir.x;
            if ((centre.z > c.z + half && dir.z > 0f) || (centre.z < c.z - half && dir.z < 0f)) dir.z = -dir.z;
            wanderHeading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        heading = Mathf.MoveTowardsAngle(heading, wanderHeading, turnSpeed * dt);
        return targetSpeed * wanderSpeedMultiplier;
    }

    // Distance from a point to the nearest surface of the player's colliders
    // (falls back to the player's position if it has no colliders).
    float DistanceToPlayer(Vector3 point, Vector3 playerPos)
    {
        float best = float.MaxValue;
        if (playerColliders != null)
        {
            foreach (Collider c in playerColliders)
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                // ClosestPoint only supports convex shapes; use the bounding box for other mesh colliders
                Vector3 closest = (c is MeshCollider mc && !mc.convex) ? c.bounds.ClosestPoint(point) : c.ClosestPoint(point);
                best = Mathf.Min(best, Vector3.Distance(point, closest));
            }
        }
        if (best == float.MaxValue) best = Vector3.Distance(point, playerPos);
        return best;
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
        if (!Application.isPlaying || rb == null) return;
        // Red sphere = the bite zone at the shark's nose
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Vector3 c = rb.position + rb.rotation * centreOffset;
        Vector3 nose = c + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * bodyHalfLength;
        Gizmos.DrawWireSphere(nose, biteRadius);
    }
}
