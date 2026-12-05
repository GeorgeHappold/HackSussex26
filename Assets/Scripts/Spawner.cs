using System.Collections.Generic;
using UnityEngine;

// Spawns objects at a random position around this object every `spawnInterval` seconds.
// Use one Spawner for sharks (single Prefab) and another for items (several Prefabs, picked at random).
public class Spawner : MonoBehaviour
{
    [Header("What to spawn")]
    public GameObject prefab;                  // a single thing to spawn (e.g. the shark)
    public GameObject[] prefabs;               // OR a list: one is picked at random each time (e.g. items)

    [Header("Timing")]
    public float spawnInterval = 30f;
    public bool spawnOnStart = true;           // spawn one immediately instead of waiting the first interval
    public int maxAlive = 0;                   // 0 = no limit
    public float lifetime = 0f;                // seconds before a spawned object disappears; 0 = never

    [Header("Area (centred on this object)")]
    public Vector2 areaSize = new Vector2(50f, 50f); // width (X) and depth (Z)

    [Header("Height")]
    public SimpleWater water;                  // optional: if set, spawns on the wave surface
    public float heightOffset = 0f;            // extra height above the water / this object

    [Header("Rotation")]
    public bool randomYRotation = true;

    float timer;
    readonly List<GameObject> pool = new List<GameObject>();

    void Start()
    {
        timer = spawnOnStart ? spawnInterval : 0f;
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= spawnInterval)
        {
            timer -= spawnInterval;
            Spawn();
        }
    }

    void Spawn()
    {
        GameObject chosen = PickPrefab();
        if (chosen == null)
        {
            Debug.LogWarning("Spawner: no prefab assigned.", this);
            return;
        }
        if (maxAlive > 0 && CountAlive() >= maxAlive) return;

        Vector3 pos = transform.position + new Vector3(
            Random.Range(-areaSize.x / 2f, areaSize.x / 2f),
            0f,
            Random.Range(-areaSize.y / 2f, areaSize.y / 2f));

        pos.y = (water != null ? water.GetHeight(pos) : transform.position.y) + heightOffset;

        Quaternion rot = randomYRotation
            ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            : chosen.transform.rotation;

        GameObject spawned = Instantiate(chosen, pos, rot, transform);
        if (lifetime > 0f) Destroy(spawned, lifetime);
    }

    // Picks at random from Prefab + everything in Prefabs (empty slots are skipped).
    GameObject PickPrefab()
    {
        pool.Clear();
        if (prefab != null) pool.Add(prefab);
        if (prefabs != null)
            foreach (GameObject p in prefabs)
                if (p != null) pool.Add(p);

        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    // Spawned objects are parented to the spawner, so destroyed ones drop out automatically.
    int CountAlive() => transform.childCount;

    // Draws the spawn area in the Scene view when the Spawner is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0.5f, 0.4f);
        Gizmos.DrawWireCube(transform.position, new Vector3(areaSize.x, 0.1f, areaSize.y));
    }
}
