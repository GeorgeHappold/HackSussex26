using UnityEngine;

// Timed power-ups for the surfer, given by FloatingItem pickups.
// - Shield:      blocks the next shark bite (used up by that bite), lasts up to `duration` seconds
// - Jump:        lets you jump with Space for `duration` seconds
// - SpeedBoost:  multiplies your speed by `speedMultiplier` for `duration` seconds
// Picking up the same power-up again resets its timer.
// Added to the player automatically by PlayerHealth if it isn't there already.
public class PlayerPowerUps : MonoBehaviour
{
    [Header("Durations (seconds)")]
    public float shieldDuration = 20f;
    public float jumpDuration = 20f;
    public float speedDuration = 20f;

    [Header("Speed boost")]
    public float speedMultiplier = 1.5f;

    [Header("On-screen timers")]
    public bool showTimers = true;
    public int fontSize = 24;
    public float topOffset = 85f;          // drawn just under the hearts

    public bool HasShield => Time.time < shieldUntil;
    public bool HasJump   => Time.time < jumpUntil;
    public bool HasSpeed  => Time.time < speedUntil;

    SurfboardController board;
    float shieldUntil, jumpUntil, speedUntil;
    GUIStyle style;

    void Awake()
    {
        board = GetComponent<SurfboardController>();
        if (board == null) board = FindFirstObjectByType<SurfboardController>();
    }

    public void Activate(ItemType type)
    {
        switch (type)
        {
            case ItemType.Shield:     shieldUntil = Time.time + shieldDuration; break;
            case ItemType.Jump:       jumpUntil   = Time.time + jumpDuration;   break;
            case ItemType.SpeedBoost: speedUntil  = Time.time + speedDuration;  break;
            default: return;
        }
        Debug.Log($"Power-up: {type}");
    }

    // Called by PlayerHealth when a bite lands. Returns true if the shield absorbed it.
    public bool TryBlockHit()
    {
        if (!HasShield) return false;
        shieldUntil = 0f;   // one bite only
        Debug.Log("Shield blocked a bite!");
        return true;
    }

    void Update()
    {
        if (board == null) return;
        board.JumpUnlocked = HasJump;
        board.SpeedMultiplier = HasSpeed ? speedMultiplier : 1f;
    }

    void OnGUI()
    {
        if (!showTimers) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, fontStyle = FontStyle.Bold };

        float y = topOffset;
        y = DrawTimer("SHIELD", shieldUntil, new Color(0.3f, 0.7f, 1f), y);
        y = DrawTimer("JUMP (Space)", jumpUntil, new Color(0.4f, 1f, 0.4f), y);
        DrawTimer($"SPEED x{speedMultiplier:0.#}", speedUntil, new Color(1f, 0.8f, 0.2f), y);
    }

    float DrawTimer(string label, float until, Color color, float y)
    {
        float left = until - Time.time;
        if (left <= 0f) return y;

        style.normal.textColor = color;
        GUI.Label(new Rect(20, y, 400, fontSize * 1.5f), $"{label}  {Mathf.CeilToInt(left)}s", style);
        return y + fontSize * 1.4f;
    }
}
