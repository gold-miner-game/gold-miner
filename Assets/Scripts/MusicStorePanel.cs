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

    Texture cabinetArt;   // art: the record cabinet the songs stand in

    void OnGUI()
    {
        ScreenFrame.BeginGUI();
        GUI.depth = -10;
        if (cardStyle == null) Styles();

        // art: a shop like the item store (PaperShop): the felt bar with the wallet and Leave, and the record
        // cabinet (Art/Store/CabinetRecords) with the radio and every song standing on its shelf and ledge as
        // records, each with its price under it; a paper strip below says what the chosen one is and does
        if (cabinetArt == null) { Sprite c = ArtLibrary.Get("Store/CabinetRecords"); cabinetArt = c != null ? c.texture : Texture2D.blackTexture; }
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        Rect cab = PaperShop.Frame(node != null ? node.displayName : Loc.T("music.music_store"),
            wallet != null ? wallet.WalletLabel() : "$0", cabinetArt != Texture2D.blackTexture ? cabinetArt : null, out bool leave, 0.4f, 0.6f);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;

        string picked = MusicLibrary.SelectedId;
        SoundDirector.Song now = SoundDirector.NowPlaying;
        var songs = MusicLibrary.Songs;
        int goods = songs.Count + 1;                        // the radio, then the songs
        int perRow = Mathf.Max(3, Mathf.CeilToInt(goods / 2f));

        // Keyboard twins of the clicks: Esc leave; arrows / WASD pick a record (Left / Right along a shelf,
        // Up / Down between the shelf and the ledge); Enter / E its Pick / Buy; Q / R back / next on the radio
        bool rowAction = false;
        int slot = keyRow + 1;
        if (Time.unscaledTime - openedAt < 0.2f) { }
        else if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
        else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A)) slot = Mathf.Max(0, slot - 1);
        else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D)) slot = Mathf.Min(goods - 1, slot + 1);
        else if (KeyHotkeys.Pressed(KeyCode.UpArrow, KeyCode.W)) slot = slot >= perRow ? slot - perRow : slot;
        else if (KeyHotkeys.Pressed(KeyCode.DownArrow, KeyCode.S)) slot = Mathf.Min(goods - 1, slot + perRow);
        else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) rowAction = true;
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.Q)) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.R)) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
        keyRow = Mathf.Clamp(slot - 1, -1, songs.Count - 1);

        // the goods: the radio first (the clear way back to the game's own music), then a record per song
        float size = cab.height * (perRow > 4 ? 0.16f : 0.2f);   // small enough that a shelf's prices clear the records on the ledge below
        for (int g = 0; g < goods; g++)
        {
            int row = g / perRow, col = g % perRow;
            int inRow = Mathf.Min(perRow, goods - row * perRow);
            Rect good = PaperShop.Spot(cab, row, col, perRow, size);
            if (inRow < perRow) { float shift = (perRow - inRow) * 0.5f * (cab.width * (PaperShop.InsideRight - PaperShop.InsideLeft) / perRow); good.x += shift; }
            bool chosen = g == keyRow + 1;
            if (chosen) good.y -= 8f;                       // the chosen record lifts off the shelf
            string under;
            if (g == 0)
            {
                if (radioArt != null) GUI.DrawTexture(good, radioArt, ScaleMode.ScaleToFit, true);
                under = picked == null ? Loc.T("music.playing") : Loc.T("music.radio");
            }
            else
            {
                MusicLibrary.Song song = songs[g - 1];
                bool owned = MusicLibrary.IsOwned(song.id);
                bool hearing = now != null && now.file == song.id;
                Texture rec = ArtLibrary.RecordFrame(hearing);
                if (rec != null) GUI.DrawTexture(good, rec, ScaleMode.ScaleToFit, true);
                if (owned && picked == song.id && starArt != null)
                    GUI.DrawTexture(new Rect(good.xMax - 26f, good.y - 4f, 28f, 28f), starArt, ScaleMode.ScaleToFit, true);
                under = owned ? Loc.T("music.owned") : song.price <= 0 ? Loc.T("music.free") : "$" + song.price.ToString("N0");
            }
            if (GUI.Button(good, GUIContent.none, GUIStyle.none)) { keyRow = g - 1; Sfx.Ui("ui_click"); }
            if (chosen) PaperShop.Mark(good);
            PaperShop.Price(good, under, chosen ? 12f : 4f, perRow > 4 ? 16 : 22);   // a full shelf: smaller prices, so they never touch
        }

        Gramophone(cab, songs, now, picked);

        // the chosen record: a paper strip under the cabinet with its title, style and what you can do
        var strip = new Rect(cab.center.x - 340f, cab.yMax + 16f, 680f, 70f);
        GUI.Box(strip, GUIContent.none, stripStyle);
        if (keyRow < 0)
        {
            GUI.Label(new Rect(strip.x + 24f, strip.y, 300f, strip.height), Loc.T("music.radio"), rowStyle);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && picked == null && SoundDirector.CanSkip;
            if (SoundPanel.ArrowButton(new Rect(strip.xMax - 380f, strip.y + 10f, 60f, 50f), backArt, "<<")) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
            if (SoundPanel.ArrowButton(new Rect(strip.xMax - 312f, strip.y + 10f, 60f, 50f), nextArt, ">>")) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
            GUI.enabled = wasEnabled;
            if (picked != null && (KeyCaps.Button(new Rect(strip.xMax - 236f, strip.y + 10f, 220f, 50f), Loc.T("music.pick") + " [Enter]") || rowAction))
            { Sfx.Ui("ui_click"); Pick(null); }
        }
        else
        {
            MusicLibrary.Song song = songs[keyRow];
            bool owned = MusicLibrary.IsOwned(song.id);
            bool free = song.price <= 0;
            bool isPick = owned && picked == song.id;
            bool hearing = now != null && now.file == song.id;
            Split(song.title, out string title, out string style);
            Rect titleRect = new Rect(strip.x + 24f, strip.y + 6f, 400f, 32f);
            GUI.Label(titleRect, title, FitLabel(rowStyle, title, titleRect));
            Rect detailRect = new Rect(strip.x + 25f, strip.y + 38f, 400f, 24f);
            string detail = style + (hearing ? "   ·   " + Loc.T("music.playing") : isPick ? "   ·   " + Loc.T("music.picked") : "");
            GUI.Label(detailRect, detail, FitLabel(styleStyle, detail, detailRect));
            string action = isPick ? null : !owned && !free ? Loc.T("music.buy") : Loc.T("music.pick");
            System.Action act = () =>
            {
                if (owned) Pick(song.id);
                else if (free) { Buy(song); if (MusicLibrary.IsOwned(song.id)) Pick(song.id); }   // a free song: taken and picked in one click (Buy's message stays if it failed)
                else Buy(song);
            };
            if (action != null && (KeyCaps.Button(new Rect(strip.xMax - 236f, strip.y + 10f, 220f, 50f), action + " [Enter]") || rowAction))
            { Sfx.Ui("ui_click"); act(); }
        }
        if (songs.Count == 0) GUI.Label(new Rect(W * 0.2f, cab.center.y, W * 0.6f, 30f), Loc.T("music.no_songs_for_sale_yet"), noteStyle);
        if (message != "") GUI.Label(new Rect(W * 0.2f, cab.y - 40f, W * 0.6f, 32f), message, noteStyle);
        GUI.Label(new Rect(0f, H - 30f, W, 24f), Loc.T("music.up_down_pick_enter_e_pick_or"), noteStyle);
    }

    // art: the paper gramophone beside the cabinet. The record you are looking at turns on it (a held notch per
    // stop-motion beat), and while what you look at is what you hear, felt notes drift up out of its horn
    void Gramophone(Rect cab, System.Collections.Generic.IReadOnlyList<MusicLibrary.Song> songs, SoundDirector.Song now, string picked)
    {
        if (gramophoneArt == null) { Sprite gs = ArtLibrary.Get("Store/Gramophone"); gramophoneArt = gs != null ? gs.texture : Texture2D.blackTexture; }
        if (noteArt == null) { Sprite n = ArtLibrary.Get("Music/Icon_Note"); noteArt = n != null ? n.texture : Texture2D.blackTexture; }
        if (gramophoneArt == Texture2D.blackTexture) return;
        float gh = cab.height * 0.78f, gw = gh * gramophoneArt.width / gramophoneArt.height;
        var g = new Rect(cab.xMax + 20f, cab.yMax - gh, gw, gh);
        GUI.DrawTexture(g, gramophoneArt, ScaleMode.ScaleToFit, true);
        bool hearing = keyRow < 0 ? picked == null : now != null && keyRow < songs.Count && now.file == songs[keyRow].id;
        // the record on the platter, seen from the front: a flat disc
        Texture rec = ArtLibrary.RecordFrame(true);
        if (rec != null)
        {
            var platter = new Rect(g.x + g.width * 0.38f, g.y + g.height * 0.66f, g.width * 0.5f, g.height * 0.08f);
            GUI.DrawTexture(platter, rec, ScaleMode.StretchToFill, true);
        }
        if (!hearing || noteArt == Texture2D.blackTexture) return;
        int beat = Mathf.FloorToInt(Time.unscaledTime * StopMotion.Pose);
        Color was = GUI.color;
        for (int i = 0; i < 3; i++)
        {
            int t = (beat + i * 5) % 15;                     // each note rises from the horn, drifts and fades
            float k = t / 15f;
            var mouth = new Vector2(g.x + g.width * 0.22f, g.y + g.height * 0.22f);
            float x = mouth.x - k * g.width * 0.5f + (t % 2 == 0 ? 4f : -4f), y = mouth.y - k * g.height * 0.45f;
            GUI.color = new Color(1f, 0.84f, 0.42f, 1f - k);
            float s = g.width * 0.16f;
            GUI.DrawTexture(new Rect(x - s * 0.5f, y - s * 0.5f, s, s), noteArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }
    Texture gramophoneArt, noteArt;

    // The keyboard's row: a gold bar down its left edge
    static void KeyMark(Rect r)
    {
        Color was = GUI.color;
        GUI.color = new Color(1f, 0.84f, 0.42f);
        GUI.DrawTexture(new Rect(r.x - 2f, r.y + 4f, 6f, r.height - 8f), Texture2D.whiteTexture);
        GUI.color = was;
    }

    // The radio has track controls in place of the song rows' price and stamps.
    void RadioStrip(Rect r, bool selected)
    {
        GUI.Box(r, GUIContent.none, stripStyle);
        if (radioArt != null)
            GUI.DrawTexture(new Rect(r.x + 8f, r.y + 5f, r.height - 10f, r.height - 10f), radioArt, ScaleMode.ScaleToFit, true);

        float controlsX = r.xMax - 126f - (selected ? 0f : 126f);
        float tx = r.x + r.height + 6f;
        float textW = controlsX - tx - 10f;
        GUI.Label(new Rect(tx, r.y, textW, r.height), Loc.T("music.radio"), rowStyle);

        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && selected && SoundDirector.CanSkip;
        if (SoundPanel.ArrowButton(new Rect(controlsX, r.y + 9f, 54f, r.height - 18f), backArt, "<<"))
        {
            SoundDirector.PreviousSong();
            Sfx.Ui("ui_click");
        }
        if (SoundPanel.ArrowButton(new Rect(controlsX + 60f, r.y + 9f, 54f, r.height - 18f), nextArt, ">>"))
        {
            SoundDirector.NextSong();
            Sfx.Ui("ui_click");
        }
        GUI.enabled = wasEnabled;
        if (!selected && Button(new Rect(r.xMax - 126f, r.y + 9f, 120f, r.height - 18f), Loc.T("music.pick"))) Pick(null);
    }

    // One paper strip: art, title over style, the Playing / picked stamps, price, the action button
    void Strip(Rect r, Texture art, bool spinning, string title, string style, string price, bool isPick, bool hearing,
               string action, System.Action onClick)
    {
        GUI.Box(r, GUIContent.none, stripStyle);
        if (art != null)
        {
            // the store freezes time, so the record turns on real time, a held notch per stop-motion pose
            Texture shown = art == recordArt ? ArtLibrary.RecordFrame(spinning) : art;
            if (shown != null) GUI.DrawTexture(new Rect(r.x + 8f, r.y + 5f, r.height - 10f, r.height - 10f), shown, ScaleMode.ScaleToFit, true);
        }
        float tx = r.x + r.height + 6f;
        float right = r.xMax - 132f;                     // the button's column
        const float priceW = 120f, stampW = 116f;
        float textW = right - priceW - (isPick || hearing ? stampW : 0f) - tx - 8f;
        Rect titleRect = new Rect(tx, r.y + 4f, textW, style != "" ? 34f : r.height - 8f);
        GUI.Label(titleRect, title, FitLabel(rowStyle, title, titleRect));
        if (style != "")
        {
            Rect styleRect = new Rect(tx + 1f, r.y + 40f, textW - 1f, 26f);
            GUI.Label(styleRect, style, FitLabel(styleStyle, style, styleRect));
        }

        // the stamps: what you hear, and what you picked
        var stamp = new Rect(right - priceW - stampW, r.y, stampW, r.height);
        if (isPick && starArt != null) GUI.DrawTexture(new Rect(stamp.center.x - 15f, r.y + 4f, 30f, 30f), starArt, ScaleMode.ScaleToFit, true);
        Rect stampRect = new Rect(stamp.x, isPick ? r.y + 39f : r.y, stampW, isPick ? 28f : r.height);
        string stampText = hearing ? Loc.T("music.playing") : isPick ? Loc.T("music.picked") : null;
        if (stampText != null) GUI.Label(stampRect, stampText, FitLabel(stampStyle, stampText, stampRect));

        Rect priceRect = new Rect(right - priceW, r.y, priceW - 10f, r.height);
        if (price != "") GUI.Label(priceRect, price, FitLabel(priceStyle, price, priceRect));
        if (action != null && Button(new Rect(right + 6f, r.y + 9f, 120f, r.height - 18f), action)) onClick();
    }
}
