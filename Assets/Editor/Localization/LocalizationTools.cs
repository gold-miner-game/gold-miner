using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Moves the words that scenes show into Assets/Resources/Localization/eng/scenes/<scene>.json and
// lists them on the scene's "Localization" object (LocalizedStrings), which writes them back when the
// scene loads. The scene keeps its old words only as an editor preview.
//
// Tools > Localization > Report Scene Strings   every string field with words in the build scenes
// Tools > Localization > Extract Scene Text     (re)builds the tables and the Localization objects
// Run Extract again after adding or renaming a label in a scene; edit the words in the .json after.
public static class LocalizationTools
{
    const string EngFolder = "Assets/Resources/Localization/" + Loc.English;
    const string SceneFolder = EngFolder + "/scenes";
    const string HolderName = "Localization";

    // Which string fields are words for the player: component type name -> field path patterns.
    // A pattern's [] matches any index of an array.
    static readonly Dictionary<string, string[]> Fields = new Dictionary<string, string[]>
    {
        { "TextMeshProUGUI", new[] { "m_text" } },
        { "TextMeshPro", new[] { "m_text" } },
        { "Text", new[] { "m_Text" } },
        { "TutorialDialogue", new[] { "lines[].text" } },
        { "LevelExit", new[] { "winText" } },
        { "LevelPortal", new[] { "lockedHint" } },
        { "LevelGate", new[] { "lockedHint" } },
    };

    [MenuItem("Tools/Localization/Report Scene Strings")]
    public static void Report()
    {
        var sb = new StringBuilder();
        ForEachBuildScene(scene =>
        {
            foreach (var (c, prop) in StringProps(scene))
                if (HasWords(prop.stringValue))
                    sb.AppendLine(scene.name + "\t" + PathOf(c.transform) + "\t" + c.GetType().Name + "\t" +
                                  prop.propertyPath + "\t" + (Picked(c, prop.propertyPath) ? "TEXT" : "-") + "\t" +
                                  prop.stringValue.Replace("\n", "\\n"));
        });
        string outPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "scene_strings_report.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("Localization: scene string report at " + outPath);
    }

    [MenuItem("Tools/Localization/Extract Scene Text")]
    public static void Extract()
    {
        Directory.CreateDirectory(SceneFolder);
        int total = 0;
        ForEachBuildScene(scene =>
        {
            string existingPath = SceneFolder + "/" + scene.name + ".json";
            var existingText = File.Exists(existingPath) ? Loc.Parse(File.ReadAllText(existingPath), existingPath)
                : new Dictionary<string, string>();
            var table = new List<KeyValuePair<string, string>>();
            var entries = new List<LocalizedStrings.Entry>();
            var used = new HashSet<string>();
            GameObject holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == HolderName && g.GetComponent<LocalizedStrings>());

            foreach (var (c, prop) in StringProps(scene))
            {
                if (c is LocalizedStrings || !Picked(c, prop.propertyPath)) continue;
                string text = prop.stringValue;
                if (!HasWords(text)) continue;
                string id = PathOf(c.transform);
                if (!(c is TMPro.TMP_Text) && !(c is UnityEngine.UI.Text))
                    id += "/" + c.GetType().Name + "." + prop.propertyPath.Replace(".Array.data[", "[");
                string key = "scenes/" + scene.name + "." + id;
                for (int n = 2; !used.Add(key); n++) key = "scenes/" + scene.name + "." + id + "#" + n;
                // JSON is authoritative after extraction. Re-extracting must not overwrite edited
                // English copy with an old scene preview (and invalidate every translation).
                if (existingText.TryGetValue(key, out string edited)) text = edited;
                table.Add(new KeyValuePair<string, string>(key, text));
                entries.Add(new LocalizedStrings.Entry { target = c, path = prop.propertyPath, key = key });
            }

            string file = SceneFolder + "/" + scene.name + ".json";
            if (entries.Count == 0)
            {
                if (File.Exists(file)) AssetDatabase.DeleteAsset(file);
                if (holder == null) return false;
                Object.DestroyImmediate(holder);
                return true;
            }
            File.WriteAllText(file, WriteTable(table), new UTF8Encoding(false));
            total += entries.Count;
            Debug.Log("Localization: " + scene.name + " - " + entries.Count + " texts");
            // the scene is saved only when its list changed: saving re-writes what editor scripts built in it
            if (holder != null && Same(holder.GetComponent<LocalizedStrings>().entries, entries)) return false;
            if (holder == null)
            {
                holder = new GameObject(HolderName);
                SceneManager.MoveGameObjectToScene(holder, scene);
                holder.AddComponent<LocalizedStrings>();
            }
            holder.GetComponent<LocalizedStrings>().entries = entries.ToArray();
            EditorUtility.SetDirty(holder);
            return true;
        });
        AssetDatabase.Refresh();
        Debug.Log("Localization: extracted " + total + " scene texts to " + SceneFolder);
    }

    // Checks live targets, keys and fields. Inspector preview words need not match edited JSON.
    [MenuItem("Tools/Localization/Check Scene Text")]
    public static void Check()
    {
        var problems = new List<string>();
        ForEachBuildScene(scene =>
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (LocalizedStrings ls in root.GetComponentsInChildren<LocalizedStrings>(true))
            foreach (LocalizedStrings.Entry e in ls.entries)
            {
                if (e.target == null) { problems.Add(scene.name + ": " + e.key + " lost its target"); continue; }
                if (!Loc.TryGet(e.key, out string text)) { problems.Add(scene.name + ": no text for " + e.key); continue; }
                var so = new SerializedObject(e.target);
                SerializedProperty p = so.FindProperty(e.path);
                if (p == null) problems.Add(scene.name + ": " + e.key + " field " + e.path + " is gone");
                // A scene's Inspector text is only a preview. Runtime text comes from its table.
            }
        });
        if (problems.Count == 0) Debug.Log("Localization: scene text check passed");
        else Debug.LogError("Localization: scene text check failed\n" + string.Join("\n", problems));
        if (Application.isBatchMode) EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
    }

    static bool Same(LocalizedStrings.Entry[] a, List<LocalizedStrings.Entry> b) =>
        a != null && a.Length == b.Count &&
        a.Zip(b, (x, y) => x.target == y.target && x.path == y.path && x.key == y.key).All(same => same);

    static void ForEachBuildScene(System.Action<Scene> visit) => ForEachBuildScene(scene => { visit(scene); return false; });

    // visit returns true when it changed the scene, which is then saved
    static void ForEachBuildScene(System.Func<Scene, bool> visit)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string[] open = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path).ToArray();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled || !File.Exists(s.path)) continue;
            Scene scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
            if (visit(scene)) EditorSceneManager.SaveScene(scene);
        }
        if (!Application.isBatchMode && open.Length > 0 && File.Exists(open[0]))
            EditorSceneManager.OpenScene(open[0], OpenSceneMode.Single);
    }

    static IEnumerable<(Component, SerializedProperty)> StringProps(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            var so = new SerializedObject(c);
            SerializedProperty it = so.GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.String)
                    yield return (c, it.Copy());
        }
    }

    static bool Picked(Component c, string path)
    {
        if (!Fields.TryGetValue(c.GetType().Name, out string[] patterns)) return false;
        string general = System.Text.RegularExpressions.Regex.Replace(path.Replace(".Array.data[", "["), @"\[\d+\]", "[]");
        return patterns.Contains(general);
    }

    static bool HasWords(string s) => !string.IsNullOrEmpty(s) && s.Any(char.IsLetter);

    static string PathOf(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    public static string WriteTable(List<KeyValuePair<string, string>> rows)
    {
        var sb = new StringBuilder("{\n");
        for (int i = 0; i < rows.Count; i++)
            sb.Append("  ").Append(Quote(rows[i].Key)).Append(": ").Append(Quote(rows[i].Value))
              .Append(i < rows.Count - 1 ? ",\n" : "\n");
        return sb.Append("}\n").ToString();
    }

    static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}
