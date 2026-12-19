using UnityEngine;

// Art + UI: the Settings card, one stitched felt card with three paper tabs, like a game's settings page:
// General | Sound | Controls ([Tab] or a click switches). The pause popup's "Sound" opens it on Sound; the
// main menu's "Settings" opens it on General, its first tab. General: the language list, inside the card
// (no separate language page). Controls: every key, in groups, in one column that scrolls, as paper key caps.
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
    public enum Tab { Sound, Controls, General }
    static readonly Tab[] Order = { Tab.General, Tab.Sound, Tab.Controls };   // left to right
    Tab tab;

    System.Action onClose;
    System.Action onLanguage;
    System.Func<bool> closeWhen;
    readonly bool[] dragging = new bool[3];
    int keyRow;           // keyboard: the volume row Up / Down picks, Left / Right changes
    Vector2 controlsScroll;
    int generalRow;       // keyboard: the General row Up / Down picks, Left / Right changes
    bool fromMenu, languageChanged;   // a language picked on the menu reloads it when the card closes
    int styleRevision = -1;
    float controlsHeight;
    float openedAt;       // keys wait a moment, so the key that opened the card doesn't act on it
    static readonly SoundDirector.Volume[] Channels = { SoundDirector.Volume.Music, SoundDirector.Volume.Sfx, SoundDirector.Volume.Ui };
    static string[] Names { get { if (NamesLocalizedRevision != Loc.Revision) { NamesLocalizedRevision = Loc.Revision; NamesLocalized = null; } if (NamesLocalized == null) NamesLocalized = new string[] { Loc.T("menu.music"), Loc.T("menu.sound_effects"), Loc.T("menu.menu_sounds") }; return NamesLocalized; } }

    static string[] NamesLocalized;
    static int NamesLocalizedRevision = -1;
    static readonly string[] Icons = { "Music/Icon_Note", "Music/Icon_Bell", "Music/Icon_Hand" };

    GUIStyle card, paper, title, label, small, percent, ink, inkSmall, thumb, emptyStyle;
    GUIStyle tabFelt, tabInk, tabCream, groupTitle, rowName, rowKeys, rowNote, rowKeyWord, arrowCap, pickValue;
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
        // the menu (the one caller that offers a language) opens on General, the first tab, where the language is
        if (onLanguage != null && start == Tab.Controls) start = Tab.General;
        if (instance != null) { instance.tab = start; instance.onLanguage = onLanguage; return; }
        var go = new GameObject("Sound Panel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SoundPanel>();
        instance.onClose = onClose;
        instance.onLanguage = onLanguage;
        instance.fromMenu = onLanguage != null;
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
        if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single || instance != this) return;
        Close();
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
        // the menu's own words and fonts are laid out once: it opens again in the new language
        if (p.fromMenu && p.languageChanged)
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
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
        if (k.tabKey.wasPressedThisFrame) { tab = Order[(System.Array.IndexOf(Order, tab) + 1) % Order.Length]; Sfx.Ui("ui_click"); return; }
        if (tab == Tab.General)
        {
            int rows = GeneralRows().Length;
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) generalRow = (generalRow + rows - 1) % rows;
            if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) generalRow = (generalRow + 1) % rows;
            int turn = (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame ? 1 : 0)
                     - (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame ? 1 : 0);
            if (turn != 0) { Change(GeneralRows()[Mathf.Clamp(generalRow, 0, rows - 1)], turn); Sfx.Ui("ui_click"); }
            return;
        }
        if (tab != Tab.Sound)   // the volume keys belong to the Sound tab; here Up / Down scroll the key list
        {
            float dy = (k.downArrowKey.isPressed || k.sKey.isPressed ? 1f : 0f) - (k.upArrowKey.isPressed || k.wKey.isPressed ? 1f : 0f);
            if (dy != 0f) controlsScroll.y = Mathf.Max(0f, controlsScroll.y + dy * 600f * Time.unscaledDeltaTime);
            return;
        }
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
        if (card == null || styleRevision != Loc.Revision) { styleRevision = Loc.Revision; Styles(); }
        const float W = 780f, H = 650f;
        var box = new Rect((ScreenFrame.GuiWidth - W) * 0.5f, (ScreenFrame.GuiHeight - H) * 0.5f, W, H);
        // a dim over everything behind, so the card reads as the only thing to touch
        Color was = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0, 0, ScreenFrame.GuiWidth, ScreenFrame.GuiHeight), Texture2D.whiteTexture);
        GUI.color = was;
        GUI.Box(box, GUIContent.none, card);

        CutPaperTitle(new Rect(box.x, box.y + 16f, box.width, 50f), Loc.T("menu.settings"));
        Tabs(new Rect(box.x + 40f, box.y + 72f, box.width - 80f, 46f));
        // footer: the [Tab] key hint, quiet, at the left of the Done row; a hint too long for that corner keeps only its cap
        string tabHint = "[Tab] " + Loc.T("menu.next_tab");
        float hintRoom = box.width * 0.5f - 90f - 60f;
        if (KeyCaps.Width(tabHint, small, 40f) > hintRoom) tabHint = "[Tab]";
        float tabHintW = KeyCaps.Width(tabHint, small, 40f);
        KeyCaps.Draw(new Rect(box.x + 44f, box.yMax - 63f, tabHintW, 40f), tabHint, small);
        if (KeyCaps.Button(new Rect(box.center.x - 90f, box.yMax - 66f, 180f, 46f), Loc.T("menu.done_enter"))) { Sfx.Ui("ui_click"); Close(); return; }
        if (tab == Tab.General) { GeneralTab(new Rect(box.x + 40f, box.y + 132f, box.width - 80f, box.height - 202f)); return; }
        if (tab == Tab.Controls) { ControlsTab(new Rect(box.x + 40f, box.y + 132f, box.width - 80f, box.height - 202f)); return; }

        // the Sound tab: one column in the middle of the card, sitting in the space between the tabs and Done
        // (not packed under the tabs with an empty third below)
        float x = box.center.x - 260f, w = 520f;
        const float contentH = 34f + 3f * 64f + 72f + 62f;
        float y = box.y + 132f + Mathf.Max(0f, (box.height - 212f - contentH) * 0.5f);
        var hint = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(x, y, w, 22f), Loc.T("menu.up_down_pick_left_right_volume_m_2"), hint);
        y += 34f;

        for (int i = 0; i < Channels.Length; i++)
        {
            Slider(new Rect(x, y + 6f, w, 44f), i);
            y += 64f;
        }

        // Mute all: a paper toggle with the speaker or the crossed speaker
        bool mute = SoundDirector.Muted;
        y += 6f;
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
        // the three pages alone on their row, centred (the [Tab] key hint is not a page: it sits in the footer)
        float tw = 180f, gap = 14f, tabsW = tw * Order.Length + gap * (Order.Length - 1);
        float x0 = r.center.x - tabsW * 0.5f;
        for (int i = 0; i < Order.Length; i++)
        {
            Tab which = Order[i];
            string name = which == Tab.General ? Loc.T("menu.general") : which == Tab.Sound ? Loc.T("menu.sound") : Loc.T("menu.controls");
            bool open = tab == which;
            // the open tab is fresh paper standing full height; the other is the same paper, older and
            // tucked a little lower behind it (not an empty dashed slot)
            var t = open ? new Rect(x0 + i * (tw + gap), r.y, tw, r.height)
                         : new Rect(x0 + i * (tw + gap) + 8f, r.y + 6f, tw - 16f, r.height - 6f);
            Color bg = GUI.backgroundColor;
            if (!open) GUI.backgroundColor = new Color(0.66f, 0.56f, 0.44f);
            if (GUI.Button(t, GUIContent.none, paper)) { tab = which; Sfx.Ui("ui_click"); }
            GUI.backgroundColor = bg;
            GUI.Label(t, name, open ? tabInk : tabCream);
        }
        // the key that switches, as a small cap beside the tabs
    }

    // Every key the game uses, in groups, two columns, each key a paper cap
    struct Row { public string name, keys, note; public Row(string n, string k, string note = null) { name = n; keys = k; this.note = note; } }
    void ControlsTab(Rect r)
    {
        // Translated action names can need more lines than English. Keep the shared card's
        // buttons visible while allowing all control groups to be read.
        // No grey scrollbar: the wheel or Up / Down scrolls, and a thin paper mark on a felt groove shows
        // where you are, only when the groups don't fit.
        bool scrolls = controlsHeight > r.height + 30f;   // the end padding alone isn't worth a groove
        var content = new Rect(0f, 0f, r.width - (scrolls ? 22f : 0f), Mathf.Max(r.height, controlsHeight));
        controlsScroll = GUI.BeginScrollView(r, controlsScroll, content, false, false, GUIStyle.none, GUIStyle.none);
        ControlsContent(content);
        GUI.EndScrollView(true);
        if (!scrolls) return;
        controlsScroll.y = Mathf.Clamp(controlsScroll.y, 0f, controlsHeight - r.height);
        // where more lies below, the last lines fade into the felt instead of being cut through
        if (controlsScroll.y < controlsHeight - r.height - 2f)
        {
            Color fw = GUI.color;
            for (int s = 0; s < 8; s++)
            {
                GUI.color = new Color(0.145f, 0.1f, 0.07f, (s + 1) / 8f);
                GUI.DrawTexture(new Rect(r.x, r.yMax - 32f + s * 4f, r.width - 14f, 4f), Texture2D.whiteTexture);
            }
            GUI.color = fw;
        }
        if (controlsScroll.y > 2f)   // and the lines scrolled past fade out at the top
        {
            Color fw = GUI.color;
            for (int s = 0; s < 6; s++)
            {
                GUI.color = new Color(0.145f, 0.1f, 0.07f, 1f - s / 6f);
                GUI.DrawTexture(new Rect(r.x, r.y + s * 4f, r.width - 14f, 4f), Texture2D.whiteTexture);
            }
            GUI.color = fw;
        }
        var groove = new Rect(r.xMax - 7f, r.y + 4f, 6f, r.height - 8f);
        Color was = GUI.color;
        GUI.color = new Color(0.15f, 0.1f, 0.08f, 0.9f);
        GUI.DrawTexture(groove, Texture2D.whiteTexture);
        GUI.color = Cream;
        float th = Mathf.Max(36f, groove.height * r.height / controlsHeight);
        float ty = groove.y + (groove.height - th) * controlsScroll.y / Mathf.Max(1f, controlsHeight - r.height);
        GUI.DrawTexture(new Rect(groove.x - 1f, ty, groove.width + 2f, th), fill, ScaleMode.StretchToFill);
        GUI.color = was;
    }

    void ControlsContent(Rect r)
    {
        // one column, the way settings pages list keys; it scrolls when it runs past the card
        float colW = Mathf.Min(r.width, 520f), cx = r.x + (r.width - colW) * 0.5f;
        float yl = Group(cx, r.y, colW, Loc.T("menu.controls_moving"), new[] {
            new Row(Loc.T("menu.move"), "[W] [A] [S] [D]", Loc.T("menu.or_arrow_keys")) });
        yl = Group(cx, yl, colW, Loc.T("menu.controls_skills"), new[] {
            new Row(Loc.T("menu.character_skill"), "[K]", Loc.T("menu.hold_for_held_skills")),
            new Row(Loc.T("menu.cut_nearby_ropes"), "[J]") });
        yl = Group(cx, yl, colW, Loc.T("menu.controls_round"), new[] {
            new Row(Loc.T("menu.pause_back"), "[Esc]"),
            new Row(Loc.T("menu.restart_the_round"), "[R]"),
            new Row(Loc.T("menu.back_to_map_after_a_win"), "[Enter]") });
        yl = Group(cx, yl, colW, Loc.T("menu.controls_places"), new[] {
            new Row(Loc.T("menu.go_through_a_door"), "[Enter]"),
            new Row(Loc.T("menu.talk_play_as_a_friend_camp"), "[E] [Enter]"),
            new Row(Loc.T("menu.store_buy_leave"), "[1]-[5] [Esc]"),
            new Row(Loc.T("menu.shop_lists"), "[W] [S] [Enter] [Esc]") });
        yl = Group(cx, yl, colW, Loc.T("menu.controls_story"), new[] {
            new Row(Loc.T("menu.next_line_skip_a_film"), null, Loc.T("menu.any_key")),
            new Row(Loc.T("menu.story_choices"), "[1] [2]"),
            new Row(Loc.T("menu.pause_menu"), "[S] [R] [Q]", Loc.T("menu.pause_menu_keys")) });
        controlsHeight = yl + 22f;   // room for a wrapped last note (fallback-font lines run taller than measured)
    }

    float Group(float x, float y, float w, string heading, Row[] rows)
    {
        GUI.Label(new Rect(x, y, w, 30f), heading, groupTitle);
        // a stitched rule under the heading, so each group reads as its own patch
        Color was = GUI.color;
        GUI.color = new Color(1f, 0.84f, 0.42f, 0.35f);
        for (float sx = x; sx < x + w - 6f; sx += 12f) GUI.DrawTexture(new Rect(sx, y + 31f, 6f, 2f), Texture2D.whiteTexture);
        GUI.color = was;
        y += 38f;
        const float capRow = 38f;
        foreach (Row row in rows)
        {
            // keys line up on the column's right edge; the name takes the rest (two lines if it must),
            // with any note in small type under the name
            bool word = row.keys == null;
            float keysW = word ? rowKeyWord.CalcSize(new GUIContent(row.note)).x + 8f
                               : KeyCaps.Width(row.keys, rowKeys, capRow);
            keysW = Mathf.Min(keysW, w - 8f);
            float nameW = w - 8f - keysW - 14f;
            // a long key list would squeeze the name into a word per line: then the name has the whole
            // line and the keys sit on their own line under it, still on the right edge
            bool stack = nameW < w * 0.46f;
            if (stack) nameW = w - 8f;
            float nameH = Mathf.Max(30f, rowName.CalcHeight(new GUIContent(row.name), nameW));
            GUI.Label(new Rect(x + 8f, y, nameW, nameH), row.name, rowName);
            var keys = new Rect(x + w - keysW, stack ? y + nameH - 2f : y - 4f, keysW, capRow);
            if (!word) KeyCaps.Draw(keys, row.keys, rowKeys);
            else GUI.Label(keys, row.note, rowKeyWord);
            float h = stack ? nameH + capRow - 2f : Mathf.Max(nameH, capRow - 4f);
            if (row.note != null && !word)
            {
                float noteY = stack ? h : nameH;
                float noteHeight = Mathf.Max(20f, rowNote.CalcHeight(new GUIContent(row.note), nameW));
                GUI.Label(new Rect(x + 8f, y + noteY, nameW, noteHeight), row.note, rowNote);
                h = Mathf.Max(h, noteY + noteHeight);
            }
            y += h + 6f;
        }
        return y + 4f;
    }

    // The card's title, in the language's chunky title face (PaperType.Display). Should that face be
    // missing (only the plain reading face left), the lettering is cut out of paper by hand instead:
    // heavier strokes, a cream paper edge round each letter and a dark felt shadow under it.
    void CutPaperTitle(Rect r, string text)
    {
        if (PaperType.Display != PaperType.Body) { GUI.Label(r, text, title); return; }   // a real title face: set like English
        if (Event.current.type != EventType.Repaint) return;
        Color was = title.normal.textColor;
        int size = title.fontSize;
        title.fontSize = 40;
        void At(float dx, float dy, Color c) { title.normal.textColor = c; GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, title); }
        At(3f, 5f, new Color(0.08f, 0.05f, 0.03f, 0.85f));                       // the shadow the cut paper throws
        for (int i = 0; i < 16; i++)                                                  // the cream paper edge
        {
            float a = i * Mathf.PI / 8f;
            At(Mathf.Cos(a) * 3.2f, Mathf.Sin(a) * 3.2f, new Color(0.97f, 0.9f, 0.74f));
        }
        for (float dx = -0.9f; dx <= 0.91f; dx += 0.6f) At(dx, 0f, Gold);           // heavier gold strokes
        At(0f, -1.2f, new Color(1f, 0.92f, 0.62f));                                  // a lighter top edge, like the felt pile
        At(0f, 0f, Gold);
        title.fontSize = size;
        title.normal.textColor = was;
    }

    // General: one row per setting, the way settings pages do it - the name on the left, and on the right a
    // paper strip with the current value between two small paper arrows (a click or Left / Right turns it)
    enum General { Language, Display, VSync, Shake, StopMotion }
    static General[] GeneralRows() => GeneralSettings.CanPickDisplay
        ? new[] { General.Language, General.Display, General.VSync, General.Shake, General.StopMotion }
        : new[] { General.Language, General.VSync, General.Shake, General.StopMotion };

    void GeneralTab(Rect r)
    {
        General[] rows = GeneralRows();
        generalRow = Mathf.Clamp(generalRow, 0, rows.Length - 1);
        float w = Mathf.Min(r.width, 600f), x = r.x + (r.width - w) * 0.5f;
        const float rowH = 64f;
        float y = r.y + Mathf.Max(0f, (r.height - rows.Length * rowH) * 0.5f);
        for (int i = 0; i < rows.Length; i++)
        {
            var row = new Rect(x, y + 6f, w, 44f);
            if (i == generalRow)
            {
                Color bw = GUI.color;
                GUI.color = new Color(1f, 0.84f, 0.42f, 0.13f);
                GUI.DrawTexture(new Rect(row.x - 14f, row.y - 6f, row.width + 28f, row.height + 12f), Texture2D.whiteTexture);
                GUI.color = Gold;
                GUI.DrawTexture(new Rect(row.x - 14f, row.y - 6f, 5f, row.height + 12f), Texture2D.whiteTexture);
                GUI.color = bw;
            }
            Color nameWas = label.normal.textColor;
            if (i == generalRow) label.normal.textColor = Gold;
            // a long name (Russian V-Sync) steps its type down until it fits on one line
            string gname = GeneralName(rows[i]);
            int size = label.fontSize;
            while (label.fontSize > 14 && label.CalcSize(new GUIContent(gname)).x > w * 0.42f) label.fontSize--;
            GUI.Label(new Rect(row.x + 4f, row.y, w * 0.42f, row.height), gname, label);
            label.fontSize = size;
            label.normal.textColor = nameWas;
            int turn = Picker(new Rect(row.x + w * 0.44f, row.y + 2f, w * 0.56f, 40f), GeneralValue(rows[i], out Font font), font);
            if (turn != 0) { generalRow = i; Change(rows[i], turn); Sfx.Ui("ui_click"); }
            y += rowH;
        }
    }

    static string GeneralName(General g)
    {
        switch (g)
        {
            case General.Language: return Loc.T("menu.language");
            case General.Display: return Loc.T("menu.display_mode");
            case General.VSync: return Loc.T("menu.vsync");
            case General.Shake: return Loc.T("menu.screen_shake");
            default: return Loc.T("menu.stop_motion");
        }
    }

    static string OnOff(bool on) => on ? Loc.T("menu.on") : Loc.T("menu.off");

    static string GeneralValue(General g, out Font font)
    {
        font = null;
        switch (g)
        {
            case General.Language:
                if (!Loc.HasManualLanguage) return Loc.T("menu.automatic_language");
                var lang = GameLanguages.Find(Loc.Language);
                font = LocalizationFonts.ForLanguage(lang.Folder);   // each language's name in its own script
                return lang.NativeName;
            case General.Display: return Screen.fullScreen ? Loc.T("menu.fullscreen") : Loc.T("menu.windowed");
            case General.VSync: return OnOff(GeneralSettings.VSync);
            case General.Shake: return OnOff(GeneralSettings.Shake);
            default: return OnOff(StopMotion.Enabled);
        }
    }

    void Change(General g, int turn)
    {
        switch (g)
        {
            case General.Language:
            {
                // Automatic, then every language in the list's order, round and round
                int n = GameLanguages.All.Length + 1, at = 0;
                if (Loc.HasManualLanguage)
                    for (int i = 0; i < GameLanguages.All.Length; i++) if (GameLanguages.All[i].Folder == Loc.Language) at = i + 1;
                at = (at + turn + n) % n;
                if (at == 0) Loc.UseAutomaticLanguage(); else Loc.SetLanguage(GameLanguages.All[at - 1].Folder);
                languageChanged = true;
                break;
            }
            case General.Display:
                Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
                break;
            case General.VSync: GeneralSettings.VSync = !GeneralSettings.VSync; break;
            case General.Shake: GeneralSettings.Shake = !GeneralSettings.Shake; break;
            case General.StopMotion: GeneralSettings.StopMotionLook = !StopMotion.Enabled; break;
        }
    }

    // [<]  value  [>] : a fresh paper strip for the value, small paper arrow caps either side
    int Picker(Rect r, string value, Font font)
    {
        int turn = 0;
        const float aw = 44f;
        if (GUI.Button(new Rect(r.x, r.y, aw, r.height), "<", arrowCap)) turn = -1;
        if (GUI.Button(new Rect(r.xMax - aw, r.y, aw, r.height), ">", arrowCap)) turn = 1;
        var strip = new Rect(r.x + aw + 8f, r.y, r.width - 2f * aw - 16f, r.height);
        GUI.Box(strip, GUIContent.none, paper);
        Font was = pickValue.font;
        if (font != null) pickValue.font = font;
        GUI.Label(strip, value, pickValue);
        pickValue.font = was;
        return turn;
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
        // The keyboard's row sits on a faint gold felt strip with a gold notch at its left (no typed ">")
        if (i == keyRow)
        {
            Color bw = GUI.color;
            GUI.color = new Color(1f, 0.84f, 0.42f, 0.13f);
            GUI.DrawTexture(new Rect(r.x - 14f, r.y - 6f, r.width + 28f, r.height + 12f), Texture2D.whiteTexture);
            GUI.color = Gold;
            GUI.DrawTexture(new Rect(r.x - 14f, r.y - 6f, 5f, r.height + 12f), Texture2D.whiteTexture);
            GUI.color = bw;
        }
        if (icons[i] != null) GUI.DrawTexture(new Rect(r.x, r.y + 4f, 36f, 36f), icons[i], ScaleMode.ScaleToFit, true);
        Color nameWas = label.normal.textColor;
        if (i == keyRow) label.normal.textColor = Gold;
        GUI.Label(new Rect(r.x + 46f, r.y, 150f, r.height), Names[i], label);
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
        tabCream = new GUIStyle(tabInk) { fontSize = 20 };
        tabCream.normal.textColor = new Color(0.3f, 0.21f, 0.14f, 0.8f);   // ink on the older paper
        groupTitle = new GUIStyle(label) { fontSize = 21, fontStyle = FontStyle.Bold };
        groupTitle.normal.textColor = Gold;
        rowName = new GUIStyle(label) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
        rowName.padding = new RectOffset(0, 0, 4, 0);
        rowKeys = new GUIStyle(label) { fontSize = 23 };
        rowNote = new GUIStyle(small) { fontSize = 14, alignment = TextAnchor.UpperLeft, wordWrap = true, clipping = TextClipping.Overflow };
        rowKeyWord = new GUIStyle(label) { fontSize = 18, alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow };
        rowKeyWord.normal.textColor = Gold;

        arrowCap = new GUIStyle(paper) { fontSize = 22, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(0, 0, 0, 2) };
        if (PaperType.Body != null) arrowCap.font = PaperType.Body;
        arrowCap.normal.textColor = arrowCap.hover.textColor = arrowCap.active.textColor = Ink;
        pickValue = new GUIStyle(ink) { alignment = TextAnchor.MiddleCenter, fontSize = 19 };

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
