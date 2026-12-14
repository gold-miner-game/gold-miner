using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Owner: Butian (Survival mode)
// The Survival scoreboard, shared by every player: one row per finished run with the player's name,
// the champion played (its in-game sprite as the icon), the time survived and the gold eaten, ranked
// by gold, then by time.
//
// Online: rows go to a shared table over HTTPS (a Supabase project's REST API, see
// docs/survival-scoreboard.md), so any player on any computer, the web build included, sees the same
// board. The address and the public key come from Resources/Online/scoreboard.json; without that file
// (or offline) the board falls back to this computer's own runs (PlayerPrefs) and says so.
//
// The real Survival is level_survival (LevelLoader's waves): LevelLoader.RecordRun calls Record when
// a run ends, and SurvivalScoreboardPanel shows the board beside the HUD's end card.
public static class SurvivalScoreboard
{
    public const string LocalKey = "survival_scoreboard";
    public const int MaxRows = 20;

    static string[] championNames { get { if (championNamesLocalizedRevision != Loc.Revision) { championNamesLocalizedRevision = Loc.Revision; championNamesLocalized = null; } if (championNamesLocalized == null) championNamesLocalized = new string[] { Loc.T("survival.mr_hyde"), Loc.T("survival.jk_rolling"), Loc.T("survival.scrat"), Loc.T("survival.rero_rero"), Loc.T("survival.elsa"), Loc.T("survival.hulk") }; return championNamesLocalized; } }

    static string[] championNamesLocalized;
    static int championNamesLocalizedRevision = -1;

    [Serializable]
    public class Entry
    {
        public string id;        // a fresh GUID per run
        public string name;
        public int champion;     // ChampionSpawner index
        public float seconds;
        public int money;
    }

    [Serializable] class Board { public List<Entry> rows = new List<Entry>(); }
    [Serializable] class Config { public string url = ""; public string key = ""; public string table = "survival_scores"; }

    static Board local;
    static Config config;
    static List<Entry> online;   // the shared board as last fetched; null until then

    public enum State { Local, Loading, Online, Failed }
    public static State Status { get; private set; } = State.Local;

    public static bool OnlineConfigured
    {
        get
        {
            if (config == null)
            {
                TextAsset file = Resources.Load<TextAsset>("Online/scoreboard");
                try { config = file != null ? JsonUtility.FromJson<Config>(file.text) : new Config(); }
                catch (Exception) { config = new Config(); }
                if (config == null) config = new Config();
            }
            return !string.IsNullOrEmpty(config.url) && !string.IsNullOrEmpty(config.key);
        }
    }

    // The player's name: the save slot picked on the main menu (New Game asks for it)
    public static string PlayerName => Clean(SaveProfiles.ActiveName);

    public static string ChampionName(int index) =>
        index >= 0 && index < championNames.Length ? championNames[index] : "?";

    // What the panel shows: the shared board when it has been fetched, else this computer's runs
    public static IReadOnlyList<Entry> Rows => online ?? Local().rows;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { local = null; config = null; online = null; Status = State.Local; }

    // ---- Recording a run ----

    // A finished run: saved here at once, sent to the shared board, then the board is fetched again
    public static Entry Record(MonoBehaviour runner, int champion, float seconds, int money)
    {
        var e = new Entry
        {
            id = Guid.NewGuid().ToString("N"), name = PlayerName, champion = champion,
            seconds = Mathf.Max(0f, seconds), money = Mathf.Max(0, money),
        };
        Local().rows.Add(e);
        SaveLocal();
        if (online != null) { online.Add(e); Sort(online); }
        if (runner != null && OnlineConfigured) runner.StartCoroutine(SendThenFetch(e));
        return e;
    }

    // 1-based rank of a row on the board shown, 0 if not on it
    public static int RankOf(Entry e)
    {
        if (e == null) return 0;
        IReadOnlyList<Entry> rows = Rows;
        for (int i = 0; i < rows.Count; i++) if (rows[i].id == e.id) return i + 1;
        return 0;
    }

    // Fetch the shared board (the panel calls this when it opens)
    public static void Refresh(MonoBehaviour runner)
    {
        if (runner != null && OnlineConfigured) runner.StartCoroutine(Fetch());
    }

    // ---- This computer's copy ----

    static Board Local()
    {
        if (local != null) return local;
        string json = PlayerPrefs.GetString(LocalKey, "");
        try { local = string.IsNullOrEmpty(json) ? new Board() : JsonUtility.FromJson<Board>(json); }
        catch (Exception) { local = null; }
        if (local == null || local.rows == null) local = new Board();
        local.rows.RemoveAll(r => r == null || string.IsNullOrEmpty(r.id));   // rows from an older format
        return local;
    }

    static void SaveLocal()
    {
        Board b = Local();
        Sort(b.rows);
        if (b.rows.Count > MaxRows) b.rows.RemoveRange(MaxRows, b.rows.Count - MaxRows);
        PlayerPrefs.SetString(LocalKey, JsonUtility.ToJson(b));
        PlayerPrefs.Save();
    }

    static void Sort(List<Entry> rows) =>
        rows.Sort((x, y) => y.money != x.money ? y.money.CompareTo(x.money) : y.seconds.CompareTo(x.seconds));

    static string Clean(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length > 16) name = name.Substring(0, 16);
        return name.Length == 0 ? Loc.T("survival.player") : name;
    }

    // ---- The shared board (Supabase REST: POST / PATCH / GET on <url>/rest/v1/<table>) ----

    static string TableUrl => config.url.TrimEnd('/') + "/rest/v1/" + config.table;

    static UnityWebRequest Request(string method, string url, string body)
    {
        var request = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 10 };
        if (body != null) request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
        request.SetRequestHeader("apikey", config.key);
        request.SetRequestHeader("Authorization", "Bearer " + config.key);
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Prefer", "return=minimal");
        return request;
    }

    static IEnumerator SendThenFetch(Entry e)
    {
        Status = State.Loading;
        using (UnityWebRequest request = Request("POST", TableUrl, JsonUtility.ToJson(e)))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
                Debug.LogWarning("Survival scoreboard: couldn't send the run (" + request.error + ")");
        }
        yield return Fetch();
    }

    static IEnumerator Fetch()
    {
        if (Status != State.Online) Status = State.Loading;
        string url = TableUrl + "?select=id,name,champion,seconds,money&order=money.desc,seconds.desc&limit=" + MaxRows;
        using (UnityWebRequest request = Request("GET", url, null))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Status = online != null ? State.Online : State.Failed;
                Debug.LogWarning("Survival scoreboard: couldn't load the shared board (" + request.error + ")");
                yield break;
            }
            Board fetched = null;
            try { fetched = JsonUtility.FromJson<Board>("{\"rows\":" + request.downloadHandler.text + "}"); }
            catch (Exception) { }
            if (fetched == null || fetched.rows == null) { Status = online != null ? State.Online : State.Failed; yield break; }
            Sort(fetched.rows);
            online = fetched.rows;
            Status = State.Online;
        }
    }

    // ---- Drawing (IMGUI, inside SurvivalScoreboardPanel.OnGUI) ----

    // The board as a table: rank, icon, name (champion), time, gold. `icons` are the champion sprites by
    // index (null gets a plain coloured square). `highlight` is this run's row
    public const float RowHeight = 30f;   // art: tall enough to read the hero portraits

    // The board's heading and the ranks firstRow+1 .. firstRow+maxRows (a column of the big pop-out)
    public static void Draw(Rect area, Sprite[] icons, Entry highlight, GUIStyle text, int maxRows, int firstRow = 0)
    {
        IReadOnlyList<Entry> rows = Rows;
        float rowH = RowHeight;
        float x = area.x, y = area.y, w = area.width;
        Columns(w, out float cRank, out float cIcon, out float cTime, out float cMoney, out float cName);

        var head = new GUIStyle(text) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
        var cell = new GUIStyle(text) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        var rightHead = new GUIStyle(head) { alignment = TextAnchor.MiddleRight };

        GUI.Label(new Rect(x, y, cRank, rowH), "#", head);
        GUI.Label(new Rect(x + cRank + cIcon, y, cName, rowH), Loc.T("survival.name"), head);
        GUI.Label(new Rect(x + w - cMoney - cTime, y, cTime, rowH), Loc.T("survival.time_2"), rightHead);
        GUI.Label(new Rect(x + w - cMoney, y, cMoney, rowH), Loc.T("survival.gold_2"), rightHead);
        y += rowH;
        Rule(new Rect(x, y - 2f, w, 2f));   // art: a stitched rule under the heading

        if (rows.Count == 0)
        {
            if (firstRow == 0) GUI.Label(new Rect(x, y, w, rowH), Status == State.Loading ? Loc.T("survival.loading") : Loc.T("survival.no_runs_yet"), cell);
            return;
        }
        for (int i = firstRow; i < rows.Count && i < firstRow + maxRows; i++)
        {
            DrawRow(new Rect(x, y, w, rowH), rows[i], i + 1, icons, highlight, text);
            y += rowH;
        }
    }

    // One row: rank (a felt rosette for the top three, "-" when off the board), the hero's portrait, name,
    // time and gold; the highlighted run sits on a strip of gold paper
    public static void DrawRow(Rect r, Entry e, int rank, Sprite[] icons, Entry highlight, GUIStyle text)
    {
        if (e == null) return;
        Columns(r.width, out float cRank, out float cIcon, out float cTime, out float cMoney, out float cName);
        var cell = new GUIStyle(text) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        var right = new GUIStyle(cell) { alignment = TextAnchor.MiddleRight };
        float x = r.x, y = r.y, w = r.width, rowH = r.height;
        Color keep = GUI.color;
        if (highlight != null && e.id == highlight.id)
        {
            Strip(new Rect(x - 6f, y + 1f, w + 12f, rowH - 2f));   // art: your run on a strip of gold paper
            GUI.color = new Color(1f, 0.97f, 0.88f);   // bright cream on the gold strip, readable
        }
        // art: the top three wear felt rosettes (gold, silver, bronze) in place of their number
        Sprite medal = rank >= 1 && rank <= 3 ? ArtLibrary.Get(rank == 1 ? "UI/Medal_Gold" : rank == 2 ? "UI/Medal_Silver" : "UI/Medal_Bronze") : null;
        if (medal != null) GUI.DrawTexture(new Rect(x - 2f, y + 1f, rowH - 2f, rowH - 2f), medal.texture, ScaleMode.ScaleToFit);
        else GUI.Label(new Rect(x, y, cRank, rowH), rank > 0 ? rank.ToString() : "-", cell);
        DrawIcon(new Rect(x + cRank + 2f, y + 2f, rowH - 4f, rowH - 4f), icons, e.champion);
        GUI.Label(new Rect(x + cRank + cIcon, y, cName, rowH), e.name + " (" + ChampionName(e.champion) + ")", cell);
        GUI.Label(new Rect(x + w - cMoney - cTime, y, cTime, rowH), Clock(e.seconds), right);
        GUI.Label(new Rect(x + w - cMoney, y, cMoney, rowH), "$" + e.money.ToString("N0"), right);
        GUI.color = keep;
    }

    static void Columns(float w, out float cRank, out float cIcon, out float cTime, out float cMoney, out float cName)
    {
        cRank = 30f; cIcon = 34f; cTime = 58f; cMoney = 84f;
        cName = w - cRank - cIcon - cTime - cMoney;
    }

    // A player's best run (by the board's own order: gold, then time) among the shared board and this
    // computer's runs, or null. Read-only: it only looks at what is already loaded
    public static Entry BestOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        Entry best = null;
        void Consider(IEnumerable<Entry> list)
        {
            if (list == null) return;
            foreach (Entry e in list)
                if (e != null && e.name == name && (best == null || e.money > best.money || (e.money == best.money && e.seconds > best.seconds)))
                    best = e;
        }
        Consider(online);
        Consider(Local().rows);
        return best;
    }

    static readonly Color[] fallback =
    {
        new Color(0.55f, 0.35f, 0.75f), new Color(0.95f, 0.6f, 0.2f), new Color(0.6f, 0.45f, 0.3f),
        new Color(0.35f, 0.75f, 0.35f), new Color(0.55f, 0.8f, 0.95f), new Color(0.35f, 0.65f, 0.3f),
    };

    // Art: a soft gold band under a highlighted row (a plain wash: the paper card's cut edge, squeezed to a
    // row's height, ran as a line straight through the text), and a stitched rule (the game's dashed stitch)
    static void Strip(Rect r)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color keep = GUI.color;
        GUI.color = new Color(1f, 0.78f, 0.3f, 0.18f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.78f, 0.3f, 0.5f);   // a thin gold edge at the left, like a bookmark
        GUI.DrawTexture(new Rect(r.x, r.y, 4f, r.height), Texture2D.whiteTexture);
        GUI.color = keep;
    }

    static void Rule(Rect r)
    {
        Sprite stitch = ArtLibrary.Get("Fx/Stitch");
        if (stitch == null || Event.current.type != EventType.Repaint) return;
        Color keep = GUI.color;
        GUI.color = new Color(1f, 0.92f, 0.78f, 0.55f);
        float dash = 10f, gap = 6f;
        for (float dx = 0f; dx + dash <= r.width; dx += dash + gap)
            GUI.DrawTexture(new Rect(r.x + dx, r.y, dash, r.height), stitch.texture, ScaleMode.StretchToFill);
        GUI.color = keep;
    }

    static void DrawIcon(Rect r, Sprite[] icons, int champion)
    {
        Texture portrait = HeroPortraits.Peek(champion);   // art: the whole hero, not just its body shape
        if (portrait != null) { GUI.DrawTexture(r, portrait, ScaleMode.ScaleToFit); return; }
        Sprite s = icons != null && champion >= 0 && champion < icons.Length ? icons[champion] : null;
        if (s != null && s.texture != null)
        {
            Rect t = s.textureRect;
            Texture tex = s.texture;
            var uv = new Rect(t.x / tex.width, t.y / tex.height, t.width / tex.width, t.height / tex.height);
            float aspect = t.width / Mathf.Max(1f, t.height);   // keep the sprite's shape inside the square
            Rect fit = aspect >= 1f
                ? new Rect(r.x, r.y + (r.height - r.height / aspect) * 0.5f, r.width, r.height / aspect)
                : new Rect(r.x + (r.width - r.width * aspect) * 0.5f, r.y, r.width * aspect, r.height);
            GUI.DrawTextureWithTexCoords(fit, tex, uv);
            return;
        }
        Color keep = GUI.color;
        GUI.color = champion >= 0 && champion < fallback.Length ? fallback[champion] : Color.gray;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = keep;
    }

    public static string Clock(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
