using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Art + UI: the Enemy Archive, a felt card like a game's bestiary. Left: an index of paper tabs, one per
// enemy, each with its portrait. Right: the open page - the portrait, name, its story (who it is in the Evil
// Meowmeow's crew), one short tip, and a six-axis radar chart of its numbers, drawn as cut gold paper on a stitched web.
//
// The numbers are READ, never typed in here: each enemy has a reference level (the one it is played in
// most) and its values come from that level's params, falling back to the same defaults EnemyFactory /
// the enemy's script uses when a key is missing. The typed miners' hook speeds come from LevelLoader's
// fixedMinerTypes table (read by reflection) times gameSpeed. All six axes use one fixed scale, so two
// enemies' charts compare at a glance.
//
// An enemy's page fills in once the player has met it: the art that draws it in a level calls Meet(id)
// (PaperMiners, PaperMineCart, PaperBrawler, PaperSurvivalFoes), saved in PlayerPrefs. Until then the tab
// and page show its dark silhouette and "Not met yet", as bestiaries do.
// Opened from the pause popup's "Enemies" button (HUDController.OpenArchiveFromPause).
public class EnemyArchive : MonoBehaviour
{
    public static bool IsOpen => instance != null;
    static EnemyArchive instance;

    // ---- the roster ---------------------------------------------------------------------------------
    // Six spokes. Four every enemy shares, always in the same places (Speed top, Reach upper right, Warning bottom,
    // Toughness upper left), so two charts compare at a glance; two that only this enemy has (lower right and
    // lower left), each on its own scale, drawn as tags in the enemy's colour.
    public class Stat
    {
        public string key, unit = "";
        public float value, max;
        public bool endless, unique, whole;   // endless: at the outer ring with the endless sign; whole: no decimals
    }

    public class Entry
    {
        public string id, portrait, level;
        public Color accent;
        public Stat[] axes = new Stat[6];
        // a portrait built from layers, as the game stacks them: (sprite, centre x, centre y, width), in units of
        // the portrait's own size (the Miner Cat: the shaft's timber frame, the claw, the cat, its paws, the winch)
        public (string sprite, float x, float y, float w)[] layers;
    }

    static List<Entry> roster;
    public static IReadOnlyList<Entry> Roster { get { if (roster == null) Build(); return roster; } }

    const string SeenKey = "archive.seen.";
    public static void Meet(string id)
    {
        if (string.IsNullOrEmpty(id) || PlayerPrefs.GetInt(SeenKey + id, 0) == 1) return;
        PlayerPrefs.SetInt(SeenKey + id, 1);
        PlayerPrefs.Save();
    }
    public static bool Met(string id) => RevealAll || PlayerPrefs.GetInt(SeenKey + id, 0) == 1;
    public static bool RevealAll;   // the capture tool shows every page

    static LevelData Level(string name)
    {
        var asset = Resources.Load<TextAsset>("Levels/" + name);
        return asset != null ? LevelData.Parse(asset.text) : null;
    }

    static float P(LevelData l, string key, float fallback) => l != null ? l.Param(key, fallback) : fallback;

    // LevelLoader's typed miners (bandit / cat): their hook speed, which no level can change
    static float TypedHookSpeed(string type, float fallback)
    {
        float speed = fallback;
        FieldInfo f = typeof(LevelLoader).GetField("fixedMinerTypes", BindingFlags.NonPublic | BindingFlags.Static);
        // the row is a tuple (passRocks, extend, retract, ...): read its second item whatever else it holds
        if (f != null && f.GetValue(null) is System.Collections.IDictionary table && table.Contains(type)
            && table[type] is System.Runtime.CompilerServices.ITuple rule && rule.Length > 1 && rule[1] is float extend) speed = extend;
        return speed * GameSpeed;
    }

    static float GameSpeed
    {
        get
        {
            LevelLoader loader = FindAnyObjectByType<LevelLoader>();
            return loader != null ? loader.gameSpeed : 0.8f;   // LevelLoader.gameSpeed's default, as the Game scene saves it
        }
    }

    static float PerMinute(float cooldown, float telegraph) => 60f / Mathf.Max(0.1f, cooldown + telegraph);

    static Stat Shared(string key, float value, float max, string unit = "", bool endless = false, bool whole = false) =>
        new Stat { key = "enemies.axis_" + key, value = value, max = max, unit = unit, endless = endless, whole = whole };
    static Stat Own(string key, float value, float max, string unit = "", bool whole = false) =>
        new Stat { key = "enemies.own_" + key, value = value, max = max, unit = unit, unique = true, whole = whole };

    const string Hole = "@hole";
    static Texture2D holeTex;
    // the shaft's hole: a dark felt circle with a brown earth rim, soft at the edge
    static Texture2D HoleTexture()
    {
        if (holeTex != null) return holeTex;
        const int N = 128;
        holeTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        float R = N * 0.5f - 1f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x + 0.5f - N * 0.5f, y + 0.5f - N * 0.5f).magnitude;
                Color rim = new Color(0.42f, 0.27f, 0.16f), deep = new Color(0.07f, 0.05f, 0.04f);
                Color c = d > R * 0.86f ? rim : Color.Lerp(deep, new Color(0.16f, 0.1f, 0.07f), Mathf.Clamp01((d - R * 0.6f) / (R * 0.26f)));
                c.a = Mathf.Clamp01(R - d + 0.5f);
                px[y * N + x] = c;
            }
        holeTex.SetPixels(px);
        holeTex.Apply();
        return holeTex;
    }

    static Entry Add(string id, string portrait, string level, Color accent,
                     float speed, float reach, float warning, float tough, Stat ownA, Stat ownB,
                     bool reachEndless = false, bool toughEndless = false)
    {
        var e = new Entry { id = id, portrait = portrait, level = level, accent = accent };
        // a hunter's reach of 0 (or past the field) means "the whole field"
        e.axes[0] = Shared("speed", speed, 4f);
        e.axes[1] = Shared("reach", reach, 12f, "", reachEndless && (reach <= 0f || reach >= 12f));
        e.axes[2] = ownA;
        e.axes[3] = Shared("warning", warning, 2f, "s");
        e.axes[4] = ownB;
        e.axes[5] = Shared("tough", tough, 4f, "", toughEndless, true);
        roster.Add(e);
        return e;
    }

    static void Build()
    {
        roster = new List<Entry>();
        float gs = GameSpeed;

        // The miner cat as a hunter (level_carts: every cat there aims at the player). Fixed in its shaft.
        LevelData carts = Level("level_carts");
        float catTele = (P(carts, "hunter_telegraph_min", 0.3f) + P(carts, "hunter_telegraph_max", 0.45f)) * 0.5f;
        Entry miner = Add("miner", "Miner/MinerIdle", "level_carts", new Color(0.78f, 0.58f, 0.24f),
            0f, P(carts, "hunter_reach", 0f), catTele, 0f,
            Own("claw_speed", TypedHookSpeed("cat", 8f), 12f),
            Own("shots", PerMinute(P(carts, "hunter_cooldown", 0.35f), catTele), 60f, "", true),
            reachEndless: true, toughEndless: true);
        // As the level draws it (PaperMiners): the timber frame 1.25 x the miner's size, the brass claw resting in
        // the hole above the cat, the grey cat 0.95 wide sitting low with its paws over the frame's bottom edge,
        // and the winch reel 0.5 wide beside the frame
        // (the dark hole with its brown rim is painted here: in the level it is the shaft's own disc)
        miner.layers = new[] { (Hole, 0f, 0.07f, 0.9f), ("Miner/ShaftFrame", 0f, 0f, 1.25f), ("Fx/ClawPlate", 0f, 0.12f, 0.16f),
                               ("Miner/MinerIdle", 0f, -0.2f, 0.95f), ("Miner/WinchReel", 0.82f, 0f, 0.5f) };

        // The Burrow Bandit (level_hold's hunters, hooks 0 and 3); its haul is gameplay's Hook.HaulDistance
        LevelData hold = Level("level_hold");
        float banditTele = (P(hold, "hunter_telegraph_min", 0.3f) + P(hold, "hunter_telegraph_max", 0.45f)) * 0.5f;
        Add("bandit", "Burrow/Aim", "level_hold", new Color(0.62f, 0.22f, 0.18f),
            0f, 0f, banditTele, 0f,
            Own("haul", Hook.HaulDistance, 4f),
            Own("grapple_speed", TypedHookSpeed("bandit", 9.5f), 12f),
            reachEndless: true, toughEndless: true);

        // The walkers, as played in level_roam (Red Round, Brawler, Gold Round)
        LevelData roam = Level("level_roam");
        float roundTele = (P(roam, "telegraph_min", 1f) + P(roam, "telegraph_max", 1.8f)) * 0.5f;
        Add("red_round", "Enemies/CartRed_Aim", "level_roam", new Color(0.86f, 0.3f, 0.16f),
            P(roam, "round_speed", 1.2f), P(roam, "round_range", 7f), roundTele, P(roam, "round_hp", 4f),
            Own("hook_speed", P(roam, "hook_extend", 12f) * gs, 12f),
            Own("keeps_away", P(roam, "round_keep", 4f), 8f));

        Add("brawler", "Enemies/Brawler_Guard", "level_roam", new Color(0.66f, 0.12f, 0.22f),
            P(roam, "square_speed", 2.64f), P(roam, "square_rush_range", 7f), P(roam, "square_rush_windup", 0.4f), P(roam, "square_hp", 2f),
            Own("dash_speed", P(roam, "square_rush_speed", 10f), 12f),
            Own("dash_every", P(roam, "square_rush_cooldown", 5f), 8f, "s"));

        float goldTele = (P(roam, "gold_telegraph_min", 0.6f) + P(roam, "gold_telegraph_max", 0.9f)) * 0.5f;
        Add("gold_round", "Enemies/CartGold_Aim", "level_roam", new Color(0.86f, 0.66f, 0.2f),
            P(roam, "gold_speed", 1.6f), P(roam, "gold_reach", 5f), goldTele, P(roam, "gold_round_hp", 3f),
            Own("grabs", PerMinute(P(roam, "gold_cooldown", 1f), goldTele), 120f, "", true),
            Own("hook_speed", P(roam, "gold_hook_extend", 12f) * gs, 12f));

        // Survival's late arrivals
        LevelData surv = Level("level_survival");
        Add("launcher", "Enemies/Launcher_Aim", "level_survival", new Color(0.46f, 0.3f, 0.56f),
            P(surv, "launcher_speed", 2.2f), P(surv, "launcher_range", 11f), P(surv, "launcher_flight", 1.2f), P(surv, "launcher_hp", 2f),
            Own("blast", P(surv, "launcher_blast", 2f), 3f),
            Own("missiles", PerMinute(P(surv, "launcher_cooldown", 4f), 0f), 30f, "", true));

        Add("builder", "Enemies/Builder_Windup", "level_survival", new Color(0.36f, 0.52f, 0.3f),
            P(surv, "builder_speed", 2f), 12f /* Builder.buildRange (no level key) */, P(surv, "builder_windup", 0.8f), P(surv, "builder_hp", 2f),
            Own("wall_length", P(surv, "builder_wall_length", 3f), 5f, "", true),
            Own("wall_life", P(surv, "builder_wall_life", 10f), 15f, "s"));
    }

    // ---- the card -----------------------------------------------------------------------------------
    System.Action onClose;
    System.Func<bool> closeWhen;
    int page;
    float openedAt;
    int styleRevision = -1;
    readonly Dictionary<string, Texture2D> charts = new Dictionary<string, Texture2D>();
    GUIStyle card, paper, title, label, small, ink, inkSmall, inkHead, inkBody, tabName, tabNameOpen, axisLabel, axisValue, ownLabel, hintStyle;
    static readonly Color Gold = new Color(1f, 0.84f, 0.42f), Cream = new Color(0.97f, 0.9f, 0.74f),
                          Ink = new Color(0.24f, 0.16f, 0.1f), Umber = new Color(0.48f, 0.34f, 0.22f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; roster = null; RevealAll = false; holeTex = null; }

    public static void Show(System.Action onClose = null, System.Func<bool> closeWhen = null, string start = null)
    {
        if (instance != null) return;
        var go = new GameObject("Enemy Archive");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EnemyArchive>();
        instance.onClose = onClose;
        instance.closeWhen = closeWhen;
        instance.openedAt = Time.unscaledTime;
        var list = Roster;
        instance.page = 0;
        for (int i = 0; i < list.Count; i++) if (list[i].id == start) instance.page = i;
    }

    public static void Close()
    {
        if (instance == null) return;
        EnemyArchive a = instance;
        instance = null;
        a.onClose?.Invoke();
        Destroy(a.gameObject);
    }

    void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneChanged; }
    void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneChanged; }
    void SceneChanged(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single && instance == this) Close();
    }

    void OnDestroy() { foreach (var t in charts.Values) if (t != null) Destroy(t); }

    void Update()
    {
        if (closeWhen != null && closeWhen()) { Close(); return; }
        if (DeveloperConsole.CapturesInput) return;
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k == null || Time.unscaledTime - openedAt < 0.15f) return;
        if (k.escapeKey.wasPressedThisFrame && closeWhen == null) { Close(); return; }
        if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { Sfx.Ui("ui_click"); Close(); return; }
        int n = Roster.Count;
        if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) { page = (page + n - 1) % n; Sfx.Ui("ui_click"); }
        if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) { page = (page + 1) % n; Sfx.Ui("ui_click"); }
    }

    void OnGUI()
    {
        if (DeveloperConsole.CapturesInput) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -20;
        if (card == null || styleRevision != Loc.Revision) { styleRevision = Loc.Revision; Styles(); }
        const float W = 1120f, H = 680f;
        var box = new Rect((ScreenFrame.GuiWidth - W) * 0.5f, (ScreenFrame.GuiHeight - H) * 0.5f, W, H);
        Color was = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0, 0, ScreenFrame.GuiWidth, ScreenFrame.GuiHeight), Texture2D.whiteTexture);
        GUI.color = was;
        GUI.Box(box, GUIContent.none, card);

        GUI.Label(new Rect(box.x, box.y + 14f, box.width, 50f), Loc.T("enemies.archive_title"), title);
        var list = Roster;
        int met = 0;
        foreach (var e in list) if (Met(e.id)) met++;
        GUI.Label(new Rect(box.x + 44f, box.y + 64f, 240f, 24f), Loc.F("enemies.met_count", met, list.Count), small);

        // footer: the key hint at the left, Done in the middle (like the Settings card)
        string hint = "[W] [S] " + Loc.T("enemies.pick");
        KeyCaps.Draw(new Rect(box.x + 44f, box.yMax - 63f, KeyCaps.Width(hint, small, 40f), 40f), hint, small);
        if (KeyCaps.Button(new Rect(box.center.x - 90f, box.yMax - 66f, 180f, 46f), Loc.T("menu.done_enter"))) { Sfx.Ui("ui_click"); Close(); return; }

        Index(new Rect(box.x + 36f, box.y + 94f, 230f, box.height - 176f), list);
        Page(new Rect(box.x + 286f, box.y + 78f, box.width - 322f, box.height - 160f), list[Mathf.Clamp(page, 0, list.Count - 1)]);
    }

    // The index: a paper tab per enemy; the open one is fresh paper standing out to the right, the rest older paper
    void Index(Rect r, IReadOnlyList<Entry> list)
    {
        float h = Mathf.Min(62f, (r.height - (list.Count - 1) * 6f) / list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            Entry e = list[i];
            bool open = i == page, met = Met(e.id);
            var t = new Rect(r.x + (open ? 0f : 8f), r.y + i * (h + 6f), r.width - (open ? 0f : 16f), h);
            Color bg = GUI.backgroundColor;
            if (!open) GUI.backgroundColor = new Color(0.66f, 0.56f, 0.44f);
            if (GUI.Button(t, GUIContent.none, paper)) { page = i; Sfx.Ui("ui_click"); }
            GUI.backgroundColor = bg;
            if (open)   // a gold notch at its left, like the selected row in Settings
            {
                Color c = GUI.color; GUI.color = Gold;
                GUI.DrawTexture(new Rect(t.x - 7f, t.y + 6f, 5f, t.height - 12f), Texture2D.whiteTexture);
                GUI.color = c;
            }
            Portrait(new Rect(t.x + 8f, t.y + 5f, h - 10f, h - 10f), e, met);
            GUI.Label(new Rect(t.x + h + 2f, t.y, t.width - h - 8f, t.height), met ? Loc.T("enemies.name_" + e.id) : "???",
                      open ? tabNameOpen : tabName);
        }
    }

    // The open page: fresh paper with the portrait and words on the left half and the chart on the right
    void Page(Rect r, Entry e)
    {
        GUI.Box(r, GUIContent.none, paper);
        bool met = Met(e.id);
        var inner = new Rect(r.x + 26f, r.y + 22f, r.width - 52f, r.height - 44f);
        float leftW = inner.width * 0.47f;

        // portrait on a felt-dark mat, name beside it
        var mat = new Rect(inner.x, inner.y, 128f, 128f);
        Color c = GUI.color;
        GUI.color = new Color(e.accent.r * 0.5f, e.accent.g * 0.5f, e.accent.b * 0.5f, 0.22f);
        GUI.DrawTexture(mat, Texture2D.whiteTexture);
        GUI.color = c;
        Portrait(new Rect(mat.x + 6f, mat.y + 6f, mat.width - 12f, mat.height - 12f), e, met);
        // the name: as big as fits, never broken inside a word (Brawler Meowmeow takes two lines, not three)
        string nm = met ? Loc.T("enemies.name_" + e.id) : "???";
        float nameW = leftW - mat.width - 14f;
        int size = inkHead.fontSize;
        while (inkHead.fontSize > 16 && (inkHead.CalcHeight(new GUIContent(nm), nameW) > 80f || LongestWord(nm, inkHead) > nameW)) inkHead.fontSize--;
        GUI.Label(new Rect(mat.xMax + 14f, inner.y + 4f, nameW, 80f), nm, inkHead);
        inkHead.fontSize = size;
        // a stitched rule under the name
        GUI.color = new Color(Umber.r, Umber.g, Umber.b, 0.6f);
        for (float sx = mat.xMax + 14f; sx < inner.x + leftW - 6f; sx += 12f) GUI.DrawTexture(new Rect(sx, inner.y + 88f, 6f, 2f), Texture2D.whiteTexture);
        GUI.color = c;

        float y = mat.yMax + 18f;
        if (!met)
        {
            GUI.Label(new Rect(inner.x, y, leftW, 30f), Loc.T("enemies.not_met"), ink);
            GUI.Label(new Rect(inner.x, y + 34f, leftW, 80f), Loc.T("enemies.not_met_hint"), inkBody);
        }
        else
        {
            // the page tells its story (the numbers are the chart's); one short tip under it
            string desc = Loc.T("enemies.story_" + e.id);
            float dh = inkBody.CalcHeight(new GUIContent(desc), leftW);
            GUI.Label(new Rect(inner.x, y, leftW, dh), desc, inkBody);
            y += dh + 22f;
            GUI.color = new Color(Umber.r, Umber.g, Umber.b, 0.6f);
            for (float sx = inner.x; sx < inner.x + leftW - 6f; sx += 12f) GUI.DrawTexture(new Rect(sx, y - 10f, 6f, 2f), Texture2D.whiteTexture);
            GUI.color = c;
            GUI.Label(new Rect(inner.x, y, leftW, 26f), Loc.T("enemies.tip_label"), inkSmall);
            y += 26f;
            string how = Loc.T("enemies.how_" + e.id);
            GUI.Label(new Rect(inner.x, y, leftW, inkBody.CalcHeight(new GUIContent(how), leftW)), how, inkBody);
        }

        // the chart: a square on the right half, labels round it
        float side = Mathf.Min(inner.width - leftW - 24f, inner.height);
        var chartArea = new Rect(inner.xMax - side, inner.y + (inner.height - side) * 0.5f, side, side);
        Chart(chartArea, e, met);
        if (met) OwnHint(chartArea);
    }

    void Portrait(Rect r, Entry e, bool met)
    {
        if (e.layers != null)
        {
            // fit the whole stack: its extent in units, then one unit in pixels
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var l in e.layers)
            {
                Sprite ls = l.sprite == Hole ? null : ArtLibrary.Get(l.sprite);
                if (ls == null && l.sprite != Hole) continue;
                float lh = ls != null ? l.w * ls.rect.height / ls.rect.width : l.w;
                minX = Mathf.Min(minX, l.x - l.w * 0.5f); maxX = Mathf.Max(maxX, l.x + l.w * 0.5f);
                minY = Mathf.Min(minY, l.y - lh * 0.5f); maxY = Mathf.Max(maxY, l.y + lh * 0.5f);
            }
            if (maxX <= minX) return;
            float unit = Mathf.Min(r.width / (maxX - minX), r.height / (maxY - minY));
            Vector2 mid = r.center - new Vector2((minX + maxX) * 0.5f, -(minY + maxY) * 0.5f) * unit;
            foreach (var l in e.layers)
            {
                if (l.sprite == Hole)
                {
                    float hw = l.w * unit;
                    Color hc = GUI.color;
                    if (!met) GUI.color = new Color(0.12f, 0.08f, 0.06f, 0.9f);
                    GUI.DrawTexture(new Rect(mid.x + l.x * unit - hw * 0.5f, mid.y - l.y * unit - hw * 0.5f, hw, hw), HoleTexture(), ScaleMode.StretchToFill, true);
                    GUI.color = hc;
                    continue;
                }
                Sprite ls = ArtLibrary.Get(l.sprite);
                if (ls == null) continue;
                float w = l.w * unit, h = w * ls.rect.height / ls.rect.width;
                DrawSprite(new Rect(mid.x + l.x * unit - w * 0.5f, mid.y - l.y * unit - h * 0.5f, w, h), ls, met);
            }
            return;
        }
        Sprite s = ArtLibrary.Get(e.portrait);
        if (s == null) return;
        Rect tr = s.textureRect;
        float aspect = tr.width / tr.height;
        Rect fit = aspect >= 1f ? new Rect(r.x, r.y + (r.height - r.width / aspect) * 0.5f, r.width, r.width / aspect)
                                : new Rect(r.x + (r.width - r.height * aspect) * 0.5f, r.y, r.height * aspect, r.height);
        DrawSprite(fit, s, met);
    }

    static void DrawSprite(Rect fit, Sprite s, bool met)
    {
        Rect tr = s.textureRect;
        var uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
        Color c = GUI.color;
        if (!met) GUI.color = new Color(0.12f, 0.08f, 0.06f, 0.9f);   // the silhouette of one not met yet
        GUI.DrawTextureWithTexCoords(fit, s.texture, uv, true);
        GUI.color = c;
    }

    // Six spokes; the web and the gold shape are one texture per enemy, the words are labels
    void Chart(Rect r, Entry e, bool met)
    {
        float pad = 60f;   // room round the web for the axis names
        var web = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
        string key = met ? e.id : "_blank";
        if (!charts.TryGetValue(key, out Texture2D tex) || tex == null) charts[key] = tex = Rasterize(met ? e : null);
        GUI.DrawTexture(web, tex, ScaleMode.StretchToFill, true);

        Vector2 centre = web.center;
        float radius = web.width * 0.5f;
        for (int i = 0; i < 6; i++)
        {
            float a = (90f - i * 60f) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
            // top and bottom names sit above / below their corner; the side ones stand clear of the web
            Vector2 at = centre + dir * (radius + (Mathf.Abs(dir.x) > 0.3f ? 52f : 30f));
            var lr = new Rect(at.x - 70f, at.y - 24f, 140f, 48f);
            Stat st = e.axes[i];
            string name = Loc.T(st.key);
            string val = !met ? "?" : Format(st);
            if (st.unique && met)
            {
                // this enemy's own: a tag of its colour behind the name
                float tw = Mathf.Min(lr.width + 20f, ownLabel.CalcSize(new GUIContent(name)).x + 18f);
                var tagR = new Rect(lr.center.x - tw * 0.5f, lr.y, tw, 24f);
                Color cc = GUI.color;
                GUI.color = e.accent;
                GUI.DrawTexture(tagR, Texture2D.whiteTexture);
                GUI.color = cc;
                ownLabel.normal.textColor = Luma(e.accent) > 0.5f ? Ink : Cream;
                GUI.Label(tagR, name, ownLabel);
            }
            else GUI.Label(new Rect(lr.x, lr.y, lr.width, 24f), name, axisLabel);
            int vs = axisValue.fontSize;
            if (val == "\u221E") axisValue.fontSize = 30;   // the endless sign is small in the body face
            GUI.Label(new Rect(lr.x, lr.y + 22f, lr.width, 24f), val, axisValue);
            axisValue.fontSize = vs;
        }
    }

    // under the chart: what the coloured tags mean
    void OwnHint(Rect chart)
    {
        GUI.Label(new Rect(chart.x - 40f, chart.yMax + 4f, chart.width + 80f, 22f), Loc.T("enemies.own_hint"), hintStyle);
    }

    static float LongestWord(string text, GUIStyle style)
    {
        float w = 0f;
        foreach (string word in text.Split(' ')) w = Mathf.Max(w, style.CalcSize(new GUIContent(word)).x);
        return w;
    }

    static string Format(Stat st)
    {
        if (st.endless) return "\u221E";
        return (st.whole ? Mathf.RoundToInt(st.value).ToString() : st.value.ToString(st.unit == "s" ? "0.0#" : "0.#")) + st.unit;
    }

    static float Luma(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

    // CPU-drawn once per enemy: three stitched rings and the spokes in umber ink, then the enemy's shape
    // in its accent paper with a darker cut edge (a little shadow under it, like cut paper on a page)
    static Texture2D Rasterize(Entry e)
    {
        const int N = 320;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[N * N];
        float R = N * 0.5f - 6f;
        Vector2 C = new Vector2(N * 0.5f, N * 0.5f);
        Vector2 V(int i, float f) { float a = (90f - i * 60f) * Mathf.Deg2Rad; return C + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R * f; }

        var shape = new Vector2[6];
        if (e != null)
            for (int i = 0; i < 6; i++)
            {
                Stat st = e.axes[i];
                float f = st.endless ? 1f : Mathf.Clamp01(st.value / Mathf.Max(0.0001f, st.max));
                shape[i] = V(i, Mathf.Max(0.06f, f));   // a hair of shape even at zero, so the corner reads
            }
        Vector2 shadowOff = new Vector2(3f, -4f);

        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                Color col = new Color(0, 0, 0, 0);
                // web: rings at 1/3, 2/3, 1 (dashed like stitches, the outer one solid), and spokes
                for (int ring = 1; ring <= 3; ring++)
                {
                    float d = PolyEdgeDistance(p, ring / 3f, V);
                    float along = Mathf.Atan2(p.y - C.y, p.x - C.x) * R * ring / 3f;
                    bool stitch = ring == 3 || Mathf.Repeat(along, 12f) < 7f;
                    float w = ring == 3 ? 1.6f : 1.1f;
                    if (stitch) col = Over(col, new Color(Umber.r, Umber.g, Umber.b, (ring == 3 ? 0.75f : 0.45f) * Mathf.Clamp01(w + 0.5f - d)));
                }
                for (int i = 0; i < 6; i++)
                {
                    float d = SegDistance(p, C, V(i, 1f));
                    bool own = e != null && e.axes[i].unique;   // this enemy's own spokes: in its colour, a little heavier
                    Color sc = own ? e.accent : Umber;
                    col = Over(col, new Color(sc.r, sc.g, sc.b, (own ? 0.8f : 0.35f) * Mathf.Clamp01((own ? 2.2f : 1.4f) - d)));
                }
                if (e != null)
                {
                    // shadow, fill, edge
                    float sd = SignedPolyDistance(p - shadowOff, shape);
                    col = Over(col, new Color(0.1f, 0.06f, 0.04f, 0.28f * Mathf.Clamp01(0.5f - sd)));
                    float d = SignedPolyDistance(p, shape);
                    col = Over(col, new Color(e.accent.r, e.accent.g, e.accent.b, 0.78f * Mathf.Clamp01(0.5f - d)));
                    col = Over(col, new Color(e.accent.r * 0.55f, e.accent.g * 0.55f, e.accent.b * 0.55f, Mathf.Clamp01(1.8f - Mathf.Abs(d))));
                    for (int i = 0; i < 6; i++)   // a paper dot at each corner
                    {
                        float dd = (p - shape[i]).magnitude;
                        col = Over(col, new Color(e.accent.r * 0.5f, e.accent.g * 0.5f, e.accent.b * 0.5f, Mathf.Clamp01(5.5f - dd)));
                        col = Over(col, new Color(Cream.r, Cream.g, Cream.b, Mathf.Clamp01(3f - dd)));
                    }
                }
                px[y * N + x] = col;
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Color Over(Color under, Color over)
    {
        float a = over.a + under.a * (1f - over.a);
        if (a <= 0.0001f) return new Color(0, 0, 0, 0);
        Color c = (over * over.a + under * under.a * (1f - over.a)) / a;
        c.a = a;
        return c;
    }

    static float SegDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return (a + ab * t - p).magnitude;
    }

    static float PolyEdgeDistance(Vector2 p, float f, System.Func<int, float, Vector2> V)
    {
        float d = float.MaxValue;
        for (int i = 0; i < 6; i++) d = Mathf.Min(d, SegDistance(p, V(i, f), V((i + 1) % 6, f)));
        return d;
    }

    // negative inside
    static float SignedPolyDistance(Vector2 p, Vector2[] poly)
    {
        float d = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            d = Mathf.Min(d, SegDistance(p, poly[j], poly[i]));
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
        }
        return inside ? -d : d;
    }

    void Styles()
    {
        card = new GUIStyle(GUI.skin.box);
        ArtLibrary.FeltBox(card);
        paper = new GUIStyle(GUI.skin.box);
        ArtLibrary.PaperBox(paper);
        title = new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter };
        if (PaperType.Display != null) title.font = PaperType.Display;
        title.normal.textColor = Gold;
        label = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleLeft };
        if (PaperType.Body != null) label.font = PaperType.Body;
        label.normal.textColor = Cream;
        small = new GUIStyle(label) { fontSize = 15 };
        small.normal.textColor = new Color(0.85f, 0.74f, 0.56f);
        ink = new GUIStyle(label);
        ink.normal.textColor = Ink;
        inkSmall = new GUIStyle(small) { fontStyle = FontStyle.Bold };
        inkSmall.normal.textColor = Umber;
        inkHead = new GUIStyle(ink) { fontSize = 28, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        if (PaperType.Display != null) inkHead.font = PaperType.Display;
        inkBody = new GUIStyle(ink) { fontSize = 17, wordWrap = true, alignment = TextAnchor.UpperLeft };
        tabName = new GUIStyle(label) { fontSize = 17, wordWrap = true };
        tabName.normal.textColor = new Color(0.3f, 0.21f, 0.14f, 0.85f);
        tabNameOpen = new GUIStyle(tabName) { fontSize = 18 };
        tabNameOpen.normal.textColor = Ink;
        axisLabel = new GUIStyle(ink) { fontSize = 15, alignment = TextAnchor.LowerCenter, clipping = TextClipping.Overflow };
        axisLabel.normal.textColor = Umber;
        hintStyle = new GUIStyle(ink) { fontSize = 14, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
        hintStyle.normal.textColor = Umber;
        ownLabel = new GUIStyle(ink) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        axisValue = new GUIStyle(ink) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Overflow };
    }
}
