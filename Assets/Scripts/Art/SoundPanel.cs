using UnityEngine;

// Art + UI: the Settings card, one stitched felt card with two paper tabs, like a game's settings page:
// Sound and Controls ([Tab] or a click switches). The pause popup's "Sound" opens it on Sound, the main
// menu's "Settings" on Controls (Show(..., Tab.Controls)). Controls: every key, in groups, as paper key caps.
// The Sound tab, in the papercraft look:
//   Music / Sound effects / Menu sounds - a painted icon, a dark felt track with a running stitch, a gold paper fill and
//     a paper-tag handle, and the level in whole percent (SoundDirector.Get/SetVolume, 0..1). Changes
//     apply at once; on release a slider is saved (PlayerPrefs.Save, so WebGL keeps it) and the effects
//     and menu sliders play a preview (Sfx.Play("coin_small") / Sfx.Ui("ui_click")). Music is heard live.
//   Mute all - a paper toggle with the speaker / crossed speaker (SoundDirector.Muted; levels are kept).
//   Now playing - the record, the song's title and style, and back / next (SoundDirector.PreviousSong /
//     NextSong), greyed while a store pick or survival's song plays (SoundDirector.CanSkip).
// IMGUI buttons click with Sfx.Ui("ui_click"); the sliders don't (they preview on release instead).
// Art: Resources/Art/Music/{Icon_Note,Icon_Bell,Icon_Hand,Icon_Speaker,Icon_Mute,Icon_Back,Icon_Next,Record_*}, UI/FeltPanel,
// UI/PaperCard; Fredoka (PaperType.Body), the display face for the title.
public class SoundPanel : MonoBehaviour
{
    public static bool IsOpen => instance != null;
    static SoundPanel instance;
    public enum Tab { Sound, Controls }
    Tab tab;

    System.Action onClose;
    System.Action onLanguage;
    System.Func<bool> closeWhen;
    readonly bool[] dragging = new bool[3];
    int keyRow;           // keyboard: the volume row Up / Down picks, Left / Right changes
    Vector2 controlsScroll;
    float controlsHeight;
    float openedAt;       // keys wait a moment, so the key that opened the card doesn't act on it
    static readonly SoundDirector.Volume[] Channels = { SoundDirector.Volume.Music, SoundDirector.Volume.Sfx, SoundDirector.Volume.Ui };
    static string[] Names { get { if (NamesLocalizedRevision != Loc.Revision) { NamesLocalizedRevision = Loc.Revision; NamesLocalized = null; } if (NamesLocalized == null) NamesLocalized = new string[] { Loc.T("menu.music"), Loc.T("menu.sound_effects"), Loc.T("menu.menu_sounds") }; return NamesLocalized; } }

    static string[] NamesLocalized;
    static int NamesLocalizedRevision = -1;
    static readonly string[] Icons = { "Music/Icon_Note", "Music/Icon_Bell", "Music/Icon_Hand" };

    GUIStyle card, paper, title, label, small, percent, ink, inkSmall, thumb, emptyStyle;
    GUIStyle tabFelt, tabInk, tabCream, groupTitle, rowName, rowKeys, rowNote, rowKeyWord;
    Texture[] icons;
    Texture speaker, muted, record, fill, back, next;
    static readonly Color Gold = new Color(1f, 0.84f, 0.42f), Cream = new Color(0.97f, 0.9f, 0.74f),
                          Ink = new Color(0.24f, 0.16f, 0.1f), Umber = new Color(0.48f, 0.34f, 0.22f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    // closeWhen: close by itself when this turns true (the pause popup closed under it)
    public static void Show(System.Action onClose = null, System.Func<bool> closeWhen = null, Tab start = Tab.Sound,
                            System.Action onLanguage = null)
    {
        if (instance != null) { instance.tab = start; instance.onLanguage = onLanguage; return; }
        var go = new GameObject("Sound Panel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SoundPanel>();
        instance.onClose = onClose;
        instance.onLanguage = onLanguage;
        instance.closeWhen = closeWhen;
        instance.openedAt = Time.unscaledTime;
        instance.tab = start;
    }

    // A drag cut short (the window lost focus, the card closed): keep the level, no stray preview later
    void EndDrags() { for (int i = 0; i < dragging.Length; i++) dragging[i] = false; }
    void OnApplicationFocus(bool focused) { if (!focused) { EndDrags(); PlayerPrefs.Save(); } }

    // A scene change (starting the game, leaving a level) always closes the card
    void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneChanged; }
    void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneChanged; }
    void SceneChanged(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single && instance == this) Close();
    }

    public static void Close()
    {
        if (instance == null) return;
        SoundPanel p = instance;
        instance = null;
        p.EndDrags();
        PlayerPrefs.Save();
        p.onClose?.Invoke();
        Destroy(p.gameObject);
    }

    void Update()
    {
        if (closeWhen != null && closeWhen()) { Close(); return; }
        if (DeveloperConsole.CapturesInput) return;   // the console owns the keys (its Esc closes only itself)
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame && closeWhen == null) { Close(); return; }   // the menu's card; the pause popup handles its own Esc
        if (k == null || Time.unscaledTime - openedAt < 0.15f) return;
        // Keyboard twins of every click: Enter = Done, M = mute, Q / E = back / next song,
        // Up / Down = pick a volume, Left / Right = 5% down / up
        if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { Sfx.Ui("ui_click"); Close(); return; }
        if (k.tabKey.wasPressedThisFrame) { tab = tab == Tab.Sound ? Tab.Controls : Tab.Sound; Sfx.Ui("ui_click"); return; }
        if (tab != Tab.Sound) return;   // the volume keys belong to the Sound tab
        if (k.mKey.wasPressedThisFrame)
        {
            bool mute = SoundDirector.Muted;
            SoundDirector.Muted = !mute;
            PlayerPrefs.Save();
            if (mute) Sfx.Ui("ui_click");
        }
        if (SoundDirector.CanSkip && k.qKey.wasPressedThisFrame) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        if (SoundDirector.CanSkip && k.eKey.wasPressedThisFrame) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
        if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) keyRow = (keyRow + Channels.Length - 1) % Channels.Length;
        if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) keyRow = (keyRow + 1) % Channels.Length;
        int step = (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame ? 1 : 0)
                 - (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame ? 1 : 0);
        if (step != 0)
        {
            SoundDirector.Volume ch = Channels[keyRow];
            SoundDirector.SetVolume(ch, Mathf.Clamp01(Mathf.Round((SoundDirector.GetVolume(ch) + step * 0.05f) * 100f) / 100f));
            PlayerPrefs.Save();
            if (ch == SoundDirector.Volume.Sfx) Sfx.Play("coin_small");
            else if (ch == SoundDirector.Volume.Ui) Sfx.Ui("ui_click");
        }
    }

    void OnGUI()
    {
        if (DeveloperConsole.CapturesInput) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -20;
        if (card == null) Styles();
        const float W = 780f, H = 650f;
        var box = new Rect((ScreenFrame.GuiWidth - W) * 0.5f, (ScreenFrame.GuiHeight - H) * 0.5f, W, H);
        // a dim over everything behind, so the card reads as the only thing to touch
        Color was = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0, 0, ScreenFrame.GuiWidth, ScreenFrame.GuiHeight), Texture2D.whiteTexture);
        GUI.color = was;
        GUI.Box(box, GUIContent.none, card);

        GUI.Label(new Rect(box.x, box.y + 18f, box.width, 46f), Loc.T("menu.settings"), title);
        Tabs(new Rect(box.x + 40f, box.y + 72f, box.width - 80f, 46f));
        bool hasLanguage = onLanguage != null;
        if (hasLanguage && KeyCaps.Button(new Rect(box.center.x - 242f, box.yMax - 66f, 230f, 46f), Loc.T("menu.language")))
        {
            var choose = onLanguage;
            Sfx.Ui("ui_click");
            Close();
            choose();
            return;
        }
        if (KeyCaps.Button(new Rect(box.center.x + (hasLanguage ? 12f : -90f), box.yMax - 66f, hasLanguage ? 230f : 180f, 46f), Loc.T("menu.done_enter"))) { Sfx.Ui("ui_click"); Close(); return; }
        if (tab == Tab.Controls) { ControlsTab(new Rect(box.x + 40f, box.y + 132f, box.width - 80f, box.height - 210f)); return; }

        // the Sound tab: the same column as the old Sound card, in the middle
        float x = box.center.x - 246f, w = 492f, y = box.y + 132f;
        GUI.Label(new Rect(x, y, w, 22f), Loc.T("menu.up_down_pick_left_right_volume_m_2"), small);
        y += 30f;

        for (int i = 0; i < Channels.Length; i++)
        {
            Slider(new Rect(x, y, w, 44f), i);
            y += 54f;
        }

        // Mute all: a paper toggle with the speaker or the crossed speaker
        bool mute = SoundDirector.Muted;
        var muteRect = new Rect(x, y + 4f, w, 46f);
        if (GUI.Button(muteRect, GUIContent.none, paper))
        {
            SoundDirector.Muted = !mute;
            PlayerPrefs.Save();
            if (mute) Sfx.Ui("ui_click");   // unmuting: the click is heard at once
        }
        Texture mi = mute ? muted : speaker;
        if (mi != null) GUI.DrawTexture(new Rect(muteRect.x + 12f, muteRect.y + 5f, 36f, 36f), mi, ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(muteRect.x + 60f, muteRect.y, muteRect.width - 70f, muteRect.height), mute ? Loc.T("menu.muted_tap_to_hear_again_m") : Loc.T("menu.mute_all_m"), ink);
        y += 66f;

        // Now playing, with back / next
        SoundDirector.Song now = SoundDirector.NowPlaying;
        bool canSkip = SoundDirector.CanSkip;
        var np = new Rect(x, y, w, 62f);
        GUI.Box(np, GUIContent.none, paper);
        if (record != null)
        {
            GUI.DrawTexture(new Rect(np.x + 8f, np.y + 6f, 50f, 50f), ArtLibrary.RecordFrame(), ScaleMode.ScaleToFit, true);
        }
        GUI.Label(new Rect(np.x + 66f, np.y + 6f, np.width - 200f, 28f), now != null ? now.title : Loc.T("menu.no_song_playing"), ink);
        GUI.Label(new Rect(np.x + 67f, np.y + 33f, np.width - 200f, 22f),
            now == null ? "" : canSkip ? now.style : Loc.F("menu.fixed_here", now.style), inkSmall);
        GUI.enabled = canSkip;
        if (ArrowButton(new Rect(np.xMax - 124f, np.y + 9f, 54f, 44f), back, "<<")) { SoundDirector.PreviousSong(); Sfx.Ui("ui_click"); }
        if (ArrowButton(new Rect(np.xMax - 64f, np.y + 9f, 54f, 44f), next, ">>")) { SoundDirector.NextSong(); Sfx.Ui("ui_click"); }
        GUI.enabled = true;

    }

    // Two paper tabs: the open one is light paper with ink lettering, the other dark felt with cream
    void Tabs(Rect r)
    {
        string[] names = { Loc.T("menu.sound"), Loc.T("menu.controls") };
        float tw = 200f, gap = 16f;
        float x0 = r.center.x - (tw * 2f + gap) * 0.5f;
        for (int i = 0; i < 2; i++)
        {
            var t = new Rect(x0 + i * (tw + gap), r.y, tw, r.height);
            bool open = (int)tab == i;
            if (GUI.Button(t, GUIContent.none, open ? paper : tabFelt)) { tab = (Tab)i; Sfx.Ui("ui_click"); }
            GUI.Label(t, names[i], open ? tabInk : tabCream);
        }
        // the key that switches, as a small cap beside the tabs
        KeyCaps.Draw(new Rect(x0 + 2f * (tw + gap), r.y, 150f, r.height), "[Tab] " + Loc.T("menu.next_tab"), small);
    }

    // Every key the game uses, in groups, two columns, each key a paper cap
    struct Row { public string name, keys, note; public Row(string n, string k, string note = null) { name = n; keys = k; this.note = note; } }
    void ControlsTab(Rect r)
    {
        // Translated action names can need more lines than English. Keep the shared card's
        // buttons visible while allowing all control groups to be read.
        var content = new Rect(0f, 0f, r.width - 18f, Mathf.Max(r.height, controlsHeight));
        controlsScroll = GUI.BeginScrollView(r, controlsScroll, content);
        ControlsContent(content);
        GUI.EndScrollView();
    }

    void ControlsContent(Rect r)
    {
        float colW = (r.width - 30f) * 0.5f;
        float yl = Group(r.x, r.y, colW, Loc.T("menu.controls_moving"), new[] {
            new Row(Loc.T("menu.move"), "[W] [A] [S] [D]", Loc.T("menu.or_arrow_keys")) });
        yl = Group(r.x, yl, colW, Loc.T("menu.controls_skills"), new[] {
            new Row(Loc.T("menu.character_skill"), "[K]", Loc.T("menu.hold_for_held_skills")),
            new Row(Loc.T("menu.cut_nearby_ropes"), "[J]") });
        yl = Group(r.x, yl, colW, Loc.T("menu.controls_round"), new[] {
            new Row(Loc.T("menu.pause_back"), "[Esc]"),
            new Row(Loc.T("menu.restart_the_round"), "[R]"),
            new Row(Loc.T("menu.back_to_map_after_a_win"), "[Enter]") });
        float xr = r.x + colW + 30f;
        float yr = Group(xr, r.y, colW, Loc.T("menu.controls_places"), new[] {
            new Row(Loc.T("menu.go_through_a_door"), "[Enter]"),
            new Row(Loc.T("menu.talk_play_as_a_friend_camp"), "[E] [Enter]"),
            new Row(Loc.T("menu.store_buy_leave"), "[1]-[5] [Esc]"),
            new Row(Loc.T("menu.shop_lists"), "[W] [S] [Enter] [Esc]") });
        yr = Group(xr, yr, colW, Loc.T("menu.controls_story"), new[] {
            new Row(Loc.T("menu.next_line_skip_a_film"), null, Loc.T("menu.any_key")),
            new Row(Loc.T("menu.story_choices"), "[1] [2]"),
            new Row(Loc.T("menu.pause_menu"), "[S] [R] [Q]", Loc.T("menu.pause_menu_keys")) });
        controlsHeight = Mathf.Max(yl, yr) + 8f;
    }

    float Group(float x, float y, float w, string heading, Row[] rows)
    {
        GUI.Label(new Rect(x, y, w, 30f), heading, groupTitle);
        y += 32f;
        float nameW = w * 0.5f - 8f, keyX = x + w * 0.5f, keyW = w * 0.5f;
        foreach (Row row in rows)
        {
            // a long name takes two lines rather than being cut off; the keys sit level with its first line
            float nameH = Mathf.Max(30f, rowName.CalcHeight(new GUIContent(row.name), nameW));
            GUI.Label(new Rect(x + 8f, y, nameW, nameH), row.name, rowName);
            var keys = new Rect(keyX, y - 2f, keyW, 34f);
            if (row.keys != null) KeyCaps.Draw(keys, row.keys, rowKeys);
            else
            {
                keys.height = Mathf.Max(keys.height, rowKeyWord.CalcHeight(new GUIContent(row.note), keyW));
                GUI.Label(keys, row.note, rowKeyWord);
            }
            float h = Mathf.Max(nameH, keys.height - 2f);
            if (row.note != null && row.keys != null)
            {
                float noteHeight = Mathf.Max(22f, rowNote.CalcHeight(new GUIContent(row.note), keyW));
                GUI.Label(new Rect(keyX, y + 30f, keyW, noteHeight), row.note, rowNote);
                h = Mathf.Max(h, 30f + noteHeight);
            }
            y += h + 6f;
        }
        return y + 10f;
    }

    // A paper cap with the painted back / next arrow (faded with the rest when skipping is off)
    internal static bool ArrowButton(Rect r, Texture icon, string fallback)
    {
        if (icon == null) return GUI.Button(r, fallback);
        bool pressed = GUI.Button(r, GUIContent.none);
        Color was = GUI.color;
        if (!GUI.enabled) GUI.color = new Color(1f, 1f, 1f, 0.35f);
        GUI.DrawTexture(new Rect(r.x + 9f, r.y + 8f, r.width - 18f, r.height - 16f), icon, ScaleMode.ScaleToFit, true);
        GUI.color = was;
        return pressed;
    }

    // One volume row: icon, name, a felt track with a gold paper fill and a paper-tag handle, whole percent
    void Slider(Rect r, int i)
    {
        SoundDirector.Volume ch = Channels[i];
        if (icons[i] != null) GUI.DrawTexture(new Rect(r.x, r.y + 4f, 36f, 36f), icons[i], ScaleMode.ScaleToFit, true);
        // The keyboard's row is marked with a gold tick
        Color nameWas = label.normal.textColor;
        if (i == keyRow) label.normal.textColor = Gold;
        GUI.Label(new Rect(r.x + 46f, r.y, 150f, r.height), (i == keyRow ? "> " : "") + Names[i], label);
        label.normal.textColor = nameWas;
        var bar = new Rect(r.x + 200f, r.y + 14f, r.width - 270f, 16f);
        float v = SoundDirector.GetVolume(ch);

        Color before = GUI.color;
        GUI.color = new Color(0.15f, 0.1f, 0.08f);
        GUI.DrawTexture(new Rect(bar.x - 4f, bar.y - 3f, bar.width + 8f, bar.height + 6f), Texture2D.whiteTexture);
        GUI.color = new Color(0.97f, 0.9f, 0.74f, 0.55f);
        for (float sx = bar.x + 2f; sx < bar.xMax - 4f; sx += 12f)   // the felt's running stitch
            GUI.DrawTexture(new Rect(sx, bar.center.y - 1f, 6f, 2f), Texture2D.whiteTexture);
        GUI.color = before;
        if (fill != null && v > 0f)
        {
            Color was = GUI.color;
            GUI.color = Gold;
            GUI.DrawTexture(new Rect(bar.x, bar.y + 2f, bar.width * v, bar.height - 4f), fill, ScaleMode.StretchToFill);
            GUI.color = was;
        }
        float next = GUI.HorizontalSlider(new Rect(bar.x, bar.y - 6f, bar.width, bar.height + 12f), v, 0f, 1f, emptyStyle, thumb);
        if (!Mathf.Approximately(next, v))
        {
            SoundDirector.SetVolume(ch, Mathf.Round(next * 100f) / 100f);   // whole percent
            dragging[i] = true;
        }
        GUI.Label(new Rect(bar.xMax + 12f, r.y, 58f, r.height), Mathf.RoundToInt(SoundDirector.GetVolume(ch) * 100f) + "%", percent);

        // on release: save, and let the player hear the new level
        if (dragging[i] && Event.current.rawType == EventType.MouseUp)
        {
            dragging[i] = false;
            PlayerPrefs.Save();
            if (ch == SoundDirector.Volume.Sfx) Sfx.Play("coin_small");
            else if (ch == SoundDirector.Volume.Ui) Sfx.Ui("ui_click");
        }
    }

    void Styles()
    {
        card = new GUIStyle(GUI.skin.box);
        ArtLibrary.FeltBox(card);
        paper = new GUIStyle(GUI.skin.box);
        ArtLibrary.PaperBox(paper);
        title = new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter };
        label = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        small = new GUIStyle(label) { fontSize = 15 };
        percent = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
        if (PaperType.Display != null) title.font = PaperType.Display;
        if (PaperType.Body != null) label.font = small.font = percent.font = PaperType.Body;
        title.normal.textColor = Gold;
        label.normal.textColor = percent.normal.textColor = Cream;
        small.normal.textColor = new Color(0.85f, 0.74f, 0.56f);

        ink = new GUIStyle(label);
        inkSmall = new GUIStyle(small);
        ink.normal.textColor = Ink;
        inkSmall.normal.textColor = Umber;
        thumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 22f, fixedHeight = 30f };
        Sprite tag = ArtLibrary.Get("UI/PaperCard");
        if (tag != null) { thumb.normal.background = thumb.hover.background = thumb.active.background = tag.texture; thumb.border = new RectOffset(10, 10, 10, 10); }
        emptyStyle = new GUIStyle(GUIStyle.none) { fixedHeight = 28f };
        fill = tag != null ? tag.texture : Texture2D.whiteTexture;

        tabFelt = new GUIStyle(GUI.skin.box);
        ArtLibrary.FeltBox(tabFelt);
        tabInk = new GUIStyle(label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        tabInk.normal.textColor = Ink;
        tabCream = new GUIStyle(tabInk);
        tabCream.normal.textColor = new Color(0.85f, 0.74f, 0.56f);
        groupTitle = new GUIStyle(label) { fontSize = 21, fontStyle = FontStyle.Bold };
        groupTitle.normal.textColor = Gold;
        rowName = new GUIStyle(label) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
        rowName.padding = new RectOffset(0, 0, 4, 0);
        rowKeys = new GUIStyle(label) { fontSize = 23 };
        rowNote = new GUIStyle(small) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        rowKeyWord = new GUIStyle(label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        rowKeyWord.normal.textColor = Gold;

        icons = new Texture[Icons.Length];
        for (int i = 0; i < Icons.Length; i++) icons[i] = Tex(Icons[i]);
        speaker = Tex("Music/Icon_Speaker");
        muted = Tex("Music/Icon_Mute");
        record = Tex("Music/Record");
        back = Tex("Music/Icon_Back");
        next = Tex("Music/Icon_Next");
    }

    static Texture Tex(string name) { Sprite s = ArtLibrary.Get(name); return s != null ? s.texture : null; }
}
