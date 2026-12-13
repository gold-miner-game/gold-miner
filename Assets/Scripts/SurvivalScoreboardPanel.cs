using UnityEngine;

// Owner: Butian (Survival mode)
// The Survival scoreboard, once a run of level_survival is over (LevelLoader shows it from RecordRun).
// Art: it pops out large in the middle, over the HUD's end card: the top 20 in one column that rolls (ten in
// view), and your own best run pinned underneath (even when it is off the board). Close (or Enter) puts it away and the end
// card is there. While it is up, a clear full-screen blocker keeps clicks from reaching the end card below.
// The name is the save slot's (New Game asks for it), so nothing is typed here; the shared board refreshes on open.
public class SurvivalScoreboardPanel : MonoBehaviour
{
    const int ShownRows = SurvivalScoreboard.MaxRows;   // the top 20, in one column that rolls
    const int PerColumn = 10;                           // rows in view at once
    GameObject blocker;
    Vector2 scroll;
    bool aimed;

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
        // sound: the board pops out; a new personal best rings the unlock chime on top
        Sfx.Ui("ui_pause");
        SurvivalScoreboard.Entry best = row != null ? SurvivalScoreboard.BestOf(row.name) : null;
        if (best != null && best.id == row.id) Sfx.Play("unlock");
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
        if (FilmScreen.Playing) return;   // the death film plays first; OnGUI would draw over it
        ScreenFrame.BeginGUI();
        GUI.depth = -5;
        Styles();

        // art: a card in the middle that fits what the board holds: one column, up to ten runs in view and the
        // rest of the top 20 rolling up from below; under the list, this run and your best (one "new best" row when they are the
        // same run); Close at the foot. It grows as the board fills, so a young board never shows an empty frame
        float rowH = SurvivalScoreboard.RowHeight;
        const float inset = 34f, w = 560f;
        float colW = w - inset * 2f;
        int count = Mathf.Min(SurvivalScoreboard.Rows.Count, ShownRows);
        float viewH = rowH * Mathf.Clamp(count, 1, PerColumn);
        float listH = rowH + viewH;   // the heading, then up to ten rows in view; the rest roll up from below
        string who = row != null ? row.name : SurvivalScoreboard.PlayerName;
        SurvivalScoreboard.Entry best = SurvivalScoreboard.BestOf(who);
        bool newBest = row != null && best != null && best.id == row.id;
        int pinned = row == null || newBest ? 1 : 2;   // this run, your best: one row when they are the same run
        float h = 96f + listH + pinned * (26f + rowH) + 24f + 58f + 30f;
        var panel = new Rect((ScreenFrame.GuiWidth - w) * 0.5f, Mathf.Max(8f, (ScreenFrame.GuiHeight - h) * 0.5f), w, h);
        GUI.Box(panel, GUIContent.none, box);

        string where = !SurvivalScoreboard.OnlineConfigured ? Loc.T("survival.this_computer_only")
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Online ? Loc.T("survival.all_players")
            : SurvivalScoreboard.Status == SurvivalScoreboard.State.Failed ? Loc.T("survival.offline_this_computer_only")
            : Loc.T("survival.loading_2");
        GUI.Label(new Rect(panel.x + inset, panel.y + 22f, w - inset * 2f, 34f), Loc.T("survival.scoreboard"), title);
        GUI.Label(new Rect(panel.x + inset, panel.y + 58f, w - inset * 2f, 24f),
            Loc.F("survival.top_playing_as", ShownRows, where, who), text);

        float ly = panel.y + 96f;
        SurvivalScoreboard.Draw(new Rect(panel.x + inset, ly, colW, rowH), Icons(), row, text, 0, 0);   // the heading only
        List(new Rect(panel.x + inset, ly + rowH, colW, viewH), count);

        // pinned under the board: this run, then your best (rank "-" when off the top 20); when this run is
        // your best, one row says so
        float by = ly + listH + 26f;
        if (row != null)
        {
            Pinned(new Rect(panel.x + inset, by, colW, rowH), newBest ? Loc.T("survival.this_run_new_best") : Loc.T("survival.this_run"), row, newBest);
            by += 26f + rowH;
        }
        if (!newBest)
        {
            if (best != null) Pinned(new Rect(panel.x + inset, by, colW, rowH), Loc.T("survival.your_best"), best, false);
            else GUI.Label(new Rect(panel.x + inset, by, colW, rowH), Loc.T("survival.no_runs_yet"), text);
        }

        var closeRect = new Rect(panel.center.x - 110f, panel.yMax - 30f - 52f, 220f, 52f);
        if (GUI.Button(closeRect, Loc.T("survival.close"))) Close();
    }

    // Art: the top 20 in one column that rolls: ten rows in view, the mouse wheel rolls the rest up, and it
    // opens rolled to this run. A thin cream thumb at the right shows where in the list you are
    void List(Rect area, int count)
    {
        var rows = SurvivalScoreboard.Rows;
        float rowH = SurvivalScoreboard.RowHeight;
        const float pad = 8f;   // room for the gold strip and the rosettes, which reach past the column's edge
        float contentH = rowH * count;
        float maxScroll = Mathf.Max(0f, contentH - area.height);
        if (!aimed && count > 0)
        {
            aimed = true;
            int at = SurvivalScoreboard.RankOf(row);
            int inView = Mathf.RoundToInt(area.height / rowH);
            if (at > 0 && at <= count) scroll.y = Mathf.Clamp(at - 1 - (inView - 1) / 2, 0, Mathf.Max(0, count - inView)) * rowH;
        }
        var view = new Rect(area.x - pad, area.y, area.width + pad * 2f, area.height);
        // the wheel rolls one whole row a notch, so the list always rests on whole rows (no half rows at its edges)
        Event ev = Event.current;
        if (ev.type == EventType.ScrollWheel && view.Contains(ev.mousePosition) && ev.delta.y != 0f)
        {
            scroll.y = Mathf.Clamp(scroll.y + Mathf.Sign(ev.delta.y) * rowH, 0f, maxScroll);
            ev.Use();
        }
        scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, view.width, contentH), false, false, GUIStyle.none, GUIStyle.none);
        for (int i = 0; i < count; i++)
        {
            float y = i * rowH;
            if (y + rowH < scroll.y || y > scroll.y + area.height) continue;
            SurvivalScoreboard.DrawRow(new Rect(pad, y, area.width, rowH), rows[i], i + 1, Icons(), row, text);
        }
        GUI.EndScrollView();

        if (maxScroll > 0f && Event.current.type == EventType.Repaint)
        {
            var track = new Rect(area.xMax + 14f, area.y + 4f, 3f, area.height - 8f);
            float thumbH = Mathf.Max(24f, track.height * area.height / contentH);
            Color keep = GUI.color;
            GUI.color = new Color(ArtLibrary.Cream.r, ArtLibrary.Cream.g, ArtLibrary.Cream.b, 0.2f);
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            GUI.color = new Color(ArtLibrary.Cream.r, ArtLibrary.Cream.g, ArtLibrary.Cream.b, 0.75f);
            GUI.DrawTexture(new Rect(track.x, track.y + (track.height - thumbH) * scroll.y / maxScroll, track.width, thumbH), Texture2D.whiteTexture);
            GUI.color = keep;
        }
    }

    // A labelled row under the board; a new best gets its label in gold
    void Pinned(Rect r, string label, SurvivalScoreboard.Entry e, bool gold)
    {
        Color was = text.normal.textColor;
        if (gold) text.normal.textColor = new Color(1f, 0.84f, 0.42f);
        GUI.Label(new Rect(r.x, r.y - 24f, r.width, 22f), label, text);
        text.normal.textColor = was;
        SurvivalScoreboard.DrawRow(r, e, SurvivalScoreboard.RankOf(e), Icons(), row, text);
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
