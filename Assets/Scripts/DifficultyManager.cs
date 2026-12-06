using UnityEngine;

// Makes the game harder the longer you survive.
// Difficulty goes from 0 (start) to 1 (after `timeToMaxDifficulty` seconds) and then stays at max.
// At max difficulty:
// - shark and sea-mine spawners spawn `spawnRateAtMax` times as often
// - their Max Alive is multiplied by `maxAliveAtMax`
// - the player's speeds are multiplied by `playerSpeedAtMax`
// - shark speeds are multiplied by `sharkSpeedAtMax`
// Everything in between is a smooth ramp.
//
// No setup needed: one is created automatically in any scene with a player.
// To tweak the numbers, add this component to any object in the Game scene (e.g. an empty "Difficulty").
public class DifficultyManager : MonoBehaviour
{
    [Header("Ramp")]
    [Tooltip("Seconds of survival until difficulty is at its maximum")]
    public float timeToMaxDifficulty = 200f;
    [Tooltip("Shape of the ramp. Straight line = steady increase. Edit the curve for a slow start / fast finish etc.")]
    public AnimationCurve rampCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Spawning (shark and mine spawners)")]
    [Tooltip("At max difficulty, spawners spawn this many times as often. 3 = interval is a third as long")]
    public float spawnRateAtMax = 3f;
    [Tooltip("At max difficulty, each spawner's Max Alive is multiplied by this")]
    public float maxAliveAtMax = 3f;

    [Header("Speed")]
    [Tooltip("At max difficulty, the player's normal/fast/slow speeds are multiplied by this")]
    public float playerSpeedAtMax = 1.3f;
    [Tooltip("At max difficulty, shark speeds (chasing and wandering) are multiplied by this")]
    public float sharkSpeedAtMax = 1.4f;

    [Header("Debug")]
    public bool showDifficulty = true;

    float startTime;
    GUIStyle style;

    // ---------- Easy access for other scripts (all return "no change" if there's no manager) ----------

    static DifficultyManager instance;
    static bool searched;

    public static DifficultyManager Instance
    {
        get
        {
            if (instance == null && !searched)
            {
                searched = true;
                instance = FindFirstObjectByType<DifficultyManager>();
                // Only create one in the actual game (a scene with a player), not in menus
                if (instance == null && FindFirstObjectByType<SurfboardController>() != null)
                    instance = new GameObject("Difficulty (auto)").AddComponent<DifficultyManager>();
            }
            return instance;
        }
    }

    // 0 at the start, 1 at max difficulty
    public static float Level => Instance != null ? Instance.CurrentLevel : 0f;
    public static float SpawnRateMultiplier => Instance != null ? Mathf.Lerp(1f, Instance.spawnRateAtMax, Level) : 1f;
    public static float MaxAliveMultiplier  => Instance != null ? Mathf.Lerp(1f, Instance.maxAliveAtMax, Level) : 1f;
    public static float PlayerSpeedMultiplier => Instance != null ? Mathf.Lerp(1f, Instance.playerSpeedAtMax, Level) : 1f;
    public static float SharkSpeedMultiplier  => Instance != null ? Mathf.Lerp(1f, Instance.sharkSpeedAtMax, Level) : 1f;

    // Reset between plays / scene loads
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; searched = false; }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        startTime = Time.time;
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; searched = false; }
    }

    public float CurrentLevel
    {
        get
        {
            float t = timeToMaxDifficulty > 0f ? (Time.time - startTime) / timeToMaxDifficulty : 1f;
            return Mathf.Clamp01(rampCurve.Evaluate(Mathf.Clamp01(t)));
        }
    }

    void OnGUI()
    {
        if (!showDifficulty) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            style.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(Screen.width - 320, 15, 300, 30), $"Difficulty {Mathf.RoundToInt(CurrentLevel * 100f)}%", style);
    }
}
