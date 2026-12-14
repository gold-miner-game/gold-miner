using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Tools > Localization > Smoke Test (batch: -executeMethod LocalizationSmokeTest.Run, exit code 0 = passed)
//   1. every Loc.T / Loc.F / Loc.Resolve key written in the scripts exists in Localization/eng
//   2. switching language.json's "folder" alone switches the text: a throwaway folder with one table
//      and one story file is made, language.json points at it, the words come from it, anything it
//      lacks comes from eng; then everything is put back.
public static class LocalizationSmokeTest
{
    const string Root = "Assets/Resources/Localization";
    const string TestFolder = "zz_smoke";

    [MenuItem("Tools/Localization/Smoke Test")]
    public static void Run()
    {
        var errors = new List<string>();
        CheckKeys(errors);
        CheckSwitch(errors);
        if (errors.Count == 0) Debug.Log("LOCALIZATION_SMOKE_PASSED");
        else Debug.LogError("LOCALIZATION_SMOKE_FAILED\n" + string.Join("\n", errors));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
    }

    static void CheckKeys(List<string> errors)
    {
        var use = new Regex("Loc\\.(?:T|F|Resolve)\\(\\s*\"([^\"]+)\"\\s*(?:,|\\))");
        foreach (string file in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Localization/")) continue;
            foreach (Match m in use.Matches(File.ReadAllText(file)))
                if (!Loc.Has(m.Groups[1].Value)) errors.Add(file + ": no text for " + m.Groups[1].Value);
        }
    }

    static void CheckSwitch(List<string> errors)
    {
        string settings = Root + "/language.json";
        string saved = File.ReadAllText(settings);
        bool hadPreference = PlayerPrefs.HasKey(Loc.PreferenceKey);
        string preference = PlayerPrefs.GetString(Loc.PreferenceKey, "");
        PlayerPrefs.DeleteKey(Loc.PreferenceKey);
        ResetLoc();
        string originalLanguage = Loc.Language;
        string folder = Root + "/" + TestFolder;
        try
        {
            Directory.CreateDirectory(folder + "/Story");
            File.WriteAllText(folder + "/hud.json", "{\n  \"hud.time_s_up\": \"SMOKE MONEY\"\n}\n");
            File.WriteAllText(folder + "/Story/ProfessorCat.txt", "0. smoke line\n");
            File.WriteAllText(settings, "{\n  \"folder\": \"" + TestFolder + "\"\n}\n");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ResetLoc();

            Expect(errors, Loc.Language == TestFolder, "language.json folder is read (got " + Loc.Language + ")");
            Expect(errors, Loc.T("hud.time_s_up") == "SMOKE MONEY", "a key comes from the chosen folder");
            Expect(errors, Loc.T("menu.controls") == "Controls", "a key the folder lacks comes from eng");
            var story = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/eng/Story/ProfessorCat.txt");
            Expect(errors, story != null && Loc.StoryText(story) == "0. smoke line\n", "a story file comes from the chosen folder");
            var other = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/eng/Story/squeezeYou.txt");
            Expect(errors, other != null && Loc.StoryText(other) == other.text, "a story file the folder lacks comes from eng");
        }
        finally
        {
            File.WriteAllText(settings, saved);
            AssetDatabase.DeleteAsset(folder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ResetLoc();
            Expect(errors, Loc.Language == originalLanguage && Loc.T("hud.time_s_up") != "SMOKE MONEY", "back on configured language afterwards");
            if (hadPreference) PlayerPrefs.SetString(Loc.PreferenceKey, preference);
            else PlayerPrefs.DeleteKey(Loc.PreferenceKey);
            PlayerPrefs.Save();
            ResetLoc();
        }
    }

    static void ResetLoc() =>
        typeof(Loc).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

    static void Expect(List<string> errors, bool ok, string what)
    {
        if (!ok) errors.Add("switch: " + what);
    }
}
