using UnityEngine;

// Owner: Butian (Survival mode)
// The Survival scoreboard beside the HUD's end card, once a run of level_survival is over (LevelLoader
// shows it from RecordRun). The left strip of the screen is free while the card sits in the middle.
// The name is the save slot's (New Game asks for it), so nothing is typed here; the shared board refreshes on open.
public class SurvivalScoreboardPanel : MonoBehaviour
{
    const int ShownRows = 10;

    SurvivalScoreboard.Entry row;
    Sprite[] icons;
    GUIStyle box, title, text;

    public static void Show(SurvivalScoreboard.Entry row)
    {
        var go = new GameObject("Survival Scoreboard");
        var panel = go.AddComponent<SurvivalScoreboardPanel>();
        panel.row = row;
        SurvivalScoreboard.Refresh(panel);
    }

    // The run record keeps going while it's on screen; a restart or a scene change ends it with the scene
    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.IsPlaying) Destroy(gameObject);
    }

    void OnGUI()
    {
        if (DeveloperConsole.IsOpen) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -5;
        Styles();

        float boardH = 24f * (Mathf.Min(ShownRows, Mathf.Max(1, SurvivalScoreboard.Rows.Count)) + 1);
        float w = 380f, h = 128f + boardH;
        var panel = new Rect(16f, Mathf.Max(16f, (ScreenFrame.GuiHeight - h) * 0.5f), w, h);
        GUI.Box(panel, GUIContent.none, box);

        string where = !SurvivalScoreboard.OnlineConfigured ? "this computer only"
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Online ? "all players"
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Failed ? "offline: this computer only"
            : "loading...";
        GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, w - 28f, 30f), "SCOREBOARD", title);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 36f, w - 28f, 22f),
            where + (SurvivalScoreboard.RankOf(row) > 0 ? "   you: #" + SurvivalScoreboard.RankOf(row) : ""), text);

        float fy = panel.y + 62f;
        GUI.Label(new Rect(panel.x + 14f, fy, w - 28f, 26f), "Playing as " + (row != null ? row.name : SurvivalScoreboard.PlayerName), text);
        SurvivalScoreboard.Draw(new Rect(panel.x + 14f, fy + 36f, w - 28f, boardH), Icons(), row, text, ShownRows);
    }

    // Each champion's in-game sprite (ChampionSpawner's prefabs, their body), as the icons
    Sprite[] Icons()
    {
        if (icons != null) return icons;
        ChampionSpawner spawner = FindFirstObjectByType<ChampionSpawner>();
        GameObject[] prefabs = spawner != null ? spawner.champions : new GameObject[0];
        icons = new Sprite[prefabs.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            if (prefabs[i] == null) continue;
            PlayerCharacter pc = prefabs[i].GetComponent<PlayerCharacter>();
            SpriteRenderer sr = pc != null && pc.body != null ? pc.body : prefabs[i].GetComponentInChildren<SpriteRenderer>(true);
            icons[i] = sr != null ? sr.sprite : null;
        }
        return icons;
    }

    void Styles()
    {
        if (box != null) return;
        var back = new Texture2D(1, 1);
        back.SetPixel(0, 0, new Color(0.118f, 0.165f, 0.247f, 0.92f));
        back.Apply();
        box = new GUIStyle(GUI.skin.box);
        box.normal.background = back;
        title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        title.normal.textColor = new Color(1f, 0.84f, 0.42f);
        text = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        text.normal.textColor = Color.white;
    }
}

// Keeps the scoreboard's web requests alive across scene loads (a run sent just before Retry / leaving)
public class SurvivalScoreboardRunner : MonoBehaviour
{
    static SurvivalScoreboardRunner instance;
    public static SurvivalScoreboardRunner Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("Survival Scoreboard Runner");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SurvivalScoreboardRunner>();
            }
            return instance;
        }
    }
}
