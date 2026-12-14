using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Offline release checks. Does not write resource files, alter saves, or publish anything.
public static class LocalizationQualityTest
{
    const string Root = "Assets/Resources/Localization";
    static readonly Regex Tokens = new Regex(@"\{\d+(?:[^}]*)\}|<[^>]+>|\[(?:[A-Z0-9]|Enter|Esc|Space|Tab)\]");
    static readonly List<string> errors = new List<string>();
    static int checkedStrings, checkedGlyphs;

    [MenuItem("Tools/Localization/Quality Test (All Languages)")]
    public static void Run()
    {
        errors.Clear(); checkedStrings = checkedGlyphs = 0;
        bool hadPreference = PlayerPrefs.HasKey(Loc.PreferenceKey);
        string preference = PlayerPrefs.GetString(Loc.PreferenceKey, "");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (var lang in GameLanguages.All) CheckLanguage(lang);
            CheckReferences();
            CheckSwitching();
            CheckParser();
            CheckTypography();
            CheckSceneBindings();
        }
        catch (Exception ex) { errors.Add(ex.ToString()); }
        finally
        {
            if (hadPreference) PlayerPrefs.SetString(Loc.PreferenceKey, preference);
            else PlayerPrefs.DeleteKey(Loc.PreferenceKey);
            PlayerPrefs.Save();
            typeof(Loc).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            if (setup.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        string summary = $"{GameLanguages.All.Length} languages, {checkedStrings} strings, {checkedGlyphs} glyph checks";
        Directory.CreateDirectory("artifacts/localization");
        File.WriteAllText("artifacts/localization/unity-quality-report.txt", summary + "\n" +
            (errors.Count == 0 ? "PASS\n" : string.Join("\n", errors)));
        if (errors.Count == 0) Debug.Log("LOCALIZATION_QUALITY_PASSED: " + summary);
        else Debug.LogError("LOCALIZATION_QUALITY_FAILED: " + string.Join("\n", errors.Take(100)));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
    }

    static string Signature(string text) => string.Join("|", Tokens.Matches(text).Cast<Match>().Select(m => m.Value).OrderBy(s => s));
    static void CheckLanguage(GameLanguages.Language lang)
    {
        Font font = LocalizationFonts.ForLanguage(lang.Folder);
        if (font == null) { errors.Add(lang.Folder + ": font missing"); return; }
        var glyphs = new HashSet<char>(lang.NativeName);
        foreach (string source in Directory.GetFiles(Root + "/eng", "*.json", SearchOption.AllDirectories))
        {
            string relative = source.Substring((Root + "/eng/").Length).Replace('\\', '/');
            string translated = Root + "/" + lang.Folder + "/" + relative;
            if (!File.Exists(translated)) { errors.Add(translated + ": missing table"); continue; }
            var original = Loc.Parse(File.ReadAllText(source), source);
            var table = Loc.Parse(File.ReadAllText(translated), translated);
            if (table.Count != original.Count) errors.Add(translated + ": key count differs");
            foreach (var entry in original)
            {
                checkedStrings++;
                if (!table.TryGetValue(entry.Key, out string value) || string.IsNullOrWhiteSpace(value))
                { errors.Add(translated + ": empty/missing " + entry.Key); continue; }
                if (Signature(entry.Value) != Signature(value)) errors.Add(translated + ": tokens differ " + entry.Key);
                // Validate format syntax using enough arguments for every supported field.
                try { string.Format(value, Enumerable.Range(0, 32).Select(i => (object)7).ToArray()); }
                catch (FormatException) { errors.Add(translated + ": invalid format " + entry.Key); }
                foreach (char c in Regex.Replace(value, "<[^>]+>", "")) if (!char.IsControl(c)) glyphs.Add(c);
            }
        }
        foreach (string source in Directory.GetFiles(Root + "/eng/Story", "*.txt"))
        {
            string translated = Root + "/" + lang.Folder + "/Story/" + Path.GetFileName(source);
            if (!File.Exists(translated)) { errors.Add(translated + ": missing story"); continue; }
            string text = File.ReadAllText(translated);
            string a = StoryStructure(File.ReadAllText(source)), b = StoryStructure(text);
            if (a != b) errors.Add(translated + ": story commands or speaker ids changed");
            foreach (char c in text) if (!char.IsControl(c)) glyphs.Add(c);
        }
        foreach (char c in glyphs)
        {
            checkedGlyphs++;
            if (!font.HasCharacter(c) && (LocalizationFonts.Symbols == null || !LocalizationFonts.Symbols.HasCharacter(c)))
                errors.Add(lang.Folder + $": missing glyph U+{(int)c:X4} ({c}) in {font.name} and symbol fallback");
        }
        // Confirm TMP can actually add representative glyphs, not just find them in a cmap.
        var tmp = TMP_FontAsset.CreateFontAsset(font);
        tmp.isMultiAtlasTexturesEnabled = true;
        Loc.TableOf(lang.Folder, "menu").TryGetValue("menu.controls", out string controls);
        string sample = lang.NativeName + " 0123456789 " + controls;
        if (!tmp.TryAddCharacters(sample, out string missing)) errors.Add(lang.Folder + ": TMP cannot rasterize " + missing);
        UnityEngine.Object.DestroyImmediate(tmp);
    }

    static string StoryStructure(string text)
    {
        var commands = new List<string>();
        foreach (string line in text.Replace("\r", "").Split('\n'))
        {
            var speaker = Regex.Match(line, @"^\d+\.");
            if (speaker.Success) commands.Add(speaker.Value);
            if (line.StartsWith("#choice ")) commands.Add("choice:" + string.Join("|", line.Substring(8).Split('|').Select(s => s.Split(':')[0])));
            else if (line.StartsWith("#if ") || line == "#endif") commands.Add(line);
            foreach (Match m in Regex.Matches(line, @"\s(#(?:point_goods|storm_off))\b")) commands.Add(m.Groups[1].Value);
        }
        return string.Join("\n", commands);
    }

    static void CheckReferences()
    {
        var use = new Regex("Loc\\.(?:T|F|Resolve)\\(\\s*\"([^\"]+)\"\\s*(?:,|\\))");
        foreach (string file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            string code = Regex.Replace(File.ReadAllText(file), @"//[^\r\n]*", "");
            foreach (Match m in use.Matches(code)) if (!Loc.Has(m.Groups[1].Value)) errors.Add(file + ": unknown key " + m.Groups[1].Value);
        }
    }

    static void CheckSwitching()
    {
        foreach (var lang in GameLanguages.All)
        {
            if (!Loc.SetLanguage(lang.Folder) || Loc.Language != lang.Folder) errors.Add("Cannot select " + lang.Folder);
            string text = Loc.T("menu.controls");
            if (!Loc.TableOf(lang.Folder, "menu").TryGetValue("menu.controls", out string expected)) continue;
            if (text != expected) errors.Add("Stale text after switch to " + lang.Folder);
            var soundNames = (string[])typeof(SoundPanel).GetProperty("Names", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            if (soundNames[0] != Loc.T("menu.music")) errors.Add("Stale settings labels: " + lang.Folder);
            var conversations = (Dictionary<int, string[]>)typeof(CampDialogue).GetProperty("Conversations", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            if (conversations[1][0] != Loc.T("camp.i_found_the_blanket_you_left_by")) errors.Add("Stale camp dialogue: " + lang.Folder);
            var world = Resources.Load<WorldMap>("WorldMap");
            if (world != null)
            {
                var tutorial = world.nodes.Find(n => n.type == NodeType.Tutorial);
                if (tutorial != null && tutorial.displayName != Loc.T("map.node_battle_03")) errors.Add("Stale map nodes: " + lang.Folder);
            }
            foreach (var song in MusicLibrary.Songs)
                if (song.title != Loc.Resolve(song.titleKey)) errors.Add("Stale music catalogue: " + lang.Folder);
            var formatted = (Dictionary<string, string>)Loc.TableOf(lang.Folder, "hud");
            string validFormat = formatted["hud.target"];
            if (lang.Folder != "eng")
            {
                formatted["hud.target"] = "bad {";
                string fallback = string.Format(Loc.TableOf("eng", "hud")["hud.target"], 123);
                if (Loc.F("hud.target", 123) != fallback) errors.Add("Malformed format does not fall back: " + lang.Folder);
                formatted["hud.target"] = validFormat;
            }
            string english = Loc.TableOf("eng", "common")["common.player"];
            var table = (Dictionary<string, string>)Loc.TableOf(lang.Folder, "common");
            string saved = table["common.player"];
            if (lang.Folder != "eng")
            {
                table["common.player"] = "";
                if (Loc.T("common.player") != english) errors.Add("Empty text does not fall back: " + lang.Folder);
                table.Remove("common.player");
                if (Loc.T("common.player") != english) errors.Add("Missing key does not fall back: " + lang.Folder);
                table["common.player"] = saved;
            }
            typeof(Loc).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            if (Loc.Language != lang.Folder) errors.Add("Language preference not retained: " + lang.Folder);
        }
        if (Loc.SetLanguage("../eng")) errors.Add("Unsafe folder accepted");
    }

    static void CheckParser()
    {
        var valid = Loc.Parse("\uFEFF {\"quoted\":\"a\\\"b\",\"unicode\":\"\\u4F60\\u597D\",\"line\":\"a\\nb\"}");
        if (valid.Count != 3 || valid["unicode"] != "你好" || valid["line"] != "a\nb") errors.Add("JSON escapes/BOM not read correctly");
        bool logging = Debug.unityLogger.logEnabled;
        try
        {
            // Invalid resources must reject the whole table and fall back, never crash or show partial text.
            Debug.unityLogger.logEnabled = false;
            foreach (string bad in new[] { "", "{", "{\"a\":\"b\"", "{\"a\":\"b\",}", "{} garbage", "{\"a\":\"\\uZZZZ\"}", "{\"a\":\"b\",\"a\":\"c\"}" })
                if (Loc.Parse(bad).Count != 0) errors.Add("Malformed JSON accepted: " + bad);
        }
        finally { Debug.unityLogger.logEnabled = logging; }
    }

    static void CheckSceneBindings()
    {
        foreach (var item in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var scene = EditorSceneManager.OpenScene(item.path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var binding in root.GetComponentsInChildren<LocalizedStrings>(true))
            foreach (var entry in binding.entries)
            {
                if (entry.target == null || !Loc.Has(entry.key)) { errors.Add(item.path + ": broken binding " + entry.key); continue; }
                var serialized = new SerializedObject(entry.target);
                if (serialized.FindProperty(entry.path) == null) errors.Add(item.path + ": field missing " + entry.path);
            }
        }
    }

    static void CheckTypography()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var refresh = typeof(PaperType).GetMethod("RefreshFonts", BindingFlags.Static | BindingFlags.NonPublic);
        var ensure = typeof(PaperType).GetMethod("EnsureTmp", flags);
        var style = typeof(PaperType).GetMethod("Style", flags);
        foreach (var lang in GameLanguages.All)
        {
            Loc.SetLanguage(lang.Folder);
            var root = new GameObject("Localization Typography Probe", typeof(Canvas), typeof(PaperType));
            try
            {
                refresh.Invoke(null, null);
                var paper = root.GetComponent<PaperType>();
                ensure.Invoke(paper, null);
                foreach (int size in new[] { 28, 60 })
                {
                    var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    label.transform.SetParent(root.transform, false);
                    var text = label.GetComponent<TextMeshProUGUI>();
                    text.rectTransform.sizeDelta = new Vector2(620f, 100f);
                    text.fontSize = size;
                    text.text = Loc.T("menu.controls") + " — Elsa 玩家 ✓";
                    style.Invoke(paper, new object[] { text });
                    if (!text.font.HasCharacters(text.text, out uint[] missing, true, true))
                        errors.Add(lang.Folder + ": styled font missing characters " + string.Join(",", missing.Select(c => "U+" + c.ToString("X4"))));
                    Vector2 preferred = text.GetPreferredValues();
                    if (float.IsNaN(preferred.x) || preferred.x <= 0f) errors.Add(lang.Folder + ": invalid text geometry");
                    if (lang.Folder == "turkish" && (text.fontStyle & FontStyles.UpperCase) != 0)
                        errors.Add("Turkish text incorrectly forces invariant uppercase");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
