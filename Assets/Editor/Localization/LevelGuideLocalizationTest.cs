using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Covers the real level JSON loading path, including per-stage guides and legacy custom files.
public static class LevelGuideLocalizationTest
{
    static int checks;
    static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }

    [MenuItem("Tools/Localization/Level Guide Test")]
    public static void Run()
    {
        checks = 0;
        int exit = 0;
        bool hadLanguage = PlayerPrefs.HasKey(Loc.PreferenceKey);
        string language = PlayerPrefs.GetString(Loc.PreferenceKey, "");
        try
        {
            string[] files = { "level_survival", "level_roam", "level_ring" };
            string[] keys = { "levels.guide_survival", "levels.guide_roam", "levels.guide_ring" };
            foreach (var lang in GameLanguages.All)
            {
                Loc.SetLanguage(lang.Folder);
                for (int i = 0; i < files.Length; i++)
                {
                    var asset = Resources.Load<TextAsset>("Levels/" + files[i]);
                    Check(asset != null, "Missing level: " + files[i]);
                    var data = LevelData.Parse(asset.text);
                    string translated = Loc.TableOf(lang.Folder, "levels")[keys[i]];
                    Check(data.guide == translated, "Guide not translated: " + lang.Folder + "/" + files[i]);
                    if (lang.Folder != "eng")
                        Check(data.guide != Loc.TableOf("eng", "levels")[keys[i]], "English guide leaked: " + lang.Folder + "/" + files[i]);
                }
                var stages = LevelData.Parse("{\"guide\":\"levels.guide_roam\",\"hooks\":[],\"stages\":[{\"guide\":\"levels.guide_ring\",\"goal\":\"block\",\"count\":2}]}");
                Check(stages.guide == Loc.T("levels.guide_roam"), "Root guide: " + lang.Folder);
                Check(stages.stages.Count == 1 && stages.stages[0].guide == Loc.T("levels.guide_ring"), "Stage guide: " + lang.Folder);
            }
            Check(LevelData.Parse("{\"guide\":\"\",\"hooks\":[]}").guide == "", "Empty guide should stay empty");
            Check(LevelData.Parse("{\"guide\":\"Legacy custom guide\",\"hooks\":[]}").guide == "Legacy custom guide", "Legacy custom guide compatibility");
            Debug.Log("LEVEL_GUIDE_LOCALIZATION_PASSED: " + checks + " checks");
        }
        catch (Exception error) { Debug.LogException(error); exit = 1; }
        finally
        {
            if (hadLanguage) PlayerPrefs.SetString(Loc.PreferenceKey, language);
            else PlayerPrefs.DeleteKey(Loc.PreferenceKey);
            PlayerPrefs.Save();
            typeof(Loc).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
        Directory.CreateDirectory("artifacts/localization");
        File.WriteAllText("artifacts/localization/level-guide-report.txt", (exit == 0 ? "PASS" : "FAIL") + ": " + checks + " checks\n");
        if (Application.isBatchMode) EditorApplication.Exit(exit);
    }
}
