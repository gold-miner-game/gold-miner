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
        priceKey = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        priceKey.normal.textColor = Gold;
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

        // art: a record shop. The shop's shelf sells; your records live in your crate by the gramophone.
        //   - the record cabinet (Art/Store/CabinetRecords) holds only records for sale, three at a time, each sleeve
        //     with its name and price; [A] / [D] browse and turn to the next three (page dots say how many more).
        //     The chosen one carries [Enter]: buy it (a click on it too). A bought record leaves the shelf: it goes
        //     onto the gramophone and from then on lives in your crate
        //   - your crate (the house record, the game's own songs with a gold coin label, and all you bought), one
        //     sleeve up front; [A] / [D] flip it, [Enter] plays that record. [W] / [S] move between shelf and crate
        //   - the gramophone plays like a real one: the arm lifts off what is playing, the record comes out of its
        //     sleeve and is laid on the turntable, it spins, the arm swings over and the needle drops on the
        //     record's edge; only then does the song start (Pick) and notes drift from the horn. [Q] / [R] skip
        //     the house record's tracks
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        if (cabinetArt == null) { Sprite c = ArtLibrary.Get("Store/CabinetRecords"); cabinetArt = c != null ? c.texture : Texture2D.blackTexture; }
        Rect cab = PaperShop.Frame(node != null ? node.displayName : Loc.T("music.music_store"),
            wallet != null ? wallet.WalletLabel() : "$0", cabinetArt != Texture2D.blackTexture ? cabinetArt : null, out bool leave, 0.34f, 0.56f);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        string picked = MusicLibrary.SelectedId;
        SoundDirector.Song now = SoundDirector.NowPlaying;
        var songs = MusicLibrary.Songs;

        // the shop's stock and your collection ("" is the house record)
        var stock = new System.Collections.Generic.List<MusicLibrary.Song>();
        var mine = new System.Collections.Generic.List<string> { "" };
        foreach (MusicLibrary.Song song0 in songs) { if (MusicLibrary.IsOwned(song0.id)) mine.Add(song0.id); else stock.Add(song0); }
        if (!opened) { opened = true; onShelf = stock.Count > 0; crateAt = Mathf.Max(0, mine.IndexOf(picked ?? "")); }
        if (stock.Count == 0) onShelf = false;
        shelfAt = Mathf.Clamp(shelfAt, 0, Mathf.Max(0, stock.Count - 1));
        crateAt = Mathf.Clamp(crateAt, 0, mine.Count - 1);

        bool enter = false;
        if (Time.unscaledTime - openedAt < 0.2f) { }
        else if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
        else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A)) Step(-1, stock.Count, mine.Count);
        else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D)) Step(1, stock.Count, mine.Count);
        else if (KeyHotkeys.Pressed(KeyCode.UpArrow, KeyCode.W, KeyCode.DownArrow, KeyCode.S)) { if (stock.Count > 0) { onShelf = !onShelf; Sfx.Ui("ui_click"); } }
        else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) enter = true;
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.Q)) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.R)) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }

        // the gramophone, beside the shop's cabinet
        if (gramophoneArt == null) { Sprite gs = ArtLibrary.Get("Store/Gramophone"); gramophoneArt = gs != null ? gs.texture : Texture2D.blackTexture; }
        float gh = H * 0.5f, gw = gh * Mathf.Max(1, gramophoneArt.width) / Mathf.Max(1, gramophoneArt.height);
        var g = new Rect(cab.xMax + 66f, cab.yMax - gh, gw, gh);
        if (gramophoneArt != Texture2D.blackTexture) GUI.DrawTexture(g, gramophoneArt, ScaleMode.ScaleToFit, true);
        var platter = new Rect(g.x + g.width * 0.28f, g.y + g.height * 0.668f, g.width * 0.55f, g.height * 0.055f);

        // the play sequence
        int seq = playAt < 0f ? -1 : Mathf.FloorToInt((Time.unscaledTime - playAt) * StopMotion.Pose);
        const int Lift = 2, Land = 6, Swing = 8, Drop = 9;
        if (seq < 0) seqHeard = -1;   // sound
        else if (seq >= Land && seqHeard < Land) { seqHeard = Land; Sfx.Ui("record_lay"); }   // sound
        if (seq >= Drop - 1 && seqHeard < Drop - 1) { seqHeard = Drop - 1; Sfx.Ui("needle_drop"); }   // sound
        if (seq >= Drop && pendingPick != null) { string id = pendingPick == "" ? null : pendingPick; pendingPick = null; Pick(id); }
        if (seq >= Drop + 1) playAt = -1f;
        bool busy = seq >= 0 && seq < Drop;
        string onTable = busy ? (seq >= Land ? newRecord : seq >= Lift ? null : oldRecord) : (picked ?? "");
        bool spinning = !busy ? now != null : seq >= Land;
        if (onTable != null)
        {
            Texture spin = ArtLibrary.RecordFrame(spinning);
            if (spin != null) GUI.DrawTexture(platter, spin, ScaleMode.StretchToFill, true);
            if (onTable == "") Coin(platter);
        }
        float down = !busy ? (now != null ? 1f : 0f) : seq < Lift ? 1f - (seq + 1) / (float)Lift : seq < Land ? 0f : seq < Swing ? (seq - Land + 1) / (float)(Swing - Land + 1) : 1f;
        Tonearm(g, platter, down, busy && seq == Drop - 1);
        if (!busy && now != null && SoundDirector.PreviewPlaying == null) Notes(g);   // while a sample plays the notes come from its record
        if (picked == null && SoundDirector.CanSkip && !busy) KeyCaps.Draw(new Rect(g.x, g.y - 6f, g.width, 40f), "[Q] [R]", keyStyle);

        // the shop's shelf: records for sale, three at a time
        const int PerPage = 3;
        int pose = Mathf.FloorToInt((Time.unscaledTime - flipAt) * StopMotion.Pose);
        float size = cab.height * 0.4f;
        Rect chosenShelf = default;
        bool clickedShelf = false;
        int page = shelfAt / PerPage, pages = Mathf.Max(1, (stock.Count + PerPage - 1) / PerPage);
        string hovered = null;   // sound: the record under the mouse (its listening sample)
        for (int i = 0; i < PerPage; i++)
        {
            int k = page * PerPage + i;
            if (k >= stock.Count) break;
            Rect sleeve = PaperShop.Spot(cab, 0, i, PerPage, size);
            bool isChosen = onShelf && k == shelfAt;
            if (isChosen) { sleeve.y -= pose < 2 ? 14f : 10f; chosenShelf = sleeve; }
            if (busy && newRecord == stock[k].id && seq >= Lift) { }   // out of its sleeve, on its way
            Sleeve(sleeve, stock[k].id, stock[k].title, isChosen, busy && newRecord == stock[k].id && seq >= Lift);
            if (sleeve.Contains(Event.current.mousePosition)) hovered = stock[k].id;   // sound
            if (GUI.Button(sleeve, GUIContent.none, GUIStyle.none)) { if (isChosen) clickedShelf = true; else { onShelf = true; shelfAt = k; flipAt = Time.unscaledTime; Sfx.Ui("ui_click"); } }
            if (isChosen) PaperShop.Mark(sleeve);
            string price = stock[k].price <= 0 ? Loc.T("music.free") : "$" + stock[k].price.ToString("N0");
            if (isChosen) KeyCaps.Draw(new Rect(sleeve.center.x - 120f, sleeve.yMax + 10f, 240f, 40f), price + " [Enter]", priceKey);
            else PaperShop.Price(sleeve, price, 4f, 22);
        }
        // sound: a record for sale that stays in focus (hovered, else chosen on the shelf) plays a sample of its song
        SoundDirector.Preview(busy || stock.Count == 0 ? null : hovered ?? (onShelf ? stock[Mathf.Clamp(shelfAt, 0, stock.Count - 1)].id : null));
        if (stock.Count == 0 && songs.Count > 0) GUI.Label(new Rect(cab.x, cab.y + cab.height * 0.35f, cab.width, 40f), Loc.T("music.owned"), sleevePrice);
        if (chevronArt == null) { Sprite ch = ArtLibrary.Get("Fx/Chevron"); chevronArt = ch != null ? ch.texture : Texture2D.blackTexture; }
        if (onShelf && shelfAt > 0) Arrow(new Rect(cab.x - 82f, cab.center.y - 34f, 68f, 68f), false, "[A]", stock.Count, mine.Count, -1);
        if (onShelf && shelfAt < stock.Count - 1) Arrow(new Rect(cab.xMax + 4f, cab.center.y - 34f, 60f, 60f), true, "[D]", stock.Count, mine.Count, 1);
        for (int p2 = 0; p2 < pages && pages > 1; p2++)
        {
            Color was = GUI.color; GUI.color = p2 == page ? Gold : new Color(0.6f, 0.5f, 0.38f);
            GUI.DrawTexture(new Rect(cab.center.x - pages * 11f + p2 * 22f, cab.yMax + 10f, 12f, 12f), Texture2D.whiteTexture);
            GUI.color = was;
        }

        // your records: ALL of them at once on a plank along the bottom (nothing new to read there, so no burden):
        // the house record first, then every record you bought. The one in focus lifts and carries [Enter]; the
        // one on the gramophone has an empty sleeve and "Playing" under it
        bool clickedMine = false;
        float sz = Mathf.Min(96f, (W - 80f) / Mathf.Max(1, mine.Count) - 8f), gap = sz + 8f;
        float ledge = H * 0.965f, left = W * 0.5f - gap * mine.Count * 0.5f + 4f;
        if (plankArt == null) { Sprite pl = ArtLibrary.Get("Props/Plank"); plankArt = pl != null ? pl.texture : Texture2D.blackTexture; }
        var plank = new Rect(left - 30f, ledge - 8f, gap * mine.Count + 52f, 34f);
        if (plankArt != Texture2D.blackTexture) GUI.DrawTexture(plank, plankArt, ScaleMode.StretchToFill, true);
        else { Color was = GUI.color; GUI.color = new Color(0.42f, 0.3f, 0.2f); GUI.DrawTexture(plank, Texture2D.whiteTexture); GUI.color = was; }
        Rect focusMine = default;
        string pickedMine = null;
        for (int i = 0; i < mine.Count; i++)
        {
            string id = mine[i];
            bool isFocus = !onShelf && i == crateAt;
            var r = new Rect(left + i * gap, ledge - sz - (isFocus ? 12f : 0f), sz, sz);
            bool onGram = busy ? newRecord == id && seq >= Lift : id == (picked ?? "") || onTable == id;
            string title = id == "" ? Loc.T("menu.oinky_oinky") : (MusicLibrary.Find(id) != null ? MusicLibrary.Find(id).title : id);
            Sleeve(r, id, title, isFocus || onShelf, onGram, true);
            if (isFocus) { PaperShop.Mark(r); focusMine = r; pickedMine = id; }
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                if (isFocus) clickedMine = true;
                else { onShelf = false; crateAt = i; flipAt = Time.unscaledTime; Sfx.Ui("ui_click"); }
            }
            if (id == (picked ?? "") && !busy) GUI.Label(new Rect(r.x - 20f, r.y - 30f, r.width + 40f, 28f), Loc.T("music.playing"), priceKey);
        }
        if (focusMine.width > 0f && pickedMine != (picked ?? ""))
            KeyCaps.Draw(new Rect(focusMine.center.x - 100f, focusMine.y - 46f, 200f, 40f), Loc.T("music.pick") + " [Enter]", priceKey);
        // moving between the shop's shelf and your records
        if (stock.Count > 0) KeyCaps.Draw(new Rect(plank.xMax + 4f, ledge - 52f, 70f, 40f), onShelf ? "[S]" : "[W]", keyStyle);
        bool frontPlaying = pickedMine == null || pickedMine == (picked ?? "");
        string front = pickedMine ?? "";
        var cs = focusMine;
        bool clickedCrate = clickedMine;

        // Enter / a click on the chosen record: buy it from the shelf (then it plays), or play it from your crate
        if ((enter || clickedShelf || clickedCrate) && playAt < 0f)
        {
            if (onShelf && stock.Count > 0)
            {
                MusicLibrary.Song song = stock[shelfAt];
                Sfx.Ui("ui_click");
                Buy(song);
                if (MusicLibrary.IsOwned(song.id))
                {
                    boughtAt = Time.unscaledTime; boughtFrom = chosenShelf;
                    oldRecord = picked ?? ""; newRecord = song.id; pendingPick = song.id;
                    playAt = Time.unscaledTime; playFrom = chosenShelf;
                }
            }
            else if (!frontPlaying)
            {
                Sfx.Ui("ui_click");
                oldRecord = picked ?? ""; newRecord = front; pendingPick = front;
                playAt = Time.unscaledTime; playFrom = cs;
            }
        }
        // the record on its way: up out of its sleeve, carried over, laid flat on the turntable
        if (busy && seq >= Lift && seq < Land)
        {
            int k = seq - Lift;
            float t = k / 3f;
            var from = new Rect(playFrom.center.x - playFrom.width * 0.36f, playFrom.y - playFrom.width * 0.2f - (k == 0 ? 26f : 0f), playFrom.width * 0.72f, playFrom.width * 0.72f);
            float flat = Mathf.Lerp(1f, platter.height / platter.width, t);
            float w2 = Mathf.Lerp(from.width, platter.width, t);
            var disc = new Rect(Mathf.Lerp(from.center.x, platter.center.x, t) - w2 * 0.5f,
                                Mathf.Lerp(from.center.y, platter.center.y, t) - w2 * flat * 0.5f - Mathf.Sin(t * Mathf.PI) * 50f, w2, w2 * flat);
            Texture rec = ArtLibrary.RecordFrame(false);
            if (rec != null) GUI.DrawTexture(disc, rec, ScaleMode.StretchToFill, true);
            if (newRecord == "") Coin(disc);
        }
        if (Time.unscaledTime - boughtAt < 0.6f && boughtFrom.width > 0f) Sparkles(boughtFrom);
        if (message != "") GUI.Label(new Rect(W * 0.1f, H * 0.095f, W * 0.8f, 30f), message, noteStyle);
    }

    // one record's sleeve: its colour, the record peeking out (unless it's out on its way), the name and style
    void Sleeve(Rect r, string id, string fullTitle, bool chosen, bool recordOut, bool small = false)
    {
        Color c0 = GUI.color; GUI.color = SleeveColour(id) * (chosen ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f));
        GUI.Box(r, GUIContent.none, stripStyle);
        GUI.color = c0;
        // the record whose sample is playing (SoundDirector.PreviewPlaying) comes further out of its sleeve, turns,
        // and puffs a few felt notes, so you can see which one you are hearing
        bool sampling = id != "" && !recordOut && SoundDirector.PreviewPlaying == id;
        Texture rec = ArtLibrary.RecordFrame(sampling);
        var disc = new Rect(r.center.x - r.width * 0.36f, r.y - r.width * (sampling ? 0.34f : 0.2f), r.width * 0.72f, r.width * 0.72f);
        if (rec != null && !recordOut) { GUI.DrawTexture(disc, rec, ScaleMode.ScaleToFit, true); if (id == "") Coin(disc); }
        if (sampling) SampleNotes(disc);
        string title = fullTitle, style = "";
        if (id != "") Split(fullTitle, out title, out style);
        var tr = new Rect(r.x + 6f, r.y + r.height * 0.52f, r.width - 12f, r.height * 0.26f);
        sleeveTitle.wordWrap = false;
        for (sleeveTitle.fontSize = small ? 18 : 22; sleeveTitle.fontSize > 11 && sleeveTitle.CalcSize(new GUIContent(title)).x > tr.width; sleeveTitle.fontSize--) { }
        GUI.Label(tr, title, sleeveTitle);
        if (style != "" && !small) GUI.Label(new Rect(r.x + 6f, r.y + r.height * 0.76f, r.width - 12f, r.height * 0.2f), style, sleeveNote);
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

    // felt notes rising out of a sampled record, one pose a beat: they wobble up and fade, leaning a little right
    void SampleNotes(Rect disc)
    {
        if (noteArt == null) { Sprite n = ArtLibrary.Get("Music/Icon_Note"); noteArt = n != null ? n.texture : Texture2D.blackTexture; }
        if (noteArt == Texture2D.blackTexture) return;
        int beat = Mathf.FloorToInt(Time.unscaledTime * StopMotion.Pose);
        Color was = GUI.color;
        for (int i = 0; i < 3; i++)
        {
            int t = (beat + i * 4) % 12;
            float k = t / 12f;
            float x = disc.center.x + (i - 1) * disc.width * 0.22f + k * disc.width * 0.18f + (t % 2 == 0 ? 3f : -3f);
            float y = disc.y + disc.height * 0.15f - k * disc.height * 0.75f;
            GUI.color = new Color(1f, 0.84f, 0.42f, 1f - k * k);
            float sz = disc.width * (0.32f + 0.06f * (t % 2));
            GUI.DrawTexture(new Rect(x - sz * 0.5f, y - sz * 0.5f, sz, sz), noteArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    // A / D: along the shelf (and on to the next page), or through your crate
    void Step(int dir, int stockCount, int mineCount)
    {
        if (onShelf) { int n = Mathf.Clamp(shelfAt + dir, 0, Mathf.Max(0, stockCount - 1)); if (n == shelfAt) return; shelfAt = n; }
        else { int n = Mathf.Clamp(crateAt + dir, 0, mineCount - 1); if (n == crateAt) return; crateAt = n; }
        flipAt = Time.unscaledTime; flipDir = dir;
        Sfx.Ui("ui_click");
    }

    void Arrow(Rect r, bool mirrored, string key, int stockCount, int mineCount, int dir)
    {
        if (chevronArt != Texture2D.blackTexture)
        {
            // the paper chevron points left as drawn; the right one is the same picture mirrored
            Color was = GUI.color; GUI.color = Gold;
            GUI.DrawTextureWithTexCoords(r, chevronArt, mirrored ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f), true);
            GUI.color = was;
        }
        if (key != "") KeyCaps.Draw(new Rect(r.x - 20f, r.yMax + 6f, r.width + 40f, 40f), key, keyStyle);
        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Step(dir, stockCount, mineCount);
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
    static Color SleeveColour(string id) => SleeveColour(string.IsNullOrEmpty(id) ? 0 : 1 + (id.GetHashCode() & 0x7fffffff) % 5);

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
    bool onShelf = true; int shelfAt, crateAt;   // art: browsing the shop's shelf, or your crate
    Rect boughtFrom;
    int seqHeard = -1;   // sound: the play sequence's beats already heard
    float playAt = -1f; Rect playFrom; string oldRecord, newRecord, pendingPick;   // art: the play sequence
    Texture armArt, plankArt; GUIStyle priceKey;

    // the tonearm: turns about its pivot at the gramophone's right; down = 1 rests the needle on the record's edge,
    // 0 parks it off to the side. bump: the needle's little drop onto the record
    void Tonearm(Rect g, Rect platter, float down, bool bump)
    {
        if (armArt == null) { Sprite a = ArtLibrary.Get("Store/Tonearm"); armArt = a != null ? a.texture : Texture2D.blackTexture; }
        if (armArt == Texture2D.blackTexture) return;
        // in the picture the pivot disc sits at (0.856, 0.41) and the needle tip at (0.152, 1.0)
        float aw = g.width * 0.5f, ah = aw * armArt.height / Mathf.Max(1f, armArt.width);
        var pivot = new Vector2(g.x + g.width * 0.88f, platter.center.y - ah * 0.59f + (bump ? -5f : 0f));
        var r = new Rect(pivot.x - aw * 0.856f, pivot.y - ah * 0.41f, aw, ah);
        // rotate in GUI space (not screen space), so it stays put under ScreenFrame's scale; parked = swung up off the record
        Matrix4x4 m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, Mathf.Lerp(42f, 0f, down)), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        GUI.DrawTexture(r, armArt, ScaleMode.ScaleToFit, true);
        GUI.matrix = m;
    }
    Rect dropFrom;
    GUIStyle sleeveTitle, sleeveNote, sleevePrice, keyStyle;
}
