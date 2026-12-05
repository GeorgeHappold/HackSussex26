using UnityEngine;
using UnityEngine.Events;

// Heart-based health for the surfer.
// - Sharks call TakeDamage(1) when their nose hits the player
// - Heart items call Heal(1) when picked up
// - Shows hearts in the top-left corner (no UI setup needed)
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

    [Header("Events (optional, for sounds/effects later)")]
    public UnityEvent onDamaged;
    public UnityEvent onHealed;
    public UnityEvent onDied;

    public int Hearts { get; private set; }
    public bool IsDead => Hearts <= 0;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    public PlayerPowerUps PowerUps { get; private set; }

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
    GUIStyle heartStyle, textStyle;

    void Awake()
    {
        Hearts = Mathf.Clamp(startHearts, 0, maxHearts);
        renderers = GetComponentsInChildren<Renderer>();

        // Power-ups live on the same object; add them if missing so items always work
        PowerUps = GetComponent<PlayerPowerUps>();
        if (PowerUps == null) PowerUps = gameObject.AddComponent<PlayerPowerUps>();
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
            onDied?.Invoke();
        }
        return true;
    }

    // Returns true if a heart was actually added (false if already full or dead).
    public bool Heal(int amount = 1)
    {
        if (IsDead || amount <= 0 || Hearts >= maxHearts) return false;

        Hearts = Mathf.Min(Hearts + amount, maxHearts);
        Debug.Log($"Heart picked up! Hearts: {Hearts}/{maxHearts}");
        onHealed?.Invoke();
        return true;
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
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = heartSize, fontStyle = FontStyle.Bold };
            textStyle.normal.textColor = Color.white;
        }

        // Full hearts red, empty ones dark grey
        for (int i = 0; i < maxHearts; i++)
        {
            heartStyle.normal.textColor = i < Hearts ? new Color(0.9f, 0.1f, 0.15f) : new Color(0.2f, 0.2f, 0.2f, 0.6f);
            GUI.Label(new Rect(20 + i * heartSize * 1.1f, 15, heartSize * 1.2f, heartSize * 1.4f), "♥", heartStyle);
        }

        if (IsDead)
        {
            Vector2 size = textStyle.CalcSize(new GUIContent("GAME OVER"));
            GUI.Label(new Rect((Screen.width - size.x) / 2f, (Screen.height - size.y) / 2f, size.x, size.y), "GAME OVER", textStyle);
        }
    }
}
