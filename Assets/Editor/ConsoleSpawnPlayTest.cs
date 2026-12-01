using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run only in the disposable capture project, so test progress never touches player saves.
public static class ConsoleSpawnPlayTest
{
    const string Pending = "gm.tests.consoleSpawn";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static IEnumerator test;
    static int checks, frame = -1;
    static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
    static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, Hidden).Invoke(target, args);
    static string Command(DeveloperConsole console, string value)
    {
        typeof(DeveloperConsole).GetField("command", Hidden).SetValue(console, value);
        Call(console, "ExecuteCommand");
        return (string)typeof(DeveloperConsole).GetField("feedback", Hidden).GetValue(console);
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "GoldMinerArtCapture") throw new Exception("Use the isolated capture project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Watch() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling || frame == Time.frameCount) return;
        frame = Time.frameCount;
        if (test == null)
        {
            if (!SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false); test = Exercise();
        }
        try { if (test.MoveNext()) return; }
        catch (Exception error) { Debug.LogException(error); test = null; EditorApplication.Exit(1); return; }
        test = null; EditorApplication.Exit(0);
    }
    static IEnumerator Exercise()
    {
        Application.runInBackground = true;
        GameUnlocks.UnlockEverything();
        CrossLevelStatus.StartFresh(typeof(PigStatus));
        ProgressStore.SelectedCharacter = "0";
        LevelLoader.ScriptedTutorial = false;
        LevelLoader.WaitToAdvance = true;
        yield return null;
        var console = UnityEngine.Object.FindFirstObjectByType<DeveloperConsole>();
        Check(Command(console, "spawn hook").Contains("requires an active"), "Menu/empty scene rejects spawn");
        foreach (string scene in new[] { "level_04", "level_survival", "Survival" })
        {
            if (scene != "Survival") LevelLoader.Requested = Resources.Load<TextAsset>("Levels/" + scene);
            var loading = SceneManager.LoadSceneAsync(scene == "Survival" ? scene : LevelLayout.SceneFor(LevelLoader.Requested));
            while (!loading.isDone) yield return null;
            yield return null; yield return null;
            var gm = GameManager.Instance;
            Check(gm != null && gm.IsPlaying, scene + " is playing");
            gm.SetLives(100);
            var loader = UnityEngine.Object.FindFirstObjectByType<LevelLoader>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacter>();
            Call(console, "SetOpen", true);
            int beforeInvalid = RedEnemy.All.Count;
            foreach (string invalid in new[] { "spawn", "spawn help", "spawn dragon", "spawn hook 0", "spawn hook -1", "spawn hook 21", "spawn hook 1.5", "spawn hook 999999999999", "spawn hook 2 extra" })
                Check(Command(console, invalid).StartsWith("Usage:"), scene + " rejects " + invalid);
            Check(RedEnemy.All.Count == beforeInvalid, "Invalid commands create nothing");
            typeof(DeveloperConsole).GetField("command", Hidden).SetValue(console, "spawn lau");
            Call(console, "CompleteCommand");
            Check((string)typeof(DeveloperConsole).GetField("command", Hidden).GetValue(console) == "spawn launcher", "Tab completes enemy");
            var added = new List<RedEnemy>();
            int countBefore = loader != null ? loader.EnemiesLeft : 0;
            foreach (string kind in EnemySpawnCommand.Names)
            {
                var old = new HashSet<RedEnemy>(RedEnemy.All);
                string result = Command(console, "SpAwN " + kind.ToUpperInvariant());
                Check(result.StartsWith("Spawned 1 "), scene + " spawns " + kind + ": " + result);
                foreach (RedEnemy enemy in RedEnemy.All)
                    if (!old.Contains(enemy)) added.Add(enemy);
            }
            Check(added.Count == 5, scene + " creates all five real enemy types");
            Check(DeveloperConsole.IsOpen && Time.timeScale == 0f, "Spawning preserves console pause");
            if (loader != null) Check(loader.EnemiesLeft == countBefore + 5, "All five enemies counted once");
            foreach (RedEnemy enemy in added)
            {
                Check(Vector2.Distance(player.transform.position, enemy.transform.position) >= 3f, "Spawn leaves player reaction room");
                foreach (RedEnemy other in added)
                    if (other != enemy) Check(Vector2.Distance(other.transform.position, enemy.transform.position) >= 2.2f, "Batch bodies do not overlap");
                if (enemy is Builder builder) Check(builder.rockPrefab != null, "Builder has actual wall prefab");
                Check(enemy.GetComponent<HookHealth>() != null, "Enemy can be defeated");
            }
            float until = Time.realtimeSinceStartup + .7f;
            while (Time.realtimeSinceStartup < until) yield return null;
            foreach (RedEnemy enemy in added)
            {
                Check(enemy.GetComponent<Rigidbody2D>() != null, "Enemy initializes while console is paused");
                if (!(enemy is GoldRound)) Check(enemy.target == player.transform, "Enemy targets player");
                if (enemy is Launcher) Check(enemy.GetComponent<SpriteRenderer>().sprite.name.StartsWith("Launcher_"), "Launcher uses painted art");
                if (enemy is Builder) Check(enemy.GetComponent<SpriteRenderer>().sprite.name.StartsWith("Builder_"), "Builder uses painted art");
                if (enemy is RedRound || enemy is GoldRound) Check(enemy.GetComponent<PaperMineCart>() != null, "Miner uses cart artwork");
            }
            // Destroy through gameplay health; the attack counter must not finish with these alive.
            foreach (RedEnemy enemy in added) enemy.GetComponent<HookHealth>().Damage(1000);
            Call(console, "SetOpen", false);
            Check(!DeveloperConsole.IsOpen && Time.timeScale > 0f, "Closing console resumes gameplay");
            until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until) yield return null;
            foreach (RedEnemy enemy in added) Check(enemy == null || !enemy.isActiveAndEnabled, "Defeated enemies leave play");
            if (loader != null) Check(loader.EnemiesLeft == countBefore, "Defeating spawned enemies restores remaining count");
            Call(console, "SetOpen", true);
            Check(Command(console, "spawn chaser 2").StartsWith("Spawned 2 "), "Count argument creates a batch");
            Check(Command(console, "spawn gold-hook").StartsWith("Spawned 1 "), "Hyphen alias works");
            gm.WinRound("Console test complete");
            Check(Command(console, "spawn hook").Contains("requires an active"), "Finished round rejects spawn");
            Call(console, "SetOpen", false);
            Debug.Log("CONSOLE_SPAWN_SCENE_PASS: " + scene);
        }
        Debug.Log("CONSOLE_SPAWN_PLAY_PASS: " + checks + " checks.");
    }
}
