using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Heart-based health for the surfer.
// - Sharks call TakeDamage(1) when their nose hits the player
// - Heart items call Heal(1) when picked up
// - Shows hearts in the top-left corner (no UI setup needed; drag in heart sprites to use your own art)
// - Loads the Death Screen scene shortly after the player dies
// Put this on the same object as SurfboardController.
public class PlayerHealth : MonoBehaviour
{
    [Header("Hearts")]
    public int maxHearts = 5;
    public int startHearts = 3;

    [Header("After being hit")]
    public float invulnerableTime = 1.5f;   // can't be hit again for this long (stops one bite draining every heart)
    public float blinkRate = 10f;           // flashes the player while invulnerable

    [Header("On-screen hearts")]
    public bool showHearts = true;
    public int heartSize = 48;
    [Tooltip("Your full heart image (empty = red ♥ symbol)")]
    public Sprite fullHeart;
    [Tooltip("Your empty heart image (empty = grey ♥ symbol)")]
    public Sprite emptyHeart;
    [Tooltip("Space between hearts, as a fraction of the heart size")]
    public float heartSpacing = 0.1f;

    [Header("Death")]
    public string deathSceneName = "Death Screen";   // must match the scene name exactly (and be in Build Settings)
    public float deathScreenDelay = 1.5f;            // seconds to wait after dying before switching scenes (0 = instant)

    [Header("Sound")]
    public AudioClip hitSound;              // played when a shark bite or sea mine takes a heart
    [Range(0f, 1f)] public float hitVolume = 1f;
    public AudioClip deathSound;            // played when the last heart is lost
    [Range(0f, 1f)] public float deathVolume = 1f;
    public AudioClip powerUpEndSound;       // played when a power-up's timer runs out (see PlayerPowerUps)
    [Range(0f, 1f)] public float powerUpEndVolume = 1f;
    public AudioClip landSound;             // splash when the board lands back on the water after being in the air
    [Range(0f, 1f)] public float landVolume = 1f;
    public float minLandingImpact = 1f;     // ignore tiny landings slower than this (m/s)

    [Header("Events (optional, for sounds/effects later)")]
    public UnityEvent onDamaged;
    public UnityEvent onHealed;
    public UnityEvent onDied;

    public int Hearts { get; private set; }
    public bool IsDead => Hearts <= 0;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    public PlayerPowerUps PowerUps { get; private set; }
    public PlayerScore Score { get; private set; }

    // Finds the player's PlayerHealth, adding one to the surfer if it was forgotten.
    public static PlayerHealth FindOrCreate()
    {
        PlayerHealth h = FindFirstObjectByType<PlayerHealth>();
        if (h != null) return h;
        SurfboardController board = FindFirstObjectByType<SurfboardController>();
        if (board == null) return null;
        Debug.Log("PlayerHealth was missing on the player, so it was added automatically.");
        return board.gameObject.AddComponent<PlayerHealth>();
    }

    float invulnerableUntil;
    Renderer[] renderers;
    GUIStyle heartStyle;

    void Awake()
    {
        Hearts = Mathf.Clamp(startHearts, 0, maxHearts);
        renderers = GetComponentsInChildren<Renderer>();

        // Power-ups live on the same object; add them if missing so items always work
        PowerUps = GetComponent<PlayerPowerUps>();
        if (PowerUps == null) PowerUps = gameObject.AddComponent<PlayerPowerUps>();

        // Same for the score
        Score = GetComponent<PlayerScore>();
        if (Score == null) Score = gameObject.AddComponent<PlayerScore>();

#if UNITY_EDITOR
        // Fallback in case the clip wasn't assigned in the Inspector
        if (hitSound == null)
            hitSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultHitSoundPath);
        if (deathSound == null)
            deathSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultDeathSoundPath);
        if (powerUpEndSound == null)
            powerUpEndSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultPowerUpEndSoundPath);
        if (landSound == null)
            landSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultLandSoundPath);
#endif
        if (hitSound == null) Debug.LogWarning("PlayerHealth: no Hit Sound assigned, hits will be silent.");
        else hitSound.LoadAudioData();   // load now so the first hit isn't silent
        if (deathSound != null) deathSound.LoadAudioData();
        if (powerUpEndSound != null) powerUpEndSound.LoadAudioData();
        if (landSound != null) landSound.LoadAudioData();

        // Splash on landing
        board = GetComponent<SurfboardController>();
        if (board == null) board = FindFirstObjectByType<SurfboardController>();
        if (board != null) board.Landed += OnLanded;

        hitAudio = gameObject.AddComponent<AudioSource>();
        hitAudio.playOnAwake = false;
        hitAudio.spatialBlend = 0f;   // 2D: same loudness wherever the camera is
    }

    const string DefaultHitSoundPath = "Assets/AmazingSFX/Cozy Feedback SFX Free/Audio/UI/UI_Error_02.wav";
    const string DefaultDeathSoundPath = "Assets/Free Pack/Explosion 8.wav";
    const string DefaultPowerUpEndSoundPath = "Assets/Free Pack/Explosion 8.wav";
    const string DefaultLandSoundPath = "Assets/Rocklynn Productions - Water Splash Pack/WaterSplash_Out_Short2.wav";

    SurfboardController board;

    void OnLanded(float impact)
    {
        if (IsDead || impact < minLandingImpact) return;
        PlaySound(landSound, landVolume);
    }

    void OnDestroy()
    {
        if (board != null) board.Landed -= OnLanded;
    }

    public void PlayPowerUpEndSound() => PlaySound(powerUpEndSound, powerUpEndVolume);

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip != null && hitAudio != null) hitAudio.PlayOneShot(clip, volume);
    }

    // Returns true if the hit landed (false if blocked by shield / invulnerability).
    public bool TakeDamage(int amount = 1)
    {
        if (IsDead || IsInvulnerable || amount <= 0) return false;

        // Shield power-up soaks up this bite, then a short safe window so the same shark can't bite straight away
        if (PowerUps != null && PowerUps.TryBlockHit())
        {
            invulnerableUntil = Time.time + invulnerableTime;
            return false;
        }

        Hearts = Mathf.Max(Hearts - amount, 0);
        invulnerableUntil = Time.time + invulnerableTime;
        Debug.Log($"Player hit! Hearts: {Hearts}/{maxHearts}");
        onDamaged?.Invoke();

        if (IsDead)
        {
            Debug.Log("Player died.");
            PlaySound(deathSound, deathVolume);   // death sound plays alone (no hit sound on the final hit)
            onDied?.Invoke();
            if (Score != null) Score.SaveFinalScore();   // so the Death Screen can show it
            Invoke(nameof(LoadDeathScreen), deathScreenDelay);
        }
        else
        {
            PlaySound(hitSound, hitVolume);
        }
        return true;
    }

    AudioSource hitAudio;   // 2D one-shot source shared by all player sounds

    // Returns true if a heart was actually added (false if already full or dead).
    public bool Heal(int amount = 1)
    {
        if (IsDead || amount <= 0 || Hearts >= maxHearts) return false;

        Hearts = Mathf.Min(Hearts + amount, maxHearts);
        Debug.Log($"Heart picked up! Hearts: {Hearts}/{maxHearts}");
        onHealed?.Invoke();
        return true;
    }

    void LoadDeathScreen()
    {
        SceneManager.LoadScene(deathSceneName);
    }

    void Update()
    {
        // Blink while invulnerable so the player can see they were hit
        bool visible = !IsInvulnerable || Mathf.Repeat(Time.time * blinkRate, 1f) < 0.5f;
        foreach (Renderer r in renderers)
            if (r != null) r.enabled = visible;
    }

    void OnGUI()
    {
        if (!showHearts) return;

        if (heartStyle == null)
        {
            heartStyle = new GUIStyle(GUI.skin.label) { fontSize = heartSize };
        }

        for (int i = 0; i < maxHearts; i++)
        {
            bool full = i < Hearts;
            Sprite sprite = full ? fullHeart : emptyHeart;
            float x = 20 + i * heartSize * (1f + heartSpacing);

            if (sprite != null)
            {
                // Your own heart image, kept in its own shape
                float aspect = sprite.rect.width / sprite.rect.height;
                DrawSprite(new Rect(x, 15, heartSize * aspect, heartSize), sprite);
            }
            else
            {
                // No image: full hearts red, empty ones dark grey
                heartStyle.normal.textColor = full ? new Color(0.9f, 0.1f, 0.15f) : new Color(0.2f, 0.2f, 0.2f, 0.6f);
                GUI.Label(new Rect(x, 15, heartSize * 1.2f, heartSize * 1.4f), "♥", heartStyle);
            }
        }
    }

    // Draws just this sprite's part of its texture (works for sliced sprite sheets too)
    static void DrawSprite(Rect r, Sprite s)
    {
        Texture2D tex = s.texture;
        Rect tr = s.textureRect;
        Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        GUI.DrawTextureWithTexCoords(r, tex, uv, true);
    }
}