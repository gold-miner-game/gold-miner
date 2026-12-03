using UnityEngine;

// Owner: Butian (Survival mode)
// The Survival scoreboard, once a run of level_survival is over (LevelLoader shows it from RecordRun).
// Art: it pops out large in the middle, over the HUD's end card: the top 20 in two columns of ten, and your
// own best run pinned underneath (even when it is off the board). Close (or Enter) puts it away and the end
// card is there. While it is up, a clear full-screen blocker keeps clicks from reaching the end card below.
// The name is the save slot's (New Game asks for it), so nothing is typed here; the shared board refreshes on open.
public class SurvivalScoreboardPanel : MonoBehaviour
{
    const int ShownRows = SurvivalScoreboard.MaxRows;   // the top 20, in two columns of ten
    const int PerColumn = 10;
    GameObject blocker;

    SurvivalScoreboard.Entry row;
    Sprite[] icons;
    GUIStyle box, title, text;

    public static void Show(SurvivalScoreboard.Entry row)
    {
        var go = new GameObject("Survival Scoreboard");
        var panel = go.AddComponent<SurvivalScoreboardPanel>();
        panel.row = row;
        SurvivalScoreboard.Refresh(panel);
        panel.Block();
    }

    // A clear full-screen uGUI image above the HUD: the end card's buttons below can't be clicked through
    // the board (IMGUI draws on top but doesn't stop uGUI clicks)
    void Block()
    {
        blocker = new GameObject("Scoreboard Click Blocker", typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster), typeof(UnityEngine.UI.Image));
        blocker.transform.SetParent(transform, false);
        Canvas c = blocker.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30000;
        var img = blocker.GetComponent<UnityEngine.UI.Image>();
        img.color = new Color(0f, 0f, 0f, 0.35f);   // and a soft dimming of the scene behind the board
        img.raycastTarget = true;
    }

    void Close() { Sfx.Ui("ui_click"); Destroy(gameObject); }

    // The run record keeps going while it's on screen; a restart or a scene change ends it with the scene
    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.IsPlaying) { Destroy(gameObject); return; }
        // art: each listed hero's full portrait, made here, before the GUI draws (it can't be made mid-draw)
        foreach (SurvivalScoreboard.Entry e in SurvivalScoreboard.Rows) HeroPortraits.Get(e.champion);
        if (row != null) HeroPortraits.Get(row.champion);
        SurvivalScoreboard.Entry best = SurvivalScoreboard.BestOf(row != null ? row.name : SurvivalScoreboard.PlayerName);
        if (best != null) HeroPortraits.Get(best.champion);
        if (KeyHotkeys.Pressed(KeyCode.Return) || KeyHotkeys.Pressed(KeyCode.KeypadEnter)) Close();
    }

    void OnGUI()
    {
        if (DeveloperConsole.IsOpen) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -5;
        Styles();

        // art: a card in the middle that fits what the board holds: one column of up to ten runs, a second
        // column only past ten, your best right under the list, Close at the foot. It grows as the board
        // fills, so a young board never shows an empty frame
        float rowH = SurvivalScoreboard.RowHeight;
        const float inset = 34f, gutter = 40f, oneColumn = 560f;
        int shown = Mathf.Clamp(SurvivalScoreboard.Rows.Count, 1, ShownRows);
        bool two = shown > PerColumn;
        float colW = oneColumn - inset * 2f;
        float w = two ? oneColumn * 2f - inset * 2f + gutter : oneColumn;
        float listH = rowH * (Mathf.Min(shown, PerColumn) + 1);
        float h = 96f + listH + 26f + rowH + 24f + 58f + 30f;
        var panel = new Rect((ScreenFrame.GuiWidth - w) * 0.5f, Mathf.Max(8f, (ScreenFrame.GuiHeight - h) * 0.5f), w, h);
        GUI.Box(panel, GUIContent.none, box);

        string where = !SurvivalScoreboard.OnlineConfigured ? "this computer only"
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Online ? "all players"
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Failed ? "offline: this computer only"
            : "loading...";
        string who = row != null ? row.name : SurvivalScoreboard.PlayerName;
        GUI.Label(new Rect(panel.x + inset, panel.y + 22f, w - inset * 2f, 34f), "SCOREBOARD", title);
        int rank = SurvivalScoreboard.RankOf(row);
        GUI.Label(new Rect(panel.x + inset, panel.y + 58f, w - inset * 2f, 24f),
            "Top " + ShownRows + ", " + where + (rank > 0 ? "    this run: #" + rank : ""), text);

        float ly = panel.y + 96f;
        SurvivalScoreboard.Draw(new Rect(panel.x + inset, ly, colW, listH), Icons(), row, text, PerColumn, 0);
        if (two)
            SurvivalScoreboard.Draw(new Rect(panel.x + inset + colW + gutter, ly, colW, listH), Icons(), row, text, PerColumn, PerColumn);

        // your best, pinned under the board (rank "-" when it is not in the top 20)
        float by = ly + listH + 26f;
        GUI.Label(new Rect(panel.x + inset, by - 24f, colW, 22f), "Your best, playing as " + who, text);
        SurvivalScoreboard.Entry best = SurvivalScoreboard.BestOf(who);
        if (best != null)
            SurvivalScoreboard.DrawRow(new Rect(panel.x + inset, by, colW, rowH), best, SurvivalScoreboard.RankOf(best), Icons(), best, text);
        else GUI.Label(new Rect(panel.x + inset, by, colW, rowH), "No runs yet", text);

        var closeRect = new Rect(panel.center.x - 110f, panel.yMax - 30f - 52f, 220f, 52f);
        if (GUI.Button(closeRect, "Close")) Close();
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

    // Art: the stitched felt card and the game's own type (display face for the title, body face for the
    // rows), like the other papercraft info boxes; the flat navy box and default font stay as the fallback
    void Styles()
    {
        if (box != null) return;
        box = new GUIStyle(GUI.skin.box);
        if (!ArtLibrary.FeltBox(box))
        {
            var back = new Texture2D(1, 1);
            back.SetPixel(0, 0, new Color(0.118f, 0.165f, 0.247f, 0.92f));
            back.Apply();
            box.normal.background = back;
        }
        title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = PaperType.Display != null ? FontStyle.Normal : FontStyle.Bold };
        if (PaperType.Display != null) title.font = PaperType.Display;
        title.normal.textColor = new Color(1f, 0.84f, 0.42f);
        text = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        if (PaperType.Body != null) text.font = PaperType.Body;
        text.normal.textColor = ArtLibrary.Cream;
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
