using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Put this on an object in the Death Screen scene and hook the buttons up to StartGame / QuitGame.
// Shows the score from the run that just ended:
// - Drag TextMeshPro texts into Score Text / High Score Text to use your own UI, or
// - leave them empty and the score is drawn automatically above the buttons.
public class UIDeathMenu : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Game";   // must match your gameplay scene name exactly

    [Header("Score (optional - leave empty to draw it automatically)")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text highScoreText;

    [Header("Automatic score display")]
    [SerializeField] private Font font;                        // drag a .ttf/.otf font here (empty = Unity's default)
    [Tooltip("Score text size at 720p - grows and shrinks with the screen so it always fits the same way")]
    [SerializeField] private int scoreFontSize = 56;
    [Tooltip("Where the middle of the score + best score sits: 0 = top of the screen, 1 = bottom")]
    [Range(0f, 1f)] [SerializeField] private float textHeightOnScreen = 0.37f;
    [Tooltip("Gap between the score and the best score, as a fraction of the score's size")]
    [SerializeField] private float lineGap = 0.15f;

    [Header("Colours")]
    [SerializeField] private Color scoreColour = new Color(0.40f, 0.22f, 0.07f);        // dark brown
    [SerializeField] private Color bestColour = new Color(0.58f, 0.38f, 0.18f);         // lighter brown
    [SerializeField] private Color newHighScoreColour = new Color(0.86f, 0.24f, 0.18f); // red, matches Play Again
    [SerializeField] private Color shadowColour = new Color(1f, 1f, 1f, 0.6f);          // soft light edge

    GUIStyle bigStyle, smallStyle;

    string ScoreLine => $"Score: {PlayerScore.LastScore}";
    string HighScoreLine => PlayerScore.LastWasNewHighScore ? "New high score!" : $"Best: {PlayerScore.HighScore}";

    void Start()
    {
        // Make sure the mouse can click the buttons, even if the game locked or hid the cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (scoreText != null) scoreText.text = ScoreLine;
        if (highScoreText != null) highScoreText.text = HighScoreLine;
    }

    void OnGUI()
    {
        // Only draw it ourselves if no UI text was assigned
        if (scoreText != null) return;

        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (font != null) bigStyle.font = font;
            smallStyle = new GUIStyle(bigStyle);
        }

        // Scale with the screen so it lines up with the background at any resolution
        float scale = Screen.height / 720f;
        int bigSize = Mathf.Max(8, Mathf.RoundToInt(scoreFontSize * scale));
        int smallSize = Mathf.Max(8, Mathf.RoundToInt(bigSize * 0.6f));
        bigStyle.fontSize = bigSize;
        smallStyle.fontSize = smallSize;

        float bigHeight = bigSize * 1.3f;
        float smallHeight = smallSize * 1.3f;
        // Centre the score and best score together, so they sit in the middle of the gap above the buttons
        bool drawBest = highScoreText == null;
        float blockHeight = drawBest ? bigHeight + bigSize * lineGap + smallHeight : bigHeight;
        float y = Screen.height * textHeightOnScreen - blockHeight / 2f;

        DrawWithShadow(new Rect(0, y, Screen.width, bigHeight), ScoreLine, bigStyle, scoreColour);

        if (drawBest)
        {
            float y2 = y + bigHeight + bigSize * lineGap;
            Color c = PlayerScore.LastWasNewHighScore ? newHighScoreColour : bestColour;
            DrawWithShadow(new Rect(0, y2, Screen.width, smallHeight), HighScoreLine, smallStyle, c);
        }
    }

    void DrawWithShadow(Rect r, string text, GUIStyle style, Color colour)
    {
        style.normal.textColor = shadowColour;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = colour;
        GUI.Label(r, text, style);
    }

    public void StartGame()
    {
        Time.timeScale = 1f;   // just in case the game was paused when the player died
        SceneManager.LoadScene(gameSceneName);
    }

    public void QuitGame()
    {
    #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
    #else
        Application.Quit();
    #endif
    }
}