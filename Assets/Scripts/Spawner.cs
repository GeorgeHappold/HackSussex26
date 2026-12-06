using System.Collections.Generic;
using UnityEngine;

// Spawns objects at a random position around this object every `spawnInterval` seconds.
// Use one Spawner for sharks (single Prefab) and another for items (several Prefabs, picked at random).
public class Spawner : MonoBehaviour
{
    [Header("What to spawn")]
    public GameObject prefab;                  // a single thing to spawn (e.g. the shark)
    public GameObject[] prefabs;               // OR a list: one is picked at random each time (e.g. items)
    [Tooltip("Sharks only: spawned INSTEAD of the above while fewer sharks are chasing than this prefab's Max Chasers " +
             "(e.g. the pink chasing shark). Leave empty to ignore.")]
    public GameObject chaserPrefab;

    [Header("Timing (these are the values at the START of the game)")]
    public float spawnInterval = 30f;
    public bool spawnOnStart = true;           // spawn one immediately instead of waiting the first interval
    public int maxAlive = 0;                   // 0 = no limit

    public enum DifficultyScaling { Auto, Always, Never }
    [Tooltip("Auto = speeds up over time if this spawner makes sharks or sea mines. " +
             "Always/Never to choose yourself. See DifficultyManager for how much.")]
    public DifficultyScaling difficulty = DifficultyScaling.Auto;
    public float lifetime = 0f;                // seconds before a spawned object disappears; 0 = never

    [Header("Area")]
    public Vector2 areaSize = new Vector2(50f, 50f); // width (X) and depth (Z)
    public bool aroundPlayer = true;           // centre the area on the player (needed for the endless ocean)
    public float minDistanceFromPlayer = 15f;  // never spawn closer than this to the player
    public float despawnDistance = 150f;       // remove spawned objects left this far behind; 0 = never

    [Header("Height")]
    public SimpleWater water;                  // optional: if set, spawns on the wave surface
    public float heightOffset = 0f;            // extra height above the water / this object

    [Header("Rotation")]
    public bool randomYRotation = true;

    float timer;
    readonly List<GameObject> pool = new List<GameObject>();
    Transform player;
    bool scalesWithDifficulty;

    void Start()
    {
        timer = spawnOnStart ? spawnInterval : 0f;
        SurfboardController board = FindFirstObjectByType<SurfboardController>();
        if (board != null) player = board.transform;

        scalesWithDifficulty = difficulty == DifficultyScaling.Always ||
                               (difficulty == DifficultyScaling.Auto && SpawnsSharksOrMines());
    }

    Vector3 AreaCentre() => aroundPlayer && player != null ? player.position : transform.position;

    // Current values, after difficulty is applied
    public float CurrentInterval =>
        scalesWithDifficulty ? spawnInterval / Mathf.Max(DifficultyManager.SpawnRateMultiplier, 0.01f) : spawnInterval;

    public int CurrentMaxAlive =>
        maxAlive <= 0 ? 0 : (scalesWithDifficulty ? Mathf.RoundToInt(maxAlive * DifficultyManager.MaxAliveMultiplier) : maxAlive);

    void Update()
    {
        DespawnFarAway();

        timer += Time.deltaTime;
        float interval = CurrentInterval;
        if (timer >= interval)
        {
            timer -= interval;
            Spawn();
        }
    }

    // Auto difficulty: does anything in this spawner's list contain a shark or a sea mine?
    bool SpawnsSharksOrMines()
    {
        pool.Clear();
        if (prefab != null) pool.Add(prefab);
        if (prefabs != null) foreach (GameObject p in prefabs) if (p != null) pool.Add(p);
        if (chaserPrefab != null) pool.Add(chaserPrefab);

        foreach (GameObject p in pool)
        {
            if (p.GetComponentInChildren<SharkMovement>(true) != null) return true;
            FloatingItem item = p.GetComponentInChildren<FloatingItem>(true);
            if (item != null && item.type == ItemType.SeaMine) return true;
        }
        return false;
    }

    void Spawn()
    {
        GameObject chosen = PickPrefab();
        if (chosen == null)
        {
            Debug.LogWarning("Spawner: no prefab assigned.", this);
            return;
        }
        int cap = CurrentMaxAlive;
        if (cap > 0 && CountAlive() >= cap) return;

        Vector3 centre = AreaCentre();
        Vector3 pos = centre;
        for (int tries = 0; tries < 20; tries++)
        {
            pos = centre + new Vector3(
                Random.Range(-areaSize.x / 2f, areaSize.x / 2f),
                0f,
                Random.Range(-areaSize.y / 2f, areaSize.y / 2f));
            if (player == null || FlatDistance(pos, player.position) >= minDistanceFromPlayer) break;
        }

        pos.y = (water != null ? water.GetHeight(pos) : centre.y) + heightOffset;

        Quaternion rot = randomYRotation
            ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            : chosen.transform.rotation;

        GameObject spawned = Instantiate(chosen, pos, rot, transform);
        if (lifetime > 0f) Destroy(spawned, lifetime);
    }

    // Picks at random from Prefab + everything in Prefabs (empty slots are skipped).
    GameObject PickPrefab()
    {
        // Top up the chasers first (pink sharks), then spawn the normal ones
        if (chaserPrefab != null)
        {
            SharkMovement chaser = chaserPrefab.GetComponentInChildren<SharkMovement>(true);
            int maxChasers = chaser != null ? chaser.maxChasers : 5;
            if (SharkMovement.ChaserCount < maxChasers) return chaserPrefab;
        }

        pool.Clear();
        if (prefab != null) pool.Add(prefab);
        if (prefabs != null)
            foreach (GameObject p in prefabs)
                if (p != null) pool.Add(p);

        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    // Spawned objects are parented to the spawner, so destroyed ones drop out automatically.
    int CountAlive() => transform.childCount;

    // On the endless ocean the player rides away from old objects; clear those out
    // so they don't use up Max Alive and new ones can appear near the player.
    void DespawnFarAway()
    {
        if (despawnDistance <= 0f || player == null) return;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (FlatDistance(child.position, player.position) > despawnDistance)
                Destroy(child.gameObject);
        }
    }

    static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // Draws the spawn area in the Scene view when the Spawner is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0.5f, 0.4f);
        Gizmos.DrawWireCube(AreaCentre(), new Vector3(areaSize.x, 0.1f, areaSize.y));
    }
}
