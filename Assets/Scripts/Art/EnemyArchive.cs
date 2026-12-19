using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Art + UI: the Enemy Archive, a felt card like a game's bestiary. Left: an index of paper tabs, one per
// enemy, each with its portrait. Right: the open page - the portrait, name, what it does, what a hit costs,
// how to beat it, and a six-axis radar chart of its numbers, drawn as cut gold paper on a stitched web.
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
    public enum Axis { Speed, Reach, Strike, Tempo, Tough, Warning }
    static readonly float[] AxisMax = { 4f, 12f, 12f, 60f, 4f, 2f };   // the outer ring of every chart
    static readonly string[] AxisKeys = { "enemies.axis_speed", "enemies.axis_reach", "enemies.axis_strike",
                                          "enemies.axis_tempo", "enemies.axis_tough", "enemies.axis_warning" };

    public class Entry
    {
        public string id, portrait, level;
        public Color accent;
        public float[] value = new float[6];
        public bool[] endless = new bool[6];   // drawn at the outer ring, labelled with the endless sign
        public object[] args = new object[0];  // live numbers the description quotes ({0}, {1})
        // a portrait built from layers, as the game stacks them: (sprite, centre x, centre y, width), in units of
        // the portrait's own size (the Miner Cat: the shaft's timber frame, the cat, its paws, the winch beside it)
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

    static void Build()
    {
        roster = new List<Entry>();
        float gs = GameSpeed;

        // The miner cat as a hunter (level_carts: every cat there aims at the player). Fixed in its shaft.
        LevelData carts = Level("level_carts");
        float catTele = (P(carts, "hunter_telegraph_min", 0.3f) + P(carts, "hunter_telegraph_max", 0.45f)) * 0.5f;
        Add("miner", "Miner/MinerGlare", "level_carts", new Color(0.78f, 0.58f, 0.24f),
            0f, P(carts, "hunter_reach", 0f), TypedHookSpeed("cat", 8f), PerMinute(P(carts, "hunter_cooldown", 0.35f), catTele),
            0f, catTele, reachEndless: true, toughEndless: true);
        // PaperMiners' proportions: frame 1.25 x the miner size, the cat 0.95, the reel 0.55 at 0.78 to the side
        Last.layers = new[] { ("Miner/WinchReel", -0.78f, 0.1f, 0.55f), ("Miner/ShaftFrame", 0f, 0f, 1.25f),
                              ("Miner/MinerGlare", 0f, 0f, 0.95f), ("Miner/MinerGlare_paws", 0f, 0f, 0.95f) };

        // The Burrow Bandit (level_hold's hunters, hooks 0 and 3)
        LevelData hold = Level("level_hold");
        float banditTele = (P(hold, "hunter_telegraph_min", 0.3f) + P(hold, "hunter_telegraph_max", 0.45f)) * 0.5f;
        Add("bandit", "Burrow/Aim", "level_hold", new Color(0.62f, 0.22f, 0.18f),
            0f, 0f, TypedHookSpeed("bandit", 9.5f), PerMinute(P(hold, "hunter_cooldown", 0.35f), banditTele),
            0f, banditTele, reachEndless: true, toughEndless: true);

        Last.args = new object[] { Num(Hook.HaulDistance) };   // the haul after its hit (gameplay's Hook)

        // The walkers, as played in level_roam (Red Round, Brawler, Gold Round)
        LevelData roam = Level("level_roam");
        float roundTele = (P(roam, "telegraph_min", 1f) + P(roam, "telegraph_max", 1.8f)) * 0.5f;
        Add("red_round", "Enemies/CartRed_Aim", "level_roam", new Color(0.86f, 0.3f, 0.16f),
            P(roam, "round_speed", 1.2f), P(roam, "round_range", 7f), P(roam, "hook_extend", 12f) * gs,
            PerMinute(P(roam, "cooldown", 0.8f), roundTele), P(roam, "round_hp", 4f), roundTele);
        Last.args = new object[] { Num(P(roam, "round_range", 7f)) };

        float windup = P(roam, "square_rush_windup", 0.4f);
        Add("brawler", "Enemies/Brawler_Guard", "level_roam", new Color(0.66f, 0.12f, 0.22f),
            P(roam, "square_speed", 2.64f), P(roam, "square_rush_range", 7f), P(roam, "square_rush_speed", 10f),
            PerMinute(P(roam, "square_rush_cooldown", 5f), windup), P(roam, "square_hp", 2f), windup);
        Last.args = new object[] { Num(P(roam, "square_rush_range", 7f)), Num(windup), Num(P(roam, "square_rush_cooldown", 5f)) };

        float goldTele = (P(roam, "gold_telegraph_min", 0.6f) + P(roam, "gold_telegraph_max", 0.9f)) * 0.5f;
        Add("gold_round", "Enemies/CartGold_Aim", "level_roam", new Color(0.86f, 0.66f, 0.2f),
            P(roam, "gold_speed", 1.6f), P(roam, "gold_reach", 5f), P(roam, "gold_hook_extend", 12f) * gs,
            PerMinute(P(roam, "gold_cooldown", 1f), goldTele), P(roam, "gold_round_hp", 3f), goldTele);
        Last.args = new object[] { Num(P(roam, "gold_reach", 5f)) };

        // Survival's late arrivals
        LevelData surv = Level("level_survival");
        float range = P(surv, "launcher_range", 11f), flight = P(surv, "launcher_flight", 1.2f);
        Add("launcher", "Enemies/Launcher_Aim", "level_survival", new Color(0.46f, 0.3f, 0.56f),
            P(surv, "launcher_speed", 2.2f), range, range / Mathf.Max(0.1f, flight),
            PerMinute(P(surv, "launcher_cooldown", 4f), 0f), P(surv, "launcher_hp", 2f), flight);
        Last.args = new object[] { Num(P(surv, "launcher_cooldown", 4f)), Num(flight) };

        float bWind = P(surv, "builder_windup", 0.8f);
        Add("builder", "Enemies/Builder_Windup", "level_survival", new Color(0.36f, 0.52f, 0.3f),
            P(surv, "builder_speed", 2f), 12f /* Builder.buildRange (no level key) */, 0f,
            PerMinute(P(surv, "builder_build_every", 6f), bWind), P(surv, "builder_hp", 2f), bWind);
        Last.args = new object[] { Num(P(surv, "builder_build_every", 6f)), Num(P(surv, "builder_wall_life", 10f)) };
    }

    static Entry Last => roster[roster.Count - 1];
    static string Num(float v) => v.ToString("0.##");

    static void Add(string id, string portrait, string level, Color accent, float speed, float reach, float strike,
                    float tempo, float tough, float warning, bool reachEndless = false, bool toughEndless = false)
    {
        var e = new Entry { id = id, portrait = portrait, level = level, accent = accent };
        e.value[0] = speed; e.value[1] = reach; e.value[2] = strike; e.value[3] = tempo; e.value[4] = tough; e.value[5] = warning;
        // a hunter's reach of 0 (or past the field) means "the whole field"
        if (reachEndless && (reach <= 0f || reach >= AxisMax[1])) e.endless[1] = true;
        if (toughEndless) e.endless[4] = true;
        roster.Add(e);
    }

    // ---- the card -----------------------------------------------------------------------------------
    System.Action onClose;
    System.Func<bool> closeWhen;
    int page;
    float openedAt;
    int styleRevision = -1;
    readonly Dictionary<string, Texture2D> charts = new Dictionary<string, Texture2D>();
    GUIStyle card, paper, title, label, small, ink, inkSmall, inkHead, inkBody, tabName, tabNameOpen, axisLabel, axisValue, badge;
    static readonly Color Gold = new Color(1f, 0.84f, 0.42f), Cream = new Color(0.97f, 0.9f, 0.74f),
                          Ink = new Color(0.24f, 0.16f, 0.1f), Umber = new Color(0.48f, 0.34f, 0.22f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; roster = null; RevealAll = false; }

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
            string desc = Loc.F("enemies.desc_" + e.id, e.args);
            float dh = inkBody.CalcHeight(new GUIContent(desc), leftW);
            GUI.Label(new Rect(inner.x, y, leftW, dh), desc, inkBody);
            y += dh + 14f;
            // what a hit costs, on a small accent tag
            string hit = Loc.T("enemies.hit_" + e.id);
            var tag = new Rect(inner.x, y, leftW, badge.CalcHeight(new GUIContent(hit), leftW - 20f) + 12f);
            GUI.color = new Color(e.accent.r, e.accent.g, e.accent.b, 0.85f);
            GUI.DrawTexture(tag, Texture2D.whiteTexture);
            GUI.color = c;
            // cream words on a dark tag, ink on a light one (the Gold Round's and the Miner's brass)
            badge.normal.textColor = e.accent.r * 0.3f + e.accent.g * 0.59f + e.accent.b * 0.11f > 0.5f ? Ink : Cream;
            GUI.Label(new Rect(tag.x + 10f, tag.y + 6f, tag.width - 20f, tag.height - 12f), hit, badge);
            y = tag.yMax + 16f;
            GUI.Label(new Rect(inner.x, y, leftW, 26f), Loc.T("enemies.how_label"), inkSmall);
            y += 26f;
            string how = Loc.T("enemies.how_" + e.id);
            GUI.Label(new Rect(inner.x, y, leftW, inkBody.CalcHeight(new GUIContent(how), leftW)), how, inkBody);
        }

        // the chart: a square on the right half, labels round it
        float side = Mathf.Min(inner.width - leftW - 24f, inner.height);
        var chartArea = new Rect(inner.xMax - side, inner.y + (inner.height - side) * 0.5f, side, side);
        Chart(chartArea, e, met);
    }

    void Portrait(Rect r, Entry e, bool met)
    {
        if (e.layers != null)
        {
            // fit the whole stack: its extent in units, then one unit in pixels
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var l in e.layers)
            {
                Sprite ls = ArtLibrary.Get(l.sprite);
                if (ls == null) continue;
                float lh = l.w * ls.rect.height / ls.rect.width;
                minX = Mathf.Min(minX, l.x - l.w * 0.5f); maxX = Mathf.Max(maxX, l.x + l.w * 0.5f);
                minY = Mathf.Min(minY, l.y - lh * 0.5f); maxY = Mathf.Max(maxY, l.y + lh * 0.5f);
            }
            if (maxX <= minX) return;
            float unit = Mathf.Min(r.width / (maxX - minX), r.height / (maxY - minY));
            Vector2 mid = r.center - new Vector2((minX + maxX) * 0.5f, -(minY + maxY) * 0.5f) * unit;
            foreach (var l in e.layers)
            {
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
            string name = Loc.T(AxisKeys[i]);
            string val = !met ? "?" : Format((Axis)i, e);
            GUI.Label(new Rect(lr.x, lr.y, lr.width, 24f), name, axisLabel);
            int vs = axisValue.fontSize;
            if (val == "\u221E") axisValue.fontSize = 30;   // the endless sign is small in the body face
            GUI.Label(new Rect(lr.x, lr.y + 22f, lr.width, 24f), val, axisValue);
            axisValue.fontSize = vs;
        }
    }

    static float LongestWord(string text, GUIStyle style)
    {
        float w = 0f;
        foreach (string word in text.Split(' ')) w = Mathf.Max(w, style.CalcSize(new GUIContent(word)).x);
        return w;
    }

    static string Format(Axis a, Entry e)
    {
        int i = (int)a;
        if (e.endless[i]) return "\u221E";
        float v = e.value[i];
        switch (a)
        {
            case Axis.Tempo: return Mathf.RoundToInt(v).ToString();
            case Axis.Tough: return Mathf.RoundToInt(v).ToString();
            case Axis.Warning: return v.ToString("0.0#") + "s";
            default: return v.ToString("0.#");
        }
    }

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
                float f = e.endless[i] ? 1f : Mathf.Clamp01(e.value[i] / AxisMax[i]);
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
                    col = Over(col, new Color(Umber.r, Umber.g, Umber.b, 0.35f * Mathf.Clamp01(1.4f - d)));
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
        axisValue = new GUIStyle(ink) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Overflow };
        badge = new GUIStyle(label) { fontSize = 16, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        badge.normal.textColor = Cream;
    }
}
