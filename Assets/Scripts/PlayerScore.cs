using UnityEngine;

// Score for the surfer.
// - Points for every metre you surf
// - Bonus points for air time, added when you land (shows a "+150 AIR!" pop-up)
// - The number is drawn inside your score box UI image; saved when you die so the Death Screen can show it
// PlayerHealth adds this to the player automatically, so there's nothing to set up.
public class PlayerScore : MonoBehaviour
{
    [Header("Points")]
    public float pointsPerMetre = 1f;
    public float pointsPerAirSecond = 100f;
    [Tooltip("Shorter hops than this don't give an air bonus")]
    public float minAirTimeForBonus = 0.3f;

    [Header("On-screen score")]
    public bool showScore = true;
    public Font font;                      // drag a .ttf/.otf font here (empty = Unity's default)
    public int fontSize = 32;              // only used if there's no score box
    public float popupDuration = 1.2f;

    [Header("Score box (the scoreboard image on your Canvas)")]
    [Tooltip("Drag the Score image here. If empty, it looks for a UI object called 'Score'.")]
    public RectTransform scoreBox;
    public string scoreBoxName = "Score";
    [Tooltip("Where the light area of the box starts and ends, as a fraction of the box's width (skips the coin)")]
    [Range(0f, 1f)] public float textAreaLeft = 0.26f;
    [Range(0f, 1f)] public float textAreaRight = 0.94f;
    [Tooltip("Text size as a fraction of the box's height")]
    [Range(0.1f, 1f)] public float textSizeInBox = 0.45f;
    [Tooltip("Nudge the number up (-) or down (+), as a fraction of the box's height")]
    [Range(-0.5f, 0.5f)] public float textNudgeDown = 0f;
    [Tooltip("Colour of the number inside the box (dark reads best on the light box)")]
    public Color textColour = new Color(0.45f, 0.25f, 0.08f);

    public int Score => Mathf.FloorToInt(score);

    // Where the score ends on screen. PlayerPowerUps uses BottomY to go underneath.
    public float TopY => 15 + (health != null ? health.heartSize : 48) * 1.4f;
    public float BottomY
    {
        get
        {
            if (FindScoreBox()) return GetScreenRect(scoreBox).yMax;
            return showScore ? TopY + fontSize * 1.4f : TopY;
        }
    }

    // These survive the scene change, so the Death Screen can read them
    public static int LastScore { get; private set; }
    public static bool LastWasNewHighScore { get; private set; }
    public static int HighScore => PlayerPrefs.GetInt("HighScore", 0);

    float score;
    float airTime;
    Vector3 lastPos;
    bool finished;
    string popupText;
    float popupUntil;
    bool searchedForBox;

    SurfboardController board;
    PlayerHealth health;
    GUIStyle style;
    readonly Vector3[] corners = new Vector3[4];

    void Awake()
    {
        board = GetComponent<SurfboardController>();
        health = GetComponent<PlayerHealth>();
        lastPos = transform.position;
    }

    void OnEnable()
    {
        if (board == null) board = GetComponent<SurfboardController>();
        if (board != null) board.Landed += OnLanded;
    }

    void OnDisable()
    {
        if (board != null) board.Landed -= OnLanded;
    }

    void FixedUpdate()
    {
        if (finished) return;

        // Distance surfed (ignores up/down bobbing on the waves)
        Vector3 p = transform.position;
        Vector3 moved = p - lastPos;
        moved.y = 0f;
        score += moved.magnitude * pointsPerMetre;
        lastPos = p;

        if (board != null && board.IsAirborne) airTime += Time.fixedDeltaTime;
    }

    void OnLanded(float impact)
    {
        if (!finished && airTime >= minAirTimeForBonus)
        {
            int bonus = Mathf.RoundToInt(airTime * pointsPerAirSecond);
            AddPoints(bonus);
            popupText = $"+{bonus} AIR!";
            popupUntil = Time.time + popupDuration;
        }
        airTime = 0f;
    }

    // Other scripts can give points too, e.g. GetComponent<PlayerScore>().AddPoints(50)
    public void AddPoints(int amount)
    {
        if (!finished) score += amount;
    }

    // Called by PlayerHealth when the player dies
    public void SaveFinalScore()
    {
        if (finished) return;
        finished = true;

        LastScore = Score;
        LastWasNewHighScore = Score > HighScore;
        if (LastWasNewHighScore)
        {
            PlayerPrefs.SetInt("HighScore", Score);
            PlayerPrefs.Save();
        }
    }

    void OnGUI()
    {
        if (!showScore) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            if (font != null) style.font = font;
        }

        string text = Score.ToString();
        Rect popupArea;

        if (FindScoreBox())
        {
            // Fit the number inside the light part of the box, sized to the box
            Rect box = GetScreenRect(scoreBox);
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(box.height * textSizeInBox));
            style.alignment = TextAnchor.MiddleCenter;

            Rect area = new Rect(
                box.x + box.width * textAreaLeft,
                box.y + box.height * textNudgeDown,
                box.width * (textAreaRight - textAreaLeft),
                box.height);
            DrawWithShadow(area, text, textColour, new Color(1f, 1f, 1f, 0.5f));

            popupArea = new Rect(box.xMax + 15, box.y, 400, box.height);
        }
        else
        {
            // No box found: plain number under the hearts
            style.fontSize = fontSize;
            style.alignment = TextAnchor.UpperLeft;
            Vector2 size = style.CalcSize(new GUIContent(text));
            DrawWithShadow(new Rect(22, TopY, size.x, size.y), text, Color.white);

            popupArea = new Rect(22 + size.x + 15, TopY, 400, size.y);
        }

        // Air bonus pop-up, to the right of the score
        if (Time.time < popupUntil)
        {
            style.alignment = scoreBox != null ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            DrawWithShadow(popupArea, popupText, new Color(1f, 0.85f, 0.2f));
        }
    }

    // Where the score box is on screen (used by PlayerPowerUps to line its boxes up underneath)
    public bool TryGetBoxScreenRect(out Rect rect)
    {
        if (FindScoreBox()) { rect = GetScreenRect(scoreBox); return true; }
        rect = default;
        return false;
    }

    bool FindScoreBox()
    {
        if (scoreBox != null) return true;
        if (searchedForBox) return false;
        searchedForBox = true;

        GameObject go = GameObject.Find(scoreBoxName);
        if (go != null) scoreBox = go.GetComponent<RectTransform>();
        return scoreBox != null;
    }

    // The UI element's position on screen, in OnGUI coordinates (y counts down from the top)
    Rect GetScreenRect(RectTransform rt)
    {
        rt.GetWorldCorners(corners);
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;

        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        return new Rect(min.x, Screen.height - max.y, max.x - min.x, max.y - min.y);
    }

    void DrawWithShadow(Rect r, string text, Color colour)
    {
        DrawWithShadow(r, text, colour, new Color(0f, 0f, 0f, 0.6f));
    }

    void DrawWithShadow(Rect r, string text, Color colour, Color shadow)
    {
        style.normal.textColor = shadow;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = colour;
        GUI.Label(r, text, style);
    }
}