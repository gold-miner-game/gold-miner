using UnityEngine;
using UnityEngine.InputSystem;

// Owner: Butian (main menu)
// The Menu scene: the first page a build shows (Boot opens it). Start / Continue goes to the world
// map, New Game wipes the saved progress first (after a confirm), and Quit closes the app
// (not on the web, where a page can't close itself).
// Same palette as the map (WorldMapController): OnGUI in ScreenFrame's 1280x720 space.
public class MainMenu : MonoBehaviour
{
    static readonly Color BgTop      = new Color(0.10f, 0.12f, 0.17f, 1f);
    static readonly Color BgBottom   = new Color(0.05f, 0.06f, 0.09f, 1f);
    static readonly Color Gold       = new Color(0.98f, 0.80f, 0.33f, 1f);
    static readonly Color Button     = new Color(0.17f, 0.20f, 0.27f, 1f);
    static readonly Color ButtonHot  = new Color(0.24f, 0.28f, 0.37f, 1f);
    static readonly Color Panel      = new Color(0.12f, 0.14f, 0.19f, 0.97f);
    static readonly Color TextBright = new Color(0.94f, 0.96f, 0.98f, 1f);
    static readonly Color TextDim    = new Color(0.62f, 0.66f, 0.74f, 1f);
    static readonly Color Danger     = new Color(0.85f, 0.33f, 0.30f, 1f);

    const int Radius = 12;
    const float ButtonWidth = 300f;
    const float ButtonHeight = 54f;
    const float ButtonGap = 14f;

    enum Page { Main, NewName, Continue, Replace, Settings, Language }
    const string NameField = "PlayerName";
    string typedName = "";
    bool nameFocused;
    int replaceIndex = -1;   // New Game with three saves: the one it overwrites
    bool deleting;           // Continue page: 1-3 delete instead of load
    GUIStyle nameStyle;

    Page page = Page.Main;
    Texture2D gradient;
    Texture2D rounded;
    GUIStyle box;
    GUIStyle titleStyle;
    GUIStyle taglineStyle;
    GUIStyle buttonStyle;
    GUIStyle bodyStyle;
    GUIStyle footStyle;
    GUIStyle paperBox;      // art: paper card (gold "main choice" tab); the rounded box without art
    Texture2D titleArt;     // art: painted title backdrop; null = the gradient
    Texture2D logo;         // art: felt and gold-leaf "Oinky Oinky" logo; null = the text title
    bool crafted;           // art: felt buttons are in use (tints become light, the felt has its own colour)
    static readonly Color FeltTint    = new Color(0.9f, 0.88f, 0.86f, 1f);
    static readonly Color FeltHot     = new Color(1f, 1f, 1f, 1f);
    static readonly Color Cream       = new Color(0.95f, 0.88f, 0.74f, 1f);
    static readonly Color TitleShadow = new Color(0.12f, 0.06f, 0.02f, 0.75f);

    static bool HasProgress => ProgressStore.TutorialDone || ProgressStore.HasPickedCharacter;

    // A save from before the named slots becomes the first slot
    void Start() { SaveProfiles.AdoptOldSave(HasProgress); }

    static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;

    void Update()
    {
        if (peelStart >= 0f && Time.unscaledTime - peelStart >= PeelTime)
        {
            peelStart = -1f;
            peeled = true;   // the sticker is gone: don't redraw it while the next scene loads
            Play();
            return;
        }
        Keyboard keyboard = DeveloperConsole.CapturesInput ? null : Keyboard.current;
        if (keyboard == null || SoundPanel.IsOpen) return;   // keys belong to the Sound card while it is open
        if (keyboard.escapeKey.wasPressedThisFrame && page != Page.Main) { page = page == Page.Language ? Page.Settings : Page.Main; deleting = false; }
        else if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && page == Page.Main) MainChoice();
    }

    // Art: the main button is a felt sticker. Pressing it peels the sticker off, right to left, in
    // stop-motion poses (docs/art-style.md), then the game starts. Without art it starts at once.
    // Shot on threes (8 poses a second), every pose held 0.125 s so each reads as a separate exposure:
    // corner lifts and holds (anticipation), a third, two thirds, all of it curled, then it flips off.
    static readonly float[] PeelPoses = { 0.06f, 0.06f, 0.34f, 0.68f, 1f, 1f };
    const float PeelTime = 0.75f;   // the Start/Continue transition, as before; the six poses share it evenly
    float peelStart = -1f;
    bool peeled;

    void StartGame()
    {
        if (!crafted) { Play(); return; }
        if (peelStart < 0f) peelStart = Time.unscaledTime;
    }

    void DrawPeel(Rect rect, string label)
    {
        int pose = Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - peelStart) / PeelTime * PeelPoses.Length), 0, PeelPoses.Length - 1);
        float p = PeelPoses[pose];
        bool flipping = pose == PeelPoses.Length - 1;   // last pose: the sticker leaves the backdrop
        // Pulled by its gold tab on the left: the sticker peels left to right.
        float edge = rect.x + rect.width * p;
        float curl = Mathf.Min(rect.width * p * 0.5f, 46f);

        // the sticker's shadow on the backdrop where it has already lifted
        Color before = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
        GUI.Box(new Rect(rect.x, rect.y + 4f, edge - rect.x, rect.height), GUIContent.none, paperBox);

        // the part still stuck down (the right of the sticker)
        GUI.BeginGroup(new Rect(edge, rect.y, Mathf.Max(0f, rect.xMax - edge), rect.height));
        GUI.backgroundColor = FeltHot;
        GUI.Box(new Rect(rect.x - edge, 0f, rect.width, rect.height), GUIContent.none, box);
        buttonStyle.normal.textColor = Gold;
        GUI.Label(new Rect(rect.x - edge, 0f, rect.width, rect.height), label, buttonStyle);
        GUI.EndGroup();

        // the peeled flap: the sticker's paper back, folded over the edge
        if (curl > 1f)
        {
            GUI.backgroundColor = new Color(0.95f, 0.9f, 0.8f);
            // on the last pose the curled sticker is lifted clear, up and to the right, as it is pulled off
            float lift = flipping ? rect.height * 0.9f : 0f;
            GUI.Box(new Rect(edge + lift * 0.4f, rect.y - 2f - lift, curl, rect.height + 4f), GUIContent.none, paperBox);
        }
        GUI.backgroundColor = before;
    }

    void OnGUI()
    {
        if (DeveloperConsole.CapturesInput) return;
        ScreenFrame.BeginGUI();
        EnsureStyles();
        float w = ScreenFrame.GuiWidth;
        float h = ScreenFrame.GuiHeight;
        if (titleArt != null) GUI.DrawTexture(new Rect(0, 0, w, h), titleArt, ScaleMode.ScaleAndCrop);
        else GUI.DrawTexture(new Rect(0, 0, w, h), gradient, ScaleMode.StretchToFill);

        if (logo != null)
        {
            // art: the felt and gold-leaf logo (the same words), centred where the title was
            float lh = 175f, lw = lh * logo.width / logo.height;
            GUI.DrawTexture(new Rect((w - lw) * 0.5f, 52f, lw, lh), logo, ScaleMode.ScaleToFit);
        }
        else
        {
            if (crafted)
            {
                // cut-paper title: a dark shadow card slightly down-right of the gold letters
                Color gold = titleStyle.normal.textColor;
                titleStyle.normal.textColor = TitleShadow;
                GUI.Label(new Rect(4, 125, w, 90), Loc.T("menu.oinky_oinky"), titleStyle);
                titleStyle.normal.textColor = gold;
            }
            GUI.Label(new Rect(0, 120, w, 90), Loc.T("menu.oinky_oinky"), titleStyle);
        }
        if (page != Page.Settings && page != Page.Language)
            GUI.Label(new Rect(0, logo != null ? 228f : 205f, w, 30), Loc.T("menu.eat_the_gold_dodge_the_hook"), taglineStyle);

        if (SoundPanel.IsOpen) return;   // the Sound card is on top: no menu button under it
        switch (page)
        {
            case Page.Main: DrawMain(w); break;
            case Page.NewName: DrawNewName(w); break;
            case Page.Continue: DrawSlots(w, false); break;
            case Page.Replace: DrawSlots(w, true); break;
            case Page.Settings: DrawSettings(w, h); break;
            case Page.Language: DrawLanguages(w, h); break;
        }

        if (page == Page.Main)
        {
            float best = PlayerPrefs.GetFloat(SurvivalLoader.BestTimeKey, 0f);
            string who = SaveProfiles.ActiveName;
            string foot = who != null ? Loc.F("menu.last_played", who) : "";
            if (best > 0f && who != null)
            {
                int s = Mathf.FloorToInt(best);
                foot += Loc.F("menu.best_survival", (s / 60), (s % 60).ToString("00"));
            }
            if (foot != "") GUI.Label(new Rect(0, h - 40, w, 24), foot, footStyle);
        }
    }

    void DrawMain(float w)
    {
        float x = (w - ButtonWidth) * 0.5f;
        float y = 290f;
        bool saves = SaveProfiles.Slots.Count > 0;
        Rect main = new Rect(x, y, ButtonWidth, ButtonHeight);
        string mainLabel = saves ? Loc.T("menu.continue_enter") : Loc.T("menu.new_game_enter");
        if (peeled) { }
        else if (peelStart >= 0f) DrawPeel(main, mainLabel);
        else if (DrawButton(main, mainLabel, true)) MainChoice();
        y += ButtonHeight + ButtonGap;
        if (saves)
        {
            if (DrawButton(new Rect(x, y, ButtonWidth, ButtonHeight), Loc.T("menu.new_game_n"), false, null, KeyCode.N)) BeginNewGame();
            y += ButtonHeight + ButtonGap;
        }
        if (DrawButton(new Rect(x, y, ButtonWidth, ButtonHeight), Loc.T("menu.settings_s"), false, null, KeyCode.S)) page = Page.Settings;
        y += ButtonHeight + ButtonGap;
        if (CanQuit && DrawButton(new Rect(x, y, ButtonWidth, ButtonHeight), Loc.T("menu.quit_q"), false, null, KeyCode.Q)) Application.Quit();
    }

    // Enter / the main button: the saves to continue, or a new game when there are none
    void MainChoice()
    {
        if (peelStart >= 0f || peeled) return;
        if (SaveProfiles.Slots.Count > 0) { page = Page.Continue; deleting = false; }
        else BeginNewGame();
    }

    void BeginNewGame()
    {
        typedName = "";
        nameFocused = false;
        if (SaveProfiles.Full) { replaceIndex = -1; page = Page.Replace; }
        else { replaceIndex = -1; page = Page.NewName; }
    }

    // New Game: the player's name (it is also their name on the Survival scoreboard)
    void DrawNewName(float w)
    {
        Rect panel = new Rect((w - 560f) * 0.5f, 280f, 560f, 250f);
        DrawPanel(panel);
        string what = replaceIndex >= 0 ? Loc.F("menu.replaces_s_save", SaveProfiles.Slots[replaceIndex].name) : Loc.T("menu.a_new_save");
        GUI.Label(new Rect(panel.x + 30f, panel.y + 20f, panel.width - 60f, 56f), Loc.F("menu.your_name", what), bodyStyle);

        Event e = Event.current;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
        {
            e.Use();
            StartNewGame();
            return;
        }
        GUI.SetNextControlName(NameField);
        Color cursorWas = GUI.skin.settings.cursorColor;   // art: a dark ink caret on the paper field
        GUI.skin.settings.cursorColor = nameStyle.normal.textColor;
        typedName = GUI.TextField(new Rect(panel.x + 90f, panel.y + 92f, panel.width - 180f, 40f), typedName ?? "", 16, nameStyle);
        GUI.skin.settings.cursorColor = cursorWas;
        if (!nameFocused) { GUI.FocusControl(NameField); nameFocused = true; }

        float bw = (panel.width - 90f) * 0.5f;
        if (DrawButton(new Rect(panel.x + 30f, panel.yMax - 84f, bw, ButtonHeight), Loc.T("menu.back_esc"), false)) page = Page.Main;
        if (DrawButton(new Rect(panel.x + 60f + bw, panel.yMax - 84f, bw, ButtonHeight), Loc.T("menu.start_enter"), true)) StartNewGame();
    }

    void StartNewGame()
    {
        string name = SaveProfiles.Clean(typedName);
        if (name.Length == 0) return;   // a name is needed
        if (!SaveProfiles.Create(name, replaceIndex)) return;
        GUI.FocusControl(null);
        page = Page.Main;
        StartGame();   // the sticker peels, then the map (the tutorial first, for a new save)
    }

    // Continue: up to three saves, 1 / 2 / 3. D switches to deleting. Replace: the one New Game overwrites
    void DrawSlots(float w, bool replacing)
    {
        var slots = SaveProfiles.Slots;
        float rowH = ButtonHeight, gap = 12f;
        float h = 96f + slots.Count * (rowH + gap) + ButtonHeight + 30f;
        Rect panel = new Rect((w - 600f) * 0.5f, 270f, 600f, h);
        DrawPanel(panel);
        string head = replacing ? Loc.F("menu.all_saves_are_used_pick_one_to", SaveProfiles.MaxSlots)
                    : deleting ? Loc.T("menu.delete_which_save_it_can_t_be") : Loc.T("menu.continue_as");
        GUI.Label(new Rect(panel.x + 30f, panel.y + 24f, panel.width - 60f, 50f), head, bodyStyle);

        float y = panel.y + 80f;
        for (int i = 0; i < slots.Count; i++)
        {
            SaveProfiles.Slot slot = slots[i];
            string label = (i + 1) + "   " + slot.name + "   " + (slot.saved ?? "");
            if (deleting && !replacing) label = Loc.F("menu.delete", slot.name, (i + 1));
            else label += "   [" + (i + 1) + "]";
            Color? tint = deleting && !replacing ? Danger : (Color?)null;
            if (DrawButton(new Rect(panel.x + 30f, y, panel.width - 60f, rowH), label, !deleting, tint, KeyCode.Alpha1 + i)
                || KeyHotkeys.Pressed(KeyCode.Keypad1 + i))
            {
                if (replacing) { replaceIndex = i; typedName = ""; nameFocused = false; page = Page.NewName; }
                else if (deleting)
                {
                    SaveProfiles.Delete(i);
                    deleting = false;
                    if (SaveProfiles.Slots.Count == 0) page = Page.Main;
                }
                else
                {
                    SaveProfiles.Pick(i);
                    page = Page.Main;
                    StartGame();
                }
                return;
            }
            y += rowH + gap;
        }

        float bw = (panel.width - 90f) * 0.5f;
        float by = panel.yMax - ButtonHeight - 20f;
        if (DrawButton(new Rect(panel.x + 30f, by, bw, ButtonHeight), Loc.T("menu.back_esc"), false)) { page = Page.Main; deleting = false; }
        if (!replacing && DrawButton(new Rect(panel.x + 60f + bw, by, bw, ButtonHeight), deleting ? Loc.T("menu.cancel_delete_d") : Loc.T("menu.delete_a_save_d"), false, null, KeyCode.D))
            deleting = !deleting;
    }

    // Settings: every key the game uses, and the Sound card
    static string[,] Controls { get { if (ControlsLocalizedRevision != Loc.Revision) { ControlsLocalizedRevision = Loc.Revision; ControlsLocalized = null; } if (ControlsLocalized == null) ControlsLocalized = new string[,] {
        { Loc.T("menu.move"), Loc.T("menu.w_a_s_d_or_arrow_keys") },
        { Loc.T("menu.character_skill"), Loc.T("menu.k_hold_for_held_skills") },
        { Loc.T("menu.cut_nearby_ropes"), Loc.T("menu.j") },
        { Loc.T("menu.pause_back"), Loc.T("menu.esc") },
        { Loc.T("menu.restart_the_round"), Loc.T("menu.r") },
        { Loc.T("menu.back_to_map_after_a_win"), Loc.T("menu.enter") },
        { Loc.T("menu.talk_play_as_a_friend_camp"), Loc.T("menu.e_enter") },
        { Loc.T("menu.next_line_skip_a_film"), Loc.T("menu.any_key") },
        { Loc.T("menu.story_choices"), Loc.T("menu.1_2_left_right_a_d") },
        { Loc.T("menu.store_buy_leave"), Loc.T("menu.1_5_esc_or_e") },
        { Loc.T("menu.music_store"), Loc.T("menu.up_down_or_w_s_enter_or") },
        { Loc.T("menu.pause_menu"), Loc.T("menu.s_sound_r_restart_q_quit") },
        { Loc.T("menu.sound_card"), Loc.T("menu.up_down_pick_left_right_volume_m") },
        { Loc.T("menu.developer_console"), Loc.T("menu.needs_a_login") },
    }; return ControlsLocalized; } }

    static string[,] ControlsLocalized;
    static int ControlsLocalizedRevision = -1;

    void DrawSettings(float w, float h)
    {
        if (DrawButton(new Rect((w - 760f) * 0.5f, 228f, 760f, 30f),
            Loc.F("menu.language_current", GameLanguages.Find(Loc.Language).NativeName), false)) page = Page.Language;
        int n = Controls.GetLength(0);
        float rowH = 26f;
        Rect panel = new Rect((w - 760f) * 0.5f, 262f, 760f, Mathf.Min(h - 280f, 74f + n * rowH + ButtonHeight + 30f));
        // art: the rows fit the panel (the panel stops below the logo, so a long list tightens its rows
        // instead of running under the buttons)
        rowH = Mathf.Clamp((panel.height - 74f - ButtonHeight - 30f) / Mathf.Max(1, n), 15f, 26f);
        int rowFont = Mathf.Clamp(Mathf.RoundToInt(rowH * 0.62f), 11, 16);
        DrawPanel(panel);
        var left = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleLeft, fontSize = rowFont, wordWrap = false };
        var right = new GUIStyle(left) { fontStyle = FontStyle.Bold };
        right.normal.textColor = Gold;
        GUI.Label(new Rect(panel.x, panel.y + 14f, panel.width, 30f), Loc.T("menu.controls"), bodyStyle);
        float y = panel.y + 48f;
        for (int i = 0; i < n; i++)
        {
            GUI.Label(new Rect(panel.x + 40f, y, 330f, rowH), Controls[i, 0], left);
            GUI.Label(new Rect(panel.x + 380f, y, panel.width - 420f, rowH), Controls[i, 1], right);
            y += rowH;
        }
        float bw = (panel.width - 90f) * 0.5f;
        float by = panel.yMax - ButtonHeight - 16f;
        if (DrawButton(new Rect(panel.x + 30f, by, bw, ButtonHeight), Loc.T("menu.back_esc"), false)) page = Page.Main;
        if (DrawButton(new Rect(panel.x + 60f + bw, by, bw, ButtonHeight), Loc.T("menu.sound_s"), false, null, KeyCode.S)) SoundPanel.Show();
    }

    void DrawLanguages(float w, float h)
    {
        Rect panel = new Rect((w - 900f) * 0.5f, 262f, 900f, Mathf.Min(h - 280f, 430f));
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 12f, panel.width - 40f, 30f), Loc.T("menu.select_language"), bodyStyle);
        var automaticStyle = new GUIStyle(buttonStyle) { fontSize = 19 };
        automaticStyle.normal.textColor = !Loc.HasManualLanguage ? Gold : Cream;
        if (GUI.Button(new Rect(panel.x + 24f, panel.y + 44f, panel.width - 48f, 34f),
            Loc.T("menu.automatic_language"), automaticStyle) && Loc.HasManualLanguage)
        {
            Loc.UseAutomaticLanguage();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            GUIUtility.ExitGUI();
        }
        float cellH = Mathf.Min(44f, (panel.height - 172f) / 5f);
        for (int i = 0; i < GameLanguages.All.Length; i++)
        {
            var item = GameLanguages.All[i];
            Rect cell = new Rect(panel.x + 24f + (i % 3) * 288f, panel.y + 88f + (i / 3) * cellH, 276f, cellH - 4f);
            var style = new GUIStyle(buttonStyle) { font = LocalizationFonts.ForLanguage(item.Folder), fontSize = 19 };
            style.normal.textColor = Loc.HasManualLanguage && item.Folder == Loc.Language ? Gold : Cream;
            // Native names are deliberately not translated into the currently selected language.
            if (GUI.Button(cell, item.NativeName, style) && (!Loc.HasManualLanguage || item.Folder != Loc.Language))
            {
                Loc.SetLanguage(item.Folder);
                ControlsLocalized = null;
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                GUIUtility.ExitGUI();
            }
        }
        GUI.Label(new Rect(panel.x + 24f, panel.yMax - 82f, panel.width - 48f, 32f), Loc.T("menu.language_hint"), footStyle);
        if (DrawButton(new Rect(panel.center.x - 150f, panel.yMax - 48f, 300f, 36f), Loc.T("menu.back_esc"), false)) page = Page.Settings;
    }

    void Play()
    {
        // The picked save is already in place (SaveProfiles); the map opens on it
        GameFlow.Instance.OpenMap();
    }

    bool DrawButton(Rect rect, string label, bool primary, Color? tint = null, KeyCode hotkey = KeyCode.None)
    {
        bool hot = rect.Contains(Event.current.mousePosition);
        Color before = GUI.backgroundColor;
        GUI.backgroundColor = tint ?? (crafted ? (hot ? FeltHot : FeltTint) : (hot ? ButtonHot : Button));
        GUI.Box(rect, GUIContent.none, box);
        GUI.backgroundColor = before;

        if (primary && tint == null)
        {
            // A gold bar on the left marks the main choice (art: a gold paper tab)
            GUI.backgroundColor = Gold;
            if (crafted) GUI.Box(new Rect(rect.x - 10f, rect.y + 6f, 22f, rect.height - 12f), GUIContent.none, paperBox);
            else GUI.Box(new Rect(rect.x, rect.y, 6f, rect.height), GUIContent.none, box);
            GUI.backgroundColor = before;
        }
        buttonStyle.normal.textColor = hot ? Gold : (crafted ? Cream : TextBright);
        if (tint != null) buttonStyle.normal.textColor = TextBright;
        // art: the title screen stays soft: menu buttons show their words only, never key hints. The keys work
        // the same, and the Settings page's controls list is where they are shown
        string words = KeyCaps.Plain(label);
        var fitted = new GUIStyle(buttonStyle);
        while (fitted.fontSize > 13 && fitted.CalcSize(new GUIContent(words)).x > rect.width - 24f) fitted.fontSize--;
        bool pressed = GUI.Button(rect, words, fitted)
                    || (hotkey != KeyCode.None && KeyHotkeys.Pressed(hotkey));
        if (pressed) Sfx.Ui("ui_click");   // sound
        return pressed;
    }

    void DrawPanel(Rect rect)
    {
        Color before = GUI.backgroundColor;
        GUI.backgroundColor = crafted ? FeltHot : Panel;
        GUI.Box(rect, GUIContent.none, box);
        GUI.backgroundColor = before;
    }

    void EnsureStyles()
    {
        if (box != null) return;

        gradient = new Texture2D(1, 64, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < 64; i++) gradient.SetPixel(0, i, Color.Lerp(BgBottom, BgTop, i / 63f));
        gradient.Apply();

        rounded = WorldMapController.MakeRounded(Radius);
        box = new GUIStyle { border = new RectOffset(Radius, Radius, Radius, Radius) };
        box.normal.background = rounded;
        paperBox = box;

        // Art (papercraft): painted title backdrop, stitched felt buttons, a gold paper tab
        Sprite backdrop = ArtLibrary.Get("Menu/TitleBackdrop");
        Sprite felt = ArtLibrary.Get("UI/FeltPanel");
        Sprite paper = ArtLibrary.Get("UI/PaperCard");
        if (backdrop != null) titleArt = backdrop.texture;
        Sprite logoArt = ArtLibrary.Get("Menu/Logo");
        if (logoArt != null) logo = logoArt.texture;
        if (felt != null)
        {
            box = new GUIStyle { border = new RectOffset(24, 24, 24, 24) };
            box.normal.background = felt.texture;
            crafted = true;
        }
        if (paper != null)
        {
            paperBox = new GUIStyle { border = new RectOffset(20, 20, 20, 20) };
            paperBox.normal.background = paper.texture;
        }

        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = Gold;
        taglineStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        taglineStyle.normal.textColor = TextDim;
        buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, alignment = TextAnchor.UpperCenter };
        bodyStyle.normal.textColor = TextBright;
        nameStyle = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
        // art: a paper card with dark ink in the game's body type, instead of Unity's white text box
        if (ArtLibrary.PaperBox(nameStyle))
        {
            nameStyle.hover.background = nameStyle.focused.background = nameStyle.active.background = nameStyle.normal.background;
            Color ink = new Color(0.24f, 0.16f, 0.1f);
            nameStyle.normal.textColor = nameStyle.hover.textColor = nameStyle.focused.textColor = nameStyle.active.textColor = ink;
            nameStyle.padding = new RectOffset(18, 18, 6, 6);
            if (PaperType.Body != null) nameStyle.font = PaperType.Body;
        }
        footStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
        footStyle.normal.textColor = TextDim;
        if (crafted) { taglineStyle.normal.textColor = Cream; footStyle.normal.textColor = Cream; }
        if (PaperType.Display != null) titleStyle.font = PaperType.Display;   // art: hand-cut title letters
    }
}
