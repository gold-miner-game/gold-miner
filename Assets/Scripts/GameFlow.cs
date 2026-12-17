using UnityEngine;
using UnityEngine.SceneManagement;

// Owner: Penny (Level map & tutorial)
// The one persistent object that moves the player between scenes. Scenes never reference each
// other; they all talk to GameFlow. It holds the WorldMap and drives:
//   Menu -> (first time: every tutorial level back to back) -> Map (the hub level, MapHub) -> (portal) -> level scene + Game / RolePick / Store / Survival -> back to Map.
// See docs/level-map-tutorial-design.md.
public class GameFlow : MonoBehaviour
{
    public const string BootScene = "Boot";
    public const string MenuScene = "Menu";
    public const string MapScene = "Map";
    public const string GameScene = "Game";
    public const string RolePickScene = "Select";
    public const string StoreScene = "Store";
    public const string SurvivalScene = "Survival";

    [Tooltip("Seconds the win result stays on screen before returning to the map.")]
    public float returnDelay = 2.5f;

    enum Flow { None, Menu, Map, Hub, Game, RolePick, Store, Survival, Room }

    static GameFlow instance;
    public static GameFlow Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("GameFlow");
                instance = go.AddComponent<GameFlow>();
            }
            return instance;
        }
    }

    public WorldMap Map { get; private set; }
    public MapNode CurrentNode { get; private set; }
    // True while the world-map hub (a walkable level, MapHub) is open
    public bool InHub => flow == Flow.Hub || MapHub.Active != null || CampHub.Active != null || CostumeRoom.Active != null;   // or its scene was played directly; the camp is a hub too (no clock, the wallet on the bar)
    // True while the first-time tutorialLevels run is playing (not a map Battle node).
    public bool InTutorialRun => tutorialStep >= 0;
    // True while a world map Battle node is being played (read without creating a GameFlow)
    // True while the map's Survival node is being played (its scoreboard records the run)
    public static bool InSurvivalNode => instance != null && instance.CurrentNode != null && instance.CurrentNode.type == NodeType.Survival;
    public static bool InMapBattle => instance != null && instance.CurrentNode != null && instance.CurrentNode.type == NodeType.Battle;

    Flow flow = Flow.None;
    int tutorialStep = -1;   // index into Map.tutorialLevels while the tutorial run plays; -1 = not in it
    bool winHandled;
    float winAt;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        if (Map == null) Map = Resources.Load<WorldMap>("WorldMap");
        if (Map == null) Debug.LogWarning("GameFlow: no WorldMap in Resources. Run Tools > Gold Miner > Build Flow Scenes.");
    }

    // Called by the Boot scene, and the map's Menu button: the main menu (MainMenu)
    public void OpenMenu()
    {
        ClearGameHooks();
        CurrentNode = null;
        flow = Flow.Menu;
        SceneManager.LoadScene(MenuScene);
    }

    // Called by the main menu (or anyone) to show the map.
    public void OpenMap()
    {
        bool backFromNode = CurrentNode != null;   // already on the map, so not the first visit
        ClearGameHooks();
        CurrentNode = null;
        tutorialStep = -1;
        if (!backFromNode && !ProgressStore.TutorialDone && Map != null && Map.tutorialLevels.Count > 0)
        {
            PlayTutorial(0);   // a new player goes through every tutorial before seeing the map
            return;
        }
        if (Map != null && Map.hubLevel != null)
        {
            // The map is a place to walk around in: the hub level in the Game scene, a portal per node
            LevelLoader.ScriptedTutorial = true;   // the pig, and the run record is left alone
            LevelLoader.Requested = Map.hubLevel;
            LevelLoader.WaitToAdvance = true;
            LevelLoader.AdvanceNow = false;
            flow = Flow.Hub;
            SceneManager.LoadScene(LevelLayout.SceneFor(Map.hubLevel));
            return;
        }
        // No hub level: the card map scene
        flow = Flow.Map;
        SceneManager.LoadScene(MapScene);
    }

    // The tutorial run: level i of Map.tutorialLevels, always as Mr. Hyde. Winning moves to the next
    // one (Update); after the last, the run is saved as done and the map opens.
    void PlayTutorial(int i)
    {
        TextAsset level = Map.tutorialLevels[i];
        if (level == null) { NextTutorial(i); return; }   // an empty slot in the list: skip it
        tutorialStep = i;
        CurrentNode = null;
        winHandled = false;
        winAt = 0f;
        LevelLoader.ScriptedTutorial = true;
        LevelLoader.Requested = level;
        LevelLoader.WaitToAdvance = true;   // GameFlow handles the transition, not LevelLoader
        LevelLoader.AdvanceNow = false;
        flow = Flow.Game;
        SceneManager.LoadScene(LevelLayout.SceneFor(level));
    }

    void NextTutorial(int finished)
    {
        if (finished + 1 < Map.tutorialLevels.Count) { PlayTutorial(finished + 1); return; }
        FinishTutorialRun();
    }

    // Console pass skips only the current lesson/battle, preserving normal progression.
    public bool AdvancePassedLevel()
    {
        if (tutorialStep >= 0) { MapHub.RefillHp(); NextTutorial(tutorialStep); return true; }
        if (flow == Flow.Game && CurrentNode != null) { CompleteCurrentNode(); return true; }
        return false;
    }

    // Completing Tutorial opens the hub; the register unlocks Level 1 and Pick Character.
    // An optional afterTutorialNode can still redirect the flow.
    public void FinishTutorialRun()
    {
        GameManager round = GameManager.Instance;
        LevelLoader loader = FindFirstObjectByType<LevelLoader>();
        if (round != null && !round.IsPlaying && loader != null && !loader.IsMazeLevel) round.BankLevelEarnings();
        ProgressStore.MarkCompleted(ProgressStore.TutorialDoneId);
        if (Map != null)
            foreach (MapNode node in Map.nodes)
                if (node != null && node.type == NodeType.Tutorial && Map.tutorialLevels.Contains(node.levelAsset))
                    ProgressStore.MarkCompleted(node.id);
        tutorialStep = -1;
        winHandled = true;
        MapNode next = Map != null && !string.IsNullOrEmpty(Map.afterTutorialNode) ? Map.Find(Map.afterTutorialNode) : null;
        if (next != null && Map.IsUnlocked(next)) { ClearGameHooks(); EnterNode(next); return; }
        CurrentNode = null;
        OpenMap();
    }

    // Maze level portal → battle Game scene. Snapshot the hub first so return restores it.
    public void EnterBattleFromMaze(string nodeId)
    {
        if (Map == null || string.IsNullOrEmpty(nodeId)) return;
        MapNode node = Map.Find(nodeId);
        if (node == null || node.type != NodeType.Battle)
        {
            Debug.LogWarning("GameFlow: no battle node '" + nodeId + "'");
            return;
        }
        MazeHubState.CaptureFromScene();
        EnterNode(node);
    }

    // Called by the map when the player clicks an unlocked node.
    public void EnterNode(MapNode node)
    {
        if (node == null) return;
        if (node.type == NodeType.Store && (Map == null || !Map.IsUnlocked(node))) return;
        // The music store has no scene: MapHub opens it on the map (MusicStorePanel)
        if (node.type == NodeType.MusicStore) return;
        // Nor the costume shop: MapHub opens its screen on the map (CostumeStorePanel)
        if (node.type == NodeType.CostumeStore) return;
        CurrentNode = node;
        winHandled = false;
        winAt = 0f;
        PlayAnalytics.NodeEnter(node.id);
        if (node.type == NodeType.Battle) PlayAnalytics.StoreChance(node.id, StoreView.AffordableCount());

        switch (node.type)
        {
            case NodeType.Tutorial:
                LevelLoader.ScriptedTutorial = true;   // tutorials are always Mr. Hyde
                LevelLoader.Requested = node.levelAsset;
                LevelLoader.WaitToAdvance = true;   // GameFlow handles the transition, not LevelLoader
                LevelLoader.AdvanceNow = false;
                flow = Flow.Game;
                SceneManager.LoadScene(LevelLayout.SceneFor(node.levelAsset));   // its level scene, else Game
                break;

            case NodeType.Battle:
                ApplyChosenCharacter();             // keep the picked champion across levels / restarts
                LevelLoader.ScriptedTutorial = false;  // battles play as whoever was picked
                LevelLoader.Requested = node.levelAsset;
                LevelLoader.WaitToAdvance = true;
                LevelLoader.AdvanceNow = false;
                flow = Flow.Game;
                SceneManager.LoadScene(LevelLayout.SceneFor(node.levelAsset));   // its level scene, else Game
                break;

            case NodeType.RolePick:
                flow = Flow.RolePick;
                TextAsset camp = CampHub.CampLevel;
                if (camp != null)
                {
                    // The character camp: a safe place to walk as your hero, meet the others, switch or hire
                    ApplyChosenCharacter();
                    LevelLoader.ScriptedTutorial = true;
                    LevelLoader.Requested = camp;
                    LevelLoader.WaitToAdvance = true;
                    LevelLoader.AdvanceNow = false;
                    SceneManager.LoadScene(LevelLayout.SceneFor(camp));
                    break;
                }
                SceneManager.LoadScene(RolePickScene);   // the old Select scene ("WHO ARE U")
                break;

            case NodeType.CostumeStore:
                // The costume shop's room: walk in as your hero (CostumeRoom), like the camp
                ApplyChosenCharacter();
                LevelLoader.ScriptedTutorial = true;
                LevelLoader.Requested = CostumeRoom.RoomLevel;
                LevelLoader.WaitToAdvance = true;
                LevelLoader.AdvanceNow = false;
                flow = Flow.Room;
                SceneManager.LoadScene(LevelLayout.SceneFor(CostumeRoom.RoomLevel));
                break;

            case NodeType.Store:
                ApplyChosenCharacter();             // the store reads the run record (wallet/skills)
                flow = Flow.Store;
                SceneManager.LoadScene(StoreScene);
                break;

            case NodeType.Survival:
                ApplyChosenCharacter();             // the real mode plays as whoever was picked
                if (node.levelAsset != null)
                {
                    // Survival on a level's map (level_survival: the roam map, endless enemy waves):
                    // played like a battle level, as whoever was picked; a lost run stays put (R retries)
                    LevelLoader.ScriptedTutorial = false;
                    LevelLoader.Requested = node.levelAsset;
                    LevelLoader.WaitToAdvance = true;
                    LevelLoader.AdvanceNow = false;
                    flow = Flow.Game;
                    SceneManager.LoadScene(LevelLayout.SceneFor(node.levelAsset));
                    break;
                }
                flow = Flow.Survival;
                SceneManager.LoadScene(SurvivalScene);   // the old open-field Survival scene
                break;
        }
    }

    // Mark the current node cleared and go back to the map. Store / RolePick call this on "leave";
    // Game levels reach it by themselves once the win result has shown.
    public void CompleteCurrentNode()
    {
        MapNode node = CurrentNode;
        if (node != null)
        {
            // Fallback settlement shares the round's payment guard with LevelLoader.
            if (node.type == NodeType.Battle)
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.PlayerWon)
                {
                    MapHub.RefillHp();   // every won level refills the world map's HP
                    gm.BankLevelEarnings();
                }
            }
            // Maze hub stays replayable; do not treat it as a cleared tree node that opens LEVELS.
            if (node.id != "tut_maze")
                ProgressStore.MarkCompleted(node.id);
        }
        OpenMap();
    }

    // Leave without clearing the node. Store's normal Leave uses CompleteCurrentNode even without a purchase.
    public void ReturnToMap()
    {
        OpenMap();
    }

    // Make the saved character choice stick. ChampionSpawner.Chosen is a static that is wiped every
    // time Play starts, while the pick lives in ProgressStore (PlayerPrefs). So before any battle we
    // re-seed Chosen from the save, and (re)create the run record if it is missing or the wrong kind
    // (e.g. after a restart). An existing record of the right type is kept so wallet/skills carry on.
    void ApplyChosenCharacter()
    {
        int index = ChampionSpawner.MrHyde;   // 0 = the pig, the default
        if (ProgressStore.HasPickedCharacter && int.TryParse(ProgressStore.SelectedCharacter, out int picked))
            index = picked;

        if (!CharacterUnlocks.IsUnlocked(index)) index = ChampionSpawner.MrHyde;
        ChampionSpawner.Chosen = index;

        System.Type want = ChampionSpawner.RecordType(index);
        if (CrossLevelStatus.Active == null || CrossLevelStatus.Active.GetType() != want)
            CrossLevelStatus.Install(want);
    }

    void ClearGameHooks()
    {
        LevelLoader.Requested = null;
        LevelLoader.ScriptedTutorial = null;
        LevelLoader.WaitToAdvance = false;
        LevelLoader.AdvanceNow = false;
    }

    void Update()
    {
        if (flow != Flow.Game || (CurrentNode == null && tutorialStep < 0)) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (gm.IsPlaying)
        {
            // Still playing, or the player pressed R to retry: reset the win timer.
            winHandled = false;
            return;
        }
        if (!gm.PlayerWon) return;   // a loss stays put; R retries the same level
        if (TutorialDialogue.Playing) { winHandled = false; return; }   // a story after the win: wait for it
        if (SkillUnlockSummary.Playing) { winHandled = false; return; }   // the skill summary after the win: wait for it

        if (!winHandled)
        {
            winHandled = true;
            winAt = Time.unscaledTime + returnDelay;
        }
        if (Time.unscaledTime < winAt) return;
        if (tutorialStep >= 0)
        {
            // Tutorial completion opens Level 1 and Pick Character through the register.
            MapHub.RefillHp();
            NextTutorial(tutorialStep);
        }
        else CompleteCurrentNode();
    }

}
