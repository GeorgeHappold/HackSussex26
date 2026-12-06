using UnityEngine;

// Looping background music that plays all the time, in every scene, without restarting
// when the scene changes (Main Menu -> Game -> Death Screen...).
// No setup needed: it creates itself when the game starts and loads the track from
// Assets/Resources/Music/. To change the track, put the new file in that folder and
// update `trackName`.
public class BackgroundMusic : MonoBehaviour
{
    const string trackName = "Music/Exciting City 2";   // path inside Assets/Resources, no extension
    const float volume = 0.5f;

    public static BackgroundMusic Instance { get; private set; }
    public AudioSource Source { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStart()
    {
        if (Instance != null) return;

        AudioClip clip = Resources.Load<AudioClip>(trackName);
        if (clip == null)
        {
            Debug.LogWarning($"BackgroundMusic: couldn't find Assets/Resources/{trackName}");
            return;
        }

        GameObject go = new GameObject("BackgroundMusic");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<BackgroundMusic>();

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.volume = volume;
        src.spatialBlend = 0f;   // 2D: same loudness everywhere
        src.priority = 0;        // never cut off by sound effects
        src.Play();
        Instance.Source = src;
    }
}
