using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Available in every scene and player build without adding anything to saved scenes.
[DefaultExecutionOrder(-10000)]
public class DeveloperConsole : MonoBehaviour
{
    static DeveloperConsole instance;
    static int consumedFrame = -1;
    public static bool IsOpen => instance != null && instance.open;
    public static bool CapturesInput => IsOpen || (instance != null && instance.checkPaused) || consumedFrame == Time.frameCount;

    readonly List<EventSystem> suspended = new List<EventSystem>();
    Keyboard keyboard;
    bool open;
    bool checkMode = false;
    bool checkPaused;
    float scaleBeforeCheckPause;
    float previousTimeScale;
    string command = "";
    static string Commands => Loc.T("console.available_commands_spawn_count_checkmode_stopmotion_money");
    string feedback;   // set in Awake: the text is read from Localization, which can't happen while Unity builds the object
    string CheckModeStatus => Loc.F("console.checkmode", (checkMode ? Loc.T("console.true") : Loc.T("console.false")));
    string StopMotionStatus => StopMotion.Enabled ? Loc.T("console.stopmotion_on_8_poses_s") : Loc.T("console.stopmotion_off_characters_smooth_gait_off");

    // --- Login: the console asks for a username and password once per game launch -----------------
    // Only the SHA-256 of the one allowed account is kept here, never the words themselves.
    const string UserHash = "6ccac97f1a1042d3afc410b055903577b4f4cf4f4dca47ac27d58522074bd8f8";
    const string PassHash = "7b6ea9ceadb5aa2c2e4938c441b940e191a7fe0e9af05e22f50ea386a095b907";
    static bool loggedIn;          // this launch only: not saved, so the next launch asks again
    string loginUser = "", loginPass = "";
    bool typingPassword;
    string loginMessage = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; consumedFrame = -1; loggedIn = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (instance == null) new GameObject("Developer Console").AddComponent<DeveloperConsole>();
    }

    void Awake()
    {
        feedback = Commands;
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += SceneLoaded;
    }

    void Update()
    {
        if (keyboard != Keyboard.current)
        {
            if (keyboard != null) keyboard.onTextInput -= ReceiveText;
            keyboard = Keyboard.current;
            if (keyboard != null) keyboard.onTextInput += ReceiveText;
        }
        if (keyboard == null) return;
        if (keyboard.backquoteKey.wasPressedThisFrame)
        {
            SetOpen(!open);
            return;
        }
        if (!open)
        {
            if (keyboard.spaceKey.wasPressedThisFrame) ToggleCheckPause();
            return;
        }
        if (keyboard.escapeKey.wasPressedThisFrame) { SetOpen(false); return; }
        if (!loggedIn) { UpdateLogin(); return; }
        if (keyboard.backspaceKey.wasPressedThisFrame && command.Length > 0)
            command = command.Substring(0, command.Length - 1);
        if (keyboard.tabKey.wasPressedThisFrame) CompleteCommand();
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            ExecuteCommand();
    }

    void ReceiveText(char character)
    {
        if (!open || char.IsControl(character) || character == '`' || character == '~') return;
        if (!loggedIn)
        {
            if (typingPassword) { if (loginPass.Length < 40) loginPass += character; }
            else if (loginUser.Length < 40) loginUser += character;
            return;
        }
        if (command.Length < 120) command += character;
    }

    // Username, then password: Tab / Enter moves on, Enter on the password checks both
    void UpdateLogin()
    {
        if (keyboard.backspaceKey.wasPressedThisFrame)
        {
            if (typingPassword && loginPass.Length > 0) loginPass = loginPass.Substring(0, loginPass.Length - 1);
            else if (!typingPassword && loginUser.Length > 0) loginUser = loginUser.Substring(0, loginUser.Length - 1);
        }
        if (keyboard.tabKey.wasPressedThisFrame) typingPassword = !typingPassword;
        if (!keyboard.enterKey.wasPressedThisFrame && !keyboard.numpadEnterKey.wasPressedThisFrame) return;
        if (!typingPassword) { typingPassword = true; return; }
        if (Sha256(loginUser.Trim()) == UserHash && Sha256(loginPass) == PassHash)
        {
            loggedIn = true;
            loginMessage = "";
            feedback = Loc.F("console.logged_in_as", loginUser.Trim(), Commands);
        }
        else
        {
            loginMessage = Loc.T("console.wrong_username_or_password");
            typingPassword = false;
        }
        loginUser = loggedIn ? "" : loginUser;
        loginPass = "";
    }

    static string Sha256(string text)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
            var hex = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }
    }

    void SetOpen(bool value)
    {
        consumedFrame = Time.frameCount;
        open = value;
        if (!loggedIn) { loginPass = ""; typingPassword = loginUser.Length > 0; }   // never keep a half-typed password
        if (value)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SuspendUI();
        }
        else
        {
            foreach (EventSystem system in suspended)
                if (system != null) system.enabled = true;
            suspended.Clear();
            Time.timeScale = previousTimeScale;
        }
    }

    void SuspendUI()
    {
        foreach (EventSystem system in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            if (system.enabled) { suspended.Add(system); system.enabled = false; }
    }

    void LateUpdate()
    {
        if (checkPaused) Time.timeScale = 0f;
        if (!open) return;
        Time.timeScale = 0f;
        SuspendUI();
    }

    void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (open) SetOpen(false);
        if (checkPaused) { checkPaused = false; Time.timeScale = 1f; }
    }

    void ToggleCheckPause()
    {
        GameManager round = GameManager.Instance;
        if (!checkMode || open || round == null || !round.IsPlaying) return;
        HUDController hud = FindFirstObjectByType<HUDController>();
        if (!checkPaused && hud != null && hud.IsPaused) return;
        consumedFrame = Time.frameCount;
        if (checkPaused) ResumeCheckPause();
        else
        {
            scaleBeforeCheckPause = Time.timeScale;
            checkPaused = true;
            Time.timeScale = 0f;
        }
    }

    void ResumeCheckPause()
    {
        if (!checkPaused) return;
        checkPaused = false;
        // Closing the console must restore the resumed clock, rather than reapply the pause.
        if (open) previousTimeScale = scaleBeforeCheckPause;
        else Time.timeScale = scaleBeforeCheckPause;
    }

    void ExecuteCommand()
    {
        string entered = command.Trim();
        command = "";
        if (entered.Length == 0) return;
        int separator = entered.IndexOfAny(new[] { ' ', '\t' });
        string verb = separator < 0 ? entered : entered.Substring(0, separator);
        string argument = separator < 0 ? "" : entered.Substring(separator).Trim();
        if (string.Equals(verb, "spawn", StringComparison.OrdinalIgnoreCase))
        {
            feedback = EnemySpawnCommand.Execute(argument);
            return;
        }
        if (string.Equals(verb, "stopmotion", StringComparison.OrdinalIgnoreCase))
        {
            bool turnOn = string.Equals(argument, "on", StringComparison.OrdinalIgnoreCase);
            if (!turnOn && !string.Equals(argument, "off", StringComparison.OrdinalIgnoreCase))
            {
                feedback = Loc.F("console.usage_stopmotion_on_or_stopmotion_off", StopMotionStatus);
                return;
            }
            StopMotion.Enabled = turnOn;
            feedback = StopMotionStatus + ".";
            return;
        }
        if (string.Equals(verb, "checkmode", StringComparison.OrdinalIgnoreCase))
        {
            if (!bool.TryParse(argument, out bool enabled))
            {
                feedback = Loc.F("console.usage_checkmode_true_or_checkmode_false", CheckModeStatus);
                return;
            }
            checkMode = enabled;
            if (!checkMode) ResumeCheckPause();
            feedback = CheckModeStatus + (checkMode
                ? Loc.T("console.close_the_console_space_pauses_continues_gameplay")
                : Loc.T("console.space_no_longer_pauses_continues_gameplay"));
            return;
        }
        if (string.Equals(verb, "money", StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount))
            {
                feedback = Loc.T("console.usage_money_a_whole_number_e_g");
                return;
            }
            CrossLevelStatus player = CrossLevelStatus.Ensure();
            long balance = (long)player.getWallet() + amount;
            if (balance < int.MinValue || balance > int.MaxValue)
            {
                feedback = Loc.T("console.that_amount_would_exceed_the_wallet_s");
                return;
            }
            player.addWallet(amount);
            StoreView.RefreshWallet();
            feedback = Loc.F("console.wallet", player.WalletLabel());
            return;
        }
        if (string.Equals(entered, "pass", StringComparison.OrdinalIgnoreCase))
        {
            LevelLoader loader = FindFirstObjectByType<LevelLoader>();
            GameManager round = GameManager.Instance;
            if (loader == null || loader.IsMazeLevel || MapHub.Active != null || round == null || !round.IsPlaying)
            {
                feedback = Loc.T("console.pass_requires_an_active_level_or_tutorial");
                return;
            }
            feedback = Loc.T("console.level_passed_all_remaining_treasure_collected_and");
            SetOpen(false);
            loader.PassCurrentLevel();
            return;
        }
        if (string.Equals(verb, "good", StringComparison.OrdinalIgnoreCase))
        {
            feedback = StoreView.GrantConsoleItem(argument);
            return;
        }
        if (!string.Equals(entered, "unlock", StringComparison.OrdinalIgnoreCase))
        {
            feedback = Loc.F("console.unknown_command", entered, Commands);
            return;
        }
        GameUnlocks.UnlockEverything();
        feedback = Loc.T("console.available_content_unlocked_hidden_characters_stay_locked");
        SetOpen(false);
        GameFlow.Instance.OpenMap();
        // Old scene teardown may release a tutorial freeze; leave the new map running.
        Time.timeScale = 1f;
    }

    void CompleteCommand()
    {
        string entered = command.TrimStart();
        var candidates = new List<string> { "checkmode True", "checkmode False", "stopmotion on", "stopmotion off", "money ", "pass" };
        foreach (string name in StoreView.ConsoleItemNames()) candidates.Add("good " + name);
        foreach (string name in EnemySpawnCommand.Names) candidates.Add("spawn " + name);
        candidates.Add("unlock");
        var matches = candidates.FindAll(candidate => candidate.StartsWith(entered, StringComparison.OrdinalIgnoreCase));
        if (matches.Count == 1)
        {
            command = matches[0];
            feedback = Loc.F("console.press_enter_to_run", command);
        }
        else if (matches.Count == 0) feedback = Loc.F("console.no_completion_found", Commands);
        else
        {
            string common = matches[0];
            foreach (string match in matches)
                while (!match.StartsWith(common, StringComparison.OrdinalIgnoreCase))
                    common = common.Substring(0, common.Length - 1);
            if (common.Length > entered.Length) command = common;
            feedback = Loc.F("console.matches", string.Join(", ", matches));
        }
    }

    void OnGUI()
    {
        if (!open) return;
        GUI.depth = -10000;
        ScreenFrame.BeginGUI();
        GUI.ModalWindow(GetInstanceID(), new Rect(0, 0, ScreenFrame.GuiWidth, ScreenFrame.GuiHeight),
            DrawConsole, Loc.T("console.developer_console"));
    }

    void DrawConsole(int id)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true, richText = false };
        if (!loggedIn)
        {
            GUI.Label(new Rect(28, 45, 1224, 40), Loc.T("console.log_in_to_use_the_console_tab"), style);
            GUI.Box(new Rect(24, 100, 640, 48), GUIContent.none);
            GUI.Label(new Rect(36, 106, 620, 40), Loc.F("console.username", loginUser, (typingPassword ? "" : "_")), style);
            GUI.Box(new Rect(24, 160, 640, 48), GUIContent.none);
            GUI.Label(new Rect(36, 166, 620, 40), Loc.F("console.password", new string('*', loginPass.Length), (typingPassword ? "_" : "")), style);
            if (loginMessage != "")
            {
                var warn = new GUIStyle(style);
                warn.normal.textColor = new Color(1f, 0.4f, 0.35f);
                GUI.Label(new Rect(28, 225, 1200, 40), loginMessage, warn);
            }
            return;
        }
        GUI.Label(new Rect(28, 45, 1224, 80), feedback, style);
        GUI.Box(new Rect(24, 136, 1232, 48), GUIContent.none);
        GUI.Label(new Rect(36, 142, 1200, 40), "> " + command + "_", style);
        GUI.Label(new Rect(28, 205, 1200, 285),
            Loc.T("console.spawn_count_create_1_20_enemies_nearby"), style);
        var statusStyle = new GUIStyle(style);
        statusStyle.normal.textColor = new Color(0.25f, 0.6f, 1f);
        GUI.Label(new Rect(28, 515, 300, 40), CheckModeStatus, statusStyle);
        GUI.Label(new Rect(340, 515, 880, 40), StopMotionStatus, statusStyle);
    }

    void OnDestroy()
    {
        if (instance != this) return;
        ResumeCheckPause();
        if (open) SetOpen(false);
        if (keyboard != null) keyboard.onTextInput -= ReceiveText;
        SceneManager.sceneLoaded -= SceneLoaded;
        instance = null;
    }
}
