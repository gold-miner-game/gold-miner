using System.Collections.Generic;
using UnityEngine;

// The music store, opened on the world map when the player walks into its portal (MapHub.Enter).
// Buy a song with the run wallet, pick an owned
// song (or the game's own music) and leave. The world map stays loaded and frozen while it is open.
// What the picked song does is the sound system's call: it reads MusicLibrary.SelectedId.
public class MusicStorePanel : MonoBehaviour
{
    public static MusicStorePanel Open { get; private set; }
    public static bool IsOpen => Open != null;

    MapNode node;
    float timeScaleBefore = 1f;
    string message = "";
    Vector2 scroll;
    int keyRow = -1;      // keyboard: -1 the radio, 0.. the songs (Up / Down), Enter does the row's button
    float openedAt;       // keys wait a moment, so nothing pressed while walking in acts on the card
    GUIStyle titleStyle, rowStyle, noteStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Open = null; }

    public static MusicStorePanel Show(MapNode node, Transform parent)
    {
        if (Open != null) return Open;
        var go = new GameObject("Music Store");
        if (parent != null) go.transform.SetParent(parent, false);
        var panel = go.AddComponent<MusicStorePanel>();
        panel.node = node;
        panel.timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        panel.openedAt = Time.unscaledTime;
        Time.timeScale = 0f;
        Open = panel;
        PlayAnalytics.NodeEnter(node != null ? node.id : "music_store");
        return panel;
    }

    // Leaving counts as a visit (like the Store), so the portal shows as cleared afterwards
    public void Leave()
    {
        if (node != null) ProgressStore.MarkCompleted(node.id);
        Close();
    }

    void Close()
    {
        if (Open == this) Open = null;
        Time.timeScale = timeScaleBefore > 0f ? timeScaleBefore : 1f;
        Destroy(gameObject);
    }

    // Keep the map frozen even if the pause popup opens and closes on top of the store
    void Update() { if (Open == this) Time.timeScale = 0f; }

    void OnDestroy()
    {
        if (Open != this) return;
        Open = null;
        Time.timeScale = timeScaleBefore > 0f ? timeScaleBefore : 1f;
    }

    public string Buy(MusicLibrary.Song song)
    {
        switch (MusicLibrary.Buy(song.id))
        {
            case MusicLibrary.BuyResult.Bought: return message = Loc.F("music.bought", song.title);
            case MusicLibrary.BuyResult.AlreadyOwned: return message = Loc.F("music.you_already_own", song.title);
            case MusicLibrary.BuyResult.NotEnoughGold: return message = Loc.F("music.not_enough_gold_for", song.title);
            default: return message = Loc.F("music.can_t_buy_now", song.title);
        }
    }

    public string Pick(string id)
    {
        if (!MusicLibrary.Select(id)) return message = Loc.T("music.buy_it_first");
        MusicLibrary.Song song = MusicLibrary.Find(id);
        return message = song != null ? Loc.F("music.now_playing", song.title) : Loc.T("music.back_to_the_game_s_own_music");
    }

    // --- The look: a cut-paper record shop (art lead) ------------------------------------------------
    // A stitched felt card; the radio first, as the clear way back to the game's rotation; then one
    // paper strip per song: its record (turning a notch per stop-motion beat while it plays), the title
    // with its style under it, a price column wide enough for four digits ("Free" for the free songs,
    // "Owned" once bought), "Playing" on the song you hear (SoundDirector.NowPlaying) and the star
    // stamp on your pick (MusicLibrary.SelectedId). A free song is taken and picked in one click.
    // IMGUI buttons click with Sfx.Ui("ui_click").
    // Art: Resources/Art/Music/{Record,Radio,Icon_Star} (tools/art/make_music.py), UI/FeltPanel, UI/PaperCard.
    GUIStyle cardStyle, stripStyle, styleStyle, priceStyle, stampStyle;
    readonly Dictionary<(GUIStyle, string, float, float), GUIStyle> fittedLabels =
        new Dictionary<(GUIStyle, string, float, float), GUIStyle>();
    Texture recordArt, radioArt, starArt, backArt, nextArt;
    const float RowH = 72f, RowGap = 8f;
    static readonly Color Ink = new Color(0.24f, 0.16f, 0.1f), Umber = new Color(0.48f, 0.34f, 0.22f),
                          Gold = new Color(1f, 0.84f, 0.42f);

    void Styles()
    {
        cardStyle = new GUIStyle(GUI.skin.box);
        ArtLibrary.FeltBox(cardStyle);
        stripStyle = new GUIStyle(GUI.skin.box);
        ArtLibrary.PaperBox(stripStyle);
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
        rowStyle = new GUIStyle(GUI.skin.label) {
            fontSize = 21, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip,
            wordWrap = false, padding = new RectOffset(), fixedWidth = 0f, fixedHeight = 0f
        };
        styleStyle = new GUIStyle(rowStyle) { fontSize = 15 };
        priceStyle = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleRight };
        stampStyle = new GUIStyle(rowStyle) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
        noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        if (PaperType.Display != null) titleStyle.font = PaperType.Display;
        if (PaperType.Body != null) rowStyle.font = styleStyle.font = priceStyle.font = stampStyle.font = noteStyle.font = PaperType.Body;
        titleStyle.normal.textColor = Gold;
        rowStyle.normal.textColor = priceStyle.normal.textColor = Ink;
        styleStyle.normal.textColor = stampStyle.normal.textColor = Umber;
        noteStyle.normal.textColor = ArtLibrary.Cream;
        sleeveTitle = new GUIStyle(rowStyle) { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
        sleeveNote = new GUIStyle(styleStyle) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
        sleevePrice = new GUIStyle(rowStyle) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        keyStyle = new GUIStyle(noteStyle) { fontSize = 26 };
        recordArt = Tex("Music/Record");
        radioArt = Tex("Music/Radio");
        starArt = Tex("Music/Icon_Star");
        backArt = Tex("Music/Icon_Back");
        nextArt = Tex("Music/Icon_Next");
    }

    static Texture Tex(string name) { Sprite s = ArtLibrary.Get(name); return s != null ? s.texture : null; }

    static bool Button(Rect r, string label)
    {
        if (!GUI.Button(r, label)) return false;
        Sfx.Ui("ui_click");   // IMGUI buttons don't click by themselves
        return true;
    }

    // "Dig It Disco (funk disco)" -> "Dig It Disco" and "funk disco"
    static void Split(string full, out string title, out string style)
    {
        title = full ?? ""; style = "";
        title = title.Trim();
        if (title.Length == 0) return;
        char close = title[title.Length - 1];
        if (close != ')' && close != '）') return;
        char start = close == ')' ? '(' : '（';
        // Walk backwards so a style containing parentheses is kept intact too.
        int depth = 0;
        for (int i = title.Length - 1; i >= 0; i--)
        {
            if (title[i] == close) depth++;
            else if (title[i] == start && --depth == 0)
            {
                string name = title.Substring(0, i).TrimEnd();
                if (name.Length == 0) return;
                style = title.Substring(i + 1, title.Length - i - 2).Trim();
                title = name;
                return;
            }
        }
    }

    // IMGUI does not auto-size labels. Fit both dimensions with the actual font metrics;
    // no wrapping into a second line hidden by a fixed-height rectangle.
    GUIStyle FitLabel(GUIStyle source, string words, Rect rect)
    {
        var key = (source, words ?? "", rect.width, rect.height);
        if (fittedLabels.TryGetValue(key, out GUIStyle cached)) return cached;
        var fitted = new GUIStyle(source) { wordWrap = false };
        var content = new GUIContent(words ?? "");
        while (fitted.fontSize > 1)
        {
            Vector2 measured = fitted.CalcSize(content);
            if (measured.x <= rect.width - 2f && measured.y <= rect.height - 2f) break;
            fitted.fontSize--;
        }
        fittedLabels[key] = fitted;
        return fitted;
    }


    void OnGUI()
    {
        ScreenFrame.BeginGUI();
        GUI.depth = -10;
        if (cardStyle == null) Styles();

        // art: a record shop. Selling comes first: the record cabinet (Art/Store/CabinetRecords) shows three records
        // at a time on its shelf, each sleeve with its name and its price under it; [A] / [D] walk along them and
        // past the third the cabinet shows the next three (dots under it say how many more). The chosen record
        // lifts, with its button under the cabinet: Buy (and it plays), or Play for one you own. The gramophone
        // stands at the side and plays what you own: the record flies over, turns, notes drift from its horn.
        // The first record is the house record, the game's own songs (a gold coin label); [Q] / [R] skip its tracks.
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        if (cabinetArt == null) { Sprite c = ArtLibrary.Get("Store/CabinetRecords"); cabinetArt = c != null ? c.texture : Texture2D.blackTexture; }
        Rect cab = PaperShop.Frame(node != null ? node.displayName : Loc.T("music.music_store"),
            wallet != null ? wallet.WalletLabel() : "$0", cabinetArt != Texture2D.blackTexture ? cabinetArt : null, out bool leave, 0.4f, 0.6f);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        string picked = MusicLibrary.SelectedId;
        SoundDirector.Song now = SoundDirector.NowPlaying;
        var songs = MusicLibrary.Songs;
        int count = songs.Count + 1;                        // the house record, then the songs
        if (!opened)
        {
            // walk in on the first page with a record for sale chosen
            opened = true;
            for (int i = 0; i < songs.Count; i++) if (!MusicLibrary.IsOwned(songs[i].id) && songs[i].price > 0) { keyRow = i; break; }
        }

        bool enter = false;
        if (Time.unscaledTime - openedAt < 0.2f) { }
        else if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
        else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A, KeyCode.UpArrow, KeyCode.W)) Flip(-1, count);
        else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D, KeyCode.DownArrow, KeyCode.S)) Flip(1, count);
        else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) enter = true;
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.Q)) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.R)) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
        int slot = Mathf.Clamp(keyRow + 1, 0, count - 1);
        const int PerPage = 3;
        int page = slot / PerPage, pages = (count + PerPage - 1) / PerPage;

        // the gramophone at the side: what you own plays on it
        if (gramophoneArt == null) { Sprite gs = ArtLibrary.Get("Store/Gramophone"); gramophoneArt = gs != null ? gs.texture : Texture2D.blackTexture; }
        float gh = H * 0.42f, gw = gh * Mathf.Max(1, gramophoneArt.width) / Mathf.Max(1, gramophoneArt.height);
        var g = new Rect(cab.xMax + 100f, cab.yMax - gh, gw, gh);
        if (gramophoneArt != Texture2D.blackTexture) GUI.DrawTexture(g, gramophoneArt, ScaleMode.ScaleToFit, true);
        var platter = new Rect(g.x + g.width * 0.28f, g.y + g.height * 0.668f, g.width * 0.55f, g.height * 0.055f);
        int onPlatter = -1;
        for (int i = 0; i < songs.Count; i++) if (songs[i].id == picked) onPlatter = i;
        bool landing = Time.unscaledTime - dropAt < 3f / StopMotion.Pose;
        if (!landing)
        {
            Texture spin = ArtLibrary.RecordFrame(now != null);
            if (spin != null) GUI.DrawTexture(platter, spin, ScaleMode.StretchToFill, true);
            if (picked == null || onPlatter < 0) Coin(platter);
            if (now != null) Notes(g);
        }
        if (picked == null && SoundDirector.CanSkip) KeyCaps.Draw(new Rect(g.x, g.yMax + 6f, g.width, 40f), "[Q] [R]", keyStyle);

        // the shelf: this page's three records, the chosen one lifted
        int pose = Mathf.FloorToInt((Time.unscaledTime - flipAt) * StopMotion.Pose);
        float size = cab.height * 0.4f;
        Rect chosen = default;
        for (int i = 0; i < PerPage; i++)
        {
            int s2 = page * PerPage + i;
            if (s2 >= count) break;
            Rect sleeve = PaperShop.Spot(cab, 0, i, PerPage, size);
            bool isChosen = s2 == slot;
            if (isChosen) { sleeve.y -= pose < 2 ? 14f : 10f; chosen = sleeve; }
            Sleeve(sleeve, s2, songs, picked, isChosen);
            if (GUI.Button(sleeve, GUIContent.none, GUIStyle.none) && !isChosen) { keyRow = s2 - 1; flipAt = Time.unscaledTime; Sfx.Ui("ui_click"); }
            if (isChosen) PaperShop.Mark(sleeve);
            string price = s2 == 0 ? (picked == null ? Loc.T("music.playing") : Loc.T("music.owned"))
                : songs[s2 - 1].id == picked ? Loc.T("music.playing") : MusicLibrary.IsOwned(songs[s2 - 1].id) ? Loc.T("music.owned")
                : songs[s2 - 1].price <= 0 ? Loc.T("music.free") : "$" + songs[s2 - 1].price.ToString("N0");
            PaperShop.Price(sleeve, price, isChosen ? 14f : 4f, 22);
        }
        // the cabinet's arrows and the page dots: there is more to explore
        if (chevronArt == null) { Sprite ch = ArtLibrary.Get("Fx/Chevron"); chevronArt = ch != null ? ch.texture : Texture2D.blackTexture; }
        if (slot > 0) Arrow(new Rect(cab.x - 82f, cab.center.y - 34f, 68f, 68f), 0f, "[A]", count, -1);
        if (slot < count - 1) Arrow(new Rect(cab.xMax + 12f, cab.center.y - 34f, 68f, 68f), 180f, "[D]", count, 1);
        for (int p2 = 0; p2 < pages; p2++)
        {
            Color was = GUI.color; GUI.color = p2 == page ? Gold : new Color(0.6f, 0.5f, 0.38f);
            GUI.DrawTexture(new Rect(cab.center.x - pages * 11f + p2 * 22f, cab.yMax + 8f, 12f, 12f), Texture2D.whiteTexture);
            GUI.color = was;
        }

        // the chosen record's button, under the cabinet
        bool house = slot == 0;
        MusicLibrary.Song song = house ? null : songs[slot - 1];
        bool owned = house || MusicLibrary.IsOwned(song.id);
        bool isPick = house ? picked == null : picked == song.id;
        string action = isPick ? null : !owned && song.price > 0 ? Loc.T("music.buy") + "  $" + song.price.ToString("N0") : Loc.T("music.pick");
        if (action != null && (KeyCaps.Button(new Rect(cab.center.x - 140f, cab.yMax + 28f, 280f, 54f), action + " [Enter]") || enter))
        {
            Sfx.Ui("ui_click");
            bool play = true;
            if (!house && !owned) { Buy(song); play = MusicLibrary.IsOwned(song.id); if (play) boughtAt = Time.unscaledTime; }
            if (play)
            {
                if (house) Pick(null); else Pick(song.id);
                dropAt = Time.unscaledTime; dropFrom = chosen;
            }
        }
        // a record flying from the shelf to the gramophone, a held pose at a time
        if (landing)
        {
            int lp = Mathf.FloorToInt((Time.unscaledTime - dropAt) * StopMotion.Pose);
            float t = (lp + 1) / 3f;
            var disc = new Rect(Mathf.Lerp(dropFrom.center.x, platter.center.x, t) - Mathf.Lerp(dropFrom.width * 0.7f, platter.width, t) * 0.5f,
                                Mathf.Lerp(dropFrom.y, platter.center.y, t) - Mathf.Lerp(dropFrom.width * 0.7f, platter.height, t) * 0.5f - (1f - t) * 40f,
                                Mathf.Lerp(dropFrom.width * 0.7f, platter.width, t), Mathf.Lerp(dropFrom.width * 0.7f, platter.height, t));
            Texture rec = ArtLibrary.RecordFrame(false);
            if (rec != null) GUI.DrawTexture(disc, rec, ScaleMode.StretchToFill, true);
        }
        if (Time.unscaledTime - boughtAt < 0.6f && chosen.width > 0f) Sparkles(chosen);
        if (message != "") GUI.Label(new Rect(W * 0.1f, H * 0.095f, W * 0.8f, 30f), message, noteStyle);
    }

    // one record's sleeve on the shelf: its colour, the record peeking out, the name and style written on it
    void Sleeve(Rect r, int slot, System.Collections.Generic.IReadOnlyList<MusicLibrary.Song> songs, string picked, bool chosen)
    {
        Color c0 = GUI.color; GUI.color = SleeveColour(slot) * (chosen ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f));
        GUI.Box(r, GUIContent.none, stripStyle);
        GUI.color = c0;
        Texture rec = ArtLibrary.RecordFrame(false);
        var disc = new Rect(r.center.x - r.width * 0.36f, r.y - r.width * 0.2f, r.width * 0.72f, r.width * 0.72f);
        bool onGram = slot == 0 ? picked == null : songs[slot - 1].id == picked;
        if (rec != null && !onGram) { GUI.DrawTexture(disc, rec, ScaleMode.ScaleToFit, true); if (slot == 0) Coin(disc); }
        string title = slot == 0 ? Loc.T("menu.oinky_oinky") : null, style = "";
        if (slot > 0) Split(songs[slot - 1].title, out title, out style);
        var tr = new Rect(r.x + 8f, r.y + r.height * 0.52f, r.width - 16f, r.height * 0.26f);
        sleeveTitle.wordWrap = false;
        for (sleeveTitle.fontSize = 22; sleeveTitle.fontSize > 12 && sleeveTitle.CalcSize(new GUIContent(title)).x > tr.width; sleeveTitle.fontSize--) { }
        GUI.Label(tr, title, sleeveTitle);
        if (style != "") GUI.Label(new Rect(r.x + 6f, r.y + r.height * 0.76f, r.width - 12f, r.height * 0.2f), style, sleeveNote);
    }

    // felt notes drifting out of the gramophone's horn while the record plays
    void Notes(Rect g)
    {
        if (noteArt == null) { Sprite n = ArtLibrary.Get("Music/Icon_Note"); noteArt = n != null ? n.texture : Texture2D.blackTexture; }
        if (noteArt == Texture2D.blackTexture) return;
        int beat = Mathf.FloorToInt(Time.unscaledTime * StopMotion.Pose);
        Color was = GUI.color;
        var mouth = new Vector2(g.x + g.width * 0.22f, g.y + g.height * 0.2f);
        for (int i = 0; i < 3; i++)
        {
            int t = (beat + i * 5) % 15;
            float k = t / 15f;
            float x = mouth.x - k * g.width * 0.45f + (t % 2 == 0 ? 4f : -4f), y = mouth.y - k * g.height * 0.25f;
            GUI.color = new Color(1f, 0.84f, 0.42f, 1f - k);
            float sz = g.width * 0.13f;
            GUI.DrawTexture(new Rect(x - sz * 0.5f, y - sz * 0.5f, sz, sz), noteArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    // walk to the next / previous record along the shelf (the house record first); past a page's end, the next page
    void Flip(int dir, int count)
    {
        int slot = Mathf.Clamp(keyRow + 1 + dir, 0, count - 1);
        if (slot == keyRow + 1) return;
        keyRow = slot - 1;
        flipAt = Time.unscaledTime; flipDir = dir;
        Sfx.Ui("ui_click");
    }

    void Arrow(Rect r, float angle, string key, int count, int dir)
    {
        if (chevronArt != Texture2D.blackTexture)
        {
            // the paper chevron points left as drawn; the right one is the same picture mirrored
            Color was = GUI.color; GUI.color = Gold;
            GUI.DrawTextureWithTexCoords(r, chevronArt, angle > 90f ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f), true);
            GUI.color = was;
        }
        KeyCaps.Draw(new Rect(r.x - 20f, r.yMax + 6f, r.width + 40f, 40f), key, keyStyle);
        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Flip(dir, count);
    }

    // the house record's label: a gold coin in the middle of the record (squashed with it on the platter)
    void Coin(Rect record)
    {
        if (coinArt == null) { Sprite c = ArtLibrary.Get("Objects/Coin"); coinArt = c != null ? c.texture : Texture2D.blackTexture; }
        if (coinArt == Texture2D.blackTexture) return;
        GUI.DrawTexture(new Rect(record.center.x - record.width * 0.17f, record.center.y - record.height * 0.17f, record.width * 0.34f, record.height * 0.34f), coinArt, ScaleMode.StretchToFill, true);
    }
    Texture coinArt;

    // each record has its own sleeve colour, from a small warm paper palette
    static Color SleeveColour(int slot)
    {
        Color[] palette = { new Color(0.98f, 0.95f, 0.88f), new Color(0.98f, 0.82f, 0.7f), new Color(0.84f, 0.9f, 0.98f),
                            new Color(0.96f, 0.86f, 0.55f), new Color(0.86f, 0.95f, 0.8f), new Color(0.95f, 0.8f, 0.88f) };
        return palette[((slot % palette.Length) + palette.Length) % palette.Length];
    }

    void Sparkles(Rect r)
    {
        if (sparkleArt == null) { Sprite sp = ArtLibrary.Get("Fx/Sparkle"); sparkleArt = sp != null ? sp.texture : Texture2D.blackTexture; }
        if (sparkleArt == Texture2D.blackTexture) return;
        int pose = Mathf.FloorToInt((Time.unscaledTime - boughtAt) * StopMotion.Pose);
        Color was = GUI.color; GUI.color = new Color(1f, 0.85f, 0.35f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad, d = 60f + pose * 22f;
            GUI.DrawTexture(new Rect(r.center.x + Mathf.Cos(a) * d - 16f, r.center.y + Mathf.Sin(a) * d - 16f, 32f, 32f), sparkleArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    Texture gramophoneArt, noteArt, chevronArt, crateArt, sparkleArt, cabinetArt;
    float flipAt = -10f, dropAt = -10f, boughtAt = -10f; int flipDir = 1;
    bool opened;
    Rect dropFrom;
    GUIStyle sleeveTitle, sleeveNote, sleevePrice, keyStyle;
}
