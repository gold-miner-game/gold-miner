// Copied only into the disposable art-capture project by capture.ps1; never part of the game.
// Started with "-artcapture <folder>", it opens each scene named by "-artscenes A,B,C", waits
// "-artwait" seconds of real time, saves a full-screen PNG (sprites, uGUI and IMGUI alike) and quits.
// "-artframes N" also saves N more frames, one per stop-motion pose (StopMotion.Pose), per scene (NAME_000.png...) to check motion.
// "-artpeel" presses the menu's main button (MainMenu.StartGame) before the Menu frames.
// A scene entry "NAME:action" also triggers a moment a plain load never shows, through the game's own
// methods, then waits "-arttriggerwait" seconds (default 2.5) and saves NAME-action.png:
//   win / fail / crush   GameManager.WinRound / EndRound(false) / Crush: result panels, CAUGHT
//   reward               SkillUnlockSummary.PlayEveryTime, then a win: the skill reward demo
//   pause                HUDController.OpenPause: the Pause card ("Quit Game?" on the world map)
//   confirm              MainMenu page = ConfirmNew: the New Game confirmation
//   tutorial             LevelLoader.ScriptedTutorial = true before the load, as GameFlow does
//   focus                MapHub.FocusPortal on the first portal: the reveal spotlight
//   target / hurt        HUDController.CelebrateTarget / FlashDamage: the Target reached banner, the red edge flash
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ArtCaptureRunner : MonoBehaviour
{
    string outDir;
    static string shotDir;   // the same folder, for static triggers (costumecards)
    string[] scenes;
    float wait = 3f;
    int frames;
    bool peel;
    int videoFps;
    float triggerWait = 2.5f;
    static bool dumpText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        string dir = null, list = null;
        float seconds = 3f;
        int count = 0;
        bool pressPeel = false;
        float triggerSeconds = 2.5f;
        int videoFps = 0;
        for (int i = 0; i < args.Length; i++)
        {
            bool hasValue = i < args.Length - 1;
            if (args[i] == "-artcapture" && hasValue) dir = args[i + 1];
            else if (args[i] == "-artscenes" && hasValue) list = args[i + 1];
            else if (args[i] == "-artwait" && hasValue) float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
            else if (args[i] == "-artframes" && hasValue) int.TryParse(args[i + 1], out count);
            else if (args[i] == "-artpeel") pressPeel = true;
            else if (args[i] == "-arttriggerwait" && hasValue) float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out triggerSeconds);
            else if (args[i] == "-artvideo" && hasValue) int.TryParse(args[i + 1], out videoFps);
            else if (args[i] == "-arttext") dumpText = true;
            // "-arthero N": play as champion N (0 Mr. Hyde, 1 JK. Rolling, 4 Elsa, 5 Hulk), unlocked in this capture save only
            else if (args[i] == "-arthero" && hasValue && int.TryParse(args[i + 1], out int hero))
            {
                if (hero > 1) ProgressStore.MarkCompleted("character_" + hero);
                ChampionSpawner.Chosen = hero;
                ProgressStore.SelectedCharacter = hero.ToString();   // the save too: the game re-seeds Chosen from it
            }
        }
        if (string.IsNullOrEmpty(dir)) return;
        var go = new GameObject("Art Capture");
        DontDestroyOnLoad(go);
        var runner = go.AddComponent<ArtCaptureRunner>();
        runner.outDir = dir;
        shotDir = dir;
        runner.scenes = (list ?? "Menu").Split(',');
        runner.wait = seconds;
        runner.frames = count;
        runner.peel = pressPeel;
        runner.videoFps = videoFps;
        // "-artvideo FPS": the game clock advances exactly 1/FPS per rendered frame and every frame is saved,
        // so saving screenshots can never slow the game: the frames play back at FPS as the game really looks.
        if (videoFps > 0) Time.captureFramerate = videoFps;
        runner.triggerWait = triggerSeconds;
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(outDir);
        Application.runInBackground = true;
        // Boot's own Start sends the game to the Menu in this first frame; let that load go first
        yield return null;
        yield return null;
        foreach (string raw in scenes)
        {
            string entry = raw.Trim();
            if (entry.Length == 0) continue;
            string[] parts = entry.Split(':');
            string scene = parts[0], action = parts.Length > 1 ? parts[1] : null;
            if (action == "reward") SkillUnlockSummary.PlayEveryTime = true;
            LevelLoader.ScriptedTutorial = action == "tutorial" ? true : (bool?)null;
            if (scene == "camp")
            {
                // the character camp (CampHub) is a level in the Game scene, opened like GameFlow's Pick Character node
                LevelLoader.ScriptedTutorial = true;
                LevelLoader.Requested = Resources.Load<TextAsset>("Hub/camp");
                LevelLoader.WaitToAdvance = true;
                LevelLoader.AdvanceNow = false;
                SceneManager.LoadScene("Game");
            }
            else if (Resources.Load<TextAsset>("Levels/" + scene) is TextAsset file)
            {
                // a level: opened exactly like GameFlow opens its map node (its file handed to the loader, then its
                // scene). Opening the scene alone made the loader fall back to the whole level list, where a level
                // sorted before the tutorials played as a tutorial (Level 8 "Maze": "LV 1/17", other enemies)
                LevelLoader.Requested = file;
                SceneManager.LoadScene(LevelLayout.SceneFor(file));
            }
            else
            {
                LevelLoader.Requested = null;   // a camp entry before this one must not leak its level into this scene
                SceneManager.LoadScene(scene);
            }
            yield return Hold(wait);
            bool overview = action == "overview";
            if (overview)
            {
                // "NAME:overview": also one shot of the whole level (every rock in frame), for levels bigger than a
                // screen; with -artframes the frames are whole-level shots too
                yield return Overview(scene + "-overview");
                action = null;
            }
            if (action != null)
            {
                Trigger(action);
                yield return Hold(triggerWait);
                scene = scene + "-" + action;
            }
            yield return Shot(scene);
            if (frames <= 0) continue;
            if (peel && scene == "Menu")
            {
                var menu = FindFirstObjectByType<MainMenu>();
                MethodInfo start = typeof(MainMenu).GetMethod("StartGame", BindingFlags.Instance | BindingFlags.NonPublic);
                if (menu != null && start != null) start.Invoke(menu, null);
            }
            string loaded = parts[0] == "camp" ? "Game" : parts[0];   // the camp is a level in the game scene
            // "NAME:walk": hold the real right-arrow key (Input System) while saving frames at 30 a second, to
            // see whether moving pieces step on the stop-motion beat or glide.
            bool walk = action == "walk" || action == "walkleft";   // walkleft: the left-arrow key (is her look mirrored right?)
            if (walk && UnityEngine.InputSystem.Keyboard.current == null) UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            if (walk && UnityEngine.InputSystem.Keyboard.current != null)
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(action == "walkleft" ? UnityEngine.InputSystem.Key.LeftArrow : UnityEngine.InputSystem.Key.RightArrow));
            for (int f = 0; f < frames; f++)
            {
                float next = Time.realtimeSinceStartup + (walk ? 1f / 30f : 1f / StopMotion.Pose);
                yield return overview ? Overview(scene + "-overview_" + f.ToString("000")) : Shot(scene + "_" + f.ToString("000"));
                if (videoFps <= 0) while (Time.realtimeSinceStartup < next) yield return null;
                if (SceneManager.GetActiveScene().name != loaded && !(peel && scene == "Menu")) break;
            }
            if (walk && UnityEngine.InputSystem.Keyboard.current != null)
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        }
        Debug.Log("ART_CAPTURE_DONE");
        Application.Quit();
    }

    // Real seconds normally; in video mode the same span of GAME time, counted in locked frames.
    IEnumerator Hold(float seconds)
    {
        if (videoFps > 0)
        {
            int n = Mathf.RoundToInt(seconds * videoFps);
            for (int i = 0; i < n; i++) yield return null;
            yield break;
        }
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }

    static void Trigger(string action)
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        GameManager gm = GameManager.Instance;
        // "earn<amount>" (survival): bank that much real round gold, then lose the run, so the scoreboard
        // records and ranks a run with gold (e.g. level_survival:earn1200). Captures never post online
        // (capture.ps1 empties the scoreboard url), so these runs stay on the capture copy's own board
        if (action.StartsWith("earn", StringComparison.Ordinal) && int.TryParse(action.Substring(4), out int earned))
        {
            if (gm != null)
            {
                gm.AddPlayerMoney(earned);
                typeof(GameManager).GetMethod("EndRound", Private)?.Invoke(gm, new object[] { false, "art capture" });
            }
            Debug.Log("ART_CAPTURE_EARN " + earned + " money " + (gm != null ? gm.PlayerMoney : -1));
            action = "earned";
        }
        switch (action)
        {
            case "win":
            case "reward":
                if (gm != null) gm.WinRound("art capture");
                break;
            case "fail":
                if (gm != null) typeof(GameManager).GetMethod("EndRound", Private)?.Invoke(gm, new object[] { false, "art capture" });
                break;
            case "crush":
                if (gm != null) gm.Crush("art capture");
                break;
            case "pause":
                var hud = FindFirstObjectByType<HUDController>();
                if (hud != null) typeof(HUDController).GetMethod("OpenPause", Private)?.Invoke(hud, null);
                break;
            case "target":   // the Target reached banner and flag swell (HUDController display methods)
            case "hurt":     // the lost-life edge flash
                var cue = FindFirstObjectByType<HUDController>();
                if (cue != null) typeof(HUDController).GetMethod(action == "target" ? "CelebrateTarget" : "FlashDamage", Private)?.Invoke(cue, null);
                break;
            case "focus":
                var hub = FindFirstObjectByType<MapHub>();
                var portal = FindFirstObjectByType<HubPortal>();
                if (hub != null && portal != null) hub.FocusPortal(portal);
                break;
            case "walk": case "walkleft": break;   // handled while saving frames
            case "radio":       // back to the radio, skip a song, open the Sound card (back / next enabled, a fresh tag)
                MusicLibrary.Select(null);
                SoundDirector.NextSong();
                SoundPanel.Show();
                break;
            case "levelsong":   // mid-level: back to the radio and skip a song, so the now-playing tag shows over the level HUD
                MusicLibrary.Select(null);
                SoundDirector.NextSong();
                break;
            case "mute":        // the Sound card muted; sound comes back on after the shot, so later runs aren't silent
                SoundDirector.Muted = true;
                SoundPanel.Show();
                new GameObject("Capture unmute").AddComponent<CaptureUnmute>();
                break;
            case "sound":       // the papercraft Sound card (SoundPanel)
                SoundPanel.Show();
                break;
            case "pausearchive":   // the pause popup's Enemies button: the Enemy Archive over the hidden pause card
                EnemyArchive.RevealAll = true;
                var hudArchive = FindFirstObjectByType<HUDController>();
                if (hudArchive != null)
                {
                    typeof(HUDController).GetMethod("OpenPause", Private)?.Invoke(hudArchive, null);
                    typeof(HUDController).GetMethod("OpenArchiveFromPause", Private)?.Invoke(hudArchive, null);
                }
                break;
            case "archivelocked":   // the archive for a new player: every page not met yet but one
                EnemyArchive.RevealAll = false;
                foreach (var en in EnemyArchive.Roster) PlayerPrefs.DeleteKey("archive.seen." + en.id);
                EnemyArchive.Meet("miner");
                EnemyArchive.Show();
                break;
            case "archive_miner": case "archive_bandit": case "archive_red_round": case "archive_brawler":
            case "archive_gold_round": case "archive_launcher": case "archive_builder":   // one archive page, every page met
                EnemyArchive.RevealAll = true;
                EnemyArchive.Show(null, null, action.Substring("archive_".Length));
                break;
            case "pausesound":  // the pause popup's Sound button: the card over the hidden pause card
                var hudForSound = FindFirstObjectByType<HUDController>();
                if (hudForSound != null)
                {
                    typeof(HUDController).GetMethod("OpenPause", Private)?.Invoke(hudForSound, null);
                    typeof(HUDController).GetMethod("OpenSoundFromPause", Private)?.Invoke(hudForSound, null);
                }
                break;
            case "musicpick":   // take and pick a free song first, so the store shows its Playing / picked stamps
                MusicLibrary.Buy("hog_wild_swing");
                MusicLibrary.Select("hog_wild_swing");
                MusicStorePanel.Show(null, null);
                break;
            case "musicstore":  // the music store panel (the radio picked, nothing bought)
                MusicStorePanel.Show(null, null);
                break;
            case "musicportal":     // the map's own way in to the Music Store (first visit: its film, then the store)
            case "costumeportal":   // the map's own way in: MapHub.Enter on the Costume Shop portal (must open the stage screen, not a room)
                {
                    string shopId = action == "musicportal" ? "music_store" : "costume_store";
                    // a fresh save has no Costume Shop portal yet (it opens after the music store), so hand MapHub a
                    // portal carrying the real node, the same thing walking onto the unlocked portal does
                    var costumeHub = FindFirstObjectByType<MapHub>();
                    MapNode costumeNode = GameFlow.Instance != null && GameFlow.Instance.Map != null ? GameFlow.Instance.Map.Find(shopId) : null;
                    if (costumeHub != null && costumeNode != null)
                    {
                        var fake = new GameObject("Capture costume portal").AddComponent<HubPortal>();
                        typeof(HubPortal).GetProperty("Node")?.SetValue(fake, costumeNode);
                        fake.nodeId = costumeNode.id;
                        costumeHub.Enter(fake);
                    }
                    Debug.Log("[capture] " + action + ": node " + (costumeNode != null) + ", film " + FilmScreen.Playing + ", music " + MusicStorePanel.IsOpen + ", costume " + CostumeStorePanel.IsOpen
                              + ", room scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                }
                break;
            case "costumepanel":   // the costume shop screen over the map, on the hero's skin for sale
                CostumeStorePanel.Show(null, null);
                break;
            case "costumepanelmany":   // the same as if the hero had 8 skins, 2 owned (A / D arrows and dots)
                CostumeStorePanel.PreviewSkins = 7;
                CostumeStorePanel.PreviewOwned = 2;
                CostumeStorePanel.Show(null, null);
                break;
            case "costumepanelworn":   // the costume screen after buying: the skin owned and worn, the puff on the stage
                {
                    var panel = CostumeStorePanel.Show(null, null);
                    var owned = typeof(CostumeShop).GetProperty("Owned", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.Generic.HashSet<string>;
                    foreach (CostumeShop.Offer o in CostumeShop.Offers()) if (o.hero == PaperCostume.Pig) { owned?.Add(o.hero + "/" + o.id); CostumeShop.Wear(o.hero, o.id); }
                    typeof(CostumeStorePanel).GetField("changedAt", Private)?.SetValue(panel, Time.unscaledTime);
                }
                break;
            case "costumepanelswitch":   // 8 skins, switching to the next one (it steps onto the stage from its side)
                {
                    CostumeStorePanel.PreviewSkins = 7;
                    CostumeStorePanel.PreviewOwned = 2;
                    var panel = CostumeStorePanel.Show(null, null);
                    typeof(CostumeStorePanel).GetMethod("Switch", Private)?.Invoke(panel, new object[] { 1, 8 });
                }
                break;
            case "costumepanel3":   // the hero's third real skin on the stage (no preview fakes)
                {
                    var panel = CostumeStorePanel.Show(null, null);
                    var sw = typeof(CostumeStorePanel).GetMethod("Switch", Private);
                    sw?.Invoke(panel, new object[] { 1, 3 }); sw?.Invoke(panel, new object[] { 1, 3 });
                }
                break;
            case "musicmine":   // the music store with most records owned (all but three): your records all on the plank
                {
                    var owned = typeof(MusicLibrary).GetProperty("Owned", Private | System.Reflection.BindingFlags.Static)?.GetValue(null) as System.Collections.Generic.HashSet<string>;
                    if (owned != null) for (int i = 0; i < MusicLibrary.Songs.Count - 3; i++) owned.Add(MusicLibrary.Songs[i].id);
                    var shop = MusicStorePanel.Show(null, null);
                    if (shop != null)
                    {
                        typeof(MusicStorePanel).GetField("opened", Private)?.SetValue(shop, true);
                        typeof(MusicStorePanel).GetField("onShelf", Private)?.SetValue(shop, false);
                        typeof(MusicStorePanel).GetField("crateAt", Private)?.SetValue(shop, 3);
                    }
                }
                break;
            case "musicplay":   // the music store, flipped to its first song (free), played: the record flies onto the gramophone
                var store = MusicStorePanel.Show(null, null);
                if (store != null && MusicLibrary.Songs.Count > 0)
                {
                    MusicLibrary.Song first = MusicLibrary.Songs[0];
                    if (!MusicLibrary.IsOwned(first.id)) store.Buy(first);
                    // play it from your crate: the arm lifts, the record is laid on, the needle drops
                    System.Type t = typeof(MusicStorePanel);
                    t.GetField("opened", Private)?.SetValue(store, true);
                    t.GetField("onShelf", Private)?.SetValue(store, false);
                    t.GetField("crateAt", Private)?.SetValue(store, 1);
                    t.GetField("oldRecord", Private)?.SetValue(store, MusicLibrary.SelectedId ?? "");
                    t.GetField("newRecord", Private)?.SetValue(store, first.id);
                    t.GetField("pendingPick", Private)?.SetValue(store, first.id);
                    t.GetField("playAt", Private)?.SetValue(store, Time.unscaledTime);
                    t.GetField("playFrom", Private)?.SetValue(store, new Rect(ScreenFrame.GuiWidth * 0.5f, ScreenFrame.GuiHeight * 0.83f, 96f, 96f));
                }
                break;
            case "needle":   // the sprint-stab cat's look (no gameplay yet): its review cycle beside the player (film it on world_map: no hooks there)
                var who = FindFirstObjectByType<PlayerCharacter>();
                if (who != null)
                {
                    var cat = new GameObject("NeedleMeowmeow (capture)");
                    cat.transform.position = who.transform.position + new Vector3(-2.2f, 1.6f, 0f);
                    var needle = cat.AddComponent<NeedleMeowmeowArt>();
                    needle.telegraphLength = 4.4f;
                    needle.previewCycle = true;
                }
                break;
            case "fxprobe":   // log what the collectible sparkle sees (PaperFx.CatchLight's lists), to debug it
                {
                    var fx = GameObject.Find("Paper Fx")?.GetComponent<PaperFx>();
                    var ft = typeof(PaperFx);
                    var gl = fx != null ? ft.GetField("glinters", Private)?.GetValue(fx) as System.Collections.ICollection : null;
                    var ng = fx != null ? ft.GetField("nextGlint", Private)?.GetValue(fx) as System.Collections.ICollection : null;
                    var lv = fx != null ? ft.GetField("live", Private)?.GetValue(fx) as System.Collections.ICollection : null;
                    var sp = fx != null ? ft.GetField("sparkle", Private)?.GetValue(fx) : null;
                    int vis = 0, en = 0;
                    foreach (Treasure t in Treasure.Active) { var r = t.GetComponent<SpriteRenderer>(); if (r != null) { if (r.isVisible) vis++; if (r.enabled) en++; } }
                    Debug.Log($"ART_FXPROBE fx={(fx != null)} sparkle={(sp != null)} active={Treasure.Active.Count} enabled={en} visible={vis} glinters={gl?.Count} scheduled={ng?.Count} live={lv?.Count} time={Time.time:0.00}");
                }
                break;
            case "needletraps":   // the hunter redesign's look: real pickups beside their felt decoys, the trap's states, the hip pincushion
                {
                    var ntMe = FindFirstObjectByType<PlayerCharacter>();
                    if (ntMe == null) break;
                    Vector3 ntO = ntMe.transform.position;
                    var ntAnyTreasure = FindFirstObjectByType<Treasure>();
                    Vector3 ntTs = ntAnyTreasure != null ? ntAnyTreasure.transform.lossyScale : Vector3.one * 0.5f;
                    string[] ntReal = { "GoldMedium", "Diamond", "Heart" };
                    var ntKinds = new[] { NeedleTrapArt.Decoy.GoldMedium, NeedleTrapArt.Decoy.Diamond, NeedleTrapArt.Decoy.Heart };
                    for (int ntI = 0; ntI < 3; ntI++)
                    {
                        // top row: the real one, then its decoy (held disguised: no blink in the shot)
                        var ntR = new GameObject("Real " + ntReal[ntI]).AddComponent<SpriteRenderer>();
                        ntR.sprite = ArtLibrary.Get("Objects/" + ntReal[ntI]);
                        ntR.transform.position = ntO + new Vector3(-3.6f + ntI * 2.0f, 0.95f, 0f);
                        ntR.transform.localScale = ntTs;
                        var ntD = new GameObject("Decoy " + ntReal[ntI]).AddComponent<NeedleTrapArt>();
                        ntD.transform.position = ntO + new Vector3(-2.8f + ntI * 2.0f, 0.95f, 0f);
                        ntD.revealEvery = 999f; ntD.revealFor = 0f;
                        ntD.DisguiseAs(ntKinds[ntI], ntTs);
                        ntD.Arm();
                    }
                    // bottom row: armed (revealed), half sewn, half unpicked, sprung, and one living its whole cycle
                    var ntA1 = new GameObject("Trap armed").AddComponent<NeedleTrapArt>(); ntA1.transform.position = ntO + new Vector3(-3.6f, -0.9f, 0f); ntA1.Arm();
                    var ntA2 = new GameObject("Trap sewing").AddComponent<NeedleTrapArt>(); ntA2.transform.position = ntO + new Vector3(-2.2f, -0.9f, 0f); ntA2.Plant(); ntA2.progress = 0.55f;
                    var ntA3 = new GameObject("Trap unpicking").AddComponent<NeedleTrapArt>(); ntA3.transform.position = ntO + new Vector3(-0.8f, -0.9f, 0f); ntA3.Unpick(); ntA3.progress = 0.45f;
                    var ntA4 = new GameObject("Trap sprung").AddComponent<NeedleTrapArt>(); ntA4.transform.position = ntO + new Vector3(0.6f, -0.9f, 0f); ntA4.Spring();
                    var ntA5 = new GameObject("Trap cycle").AddComponent<NeedleTrapArt>(); ntA5.transform.position = ntO + new Vector3(2.0f, -0.9f, 0f);
                    ntA5.DisguiseAs(NeedleTrapArt.Decoy.GoldSmall, ntTs); ntA5.previewCycle = true;
                    // the hunter with two needles left, prowling (holds the pose), and one cycling its attack with three
                    var ntC1 = new GameObject("Needle hunter").AddComponent<NeedleMeowmeowArt>();
                    ntC1.transform.position = ntO + new Vector3(3.4f, 1.9f, 0f); ntC1.needles = 2; ntC1.Aim(Vector2.left);
                    var ntC2 = new GameObject("Needle hunter cycle").AddComponent<NeedleMeowmeowArt>();
                    ntC2.transform.position = ntO + new Vector3(3.6f, 0.1f, 0f); ntC2.needles = 3; ntC2.telegraphLength = 3f; ntC2.previewCycle = true;
                }
                break;
            case "round":   // roam: put the player a few steps from the nearest walking hook hole (Red Round / Gold Round) and wake it
                var walkers = FindObjectsByType<RedEnemy>(FindObjectsSortMode.None);
                var hero = FindFirstObjectByType<PlayerCharacter>();
                RedEnemy closest = null;
                foreach (RedEnemy w in walkers)
                    if (!(w is RedSquare) && hero != null && (closest == null || (w.transform.position - hero.transform.position).sqrMagnitude < (closest.transform.position - hero.transform.position).sqrMagnitude)) closest = w;
                if (closest != null)
                {
                    Vector2 spot = (Vector2)closest.transform.position + Vector2.left * 3.5f;
                    var rb2 = hero.GetComponent<Rigidbody2D>();
                    if (rb2 != null) rb2.position = spot;
                    hero.transform.position = spot;
                    closest.WakeUp();
                    // no level places a Gold Round yet: add one through the loader's own spawner, to review its look
                    var loader = FindFirstObjectByType<LevelLoader>();
                    MethodInfo addGold = typeof(LevelLoader).GetMethod("AddGoldRound", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (loader != null && addGold != null) addGold.Invoke(loader, new object[] { spot + new Vector2(2.5f, -2.2f) });
                }
                break;
            case "cartfreeze":      // the walking-miner set-up, then real frost breathed on the nearest cart
                Trigger("round");
                new GameObject("Capture frost").AddComponent<CaptureFrost>().carts = true;
                break;
            case "brawlerfreeze":   // the brawler set-up, then real frost breathed on that square (FrostField2D.Expose, as Elsa's breath does)
                Trigger("brawler");
                new GameObject("Capture frost").AddComponent<CaptureFrost>();
                break;
            case "gateview":   // camp: stand a few steps right of the mine exit (not on it), to see the exit itself
                var gateArt = GameObject.Find("Camp Gate");
                var gatePc = FindFirstObjectByType<PlayerCharacter>();
                if (gateArt != null && gatePc != null)
                {
                    Vector2 near = (Vector2)gateArt.transform.position + new Vector2(2.4f, -0.4f);
                    var gateRb = gatePc.GetComponent<Rigidbody2D>();
                    if (gateRb != null) gateRb.position = near;
                    gatePc.transform.position = near;
                }
                break;
            case "gate":    // camp: step away from the hatch (arming it), then onto it: back to the map
                new GameObject("Capture gate walk").AddComponent<CaptureGateWalk>();
                break;
            case "switch":  // camp: walk up to JK. Rolling and press Enter twice (pop-out, then play as them: the camp re-opens)
            case "talk":    // camp: walk up to JK. Rolling, press E (talk) then Enter (the pop-out opens)
            case "hire":    // camp: walk up to Hulk (for hire) and press Enter (the pop-out with the Hire button)
            case "elsa":    // camp: walk up to Elsa at her igloo, card only
            case "scrat":   // camp: walk up to Scrat at his stump, card only
            case "soon":    // camp: walk up to Rero Rero (not released) and press E
                // whichever of the two starters is a friend here (the other is the one you play)
                GameObject starter = GameObject.Find("Camp JK. Rolling");
                if (starter == null) starter = GameObject.Find("Camp Mr. Hyde");
                var npc = action == "talk" || action == "switch" ? starter
                        : GameObject.Find(action == "hire" ? "Camp Hulk" : action == "elsa" ? "Camp Elsa" : action == "scrat" ? "Camp Scrat" : "Camp Rero Rero");
                var me = FindFirstObjectByType<PlayerCharacter>();
                if (npc != null && me != null)
                {
                    Vector2 by = (Vector2)npc.transform.position + new Vector2(-1.1f, 0f);
                    var meBody = me.GetComponent<Rigidbody2D>();
                    if (meBody != null) meBody.position = by;
                    me.transform.position = by;
                    if (action == "talk" || action == "soon") new GameObject("Capture key").AddComponent<CaptureKey>();
                    if (action == "talk" || action == "hire" || action == "switch")
                    {
                        var enter = new GameObject("Capture enter").AddComponent<CaptureKey>();
                        enter.key = UnityEngine.InputSystem.Key.Enter;
                        enter.delay = action == "talk" ? 0.6f : 0f;   // after the talk key, else at once
                    }
                    if (action == "switch")
                    {
                        var again = new GameObject("Capture enter 2").AddComponent<CaptureKey>();
                        again.key = UnityEngine.InputSystem.Key.Enter;
                        again.delay = 1.0f;
                    }
                }
                break;
            case "eyes":   // world_map: stand on the gold in the eye hollow nearest a map miner, so it shoots (burrow cat + grapple)
                var eyeMiner = FindFirstObjectByType<MinerAI>();
                var eyePc = FindFirstObjectByType<PlayerCharacter>();
                if (eyeMiner != null && eyePc != null)
                {
                    Treasure bait = null;
                    foreach (Treasure t in FindObjectsByType<Treasure>(FindObjectsSortMode.None))
                        if (bait == null || (t.transform.position - eyeMiner.transform.position).sqrMagnitude < (bait.transform.position - eyeMiner.transform.position).sqrMagnitude) bait = t;
                    Vector2 stand = bait != null ? (Vector2)bait.transform.position : (Vector2)eyeMiner.transform.position + Vector2.left * 1.5f;
                    var eyeRb = eyePc.GetComponent<Rigidbody2D>();
                    if (eyeRb != null) eyeRb.position = stand;
                    eyePc.transform.position = stand;
                    Debug.Log("ART_CAPTURE_EYES miner " + (Vector2)eyeMiner.transform.position + " player " + stand);
                }
                break;
            case "builders":   // survival: ten Builders round the player, each running its own wall planning
                               // (PlanWall), plus an audit logging lit runes / charred runes / risen stones
                var tenLoader = FindFirstObjectByType<LevelLoader>();
                var tenPc = FindFirstObjectByType<PlayerCharacter>();
                if (tenLoader != null && tenPc != null)
                {
                    MethodInfo add = typeof(LevelLoader).GetMethod("AddBuilder", Private);
                    Vector2 c = tenPc.transform.position;
                    for (int i = 0; i < 10; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 10f;
                        add?.Invoke(tenLoader, new object[] { c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 3.2f });
                    }
                    Type bt = typeof(Builder);
                    MethodInfo plan = bt.GetMethod("PlanWall", Private);
                    int planned = 0;
                    foreach (Builder bb in FindObjectsByType<Builder>(FindObjectsSortMode.None))
                    {
                        Rigidbody2D rb = bb.GetComponent<Rigidbody2D>();
                        Vector2 bAtNow = rb != null ? rb.position : (Vector2)bb.transform.position;
                        if (plan == null || !(bool)plan.Invoke(bb, new object[] { bAtNow, c })) continue;
                        planned++;
                        bt.GetField("building", Private)?.SetValue(bb, true);
                        bt.GetField("buildAt", Private)?.SetValue(bb, Time.time + bb.windup);
                        bt.GetField("nextBuild", Private)?.SetValue(bb, Time.time + bb.buildEvery);
                        bt.GetMethod("ShowGhosts", Private)?.Invoke(bb, null);
                    }
                    Debug.Log("ART_CAPTURE_BUILDERS planned " + planned);
                    new GameObject("Capture build audit").AddComponent<CaptureBuildAudit>();
                }
                break;
            case "builder":   // survival: only a Builder (the earth wizard) near the player, no missiles, to watch walls rise and crumble
            case "newfoes":   // survival: bring in a Launcher and a Builder near the player now, through the loader's own
                              // AddLauncher / AddBuilder (normally after 1 and 4 minutes)
                var foeLoader = FindFirstObjectByType<LevelLoader>();
                var foePc = FindFirstObjectByType<PlayerCharacter>();
                if (foeLoader != null && foePc != null)
                {
                    Vector2 foeAt = foePc.transform.position;
                    MethodInfo addL = typeof(LevelLoader).GetMethod("AddLauncher", Private);
                    MethodInfo addB = typeof(LevelLoader).GetMethod("AddBuilder", Private);
                    object l = addL != null && action == "newfoes" ? addL.Invoke(foeLoader, new object[] { foeAt + new Vector2(4.5f, 1.5f) }) : null;
                    // the Builder where the loader itself would put one near the player (a free spot)
                    MethodInfo near = typeof(LevelLoader).GetMethod("NearSpot", Private);
                    object[] spotArgs = { Vector2.zero };
                    Vector2 bAt = near != null && (bool)near.Invoke(foeLoader, spotArgs) ? (Vector2)spotArgs[0] : foeAt + new Vector2(-2.5f, 1f);
                    if (action == "builder") bAt = foeAt + new Vector2(3.5f, 1.5f);   // close: it builds only within 6 units of an unseen player
                    object b = addB != null ? addB.Invoke(foeLoader, new object[] { bAt }) : null;
                    if (action == "builder")   // and start a wall at once on the open floor beside the player: the
                    {                          // still test player gives the pack no run to aim across, so the plan is
                                               // set here and the Builder's own code casts, checks each spot and builds
                        Type bt = typeof(Builder);
                        foreach (Builder bb in FindObjectsByType<Builder>(FindObjectsSortMode.None))
                        {
                            var plan = bt.GetField("plan", Private)?.GetValue(bb) as System.Collections.Generic.List<Vector2>;
                            if (plan == null) continue;
                            plan.Clear();
                            for (int k = -1; k <= 1; k++) plan.Add(foeAt + new Vector2(1.6f, k * bb.spacing));
                            plan.Add(foeAt);   // one spot on the player: blocked, so its runes must stay dark and no stone rise there
                            bt.GetField("building", Private)?.SetValue(bb, true);
                            bt.GetField("buildAt", Private)?.SetValue(bb, Time.time + bb.windup);
                            bt.GetField("nextBuild", Private)?.SetValue(bb, Time.time + bb.buildEvery);
                            bt.GetMethod("ShowGhosts", Private)?.Invoke(bb, null);
                        }
                    }
                    Debug.Log("ART_CAPTURE_NEWFOES launcher " + l + " builder " + b);
                }
                break;
            case "brawler":   // roam: put the player a few steps from the nearest Red Square and wake it, to see it act
                var squares = FindObjectsByType<RedSquare>(FindObjectsSortMode.None);
                var pc = FindFirstObjectByType<PlayerCharacter>();
                if (squares.Length > 0 && pc != null)
                {
                    RedSquare near = squares[0];
                    foreach (RedSquare s in squares)
                        if ((s.transform.position - pc.transform.position).sqrMagnitude < (near.transform.position - pc.transform.position).sqrMagnitude) near = s;
                    Vector2 spot = (Vector2)near.transform.position + Vector2.left * 3f;
                    var rb = pc.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.position = spot;
                    pc.transform.position = spot;
                    near.WakeUp();
                }
                break;
            case "hit":   // the player takes a real hit (GameManager.PlayerHit): the lost-life look, a costume's hat hop
                if (GameManager.Instance != null) GameManager.Instance.PlayerHit();
                break;
            case "costumecards":   // the costume shop's card pictures: each hero in each costume (HeroPortraits), saved beside the shots
                int[] champs = { 0, 1, 5, 4 };
                foreach (int champ in champs)
                    foreach (PaperCostume.Costume c in PaperCostume.All)
                    {
                        var rt = HeroPortraits.Get(champ, c.id) as RenderTexture;
                        if (rt == null) continue;
                        var was = RenderTexture.active; RenderTexture.active = rt;
                        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                        RenderTexture.active = was;
                        File.WriteAllBytes(Path.Combine(shotDir, "card_" + champ + "_" + c.id + ".png"), tex.EncodeToPNG());
                    }
                break;
            case "skill":   // press and hold the skill key (K) for a second: the hero's skill, to see its look (costumes too)
                var skillKey = new GameObject("Capture skill").AddComponent<CaptureKey>();
                skillKey.key = UnityEngine.InputSystem.Key.K;
                skillKey.hold = 1.0f;
                break;
            case "time": Debug.Log("ART_CAPTURE_TIME " + StoreView.GrantConsoleItem("Time Machine")); break;   // the console's good Time Machine
            case "shield": Debug.Log("ART_CAPTURE_SHIELD " + StoreView.GrantConsoleItem("Shield")); break;   // the console's good Shield
            case "controls":   // the Settings card on its Controls tab (what the menu's Settings opens)
                SoundPanel.Show(null, null, SoundPanel.Tab.Controls);
                break;
            case "general":   // the Settings card on its General tab
                SoundPanel.Show(null, null, SoundPanel.Tab.General);
                break;
            case "menusettings":   // the menu's own Settings, as the player opens it (General first, the language inside)
                var mm = FindFirstObjectByType<MainMenu>();
                if (mm != null) typeof(MainMenu).GetMethod("ShowSettings", Private)?.Invoke(mm, null);
                break;
            case "controlsend":   // the Controls tab scrolled to its end (long languages)
                SoundPanel.Show(null, null, SoundPanel.Tab.Controls);
                var soundCard = FindFirstObjectByType<SoundPanel>();
                typeof(SoundPanel).GetField("controlsScroll", Private)?.SetValue(soundCard, new Vector2(0f, 99999f));
                break;
            case "eng": case "german": case "russian": case "schinese": case "tchinese": case "japanese": case "koreana": case "ukrainian": case "turkish":   // switch the capture build's language (kept for later entries)
                Loc.SetLanguage(action);
                break;
            case "autolang": Loc.UseAutomaticLanguage(); break;
            case "confirm":    // menu pages: the old new-game confirm (if this menu still has it),
            case "newname":    // the New Game name entry,
            case "settings":   // the Settings key list
                var menu = FindFirstObjectByType<MainMenu>();
                FieldInfo page = typeof(MainMenu).GetField("page", Private);
                string want = action == "confirm" ? "ConfirmNew" : action == "newname" ? "NewName" : "Settings";
                if (menu != null && page != null && Enum.GetNames(page.FieldType).Contains(want))
                    page.SetValue(menu, Enum.Parse(page.FieldType, want));
                else Debug.Log("ART_CAPTURE_NOPAGE " + want);
                break;
        }
        Debug.Log("ART_CAPTURE_TRIGGER " + action);
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), shot.EncodeToPNG());
        Destroy(shot);
        if (dumpText) File.WriteAllText(Path.Combine(outDir, name + ".txt"), TextDump());
        Debug.Log("ART_CAPTURE_SAVED " + name);
    }

    // The main camera, moved and widened for one render so every rock is in frame, into a 2400-wide PNG
    IEnumerator Overview(string name)
    {
        yield return new WaitForEndOfFrame();
        Camera cam = Camera.main;
        Rock[] rocks = FindObjectsByType<Rock>(FindObjectsSortMode.None);
        if (cam == null || rocks.Length == 0) { Debug.Log("ART_CAPTURE_NOOVERVIEW " + name); yield break; }
        var bounds = new Bounds(rocks[0].transform.position, Vector3.zero);
        foreach (Rock r in rocks) bounds.Encapsulate(r.transform.position);
        bounds.Expand(2f);
        Vector3 pos = cam.transform.position;
        float size = cam.orthographicSize;
        int w = 2400, h = Mathf.RoundToInt(w / cam.aspect);
        var rt = new RenderTexture(w, h, 24);
        cam.transform.position = new Vector3(bounds.center.x, bounds.center.y, pos.z);
        cam.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / cam.aspect);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = null;
        cam.targetTexture = null;
        cam.transform.position = pos;
        cam.orthographicSize = size;
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), shot.EncodeToPNG());
        Destroy(shot);
        Destroy(rt);
        Debug.Log("ART_CAPTURE_SAVED " + name);
    }

    // "-arttext": beside each shot, NAME.txt lists every uGUI / TextMeshPro text in the loaded scenes
    // (hidden ones too, marked "-"), one per line in hierarchy order, to compare two builds' words.
    static string TextDump()
    {
        var lines = new System.Collections.Generic.List<string>();
        var roots = new System.Collections.Generic.List<GameObject>();
        for (int s = 0; s < SceneManager.sceneCount; s++) roots.AddRange(SceneManager.GetSceneAt(s).GetRootGameObjects());
        var probe = new GameObject("TextDumpProbe");
        DontDestroyOnLoad(probe);
        roots.AddRange(probe.scene.GetRootGameObjects());
        Destroy(probe);
        foreach (GameObject root in roots)
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            string text = c is TMPro.TMP_Text t ? t.text : c is UnityEngine.UI.Text u ? u.text : null;
            if (text == null) continue;
            string path = c.transform.name;
            for (Transform p = c.transform.parent; p != null; p = p.parent) path = p.name + "/" + path;
            lines.Add((c.gameObject.activeInHierarchy ? "+ " : "- ") + path + " = " + text.Replace("\n", "\\n"));
        }
        return string.Join("\n", lines) + "\n";
    }
}

// Capture only: turns mute back off a moment after the "mute" shot
public class CaptureUnmute : MonoBehaviour
{
    float start;
    void Start() { start = Time.unscaledTime; DontDestroyOnLoad(gameObject); }   // survives the next capture scene
    void Update() { if (Time.unscaledTime - start > 2f) { SoundDirector.Muted = false; PlayerPrefs.Save(); Destroy(gameObject); } }
}

// Capture only: after a moment, breathes frost from the player onto the nearest Red Square for a
// second (the same FrostField2D.Expose call Elsa's breath makes), to film a frozen enemy.
public class CaptureFrost : MonoBehaviour
{
    public bool carts;   // breathe on the nearest walking miner (mine cart) instead of a Red Square
    float start;
    void Start() { start = Time.time; }
    void Update()
    {
        float t = Time.time - start;
        if (t < 1.0f) return;
        if (t > 2.0f) { Destroy(gameObject); return; }
        var pc = FindFirstObjectByType<PlayerCharacter>();
        if (pc == null) return;
        RedEnemy near = null;
        foreach (RedEnemy s in FindObjectsByType<RedEnemy>(FindObjectsSortMode.None))
            if ((s is RedSquare) != carts && (near == null || (s.transform.position - pc.transform.position).sqrMagnitude < (near.transform.position - pc.transform.position).sqrMagnitude)) near = s;
        if (near == null) return;
        Vector2 from = pc.transform.position;
        Vector2 to = near.transform.position;
        FrostField2D.Expose(pc.transform, from, to - from, Vector2.Distance(from, to) + 1.5f, 30f);
    }
}

// Capture only: taps E a moment later (the camp's talk key), through the Input System like a player would
// Logs, four times a second: the Builders' planned spots, how many show lit amber runes, how many show
// charred (failed) runes, and how many rocks have actually risen (BuiltWall), so runes and stones can be
// compared by number, not only by eye
[DefaultExecutionOrder(32000)]   // after the art has painted the runes this frame (it repaints the Builder's own colour)
public class CaptureBuildAudit : MonoBehaviour
{
    float next;
    void LateUpdate()
    {
        if (Time.time < next) return;
        next = Time.time + 0.25f;
        int ghosts = 0, lit = 0, charred = 0;
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (sr.gameObject.name != "Wall To Be") continue;
            ghosts++;
            if (sr.color.a <= 0.02f) continue;
            if (sr.color.r < 0.3f) charred++; else lit++;
        }
        int failed = 0;
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sr.gameObject.name == "Failed Runes") failed++;
        Debug.Log("ART_CAPTURE_AUDIT t=" + Time.time.ToString("0.00") + " planned=" + ghosts + " lit=" + lit + " charred=" + charred
                  + " failedFading=" + failed + " risen=" + FindObjectsByType<BuiltWall>(FindObjectsSortMode.None).Length);
    }
}

public class CaptureKey : MonoBehaviour
{
    public UnityEngine.InputSystem.Key key = UnityEngine.InputSystem.Key.E;
    public float delay;   // a second press waits for the first one's pop-out
    public float hold = 0.1f;   // seconds the key stays down (held skills: Elsa's breath)
    float start;
    int stage;
    void Start() { start = Time.unscaledTime; }
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
        float t = Time.unscaledTime - start;
        if (stage == 0 && t > 0.4f + delay) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key)); stage = 1; }
        else if (stage == 1 && t > 0.4f + delay + hold) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); Destroy(gameObject); }
    }
}

// Capture only: in the camp, stands the player in the middle (arming the gate), then on the hatch
public class CaptureGateWalk : MonoBehaviour
{
    float start;
    int stage;
    void Start() { start = Time.unscaledTime; }
    void Update()
    {
        var me = FindFirstObjectByType<PlayerCharacter>();
        var gate = GameObject.Find("Camp Gate");
        if (me == null || gate == null) return;
        float t = Time.unscaledTime - start;
        Vector2 to = stage == 0 ? (Vector2)gate.transform.position + new Vector2(3f, 0f) : (Vector2)gate.transform.position;
        if (stage == 0 && t > 0.3f) stage = 1;
        var body = me.GetComponent<Rigidbody2D>();
        if (body != null) body.position = to;
        me.transform.position = to;
        if (stage == 1 && t > 0.6f) Destroy(gameObject);
    }
}
