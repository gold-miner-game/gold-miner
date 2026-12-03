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
    const string Commands = "Available commands: spawn <enemy> [count], checkmode <True|False>, stopmotion <on|off>, money <amount>, pass, good <item_name>, unlock. Tab completes a unique name.";
    string feedback = Commands;
    string CheckModeStatus => "checkmode: " + (checkMode ? "TRUE" : "FALSE");
    string StopMotionStatus => StopMotion.Enabled ? "stopmotion: ON (8 poses/s)" : "stopmotion: OFF (characters smooth, gait off)";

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
            feedback = "Logged in as " + loginUser.Trim() + ". " + Commands;
        }
        else
        {
            loginMessage = "Wrong username or password.";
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
                feedback = "Usage: stopmotion on or stopmotion off. " + StopMotionStatus;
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
                feedback = "Usage: checkmode True or checkmode False. " + CheckModeStatus;
                return;
            }
            checkMode = enabled;
            if (!checkMode) ResumeCheckPause();
            feedback = CheckModeStatus + (checkMode
                ? ". Close the console; Space pauses/continues gameplay."
                : ". Space no longer pauses/continues gameplay.");
            return;
        }
        if (string.Equals(verb, "money", StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount))
            {
                feedback = "Usage: money <amount> (a whole number, e.g. money 1000).";
                return;
            }
            CrossLevelStatus player = CrossLevelStatus.Ensure();
            long balance = (long)player.getWallet() + amount;
            if (balance < int.MinValue || balance > int.MaxValue)
            {
                feedback = "That amount would exceed the wallet's supported range. Balance unchanged.";
                return;
            }
            player.addWallet(amount);
            StoreView.RefreshWallet();
            feedback = "Wallet: " + player.WalletLabel() + ".";
            return;
        }
        if (string.Equals(entered, "pass", StringComparison.OrdinalIgnoreCase))
        {
            LevelLoader loader = FindFirstObjectByType<LevelLoader>();
            GameManager round = GameManager.Instance;
            if (loader == null || loader.IsMazeLevel || MapHub.Active != null || round == null || !round.IsPlaying)
            {
                feedback = "pass requires an active level or tutorial.";
                return;
            }
            feedback = "Level passed. All remaining treasure collected and banked.";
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
            feedback = "Unknown command: " + entered + "\n" + Commands;
            return;
        }
        GameUnlocks.UnlockEverything();
        feedback = "Available content unlocked. Hidden characters stay locked. Saved. Opening the map.";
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
            feedback = "Press Enter to run: " + command;
        }
        else if (matches.Count == 0) feedback = "No completion found. " + Commands;
        else
        {
            string common = matches[0];
            foreach (string match in matches)
                while (!match.StartsWith(common, StringComparison.OrdinalIgnoreCase))
                    common = common.Substring(0, common.Length - 1);
            if (common.Length > entered.Length) command = common;
            feedback = "Matches: " + string.Join(", ", matches);
        }
    }

    void OnGUI()
    {
        if (!open) return;
        GUI.depth = -10000;
        ScreenFrame.BeginGUI();
        GUI.ModalWindow(GetInstanceID(), new Rect(0, 0, ScreenFrame.GuiWidth, ScreenFrame.GuiHeight),
            DrawConsole, "Developer Console");
    }

    void DrawConsole(int id)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true, richText = false };
        if (!loggedIn)
        {
            GUI.Label(new Rect(28, 45, 1224, 40), "Log in to use the console. Tab switches field, Enter continues, Esc closes.", style);
            GUI.Box(new Rect(24, 100, 640, 48), GUIContent.none);
            GUI.Label(new Rect(36, 106, 620, 40), "Username: " + loginUser + (typingPassword ? "" : "_"), style);
            GUI.Box(new Rect(24, 160, 640, 48), GUIContent.none);
            GUI.Label(new Rect(36, 166, 620, 40), "Password: " + new string('*', loginPass.Length) + (typingPassword ? "_" : ""), style);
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
            "spawn <enemy> [count] — create 1-20 enemies nearby (default 1).\n" +
            "    hook, gold_hook, chaser, launcher, builder (e.g. spawn launcher 3).\n" +
            "checkmode <True|False> — enable/disable Space pause/continue (default: FALSE).\n" +
            "stopmotion <on|off> — the cast on the stop-motion clock (8 poses/s): movement, hooks, aim, rocking, puppet parts, gait, roll spin, Elsa breath (default: off); off runs them smooth. Effects, props and UI stay stop-motion.\n" +
            "money <amount> — add to the wallet (e.g. money 1000).\n" +
            "pass — win this level/tutorial and bank all remaining treasure.\n" +
            "good <item_name> — grant a free effect (e.g. good Time Machine). Tab completes a unique name.\n" +
            "unlock — unlock available content and open the map; hidden characters stay locked (saved).", style);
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
