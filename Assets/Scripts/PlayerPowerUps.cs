using UnityEngine;

// Timed power-ups for the surfer, given by FloatingItem pickups.
// - Shield:      blocks the next shark bite (used up by that bite), lasts up to `duration` seconds
// - Jump:        lets you jump with Space for `duration` seconds
// - SpeedBoost:  multiplies your speed by `speedMultiplier` for `duration` seconds
// Picking up the same power-up again resets its timer.
// While a power-up is active, its box appears under the score box with the seconds left inside it.
// Added to the player automatically by PlayerHealth if it isn't there already.
public class PlayerPowerUps : MonoBehaviour
{
    [Header("Durations (seconds)")]
    public float shieldDuration = 20f;
    public float jumpDuration = 20f;
    public float speedDuration = 20f;

    [Header("Speed boost")]
    public float speedMultiplier = 1.5f;

    [Header("Power-up boxes (drag in your box sprites)")]
    public Sprite shieldBox;
    public Sprite jumpBox;
    public Sprite speedBox;

    [Header("On-screen timers")]
    public bool showTimers = true;
    public Font font;                      // drag a .ttf/.otf font here (empty = Unity's default)
    [Tooltip("Box size compared to the score box (1 = same height)")]
    public float boxScale = 0.8f;
    public float boxGap = 5f;              // space between boxes
    [Tooltip("Box height used if there's no score box on screen")]
    public float fallbackBoxHeight = 70f;
    [Tooltip("Boxes blink when this many seconds are left (0 = never blink)")]
    public float blinkWhenBelow = 3f;

    [Header("Time inside the box")]
    [Tooltip("Where the light part of the timer pill starts and ends, as a fraction of the whole image's width (skips the icon and the clock)")]
    [Range(0f, 1f)] public float timerTextLeft = 0.58f;
    [Range(0f, 1f)] public float timerTextRight = 0.95f;
    [Tooltip("Text size as a fraction of the box's height")]
    [Range(0.1f, 1f)] public float timerTextSize = 0.33f;
    [Tooltip("Nudge the time up (-) or down (+), as a fraction of the box's height")]
    [Range(-0.5f, 0.5f)] public float timerTextNudgeDown = 0f;
    public Color textColour = new Color(0.45f, 0.25f, 0.08f);

    public bool HasShield => Time.time < shieldUntil;
    public bool HasJump   => Time.time < jumpUntil;
    public bool HasSpeed  => Time.time < speedUntil;

    SurfboardController board;
    PlayerScore score;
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
        // Timer ran out -> play the "power-up ended" sound (a shield used up by a bite doesn't count)
        if (Expired(ref shieldUntil) | Expired(ref jumpUntil) | Expired(ref speedUntil))
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null && !health.IsDead) health.PlayPowerUpEndSound();
        }

        if (board == null) return;
        board.JumpUnlocked = HasJump;
        board.SpeedMultiplier = HasSpeed ? speedMultiplier : 1f;
    }

    PlayerHealth health;

    // True once, on the frame the timer passes; then clears it so it doesn't fire again
    static bool Expired(ref float until)
    {
        if (until <= 0f || Time.time < until) return false;
        until = 0f;
        return true;
    }

    void OnGUI()
    {
        if (!showTimers) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (font != null) style.font = font;
        }

        // Line the boxes up under the score box, at the same left edge
        if (score == null) score = GetComponent<PlayerScore>();
        float x, y, height;
        if (score != null && score.TryGetBoxScreenRect(out Rect scoreRect))
        {
            x = scoreRect.x;
            y = scoreRect.yMax + boxGap;
            height = scoreRect.height * boxScale;
        }
        else
        {
            x = 20f;
            y = (score != null) ? score.BottomY + boxGap : 85f;
            height = fallbackBoxHeight;
        }

        // Only active power-ups get a box, so they stack with no gaps
        y = DrawBox(shieldBox, shieldUntil, x, y, height);
        y = DrawBox(jumpBox,   jumpUntil,   x, y, height);
        DrawBox(speedBox, speedUntil, x, y, height);
    }

    float DrawBox(Sprite sprite, float until, float x, float y, float height)
    {
        float left = until - Time.time;
        if (left <= 0f) return y;

        // Blink in the last few seconds so the player knows it's running out
        bool hidden = left < blinkWhenBelow && Mathf.Repeat(Time.time * 4f, 1f) < 0.3f;

        // Keep the sprite's own shape (no stretching)
        float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 3f;
        Rect box = new Rect(x, y, height * aspect, height);

        if (!hidden)
        {
            if (sprite != null) DrawSprite(box, sprite);

            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(height * timerTextSize));
            Rect area = new Rect(
                box.x + box.width * timerTextLeft,
                box.y + box.height * timerTextNudgeDown,
                box.width * (timerTextRight - timerTextLeft),
                box.height);
            string text = $"{Mathf.CeilToInt(left)}s";

            style.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
            GUI.Label(new Rect(area.x + 2, area.y + 2, area.width, area.height), text, style);
            style.normal.textColor = textColour;
            GUI.Label(area, text, style);
        }

        return y + height + boxGap;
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