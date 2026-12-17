using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Owner: Claude (sound director)
// Proves the sounds come from real gameplay, not from a test calling them: loads real levels, lets the
// miners play, nudges the player like a person would (a K press, walking onto gold), and lists every
// cue the game itself triggered.
//   Unity -batchmode -projectPath <project> -executeMethod AudioGameplayProbe.Run -logFile <log>
// Prints AUDIO_PROBE lines; exit 0 when the core gameplay cues were heard.
public static class AudioGameplayProbe
{
    const string Pending = "AudioGameplayProbe.Pending";
    static readonly (string scene, float seconds)[] AllSteps = { ("level_02", 40f), ("level_roam", 30f), ("level_roam#cat", 20f), ("level_roam#hulk", 20f), ("level_hold", 12f), ("level_survival", 14f), ("world_map", 12f), ("world_map#shops", 10f), ("Menu", 4f) };
    static readonly List<string> songs = new List<string>();
    static float nextCharge;
    static readonly Dictionary<string, int> heard = new Dictionary<string, int>();
    static int step = -1;
    static float stepAt;
    static bool skillPressed, walkedToGold, spawned;
    static string scene;
    static string character = "?";

    public static void Run() { SessionState.SetBool(Pending, true); EditorApplication.EnterPlaymode(); }

    [InitializeOnLoadMethod]
    static void Resume() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling || !SessionState.GetBool(Pending, false)) return;
        try
        {
            if (step < 0)
            {
                SoundDirector.Played += id => { string k = scene + ":" + id; heard[k] = heard.TryGetValue(k, out int n) ? n + 1 : 1; };
                Next();
                return;
            }
            float t = Time.realtimeSinceStartup - stepAt;
            if (scene == "level_02") Nudge(t);
            if (scene.StartsWith("level_roam")) Brawl(t);
            if (scene == "world_map#shops") Shops(t);
            // Survival's Launcher and Builder only come after a minute: call them in (the console's spawn) to hear their arrivals
            if (scene == "level_survival" && !spawned && t > 3f) { spawned = true; EnemySpawnCommand.Execute("launcher"); EnemySpawnCommand.Execute("builder"); }
            if (t < Steps[step].seconds) return;
            if (step + 1 < Steps.Length) { Next(); return; }
            Finish();
        }
        catch (Exception e) { Debug.LogException(e); Finish(); }
    }

    static void Next()
    {
        if (step >= 0 && SoundDirector.Instance != null) songs.Add(scene + "=" + SoundDirector.Instance.CurrentTrack);
        if (step >= 0) Debug.Log("AUDIO_PROBE state after " + scene + ": timeScale=" + Time.timeScale + " film=" + FilmScreen.Playing
            + " player=" + (UnityEngine.Object.FindFirstObjectByType<PlayerCharacter>() != null) + " active=" + SceneManager.GetActiveScene().name);
        step++;
        nextCharge = 0f;
        scene = Steps[step].scene;
        skillPressed = walkedToGold = spawned = false;
        LevelLoader.Requested = null;
        // "level_roam#cat": the same level again as J.K. Rolling (ChampionSpawner order: 1 = the cat)
        // The level takes the SAVED character first (save slots), so set that too, and put it back in Finish
        // "level_roam#hulk": once more as Hulk (5 = the rhino), whose charge bashes and stuns the Brawlers
        int pick = scene.EndsWith("#cat") ? 1 : scene.EndsWith("#hulk") ? 5 : -1;
        if (pick >= 0)
        {
            if (!characterSwapped) savedCharacter = PlayerPrefs.HasKey(CharacterKey) ? PlayerPrefs.GetString(CharacterKey) : null;
            characterSwapped = true;
            PlayerPrefs.SetString(CharacterKey, pick.ToString());
            ChampionSpawner.Chosen = pick;
        }
        shopStage = 0;
        SceneManager.LoadScene(scene.Split('#')[0]);
        stepAt = Time.realtimeSinceStartup;
    }

    // What a player would do: press K once, then walk onto a piece of gold
    static void Nudge(float t)
    {
        PlayerCharacter player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacter>();
        if (player == null) return;
        if (!skillPressed && t > 6f)
        {
            skillPressed = true;
            player.GetType().GetMethod("UseSkill", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy)?.Invoke(player, null);
        }
        if (!walkedToGold && t > 10f && Treasure.Active.Count > 0)
        {
            walkedToGold = true;
            Treasure gold = Treasure.Active.FirstOrDefault(x => x != null);
            if (gold != null)
            {
                var body = player.GetComponent<Rigidbody2D>();
                if (body != null) body.position = gold.transform.position; else player.transform.position = gold.transform.position;
            }
        }
    }

    // The roam level's Brawlers: stand next to the nearest one and use the skill whenever it is ready
    static void Brawl(float t)
    {
        PlayerCharacter player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacter>();
        if (player == null || t < 3f || t < nextCharge) return;
        if (scene == "level_roam") character = SoundCues.Voice(player);
        nextCharge = t + 0.5f;
        RedEnemy enemy = UnityEngine.Object.FindObjectsByType<RedEnemy>(FindObjectsSortMode.None)
            .Where(e => e.isActiveAndEnabled).OrderBy(e => Vector2.Distance(e.transform.position, player.transform.position)).FirstOrDefault();
        if (enemy != null)
        {
            Vector2 spot = (Vector2)enemy.transform.position + Vector2.left * 1.2f;
            var body = player.GetComponent<Rigidbody2D>();
            if (body != null) body.position = spot; else player.transform.position = spot;
        }
        if (player.SkillReadyIn <= 0f)
            player.GetType().GetMethod("UseSkill", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy)?.Invoke(player, null);
    }

    // "world_map#shops": the costume shop puts a skin on (its puff), then the music store plays a record
    // from your crate (the record laid on, the needle drop). Ownership is added in memory only.
    static int shopStage;
    static string previewHeard, musicPickBefore;
    static bool musicPickSaved;
    // AUDIO_PROBE_ONLY=shops: just the map and the shops (a windowed run, where the stores' IMGUI draws)
    static (string scene, float seconds)[] Steps => System.Environment.GetEnvironmentVariable("AUDIO_PROBE_ONLY") == "shops"
        ? new[] { ("world_map", 6f), ("world_map#shops", 12f) } : AllSteps;
    const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
        | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
    static void Shops(float t)
    {
        if (shopStage == 0 && t > 2f)
        {
            shopStage = 1;
            var panel = CostumeStorePanel.Show(null, null);
            var skins = typeof(CostumeStorePanel).GetMethod("Skins", Any)?.Invoke(panel, null) as System.Collections.IList;
            Debug.Log("AUDIO_PROBE costume shop skins: " + (skins != null ? skins.Count : -1));
            if (skins != null && skins.Count > 0)
            {
                object skin = skins[0];
                string id = (string)skin.GetType().GetField("id").GetValue(skin);
                string hero = (string)typeof(CostumeStorePanel).GetField("hero", Any)?.GetValue(panel);
                (typeof(CostumeShop).GetProperty("Owned", Any)?.GetValue(null) as HashSet<string>)?.Add(hero + "/" + id);
                skins = typeof(CostumeStorePanel).GetMethod("Skins", Any).Invoke(panel, null) as System.Collections.IList;
                typeof(CostumeStorePanel).GetMethod("Act", Any)?.Invoke(panel, new[] { skins[0] });
                skins = typeof(CostumeStorePanel).GetMethod("Skins", Any).Invoke(panel, null) as System.Collections.IList;
                typeof(CostumeStorePanel).GetMethod("Act", Any)?.Invoke(panel, new[] { skins[0] });   // back as it was
            }
        }
        if (shopStage == 1 && t > 4f)
        {
            shopStage = 2;
            if (CostumeStorePanel.Open != null) CostumeStorePanel.Open.Leave();
            musicPickBefore = MusicLibrary.SelectedId; musicPickSaved = true;   // put back in Finish
            var store = MusicStorePanel.Show(null, null);
            if (store != null && MusicLibrary.Songs.Count > 1)
            {
                MusicLibrary.Song song = MusicLibrary.Songs[1];
                (typeof(MusicLibrary).GetProperty("Owned", Any)?.GetValue(null) as HashSet<string>)?.Add(song.id);
                System.Type st = typeof(MusicStorePanel);
                st.GetField("opened", Any)?.SetValue(store, true);
                st.GetField("onShelf", Any)?.SetValue(store, false);
                st.GetField("oldRecord", Any)?.SetValue(store, MusicLibrary.SelectedId ?? "");
                st.GetField("newRecord", Any)?.SetValue(store, song.id);
                st.GetField("pendingPick", Any)?.SetValue(store, song.id);
                st.GetField("playAt", Any)?.SetValue(store, Time.unscaledTime);
                st.GetField("playFrom", Any)?.SetValue(store, new Rect(400f, 500f, 96f, 96f));
            }
        }
        // then back to the shelf: the record for sale in focus plays its listening sample
        if (shopStage == 2 && t > 6f) { shopStage = 3; if (MusicStorePanel.Open != null) { typeof(MusicStorePanel).GetField("onShelf", Any)?.SetValue(MusicStorePanel.Open, true); typeof(MusicStorePanel).GetField("shelfAt", Any)?.SetValue(MusicStorePanel.Open, 0); } }
        if (shopStage == 3 && t > 8.5f)
        {
            shopStage = 4;
            previewHeard = SoundDirector.PreviewPlaying;
            Debug.Log("AUDIO_PROBE store sample playing: " + (previewHeard ?? "none"));
            if (MusicStorePanel.Open != null) MusicStorePanel.Open.Leave();
        }
    }

    const string CharacterKey = "gm.progress.character";   // ProgressStore's saved pick
    static string savedCharacter;
    static bool characterSwapped;

    static void Finish()
    {
        if (musicPickSaved) { musicPickSaved = false; MusicLibrary.Select(musicPickBefore); }   // the player's own music pick
        if (characterSwapped)   // leave the player's own save as it was
        {
            if (savedCharacter != null) PlayerPrefs.SetString(CharacterKey, savedCharacter); else PlayerPrefs.DeleteKey(CharacterKey);
            PlayerPrefs.Save();
            characterSwapped = false;
        }
        if (SoundDirector.Instance != null) songs.Add(scene + "=" + SoundDirector.Instance.CurrentTrack);
        Debug.Log("AUDIO_PROBE songs by scene: " + string.Join(", ", songs));
        SessionState.SetBool(Pending, false);
        foreach (var pair in heard.OrderBy(p => p.Key)) Debug.Log("AUDIO_PROBE heard " + pair.Key + " x" + pair.Value);
        // Only the pig's block and the rhino's charge knock Brawlers back (the cat rolls through them)
        var core = new List<string> { "hook_fire", "eat_munch", "round_start", "skill_ready",
            // the level-start intros and enemy arrivals
            "hatch_open", "burrow_burst", "cart_land", "brawler_slam", "crate_burst", "smoke_puff",
            // the shops' props and Hulk's charge
            "costume_change", "record_lay", "needle_drop" };
        foreach (string cue in new[] { "charge_bash", "enemy_stun" })
            if (!heard.ContainsKey("level_roam#hulk:" + cue)) core.Add("hulk-run " + cue);
        if (character == "pig" || character == "rhino") core.Add("enemy_yowl");
        // J.K. Rolling's roll: the whoosh and her battle cry, heard in the cat run
        foreach (string cue in new[] { "skill_roll", "roll_cry" })
            if (!heard.ContainsKey("level_roam#cat:" + cue)) core.Add("cat-run " + cue);
        Debug.Log("AUDIO_PROBE character in the roam level: " + character);
        if (previewHeard == null) core.Add("music store sample");
        string[] missing = core.Where(c => !heard.Keys.Any(k => k.EndsWith(":" + c))).ToArray();
        SoundDirector d = SoundDirector.Instance;
        Debug.Log("AUDIO_PROBE music now: " + (d != null ? d.CurrentTrack : "-") + ", cues heard: " + heard.Count);
        if (missing.Length == 0) Debug.Log("AUDIO_PROBE_PASS");
        else Debug.LogError("AUDIO_PROBE_FAIL missing " + string.Join(", ", missing));
        EditorApplication.Exit(missing.Length == 0 ? 0 : 1);
    }
}
