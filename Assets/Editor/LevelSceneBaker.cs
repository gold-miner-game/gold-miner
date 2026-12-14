using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Batch: -executeMethod LevelSceneBaker.BakeAll, then -executeMethod LevelSceneBaker.Verify.
// Same hierarchy as LevelSceneBuilder / level_02: Level -> PlayerStart, Hooks, Items, and for a roam level
// with walking enemies an Enemies group of markers like level_roam (Red Round N / Red Square N / Gold Round N).
// SetUpRoam spawns file entries AND scene markers, so each enemy must live in ONE place: after baking, empty the
// file's "enemies" list (the scene markers are then the source, as in level_roam.json).
public static class LevelSceneBaker
{
    const string LevelDir = "Assets/Resources/Levels/";
    const string SceneDir = "Assets/Scenes/Levels/";
    const string GamePath = "Assets/Scenes/Game.unity";
    static readonly string[] Levels = { "level_ring", "level_hold", "level_carts", "level_maze", "level_maze_d", "level_maze_e", "level_maze_f" };

    public static void BakeAll()
    {
        CheckEditor();
        // Preflight the whole batch before writing anything (including the overwrite guard).
        foreach (string name in Levels) Prepare(name);
        foreach (string name in Levels) Bake(name);
    }

    // Bakes only the levels whose scene is missing (delete a scene to rebake it after its file changed)
    public static void BakeMissing()
    {
        CheckEditor();
        foreach (string name in Levels)
            if (!File.Exists(SceneDir + name + ".unity")) Bake(name);
    }

    public static void Bake(string levelName)
    {
        CheckEditor();
        TextAsset file = Prepare(levelName);
        LevelData data = LevelData.Parse(file.text);
        Dictionary<string, GameObject> prefabs = ItemPrefabs(data);
        string path = SceneDir + levelName + ".unity";
        if (!AssetDatabase.IsValidFolder(SceneDir.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Scenes", "Levels");

        Scene before = SceneManager.GetActiveScene();
        // Additive leaves open (possibly unsaved) scenes alone, with no save dialogs. Batch mode starts
        // with an untitled scene that cannot sit beside a new one, so there the new scene replaces it
        NewSceneMode mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
        try
        {
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Level");
            LevelLayout layout = root.AddComponent<LevelLayout>();
            layout.levelFile = file;
            layout.playerStart = Child(root.transform, "PlayerStart", data.pigStart);
            layout.hooks = Child(root.transform, "Hooks", Vector2.zero);
            for (int i = 0; i < data.hooks.Count; i++)
                Child(layout.hooks, "Hook " + (i + 1), data.hooks[i]);
            layout.items = Child(root.transform, "Items", Vector2.zero);
            foreach (LevelData.Item item in data.items)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[item.type], scene);
                go.name = item.type;
                go.transform.SetParent(layout.items, false);
                go.transform.position = item.position;
                go.transform.rotation = Quaternion.identity;
                // Same rule as LevelLoader.Spawn: an explicit scale replaces, not multiplies.
                if (item.scale > 0f) go.transform.localScale = Vector3.one * item.scale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
            if (data.enemies.Count > 0)
            {
                Transform enemies = Child(root.transform, LevelLoader.EnemiesName, Vector2.zero);
                var counts = new Dictionary<string, int>();
                foreach (LevelData.Enemy e in data.enemies)
                {
                    string label = MarkerName(e.type);
                    counts[label] = counts.TryGetValue(label, out int n) ? n + 1 : 1;
                    Child(enemies, label + " " + counts[label], e.position);
                }
            }

            // Shipped level scenes have no camera, light or background objects. Game supplies them.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientSkyColor = new Color(0.212f, 0.227f, 0.259f);
            RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
            RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f);
            RenderSettings.ambientIntensity = 1f;

            Require(!File.Exists(path), "refusing to overwrite " + path);
            Require(EditorSceneManager.SaveScene(scene, path), "could not save " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Register(path);
            Debug.Log("LevelSceneBaker: baked " + path + " hooks=" + data.hooks.Count
                      + " items=" + data.items.Count + " enemy_markers=" + data.enemies.Count);
        }
        finally
        {
            if (mode == NewSceneMode.Additive)
            {
                if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    public static void Verify()
    {
        CheckEditor();
        int failed = 0;
        foreach (string name in Levels)
        {
            var errors = new List<string>();
            Scene scene = default;
            try
            {
                string path = SceneDir + name + ".unity";
                Require(File.Exists(path), "missing " + path);
                TextAsset file = LoadLevel(name);
                LevelData expected = LevelData.Parse(file.text);
                // Preview scenes do not disturb open scenes or trigger Open Game Scene With Levels.
                scene = EditorSceneManager.OpenPreviewScene(path);
                VerifyLayout(scene, file, expected, errors);
                Check(IsEnabled(path), "scene is not enabled in Build Settings", errors);
                Check(IsEnabled(GamePath), "Game is not enabled in Build Settings", errors);
            }
            catch (Exception e) { errors.Add(e.Message); }
            finally
            {
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }

            if (errors.Count == 0)
                Debug.Log("SCENE_MATCH " + name + " pig_start hooks/types/order items/types/positions/scales enemies (one source)");
            else
            {
                failed++;
                foreach (string error in errors) Debug.LogError("SCENE_MISMATCH " + name + " " + error);
            }
        }
        // An executeMethod exception also gives batch callers a failed exit status.
        Require(failed == 0, "verification failed for " + failed + " level(s)");
    }

    static void VerifyLayout(Scene scene, TextAsset file, LevelData expected, List<string> errors)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        Require(roots.Length == 1 && roots[0].name == "Level", "expected only the Level root");
        LevelLayout layout = roots[0].GetComponent<LevelLayout>();
        Require(layout != null, "missing LevelLayout");
        Check(layout.enabled && roots[0].activeSelf, "LevelLayout is inactive", errors);
        Check(roots[0].GetComponents<Component>().Length == 2, "unexpected Level components", errors);
        Check(roots[0].transform.localPosition.Equals(Vector3.zero)
              && roots[0].transform.localRotation.Equals(Quaternion.identity)
              && roots[0].transform.localScale.Equals(Vector3.one), "Level transform changed", errors);
        Check(layout.levelFile == file, "levelFile reference differs", errors);
        Require(layout.levelFile != null, "missing levelFile");
        Require(layout.playerStart != null && layout.hooks != null && layout.items != null, "missing layout references");
        Transform markers = layout.transform.Find(LevelLoader.EnemiesName);
        Check(layout.transform.childCount == (markers != null ? 4 : 3), "expected PlayerStart, Hooks, Items (+ Enemies) only", errors);
        CheckGroup(layout, layout.playerStart, "PlayerStart", 0, errors);
        CheckGroup(layout, layout.hooks, "Hooks", 1, errors);
        CheckGroup(layout, layout.items, "Items", 2, errors);
        Check(layout.playerStart.childCount == 0, "unexpected PlayerStart children", errors);
        Check(layout.playerStart.position.Equals((Vector3)expected.pigStart), "pig_start differs", errors);
        Check(layout.hooks.localPosition.Equals(Vector3.zero) && layout.items.localPosition.Equals(Vector3.zero),
              "Hooks / Items origin differs", errors);

        // Exercise the same type/position merge that LevelLoader.UseLayout uses at runtime.
        LevelData actual = LevelData.Parse(layout.levelFile.text);
        actual.UseHookOrigins(layout.HookOrigins(), file.name);
        Check(actual.hooks.Count == expected.hooks.Count && layout.hooks.childCount == expected.hooks.Count,
              "hook count differs", errors);
        for (int i = 0; i < Math.Min(expected.hooks.Count, actual.hooks.Count); i++)
        {
            Transform hook = layout.hooks.GetChild(i);
            Check(hook.name == "Hook " + (i + 1) && hook.gameObject.activeSelf && hook.childCount == 0
                  && hook.GetComponents<Component>().Length == 1, "hook[" + i + "] structure/order differs", errors);
            Check(hook.position.Equals((Vector3)expected.hooks[i]) && actual.hooks[i].Equals(expected.hooks[i]),
                  "hook[" + i + "] position/order differs", errors);
            Check(actual.hookTypes[i] == expected.hookTypes[i], "hook[" + i + "] type differs", errors);
        }

        Dictionary<string, GameObject> prefabs = ItemPrefabs(expected);
        List<LevelData.Item> items = layout.Items();
        Check(items.Count == expected.items.Count && layout.items.childCount == expected.items.Count,
              "item count differs", errors);
        for (int i = 0; i < Math.Min(expected.items.Count, layout.items.childCount); i++)
        {
            LevelData.Item item = expected.items[i];
            Transform placed = layout.items.GetChild(i);
            GameObject prefab = prefabs[item.type];
            Check(placed.gameObject.activeSelf && placed.name == item.type
                  && PrefabUtility.GetCorrespondingObjectFromSource(placed.gameObject) == prefab,
                  "item[" + i + "] type/prefab/order differs", errors);
            Check(placed.position.Equals((Vector3)item.position), "item[" + i + "] position differs", errors);
            Vector3 scale = item.scale > 0f ? Vector3.one * item.scale : prefab.transform.localScale;
            // Vector3.Equals compares exact float components; operator == uses a tolerance.
            Check(placed.localScale.Equals(scale), "item[" + i + "] scale differs", errors);
            Check(placed.rotation.Equals(Quaternion.identity), "item[" + i + "] rotation differs", errors);
            if (i < items.Count)
                Check(items[i].type == item.type && items[i].position.Equals(item.position),
                      "item[" + i + "] LevelLayout entry differs", errors);
        }

        // One enemy source: scene markers (like level_roam) with an empty file list, or file entries alone.
        if (markers != null)
        {
            CheckGroup(layout, markers, LevelLoader.EnemiesName, 3, errors);
            Check(actual.enemies.Count == 0, "file still lists enemies beside the scene's Enemies markers (they would spawn twice)", errors);
            Check(markers.childCount > 0, "empty Enemies group", errors);
            foreach (Transform m in markers)
                Check(m.gameObject.activeSelf && m.childCount == 0 && m.GetComponents<Component>().Length == 1
                      && (m.name.StartsWith(LevelLoader.RoundName + " ") || m.name.StartsWith(LevelLoader.SquareName + " ")
                          || m.name.StartsWith(LevelLoader.GoldRoundName + " ") || m.name.StartsWith(LevelLoader.LauncherName + " ")), "enemy marker '" + m.name + "' differs", errors);
        }
        Check((actual.enemies.Count == 0 && markers == null) || actual.Param("roam", 0f) > 0.5f,
              "enemies need roam mode to spawn", errors);
    }

    // The marker names LevelLoader.SetUpRoam reads back into enemy kinds
    static string MarkerName(string kind)
    {
        switch (kind)
        {
            case "hook": return LevelLoader.RoundName;
            case "chaser": return LevelLoader.SquareName;
            case "gold_hook": return LevelLoader.GoldRoundName;
            case "launcher": return LevelLoader.LauncherName;
            default: throw new InvalidOperationException("no scene marker for enemy kind '" + kind + "'");
        }
    }

    static void CheckGroup(LevelLayout layout, Transform group, string name, int index, List<string> errors)
    {
        Check(group.parent == layout.transform && group.name == name && group.GetSiblingIndex() == index
              && group.gameObject.activeSelf && group.GetComponents<Component>().Length == 1
              && group.localRotation.Equals(Quaternion.identity) && group.localScale.Equals(Vector3.one),
              name + " structure/order differs", errors);
    }

    static TextAsset Prepare(string name)
    {
        Require(!string.IsNullOrEmpty(name) && name != "." && name != ".."
                && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Path.GetFileNameWithoutExtension(name) == name,
                "expected a level file name without a path or extension");
        string path = SceneDir + name + ".unity";
        Require(!File.Exists(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null,
                "refusing to overwrite " + path);
        Require(File.Exists(GamePath) && IsEnabled(GamePath), "Game must be enabled in Build Settings");
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            Require(scene.path != path || scene.enabled, "existing Build Settings entry is disabled: " + path);
        TextAsset file = LoadLevel(name);
        LevelData data = LevelData.Parse(file.text);
        Require(!data.IsMaze, "grid levels need HubSceneBaker");
        Require(data.enemies.Count == 0 || data.Param("roam", 0f) > 0.5f, "file enemies need roam mode to spawn");
        ItemPrefabs(data);   // Missing / ambiguous prefabs fail before any scene is written.
        return file;
    }

    static TextAsset LoadLevel(string name)
    {
        TextAsset file = AssetDatabase.LoadAssetAtPath<TextAsset>(LevelDir + name + ".json");
        Require(file != null, "missing level file " + name);
        return file;
    }

    static Dictionary<string, GameObject> ItemPrefabs(LevelData data)
    {
        var prefabs = new Dictionary<string, GameObject>();
        foreach (LevelData.Item item in data.items)
        {
            if (prefabs.ContainsKey(item.type)) continue;
            GameObject found = null;
            foreach (string guid in AssetDatabase.FindAssets(item.type + " t:Prefab", new[] { "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != item.type) continue;
                Require(found == null, "ambiguous prefab " + item.type);
                found = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            Require(found != null, "missing prefab " + item.type);
            prefabs.Add(item.type, found);
        }
        return prefabs;
    }

    static Transform Child(Transform parent, string name, Vector2 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go.transform;
    }

    static bool IsEnabled(string path)
    {
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            if (scene.path == path && scene.enabled) return true;
        return false;
    }

    static void Register(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (EditorBuildSettingsScene scene in scenes)
            if (scene.path == path) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static void CheckEditor() => Require(!EditorApplication.isPlayingOrWillChangePlaymode, "requires edit mode");

    static void Check(bool condition, string message, List<string> errors)
    {
        if (!condition) errors.Add(message);
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("LevelSceneBaker: " + message);
    }
}
