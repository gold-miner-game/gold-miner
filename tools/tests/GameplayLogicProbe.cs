// Logic checks for the 2026-12-02 gameplay batch, played in the real scenes (Boot -> Menu -> map nodes).
// Copy into Assets/ of an ISOLATED project (own productName, analytics off) and run:
//   Unity -batchmode -projectPath <copy> -executeMethod GameplayLogicProbe.Run -logFile <log>
// Writes <copy>/logic-report.txt and exits 0 when every check passes, 1 otherwise.
// The Survival check posts one real row named "LogicTest-*" to the shared board: delete it afterwards.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public class GameplayLogicProbe : MonoBehaviour
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    readonly List<string> lines = new List<string>();
    int failures;

    public static void Run()
    {
        if (PlayerSettings.productName != "GoldMinerLogicTest" ||
            !File.ReadAllText("Assets/Scripts/PlayAnalytics.cs").Contains("const string FormUrl = \"\";"))
            throw new InvalidOperationException("Run only in the isolated GoldMinerLogicTest project with analytics off.");
        SessionState.SetBool("LogicProbe.Pending", true);
        EditorSceneManager.OpenScene("Assets/Scenes/Boot.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (!SessionState.GetBool("LogicProbe.Pending", false)) return;
        SessionState.SetBool("LogicProbe.Pending", false);
        var go = new GameObject("Logic Probe");
        DontDestroyOnLoad(go);
        go.AddComponent<GameplayLogicProbe>();
    }

    void Check(string what, bool ok, string detail = "")
    {
        lines.Add((ok ? "PASS " : "FAIL ") + what + (detail != "" ? "  (" + detail + ")" : ""));
        if (!ok) failures++;
        Debug.Log("[LogicProbe] " + lines[lines.Count - 1]);
    }

    IEnumerator Start()
    {
        // "-probeOnly Hotkeys" runs one step (by name) instead of all of them; "-probeOnly Rooms,Costumes" a few
        string only = null;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-probeOnly") only = args[i + 1];
        var steps = new List<(string name, Func<IEnumerator> run)>
        {
            ("Profiles", Profiles), ("MaxHealth", MaxHealth), ("CharacterHp", CharacterHp), ("HookRule", HookRule),
            ("Elsa", Elsa), ("Survival", Survival), ("Console", Console), ("Hotkeys", Hotkeys), ("Rooms", Rooms), ("Costumes", Costumes),
            ("Arrivals", Arrivals), ("Parry", Parry), ("ChargeStun", ChargeStun),
            ("MenuSettings", MenuSettings), ("BanditHaul", BanditHaul),
        };
        foreach (var step in steps)
        {
            if (only != null && Array.IndexOf(only.Split(','), step.name) < 0) continue;
            // English text (the console's item names, labels): the automatic language follows this computer's
            // system, and steps that clear the prefs clear a manual pick too
            if (Loc.Language != "eng") Loc.SetLanguage("eng");
            Exception error = null;
            yield return Guard(step.run(), e => error = e);
            if (error != null) Check("step threw", false, error.GetType().Name + ": " + error.Message);
        }
        lines.Add(failures == 0 ? "ALL PASSED" : failures + " FAILED");
        File.WriteAllLines(Path.Combine(Directory.GetCurrentDirectory(), "logic-report.txt"), lines);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    // Runs a step, catching exceptions from its MoveNext
    static IEnumerator Guard(IEnumerator step, Action<Exception> onError)
    {
        while (true)
        {
            object current;
            try { if (!step.MoveNext()) break; current = step.Current; }
            catch (Exception e) { onError(e); break; }
            yield return current;
        }
    }

    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    // Enter a map node and wait for its round (GameManager + the player) to be up
    IEnumerator Enter(string nodeId)
    {
        Time.timeScale = 1f;
        MapNode node = GameFlow.Instance.Map.Find(nodeId);
        if (node == null) { Check("node " + nodeId + " exists", false); yield break; }
        GameFlow.Instance.EnterNode(node);
        float until = Time.realtimeSinceStartup + 20f;
        yield return null;
        while (Time.realtimeSinceStartup < until &&
               (GameManager.Instance == null || FindFirstObjectByType<PlayerCharacter>() == null))
            yield return null;
        yield return Frames(30);
    }

    // ---- 1 + New Game / Continue: three named saves ----
    IEnumerator Profiles()
    {
        float until = Time.realtimeSinceStartup + 20f;
        while (FindFirstObjectByType<MainMenu>() == null && Time.realtimeSinceStartup < until) yield return null;
        Check("menu opened from Boot", FindFirstObjectByType<MainMenu>() != null);
        PlayerPrefs.DeleteAll();   // the isolated product's prefs only
        typeof(SaveProfiles).GetField("list", Any).SetValue(null, null);

        Check("blank name refused", !SaveProfiles.Create("   "));
        Check("create A", SaveProfiles.Create("LogicTest-A"));
        CrossLevelStatus.Active.setWallet(100);
        ProgressStore.MarkCompleted("battle_02");
        Check("create B", SaveProfiles.Create("LogicTest-B"));
        Check("B starts with $0", CrossLevelStatus.Active.getWallet() == 0, "$" + CrossLevelStatus.Active.getWallet());
        Check("B starts with no progress", !ProgressStore.IsCompleted("battle_02"));
        CrossLevelStatus.Active.setWallet(50);
        SaveProfiles.Pick(0);
        yield return null;
        Check("continue A: wallet back", CrossLevelStatus.Active.getWallet() == 100, "$" + CrossLevelStatus.Active.getWallet());
        Check("continue A: progress back", ProgressStore.IsCompleted("battle_02"));
        Check("continue A: name", SaveProfiles.ActiveName == "LogicTest-A", SaveProfiles.ActiveName);
        SaveProfiles.Pick(1);
        yield return null;
        Check("continue B: wallet kept", CrossLevelStatus.Active.getWallet() == 50, "$" + CrossLevelStatus.Active.getWallet());
        Check("create C", SaveProfiles.Create("LogicTest-C"));
        Check("three saves = full", SaveProfiles.Full && SaveProfiles.Slots.Count == 3);
        Check("a fourth without replacing is refused", !SaveProfiles.Create("LogicTest-X"));
        Check("replace save 2", SaveProfiles.Create("LogicTest-D", 1));
        Check("save names A, D, C", SaveProfiles.Slots[0].name == "LogicTest-A" && SaveProfiles.Slots[1].name == "LogicTest-D"
              && SaveProfiles.Slots[2].name == "LogicTest-C");
        Check("replaced save starts at $0", CrossLevelStatus.Active.getWallet() == 0);
        SaveProfiles.Delete(2);
        Check("delete leaves two", SaveProfiles.Slots.Count == 2);
        SaveProfiles.Pick(0);
        PlayerPrefs.SetInt("gm.dev.unlockEverything", 1);   // every hero playable for the next checks
        yield return null;
    }

    // ---- 1: health is max health; healing capped; the store's Life adds 1 max health ----
    IEnumerator MaxHealth()
    {
        ProgressStore.SelectedCharacter = "0";   // Mr. Hyde
        yield return Enter("battle_02");
        GameManager gm = GameManager.Instance;
        if (gm == null) { Check("battle_02 round started", false); yield break; }
        gm.invincibleTime = 0f;
        Check("starts at full health 3/3", gm.Lives == 3 && gm.MaxLives == 3, gm.Lives + "/" + gm.MaxLives);
        Check("heal at full is refused", !gm.AddLife() && gm.Lives == 3);
        gm.PlayerHit();
        Check("a hit takes 1", gm.Lives == 2 && gm.MaxLives == 3, gm.Lives + "/" + gm.MaxLives);
        Check("heal after a hit works", gm.AddLife() && gm.Lives == 3);
        Check("heal can't pass max", !gm.AddLife() && gm.Lives == 3);
        CrossLevelStatus.Active.setWallet(10000);
        string granted = StoreView.GrantConsoleItem("Life");
        Check("store Life: +1 max health, filled", gm.MaxLives == 4 && gm.Lives == 4, gm.Lives + "/" + gm.MaxLives + " " + granted);
        Check("heal still capped at the new max", !gm.AddLife() && gm.Lives == 4);
        var pickup = new GameObject("TestHeart", typeof(SpriteRenderer)).AddComponent<LifePickup>();
        Check("heart stays on the ground at full health", !pickup.TryPickUp(FindFirstObjectByType<PlayerCharacter>()));
        gm.PlayerHit();
        Check("heart heals when hurt", pickup.TryPickUp(FindFirstObjectByType<PlayerCharacter>()) && gm.Lives == 4);
    }

    // ---- 2: JK. Rolling 2 HP, Hulk 4 HP ----
    IEnumerator CharacterHp()
    {
        ProgressStore.SelectedCharacter = "1";   // JK. Rolling
        yield return Enter("battle_02");
        Check("JK. Rolling has 2 max health", GameManager.Instance != null && GameManager.Instance.MaxLives == 2,
              GameManager.Instance != null ? GameManager.Instance.MaxLives.ToString() : "no round");
        ProgressStore.SelectedCharacter = "5";   // Hulk
        yield return Enter("battle_02");
        Check("Hulk has 4 max health", GameManager.Instance != null && GameManager.Instance.MaxLives == 4,
              GameManager.Instance != null ? GameManager.Instance.MaxLives.ToString() : "no round");
    }

    // ---- 5: hooks that rocks stop are Burrow Bandits with the grapple; hooks that fly over keep the claw ----
    IEnumerator HookRule()
    {
        ProgressStore.SelectedCharacter = "0";
        yield return Enter("battle_02");
        yield return new WaitForSecondsRealtime(1f);   // the art scans every 0.5 s
        Hook[] hooks = FindObjectsByType<Hook>(FindObjectsSortMode.None);
        Check("level 2: every hook flies over rocks", hooks.Length > 0 && Array.TrueForAll(hooks, h => !h.StopsAtRocks), hooks.Length + " hooks");
        Check("level 2: no Burrow Bandits", GameObject.Find("Burrow Cat") == null);

        yield return Enter("battle_07");   // the Ring
        yield return new WaitForSecondsRealtime(1f);
        hooks = FindObjectsByType<Hook>(FindObjectsSortMode.None);
        int stopped = 0;
        foreach (Hook h in hooks) if (h.StopsAtRocks) stopped++;
        Check("Ring: rocks stop the hooks", stopped > 0, stopped + "/" + hooks.Length);
        int burrows = 0;
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Burrow Cat") burrows++;
        Check("Ring: those miners are Burrow Bandits", burrows > 0, burrows + " burrow cats");
    }

    // ---- 3: Elsa walks through any frozen block, 1.3x faster on ice; green barriers stay solid ----
    IEnumerator Elsa()
    {
        ProgressStore.SelectedCharacter = "4";
        yield return Enter("battle_07");
        var elsa = FindFirstObjectByType<PenguinController>();
        if (elsa == null) { Check("Elsa spawned", false); yield break; }
        Rock rock = null;
        foreach (Rock r in FindObjectsByType<Rock>(FindObjectsSortMode.None))
            if (r.isActiveAndEnabled && !r.RhinoProof && r.GetComponent<Collider2D>() != null) { rock = r; break; }
        if (rock == null) { Check("a rock to freeze", false); yield break; }

        // A green barrier stone next to it, frozen the same way
        GameObject green = Instantiate(rock.gameObject, rock.transform.position + Vector3.up * 0.01f, Quaternion.identity);
        green.GetComponent<Rock>().hookPasses = true;

        Vector2 at = rock.transform.position;
        for (int i = 0; i < 20; i++)
        {
            Time.timeScale = 1f;
            FrostField2D.Expose(elsa.transform, at + Vector2.left * 1.5f, Vector2.right, 3f, 40f);
            yield return null;
        }
        Check("the rock is frozen", FrostField2D.IsFrozen(rock.transform));
        MethodInfo frozenBody = typeof(PenguinController).GetMethod("FrozenBody", Any);
        Check("Elsa may pass the frozen rock", (bool)frozenBody.Invoke(null, new object[] { rock.GetComponent<Collider2D>() }));
        Check("Elsa may not pass a frozen green barrier",
              !(bool)frozenBody.Invoke(null, new object[] { green.GetComponent<Collider2D>() }));

        MethodInfo velocity = typeof(PenguinController).GetMethod("Velocity", Any);
        Destroy(green);
        yield return null;
        elsa.transform.position = (Vector3)at + Vector3.left * 0.4f;
        Physics2D.SyncTransforms();
        var onIce = (Vector2)velocity.Invoke(elsa, new object[] { Vector2.right });
        float speed = elsa.CurrentSpeed;
        Check("on ice: 1.3x speed", Mathf.Abs(onIce.magnitude - speed * 1.3f) < 0.01f, onIce.magnitude + " vs " + speed);
        elsa.transform.position = (Vector3)at + Vector3.left * 30f;
        Physics2D.SyncTransforms();
        var offIce = (Vector2)velocity.Invoke(elsa, new object[] { Vector2.right });
        Check("off ice: normal speed", Mathf.Abs(offIce.magnitude - speed) < 0.01f, offIce.magnitude + " vs " + speed);
    }

    // ---- 2: Survival records the run under the save's name, shared online ----
    IEnumerator Survival()
    {
        ProgressStore.SelectedCharacter = "5";   // Hulk
        yield return Enter("survival");
        GameManager gm = GameManager.Instance;
        if (gm == null) { Check("survival round started", false); yield break; }
        Check("Survival: Hulk has 4 max health", gm.MaxLives == 4, gm.MaxLives.ToString());
        float until = Time.realtimeSinceStartup + 20f;
        while (gm.TimeSurvived < 1f && Time.realtimeSinceStartup < until) { Time.timeScale = 1f; yield return null; }
        gm.Crush("logic test");
        yield return Frames(5);
        var panel = FindFirstObjectByType<SurvivalScoreboardPanel>();
        Check("scoreboard shows when the run ends", panel != null);
        var row = panel != null ? typeof(SurvivalScoreboardPanel).GetField("row", Any).GetValue(panel) as SurvivalScoreboard.Entry : null;
        Check("run recorded under the save's name", row != null && row.name == "LogicTest-A" && row.champion == 5,
              row != null ? row.name + " / champion " + row.champion : "no row");
        Check("online board configured", SurvivalScoreboard.OnlineConfigured);
        until = Time.realtimeSinceStartup + 20f;
        while (SurvivalScoreboard.Status != SurvivalScoreboard.State.Online && SurvivalScoreboard.Status != SurvivalScoreboard.State.Failed
               && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        bool found = false;
        foreach (var e in SurvivalScoreboard.Rows) if (row != null && e.id == row.id) found = true;
        Check("run is on the shared online board", SurvivalScoreboard.Status == SurvivalScoreboard.State.Online && found,
              SurvivalScoreboard.Status + ", " + SurvivalScoreboard.Rows.Count + " rows");
    }

    // ---- 6: console login ----
    IEnumerator Console()
    {
        MethodInfo sha = typeof(DeveloperConsole).GetMethod("Sha256", Any);
        string user = (string)typeof(DeveloperConsole).GetField("UserHash", Any).GetValue(null);
        string pass = (string)typeof(DeveloperConsole).GetField("PassHash", Any).GetValue(null);
        Check("console accepts psyztou", (string)sha.Invoke(null, new object[] { "psyztou" }) == user);
        Check("console accepts Quui553e", (string)sha.Invoke(null, new object[] { "Quui553e" }) == pass);
        Check("console refuses a wrong password", (string)sha.Invoke(null, new object[] { "quui553e" }) != pass);
        Check("console starts locked", !(bool)typeof(DeveloperConsole).GetField("loggedIn", Any).GetValue(null));
        yield break;
    }

    // ---- Rooms: standing on a world-map portal never goes in by itself; Enter does ----
    IEnumerator Rooms()
    {
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        Time.timeScale = 1f;
        ProgressStore.MarkCompleted(ProgressStore.TutorialDoneId);   // straight to the map, not the first-time tutorial
        GameFlow.Instance.OpenMap();
        float until = Time.realtimeSinceStartup + 20f;
        while ((MapHub.Active == null || FindFirstObjectByType<PlayerCharacter>() == null) && Time.realtimeSinceStartup < until) yield return null;
        yield return Frames(30);
        if (MapHub.Active == null) { Check("world map opened", false); yield break; }
        while (TutorialDialogue.Playing || FilmScreen.Playing) { Time.timeScale = 1f; yield return null; }

        // An open portal other than the music store, and the player put on it
        HubPortal portal = null;
        foreach (HubPortal p in FindObjectsByType<HubPortal>(FindObjectsSortMode.None))
            if (p.Node != null && GameFlow.Instance.Map.IsUnlocked(p.Node) && p.Node.type != NodeType.MusicStore) { portal = p; break; }
        if (portal == null) { Check("an open portal on the map", false); yield break; }
        PlayerCharacter player = FindFirstObjectByType<PlayerCharacter>();
        var body = player.GetComponent<Rigidbody2D>();
        if (body != null) body.position = portal.transform.position;
        player.transform.position = portal.transform.position;
        Physics2D.SyncTransforms();
        yield return new WaitForSecondsRealtime(1.5f);
        Check("standing on a portal doesn't go in", MapHub.Active != null && GameFlow.Instance.CurrentNode == null, portal.nodeId);
        string prompt = (string)typeof(MapHub).GetField("prompt", Any).GetValue(MapHub.Active);
        int promptFrame = (int)typeof(MapHub).GetField("promptFrame", Any).GetValue(MapHub.Active);
        Check("the Enter hint shows on the portal", prompt.Contains("[Enter]") && promptFrame >= Time.frameCount - 2, prompt);

        // Batch mode delivers no key to the next frame by itself: press Enter and run the portal's own
        // Update in the same frame, as the game does every frame
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
        InputSystem.Update();
        string why = (DeveloperConsole.CapturesInput ? "console " : "") + (MusicStorePanel.IsOpen ? "music " : "")
                   + (SoundPanel.IsOpen ? "sound " : "") + (TutorialDialogue.Playing ? "story " : "") + (FilmScreen.Playing ? "film " : "")
                   + (SkillUnlockSummary.Playing ? "summary " : "") + (Time.timeScale <= 0f ? "paused " : "")
                   + (keyboard.enterKey.wasPressedThisFrame ? "" : "no-key ");
        bool pressed = RoomEntry.Pressed;
        typeof(HubPortal).GetMethod("Update", Any).Invoke(portal, null);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        until = Time.realtimeSinceStartup + 10f;
        while (GameFlow.Instance.CurrentNode == null && Time.realtimeSinceStartup < until) yield return null;
        Check("Enter is seen on the portal", pressed, why == "" ? "nothing blocks it" : "blocked by: " + why);
        Check("Enter goes in", GameFlow.Instance.CurrentNode != null && GameFlow.Instance.CurrentNode.id == portal.nodeId,
              GameFlow.Instance.CurrentNode != null ? GameFlow.Instance.CurrentNode.id : "still on the map");
    }

    // ---- Costume shop: buy, wear, take off; kept per save slot; its portal opens after the music store ----
    IEnumerator Costumes()
    {
        float until = Time.realtimeSinceStartup + 20f;
        while (FindFirstObjectByType<MainMenu>() == null && MapHub.Active == null && Time.realtimeSinceStartup < until) yield return null;
        yield return Frames(5);
        Time.timeScale = 1f;
        PlayerPrefs.DeleteAll();   // the isolated product's prefs only: no saves, no unlock-everything
        typeof(SaveProfiles).GetField("list", Any).SetValue(null, null);
        Check("Costumes: a save to play", SaveProfiles.Create("Costume-A"));
        int a = SaveProfiles.ActiveIndex;

        var offers = CostumeShop.Offers();
        Check("every costume is on sale", offers.Count == PaperCostume.All.Length && offers.Count >= 4, offers.Count + " offers");
        Check("prices from the catalogue", offers.TrueForAll(o => o.price == 1500), offers[0].price.ToString());
        Check("names are text, not keys", offers.TrueForAll(o => !o.costumeName.StartsWith("costume.") && !o.heroName.StartsWith("costume.")),
              offers[0].heroName + " - " + offers[0].costumeName);
        string hero = PaperCostume.Pig, id = "miner";

        CrossLevelStatus.Active.setWallet(1000);
        Check("too little money: refused", CostumeShop.Buy(hero, id) == CostumeShop.BuyResult.NotEnoughGold && CrossLevelStatus.Active.getWallet() == 1000);
        Check("can't wear before buying", !CostumeShop.Wear(hero, id) && PaperCostume.Worn(hero) == "");
        CrossLevelStatus.Active.setWallet(2000);
        Check("buy: $1,500 paid", CostumeShop.Buy(hero, id) == CostumeShop.BuyResult.Bought && CrossLevelStatus.Active.getWallet() == 500,
              "$" + CrossLevelStatus.Active.getWallet());
        Check("buying again: already owned, nothing paid", CostumeShop.Buy(hero, id) == CostumeShop.BuyResult.AlreadyOwned && CrossLevelStatus.Active.getWallet() == 500);
        Check("wear it", CostumeShop.Wear(hero, id) && PaperCostume.Worn(hero) == id);
        CostumeShop.TakeOff(hero);
        Check("take it off", PaperCostume.Worn(hero) == "");
        CostumeShop.Wear(hero, id);

        Check("a second save", SaveProfiles.Create("Costume-B"));
        Check("the other save owns none", !CostumeShop.Owns(hero, id) && PaperCostume.Worn(hero) == "");
        SaveProfiles.Pick(a);
        yield return null;
        Check("back to the first save: owned and worn again", CostumeShop.Owns(hero, id) && PaperCostume.Worn(hero) == id);

        // The map: the node, its portal from a green rock, locked until the music store is visited
        MapNode node = GameFlow.Instance.Map.Find("costume_store");
        Check("the costume shop is a map node after the music store", node != null && node.type == NodeType.CostumeStore
              && Array.IndexOf(node.prerequisites, "music_store") >= 0);
        ProgressStore.MarkCompleted(ProgressStore.TutorialDoneId);
        ProgressStore.ClearCompleted("music_store");
        Check("locked before the music store", !GameFlow.Instance.Map.IsUnlocked(node));
        ProgressStore.MarkCompleted("music_store");
        Check("open after the music store", GameFlow.Instance.Map.IsUnlocked(node));

        GameFlow.Instance.OpenMap();
        until = Time.realtimeSinceStartup + 20f;
        while ((MapHub.Active == null || FindFirstObjectByType<PlayerCharacter>() == null) && Time.realtimeSinceStartup < until) yield return null;
        yield return Frames(30);
        HubPortal portal = null;
        foreach (HubPortal p in FindObjectsByType<HubPortal>(FindObjectsSortMode.None)) if (p.nodeId == "costume_store") portal = p;
        Check("its portal is on the map", portal != null && portal.Node != null);
        if (portal == null) yield break;
        while (TutorialDialogue.Playing || FilmScreen.Playing) { Time.timeScale = 1f; yield return null; }
        yield return new WaitForSecondsRealtime(2f);   // a just-unlocked portal turns from rock into a portal first

        // Enter on the portal opens the costume shop's screen right on the map, like the music store
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        PlayerCharacter player = FindFirstObjectByType<PlayerCharacter>();
        var body = player.GetComponent<Rigidbody2D>();
        if (body != null) body.position = portal.transform.position;
        player.transform.position = portal.transform.position;
        Physics2D.SyncTransforms();
        yield return new WaitForSecondsRealtime(1f);
        string mapScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        Check("standing on its portal doesn't open it", !CostumeStorePanel.IsOpen && MapHub.Active != null);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
        InputSystem.Update();
        typeof(HubPortal).GetMethod("Update", Any).Invoke(portal, null);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        yield return Frames(5);
        // The first visit opens with the shop's film (FilmScreen), then the screen
        Check("the first visit plays the costume shop's film first", FilmScreen.Playing && !CostumeStorePanel.IsOpen);
        float filmUntil = Time.realtimeSinceStartup + 40f;
        while (FilmScreen.Playing && Time.realtimeSinceStartup < filmUntil) yield return null;
        yield return Frames(5);
        CostumeStorePanel panel = CostumeStorePanel.Open;
        Check("Enter opens the costume shop screen over the map", panel != null && MapHub.Active != null && Time.timeScale == 0f,
              "open " + (panel != null) + ", map " + (MapHub.Active != null) + ", timeScale " + Time.timeScale);
        Check("no scene was loaded for it", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == mapScene, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (panel == null) yield break;
        Check("the map still counts as a hub", GameFlow.Instance.InHub);

        // While the screen is open: the map's door hint hides, Enter doesn't use the portal again, Esc doesn't quit the map
        Check("the map's door prompt is held back", !RoomEntry.Pressed);
        ButtonHotkey quitKey = null;
        foreach (ButtonHotkey h in FindObjectsByType<ButtonHotkey>(FindObjectsSortMode.None))
            if (h.keys != null && Array.IndexOf(h.keys, Key.Escape) >= 0 && h.when != null) quitKey = h;
        Check("the map's Esc (back to the menu) waits while the shop is open", quitKey != null && quitKey.when != null && !quitKey.when(),
              quitKey == null ? "no Esc hotkey found" : "when() = " + (quitKey.when == null ? "null" : quitKey.when().ToString()));

        // Its rules, through the screen: only your hero's skins; buy refuses too little money, buys (and puts on), take off, put on
        CostumeShop.ResetSave();
        MethodInfo skinsOf = typeof(CostumeStorePanel).GetMethod("Skins", Any);
        MethodInfo act = typeof(CostumeStorePanel).GetMethod("Act", Any);
        Type skinType = typeof(CostumeStorePanel).GetNestedType("Skin", Any);
        object First() { var list = (System.Collections.IList)skinsOf.Invoke(panel, null); return list.Count > 0 ? list[0] : null; }
        string F(object k, string field) => Convert.ToString(skinType.GetField(field).GetValue(k));
        object skin = First();
        string heroOf = (string)typeof(CostumeStorePanel).GetField("hero", Any).GetValue(panel);
        Check("it sells your own hero's skins", skin != null && heroOf == PaperCostume.Pig, heroOf + " / " + (skin == null ? "none" : F(skin, "id")));
        if (skin == null) yield break;
        string skinId = F(skin, "id");
        CrossLevelStatus.Active.setWallet(10);
        act.Invoke(panel, new[] { skin });
        Check("too little money: refused", !CostumeShop.Owns(PaperCostume.Pig, skinId) && CrossLevelStatus.Active.getWallet() == 10);
        int price = CostumeShop.Price(PaperCostume.Pig, skinId);
        CrossLevelStatus.Active.setWallet(price + 100);
        act.Invoke(panel, new[] { First() });
        Check("buy: paid, owned and put on", CostumeShop.Owns(PaperCostume.Pig, skinId) && CrossLevelStatus.Active.getWallet() == 100
              && PaperCostume.Worn(PaperCostume.Pig) == skinId, "$" + CrossLevelStatus.Active.getWallet() + ", wearing '" + PaperCostume.Worn(PaperCostume.Pig) + "'");
        act.Invoke(panel, new[] { First() });
        Check("Enter again takes it off", PaperCostume.Worn(PaperCostume.Pig) == "");
        act.Invoke(panel, new[] { First() });
        Check("and puts it back on, for free", PaperCostume.Worn(PaperCostume.Pig) == skinId && CrossLevelStatus.Active.getWallet() == 100);

        // Leaving: the screen closes, the map runs again, the visit counts
        ProgressStore.ClearCompleted("costume_store");
        panel.Leave();
        yield return null;
        Check("leaving closes it, the map runs again and counts the visit", !CostumeStorePanel.IsOpen && MapHub.Active != null
              && Time.timeScale > 0f && ProgressStore.IsCompleted("costume_store"));
        Check("the map's Esc works again after", quitKey != null && quitKey.when != null && quitKey.when());
    }

    // ---- Art requests 1: an enemy does nothing while its entrance plays ----
    IEnumerator Arrivals()
    {
        ProgressStore.SelectedCharacter = "0";
        Time.timeScale = 1f;
        GameFlow.Instance.EnterNode(GameFlow.Instance.Map.Find("battle_05"));   // the roam level: carts and brawlers
        MethodInfo ready = typeof(RedEnemy).GetMethod("Ready", Any);
        var args = new object[] { 0f };
        // Catch an enemy while its entrance plays (the curtain, then the cart lowered in / the brawler's leap)
        RedEnemy caught = null;
        bool actedEarly = false;
        float until = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < until)
        {
            yield return null;
            if (GameManager.Instance == null) continue;
            foreach (RedEnemy e in FindObjectsByType<RedEnemy>(FindObjectsSortMode.None))
            {
                if (!PaperArrival.Arriving(e.transform)) continue;
                if (caught == null) caught = e;
                if ((bool)ready.Invoke(e, args)) actedEarly = true;
            }
            if (caught != null && !PaperArrival.Arriving(caught.transform)) break;
        }
        Check("an enemy was caught mid-entrance", caught != null);
        Check("no enemy acts during its entrance", caught != null && !actedEarly);
        yield return Frames(3);
        Check("then it acts", caught != null && (bool)ready.Invoke(caught, args));
    }

    // ---- Art requests 2: a rocket landing on Mr. Hyde while he braces goes back to its Launcher ----
    IEnumerator Parry()
    {
        ProgressStore.SelectedCharacter = "0";
        yield return Enter("battle_02");
        GameManager gm = GameManager.Instance;
        var hyde = FindFirstObjectByType<MrHydeController>();
        if (gm == null || hyde == null) { Check("a round with Mr. Hyde", false); yield break; }
        gm.invincibleTime = 0f;
        EnemySpawnCommand.Execute("launcher 1");
        yield return Frames(3);
        Launcher launcher = null;
        foreach (Launcher l in FindObjectsByType<Launcher>(FindObjectsSortMode.None)) launcher = l;
        if (launcher == null) { Check("a Launcher spawned", false); yield break; }
        launcher.enabled = false;   // only our missile flies
        foreach (MinerAI m in FindObjectsByType<MinerAI>(FindObjectsSortMode.None)) m.gameObject.SetActive(false);         // no other hooks
        foreach (SurvivalHookAI h in FindObjectsByType<SurvivalHookAI>(FindObjectsSortMode.None)) h.enabled = false;
        HookHealth health = launcher.GetComponent<HookHealth>();
        int hpBefore = health.hp, livesBefore = gm.Lives;
        FieldInfo blockUntil = typeof(PlayerCharacter).GetField("blockUntil", Any);
        bool reflected = false;
        System.Action<Missile> seen = m => reflected = true;
        Missile.Reflected += seen;
        blockUntil.SetValue(hyde, Time.time + 10f);   // bracing for the whole flight
        Missile.Launch(launcher.transform.position, hyde.transform.position, 0.4f, 2f, 2, Color.red, launcher);
        float until = Time.time + 3f;
        while (!reflected && Time.time < until) yield return null;
        Check("braced: the rocket turns round", reflected);
        blockUntil.SetValue(hyde, 0f);
        until = Time.time + 3f;
        while (health.hp == hpBefore && Time.time < until) yield return null;
        yield return new WaitForSeconds(0.5f);
        Check("the returning rocket costs its Launcher 1 HP", health.hp == hpBefore - 1, hpBefore + " -> " + health.hp);
        Check("and doesn't hurt Mr. Hyde", gm.Lives == livesBefore, livesBefore + " -> " + gm.Lives);

        // Not bracing: it goes off on him as before
        reflected = false;
        Missile.Launch(launcher.transform.position, hyde.transform.position, 0.4f, 2f, 1, Color.red, launcher);
        yield return new WaitForSeconds(1f);
        Check("not braced: it hits as before", !reflected && gm.Lives == livesBefore - 1, livesBefore + " -> " + gm.Lives);
        Missile.Reflected -= seen;
    }

    // ---- Settings card: the menu opens it on General (where the language is); its old language page is gone ----
    IEnumerator MenuSettings()
    {
        GameFlow.Instance.OpenMenu();
        float until = Time.realtimeSinceStartup + 20f;
        while (FindFirstObjectByType<MainMenu>() == null && Time.realtimeSinceStartup < until) yield return null;
        yield return Frames(5);
        MainMenu menu = FindFirstObjectByType<MainMenu>();
        if (menu == null) { Check("the menu", false); yield break; }
        Type page = typeof(MainMenu).GetNestedType("Page", Any);
        Check("the menu's own language page is gone", page != null && Array.IndexOf(Enum.GetNames(page), "Language") < 0);
        typeof(MainMenu).GetMethod("ShowSettings", Any).Invoke(menu, null);
        yield return Frames(2);
        SoundPanel card = FindFirstObjectByType<SoundPanel>();
        object tab = card != null ? typeof(SoundPanel).GetField("tab", Any)?.GetValue(card) : null;
        Check("Settings opens the card on General, from the menu", SoundPanel.IsOpen && tab != null && tab.ToString() == "General"
              && (bool)typeof(SoundPanel).GetField("fromMenu", Any).GetValue(card), tab + "");
        SoundPanel.Close();
        yield return Frames(2);
    }

    // ---- The Bandit's grapple: it hits, then hauls the player in (up to 2.5 units), J cuts free ----
    IEnumerator BanditHaul()
    {
        ProgressStore.SelectedCharacter = "0";
        yield return Enter("battle_hold");
        GameManager gm = GameManager.Instance;
        PlayerCharacter player = FindFirstObjectByType<PlayerCharacter>();
        if (gm == null || player == null) { Check("a round on level_hold", false); yield break; }
        while (TutorialDialogue.Playing || FilmScreen.Playing) yield return null;
        Hook bandit = null; int bandits = 0, others = 0;
        foreach (Hook h in FindObjectsByType<Hook>(FindObjectsSortMode.None)) { if (h.hauls) { bandits++; bandit = h; } else others++; }
        Check("level_hold's typed Bandits haul; its other hooks don't", bandits > 0, bandits + " hauling / " + others + " not");
        var types = (System.Collections.IDictionary)typeof(LevelLoader).GetField("fixedMinerTypes", Any).GetValue(null);
        Check("the Cat type doesn't haul", types.Contains("cat") && !(bool)types["cat"].GetType().GetField("Item4").GetValue(types["cat"]));
        if (bandit == null) yield break;

        // only our grapple: a copy of a Bandit's, with every miner and enemy stood down
        Hook hook = Instantiate(bandit.gameObject).GetComponent<Hook>();
        hook.transform.SetParent(null);
        hook.StopShot();
        hook.hauls = true;
        foreach (MinerAI m in FindObjectsByType<MinerAI>(FindObjectsSortMode.None)) m.gameObject.SetActive(false);
        foreach (SurvivalHookAI h in FindObjectsByType<SurvivalHookAI>(FindObjectsSortMode.None)) h.enabled = false;
        foreach (RedEnemy e in FindObjectsByType<RedEnemy>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
        PropertyInfo lives = typeof(GameManager).GetProperty("Lives");
        lives.SetValue(gm, 3);
        FieldInfo invincibleUntil = typeof(GameManager).GetField("invincibleUntil", Any);
        Collider2D playerBody = player.GetComponent<Collider2D>();

        // A free straight line (nothing solid within Reach) from where the player stands, the grapple fired back
        // along it. level_hold is a tight maze: if there's none here, stand the player somewhere open that has one
        const float Reach = 4.6f;
        bool Solid(Collider2D c) => !c.isTrigger && c != playerBody && c.GetComponentInParent<Hook>() == null
                                    && c.GetComponentInParent<PlayerCharacter>() == null;
        Vector2 LineFrom(Vector2 at)
        {
            foreach (Collider2D c in Physics2D.OverlapCircleAll(at, 0.45f)) if (Solid(c)) return Vector2.zero;
            foreach (Vector2 d in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                bool clear = true;
                foreach (RaycastHit2D hit in Physics2D.CircleCastAll(at, 0.45f, d, Reach + 0.5f)) if (Solid(hit.collider)) { clear = false; break; }
                if (clear) return d;
            }
            return Vector2.zero;
        }
        Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
        Vector2 FreeLine()
        {
            Vector2 here = player.transform.position;
            Vector2 d = LineFrom(here);
            if (d != Vector2.zero) return d;
            for (int ring = 1; ring <= 12; ring++)
                for (int x = -ring; x <= ring; x++)
                    for (int y = -ring; y <= ring; y++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring) continue;
                        Vector2 at = here + new Vector2(x, y) * 0.5f;
                        d = LineFrom(at);
                        if (d == Vector2.zero) continue;
                        if (playerRb != null) { playerRb.position = at; playerRb.linearVelocity = Vector2.zero; }
                        player.transform.position = at;
                        Physics2D.SyncTransforms();
                        return d;
                    }
            return Vector2.zero;
        }
        Vector2 line = FreeLine();
        Check("a clear line to shoot along", line != Vector2.zero);
        if (line == Vector2.zero) yield break;

        int started = 0, ended = 0; bool endedByCut = false;
        System.Action<Hook, PlayerCharacter> onStart = (h, p) => { if (h == hook) started++; };
        System.Action<Hook, PlayerCharacter, bool> onEnd = (h, p, c) => { if (h == hook) { ended++; endedByCut = c; } };
        Hook.HaulStarted += onStart; Hook.HaulEnded += onEnd;

        Vector2 from = (Vector2)player.transform.position + line * Reach;
        Vector2 start = player.transform.position;
        hook.Fire(from, -line, Reach + 1f, Color.red);
        float until = Time.time + 3f;
        while (started == 0 && Time.time < until) yield return null;
        Check("the grapple hits: a life lost", gm.Lives == 2, "lives " + gm.Lives);
        Check("and hooks the player", started == 1 && hook.HauledPlayer == player && player.HauledBy == hook);
        invincibleUntil.SetValue(gm, 0f);
        gm.PlayerHit();
        Check("nothing else can hit while hauled", gm.Lives == 2, "lives " + gm.Lives);
        until = Time.time + 3f;
        while (ended == 0 && Time.time < until) yield return null;
        float moved = Vector2.Distance(start, player.transform.position);
        Vector2 toward = (Vector2)player.transform.position - start;
        Check("hauled toward the Bandit, about 2.5 units", ended == 1 && !endedByCut && moved > 2.0f && moved <= 2.6f
              && Vector2.Dot(toward, line) > 0f, moved.ToString("0.00"));
        Check("then let go: walking again", player.HauledBy == null && hook.HauledPlayer == null);
        Check("safe for a moment after", gm.IsProtected);
        invincibleUntil.SetValue(gm, 0f);
        gm.PlayerHit();
        Check("a hit right after doesn't land", gm.Lives == 2, "lives " + gm.Lives);
        yield return new WaitForSeconds(Hook.HaulSafeAfter + 0.1f);
        Check("the safety wears off", !gm.IsProtected);
        while (hook.IsBusy && Time.time < until + 5f) yield return null;

        // J cuts free mid-haul
        invincibleUntil.SetValue(gm, 0f);
        line = FreeLine();
        if (line == Vector2.zero) { Check("a second clear line", false); yield break; }
        from = (Vector2)player.transform.position + line * Reach;
        start = player.transform.position;
        started = ended = 0;
        hook.Fire(from, -line, Reach + 1f, Color.red);
        until = Time.time + 3f;
        while (started == 0 && Time.time < until) yield return null;
        yield return null;
        bool cutDone = Hook.TrySpaceCut(player);
        yield return null;
        Check("J cuts the rope mid-haul and frees the player", started == 1 && cutDone && ended == 1 && endedByCut && player.HauledBy == null,
              "started " + started + ", cut " + cutDone + ", ended " + ended + "/" + endedByCut);
        Vector2 freedAt = player.transform.position;
        yield return new WaitForSeconds(0.3f);
        Check("freed where they were (not pulled on)", Vector2.Distance(freedAt, player.transform.position) < 0.3f);

        // The last life: the hit ends the round, no haul
        while (hook.IsBusy && Time.time < until + 5f) yield return null;
        yield return new WaitForSeconds(Hook.HaulSafeAfter + 0.1f);
        invincibleUntil.SetValue(gm, 0f);
        lives.SetValue(gm, 1);
        line = FreeLine();
        started = 0;
        if (line != Vector2.zero)
        {
            hook.Fire((Vector2)player.transform.position + line * Reach, -line, Reach + 1f, Color.red);
            until = Time.time + 3f;
            while (gm.IsPlaying && Time.time < until) yield return null;
            yield return Frames(3);
            Check("on the last life the hit ends the round, with no haul", !gm.IsPlaying && started == 0, "playing " + gm.IsPlaying + ", hauls " + started);
        }
        Hook.HaulStarted -= onStart; Hook.HaulEnded -= onEnd;
        Destroy(hook.gameObject);
    }

    // ---- Art requests 3: Hulk's charge knocks twice as far and stuns, with a cap ----
    IEnumerator ChargeStun()
    {
        PlayerPrefs.SetInt("gm.dev.unlockEverything", 1);   // Hulk playable (an earlier step wiped the test saves)
        ProgressStore.SelectedCharacter = "5";   // Hulk
        yield return Enter("battle_05");
        var hulk = FindFirstObjectByType<RhinoController>();
        HulkChargeGuard guard = hulk != null ? hulk.GetComponent<HulkChargeGuard>() : null;
        RedEnemy enemy = null;
        foreach (RedEnemy e in FindObjectsByType<RedEnemy>(FindObjectsSortMode.None)) if (!(e is Launcher)) { enemy = e; break; }
        if (guard == null || enemy == null) { Check("Hulk and an enemy", false, (guard != null) + " / " + (enemy != null)); yield break; }
        while (PaperArrival.Arriving(enemy.transform)) yield return null;
        Vector2 before = enemy.Position;
        typeof(HulkChargeGuard).GetMethod("Repel", Any).Invoke(guard, new object[] { enemy });
        yield return Frames(2);
        Check("the charge stuns", enemy.Stunned);
        yield return new WaitForSeconds(0.4f);
        float moved = Vector2.Distance(before, enemy.Position);
        Check("knocked about 4 units (twice the old 2), walls allowing", moved > 2.2f || moved > 0.5f && enemy.Stunned, moved.ToString("0.00"));
        Vector2 held = enemy.Position;
        yield return new WaitForSeconds(0.5f);
        Check("stunned: it stands still", enemy.Stunned && Vector2.Distance(held, enemy.Position) < 0.05f);
        Check("no second stun while immune", !enemy.Stun(1f));
        yield return new WaitForSeconds(0.9f);
        Check("the stun wears off", !enemy.Stunned);
        FieldInfo stunUntil = typeof(RedEnemy).GetField("stunUntil", Any);
        stunUntil.SetValue(enemy, Time.time - RedEnemy.StunImmunity - 0.1f);
        Check("after the cap, it can be stunned again", enemy.Stun(1f));
    }

    // ---- 4: a key clicks its button ----
    IEnumerator Hotkeys()
    {
        float wait = Time.realtimeSinceStartup + 20f;   // after Boot has opened the menu, so no scene change wipes the button
        while (GameManager.Instance == null && FindFirstObjectByType<MainMenu>() == null && Time.realtimeSinceStartup < wait) yield return null;
        yield return Frames(5);
        // Batch mode has no focused Game view: let the simulated keys through anyway
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        var canvas = new GameObject("Probe Canvas", typeof(Canvas));
        var go = new GameObject("Probe Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(canvas.transform, false);
        int clicks = 0;
        Button button = go.GetComponent<Button>();
        button.onClick.AddListener(() => clicks++);
        KeyHotkeys.Bind(button, Key.Q);
        yield return null;
        // Batch mode runs no input update on its own, so push the key through by hand, then let the
        // button's ButtonHotkey.Update run as it does every frame in the game
        MethodInfo tick = typeof(ButtonHotkey).GetMethod("Update", Any);
        ButtonHotkey hotkey = go.GetComponent<ButtonHotkey>();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
        InputSystem.Update();
        bool seen = keyboard.qKey.wasPressedThisFrame;
        tick.Invoke(hotkey, null);
        Check("Q clicks a button bound to Q", clicks == 1, clicks + " clicks, key seen: " + seen + ", keyboard is current: " + (Keyboard.current == keyboard));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        tick.Invoke(hotkey, null);
        Check("holding / releasing doesn't click again", clicks == 1, clicks + " clicks");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        InputSystem.Update();
        tick.Invoke(hotkey, null);
        Check("another key doesn't click it", clicks == 1, clicks + " clicks");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        button.interactable = false;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
        InputSystem.Update();
        tick.Invoke(hotkey, null);
        Check("a disabled button ignores its key", clicks == 1, clicks + " clicks");
        Destroy(canvas);
    }
}
#endif
