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

        // art: a record shop where the gramophone does the work, one record in focus at a time (PaperShop's frame:
        // the mine floor, the felt bar with the wallet, the name and Leave). A crate holds the records; one sleeve
        // stands up in it, the next ones' edges peeking behind; [A] / [D] flip to the next. [Enter] on a record you
        // own takes it out of its sleeve onto the gramophone: it turns, notes puff from the horn, that song plays
        // (Pick). One you don't own shows its price and [Enter] buys it. The first sleeve is the house record, the
        // game's own songs (a gold coin on its label, the game's name on its sleeve): it plays on the gramophone
        // too, and [Q] / [R] skip to its previous / next track. Everything here is records: no radio.
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        PaperShop.Frame(node != null ? node.displayName : Loc.T("music.music_store"),
            wallet != null ? wallet.WalletLabel() : "$0", null, out bool leave);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        string picked = MusicLibrary.SelectedId;
        SoundDirector.Song now = SoundDirector.NowPlaying;
        var songs = MusicLibrary.Songs;
        int count = songs.Count + 1;                        // the house record, then the songs
        int slot = Mathf.Clamp(keyRow + 1, 0, count - 1);

        // keys: Esc leave; A / D (or arrows) flip; Enter / E play or buy; Q / R skip tracks on the house record
        bool enter = false;
        if (Time.unscaledTime - openedAt < 0.2f) { }
        else if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
        else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A, KeyCode.UpArrow, KeyCode.W)) Flip(-1, count);
        else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D, KeyCode.DownArrow, KeyCode.S)) Flip(1, count);
        else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) enter = true;
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.Q)) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        else if (picked == null && SoundDirector.CanSkip && KeyHotkeys.Pressed(KeyCode.R)) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
        slot = Mathf.Clamp(keyRow + 1, 0, count - 1);

        // the stage: the gramophone in the middle left, the record crate at the right
        if (gramophoneArt == null) { Sprite gs = ArtLibrary.Get("Store/Gramophone"); gramophoneArt = gs != null ? gs.texture : Texture2D.blackTexture; }
        float floor = H * 0.86f;
        float gh = H * 0.6f, gw = gh * Mathf.Max(1, gramophoneArt.width) / Mathf.Max(1, gramophoneArt.height);
        var gram = new Rect(W * 0.36f - gw * 0.5f, floor - gh, gw, gh);
        var platter = new Rect(gram.x + gram.width * 0.36f, gram.y + gram.height * 0.645f, gram.width * 0.52f, gram.height * 0.085f);
        var sleeve = new Rect(W * 0.735f - 130f, H * 0.2f, 260f, 260f);
        // the crate's front hides the sleeve's lower part: the record stands in it
        var crateR = new Rect(sleeve.center.x - 175f, sleeve.y + sleeve.height * 0.62f, 350f, floor - (sleeve.y + sleeve.height * 0.62f));

        // what turns on the gramophone: your picked record, or the house record when none is picked
        int onPlatter = -1;
        for (int i = 0; i < songs.Count; i++) if (songs[i].id == picked) onPlatter = i;
        bool landing = Time.unscaledTime - dropAt < 3f / StopMotion.Pose;
        bool house = picked == null || onPlatter < 0;
        bool playing = house ? now != null : now != null && now.file == songs[onPlatter].id;
        Gramophone(gram, platter, !landing, playing, house);

        // the record crate: the chosen sleeve standing in it, the next ones' edges behind
        Crate(crateR, sleeve, slot, count, songs, now, picked);

        // the chosen record's action, as a key cap on the crate's front
        string action = null;
        System.Action act = null;
        if (slot == 0)
        {
            if (picked != null) { action = Loc.T("music.pick"); act = () => { Pick(null); dropAt = Time.unscaledTime; dropFrom = sleeve; }; }
        }
        else
        {
            MusicLibrary.Song song = songs[slot - 1];
            bool owned = MusicLibrary.IsOwned(song.id);
            bool free = song.price <= 0;
            if (picked != song.id || !owned)
            {
                action = !owned && !free ? Loc.T("music.buy") + "  $" + song.price.ToString("N0") : Loc.T("music.pick");
                act = () =>
                {
                    if (owned) { Pick(song.id); dropAt = Time.unscaledTime; dropFrom = sleeve; }
                    else if (free) { Buy(song); if (MusicLibrary.IsOwned(song.id)) { Pick(song.id); dropAt = Time.unscaledTime; dropFrom = sleeve; } }
                    else { Buy(song); if (MusicLibrary.IsOwned(song.id)) boughtAt = Time.unscaledTime; }
                };
            }
        }
        if (action != null && (KeyCaps.Button(new Rect(crateR.center.x - 120f, crateR.y + crateR.height * 0.36f, 240f, 52f), action + " [Enter]") || enter))
        { Sfx.Ui("ui_click"); act(); }

        // a record flying from the sleeve onto the platter, a held pose at a time
        if (landing)
        {
            int pose = Mathf.FloorToInt((Time.unscaledTime - dropAt) * StopMotion.Pose);
            float t = (pose + 1) / 3f;
            var disc = new Rect(Mathf.Lerp(dropFrom.center.x, platter.center.x, t) - Mathf.Lerp(dropFrom.width * 0.8f, platter.width, t) * 0.5f,
                                Mathf.Lerp(dropFrom.center.y, platter.center.y, t) - Mathf.Lerp(dropFrom.height * 0.8f, platter.height, t) * 0.5f - (1f - t) * 30f,
                                Mathf.Lerp(dropFrom.width * 0.8f, platter.width, t), Mathf.Lerp(dropFrom.height * 0.8f, platter.height, t));
            Texture rec = ArtLibrary.RecordFrame(false);
            if (rec != null) GUI.DrawTexture(disc, rec, ScaleMode.StretchToFill, true);
        }
        if (Time.unscaledTime - boughtAt < 0.6f) Sparkles(sleeve);
        if (songs.Count == 0) GUI.Label(new Rect(W * 0.2f, H * 0.5f, W * 0.6f, 30f), Loc.T("music.no_songs_for_sale_yet"), noteStyle);
        if (message != "") GUI.Label(new Rect(W * 0.1f, H * 0.12f, W * 0.8f, 30f), message, noteStyle);
    }

    // flip the crate to the next / previous record (the radio first)
    void Flip(int dir, int count)
    {
        int slot = Mathf.Clamp(keyRow + 1 + dir, 0, count - 1);
        if (slot == keyRow + 1) return;
        keyRow = slot - 1;
        flipAt = Time.unscaledTime; flipDir = dir;
        Sfx.Ui("ui_click");
    }

    // the crate: the sleeve in focus standing up out of it (tilting as it flips in), two edges behind it, and
    // the paper chevrons with their keys; the radio's sleeve shows the radio and its skip keys
    void Crate(Rect crateR, Rect sleeve, int slot, int count, System.Collections.Generic.IReadOnlyList<MusicLibrary.Song> songs,
               SoundDirector.Song now, string picked)
    {
        // the next records' edges, behind
        for (int k = 2; k >= 1; k--)
        {
            if (slot + k >= count) continue;
            var edge = new Rect(sleeve.x + k * 14f, sleeve.y + k * 10f, sleeve.width, sleeve.height);
            Color was = GUI.color; GUI.color = SleeveColour(slot + k) * new Color(0.75f, 0.75f, 0.75f, 1f);
            GUI.Box(edge, GUIContent.none, stripStyle);
            GUI.color = was;
        }
        // the sleeve in focus, tilting in as it flips
        int pose = Mathf.FloorToInt((Time.unscaledTime - flipAt) * StopMotion.Pose);
        float tilt = pose == 0 ? -10f * flipDir : pose == 1 ? -4f * flipDir : 0f;
        float rise = pose == 0 ? 30f : pose == 1 ? 10f : 0f;
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(tilt, new Vector2(sleeve.center.x, sleeve.yMax));
        var r = new Rect(sleeve.x, sleeve.y + rise, sleeve.width, sleeve.height);
        Color c0 = GUI.color; GUI.color = SleeveColour(slot);
        GUI.Box(r, GUIContent.none, stripStyle);
        GUI.color = c0;
        if (slot == 0)
        {
            // the house record: the game's own songs, a gold coin on its label, peeking out of its sleeve
            Texture rec0 = ArtLibrary.RecordFrame(false);
            if (rec0 != null && picked != null) { GUI.DrawTexture(new Rect(r.center.x - 58f, r.y - 52f, 116f, 116f), rec0, ScaleMode.ScaleToFit, true); Coin(new Rect(r.center.x - 58f, r.y - 52f, 116f, 116f)); }
            GUI.Label(new Rect(r.x + 10f, r.y + 62f, r.width - 20f, 60f), Loc.T("menu.oinky_oinky"), sleeveTitle);
            if (picked == null) GUI.Label(new Rect(r.x + 10f, r.y + 10f, r.width - 20f, 40f), Loc.T("music.playing"), sleevePrice);
            if (picked == null && SoundDirector.CanSkip) KeyCaps.Draw(new Rect(r.x, r.y - 50f, r.width, 42f), "[Q] [R]", keyStyle);
        }
        else
        {
            MusicLibrary.Song song = songs[slot - 1];
            Split(song.title, out string title, out string style);
            // the record peeking out of its sleeve
            Texture rec = ArtLibrary.RecordFrame(false);
            if (rec != null && !(picked == song.id)) GUI.DrawTexture(new Rect(r.center.x - 58f, r.y - 52f, 116f, 116f), rec, ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(r.x + 10f, r.y + 62f, r.width - 20f, 60f), title, sleeveTitle);
            GUI.Label(new Rect(r.x + 10f, r.y + 120f, r.width - 20f, 26f), style, sleeveNote);
            bool owned = MusicLibrary.IsOwned(song.id);
            string state = picked == song.id ? Loc.T("music.playing") : owned ? Loc.T("music.owned") : song.price <= 0 ? Loc.T("music.free") : "$" + song.price.ToString("N0");
            GUI.Label(new Rect(r.x + 10f, r.y + 10f, r.width - 20f, 40f), state, sleevePrice);   // the price, on the sleeve's top corner
        }
        GUI.matrix = m;
        // the chevrons either side, with their keys
        if (chevronArt == null) { Sprite ch = ArtLibrary.Get("Fx/Chevron"); chevronArt = ch != null ? ch.texture : Texture2D.blackTexture; }
        if (slot > 0) Arrow(new Rect(sleeve.x - 92f, sleeve.y + sleeve.height * 0.3f - 35f, 70f, 70f), 0f, "[A]", count, -1);
        if (slot < count - 1) Arrow(new Rect(sleeve.xMax + 44f, sleeve.y + sleeve.height * 0.3f - 35f, 70f, 70f), 180f, "[D]", count, 1);
        if (crateArt == null) { Sprite cr = ArtLibrary.Get("Props/Crate"); crateArt = cr != null ? cr.texture : Texture2D.blackTexture; }
        if (crateArt != Texture2D.blackTexture) GUI.DrawTexture(crateR, crateArt, ScaleMode.StretchToFill, true);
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

    // the gramophone: the record on its platter turns while it plays and notes drift out of the horn; the house
    // record wears its gold coin label
    void Gramophone(Rect g, Rect platter, bool hasRecord, bool playing, bool house)
    {
        if (noteArt == null) { Sprite n = ArtLibrary.Get("Music/Icon_Note"); noteArt = n != null ? n.texture : Texture2D.blackTexture; }
        if (gramophoneArt != Texture2D.blackTexture) GUI.DrawTexture(g, gramophoneArt, ScaleMode.ScaleToFit, true);
        // its own painted record is the platter; our record sits on it, turning
        Texture rec = ArtLibrary.RecordFrame(playing);
        if (hasRecord && rec != null)
        {
            GUI.DrawTexture(platter, rec, ScaleMode.StretchToFill, true);
            if (house) Coin(platter);
        }
        if (!playing || noteArt == Texture2D.blackTexture) return;
        int beat = Mathf.FloorToInt(Time.unscaledTime * StopMotion.Pose);
        Color was = GUI.color;
        var mouth = new Vector2(g.x + g.width * 0.22f, g.y + g.height * 0.2f);
        for (int i = 0; i < 3; i++)
        {
            int t = (beat + i * 5) % 15;                     // each note rises from the horn, drifts and fades
            float k = t / 15f;
            float x = mouth.x - k * g.width * 0.45f + (t % 2 == 0 ? 4f : -4f), y = mouth.y - k * g.height * 0.35f;
            GUI.color = new Color(1f, 0.84f, 0.42f, 1f - k);
            float sz = g.width * 0.14f;
            GUI.DrawTexture(new Rect(x - sz * 0.5f, y - sz * 0.5f, sz, sz), noteArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }
    Texture gramophoneArt, noteArt, chevronArt, crateArt, sparkleArt;
    float flipAt = -10f, dropAt = -10f, boughtAt = -10f; int flipDir = 1;
    Rect dropFrom;
    GUIStyle sleeveTitle, sleeveNote, sleevePrice, keyStyle;
}
