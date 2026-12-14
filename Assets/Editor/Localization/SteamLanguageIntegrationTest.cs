using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class SteamLanguageIntegrationTest
{
    [MenuItem("Tools/Localization/Steam Language Integration Test")]
    public static void Run()
    {
        var errors = new List<string>();
        int checks = 0;
        bool hadPreference = PlayerPrefs.HasKey(Loc.PreferenceKey);
        string saved = PlayerPrefs.GetString(Loc.PreferenceKey, "");
        Action<bool, string> expect = (ok, label) => { checks++; if (!ok) errors.Add(label); };
        try
        {
            Func<string> forbidden = () => { throw new Exception("Steam was queried despite an override"); };
            expect(Loc.SelectLanguage("japanese", "auto", SystemLanguage.French, forbidden) == "japanese", "Manual choice overrides Steam without querying it");
            expect(Loc.SelectLanguage("en-US", "auto", SystemLanguage.French, forbidden) == "eng", "Manual aliases normalize");
            expect(Loc.SelectLanguage(null, "eng", SystemLanguage.French, forbidden) == "eng", "Explicit developer folder is preserved");
            expect(Loc.SelectLanguage(null, "zz_smoke", SystemLanguage.French, forbidden) == "zz_smoke", "Custom smoke-test folders still work");
            foreach (var language in GameLanguages.All)
            {
                string apiName = language.Folder == "eng" ? "english" : language.Folder;
                expect(Loc.SelectLanguage(null, "auto", SystemLanguage.ChineseSimplified, () => apiName) == language.Folder,
                    "Steam identifier maps to " + language.Folder);
                expect(Loc.TableOf(language.Folder, "menu").ContainsKey("menu.automatic_language"),
                    "Automatic option translated: " + language.Folder);
            }
            expect(Loc.SelectLanguage(null, "auto", SystemLanguage.German, () => null) == "german", "Steam unavailable falls back to OS");
            expect(Loc.SelectLanguage(null, "auto", SystemLanguage.Korean, () => "arabic") == "koreana", "Unsupported Steam language falls back to OS");
            expect(Loc.SelectLanguage(null, "auto", SystemLanguage.Arabic, () => null) == "eng", "Unsupported OS falls back to English");
            expect(Loc.SelectLanguage("invalid", "auto", SystemLanguage.French, () => "spanish") == "spanish", "Invalid preference does not block Steam");
            expect(Loc.SelectLanguage(null, "../invalid", SystemLanguage.French, () => "german") == "german", "Unsafe developer folder cannot block automatic selection");
            expect(SteamLanguage.Read() == null, "Editor tests do not connect the developer's Steam account");

            Loc.UseAutomaticLanguage();
            expect(!Loc.HasManualLanguage && !PlayerPrefs.HasKey(Loc.PreferenceKey), "Automatic mode removes the manual override");
            string automatic = Loc.Language;
            expect(!PlayerPrefs.HasKey(Loc.PreferenceKey), "Detecting a language does not persist it as a manual choice");
            expect(Loc.SetLanguage(automatic) && Loc.HasManualLanguage, "Selecting the same language can pin a manual choice");
            ResetLoc();
            expect(Loc.Language == automatic && Loc.HasManualLanguage, "Manual choice survives language cache reset");
            Loc.UseAutomaticLanguage();
            expect(!Loc.HasManualLanguage && Loc.Language == automatic, "Player can return to automatic mode");

            string helper = "steam_appid.txt";
            expect(!File.Exists(helper) || File.ReadAllText(helper).Trim() != "480", "No Spacewar demo App ID configured");
            expect(GameLanguages.Normalize(automatic) != null, "The resolved language is supported");
        }
        catch (Exception ex) { errors.Add(ex.ToString()); }
        finally
        {
            if (hadPreference) PlayerPrefs.SetString(Loc.PreferenceKey, saved);
            else PlayerPrefs.DeleteKey(Loc.PreferenceKey);
            PlayerPrefs.Save();
            ResetLoc();
        }
        Directory.CreateDirectory("artifacts/localization");
        string report = checks + " checks; " + (errors.Count == 0 ? "PASS" : "FAIL") + "\n"
            + "Build target: " + EditorUserBuildSettings.activeBuildTarget + "\n"
            + "Steam client/App ID end-to-end verification: NOT RUN (no game App ID yet).\n" + string.Join("\n", errors);
        File.WriteAllText("artifacts/localization/steam-language-report.txt", report);
        if (errors.Count == 0) Debug.Log("STEAM_LANGUAGE_TEST_PASSED: " + checks);
        else Debug.LogError("STEAM_LANGUAGE_TEST_FAILED: " + string.Join("\n", errors));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
    }

    static void ResetLoc() => typeof(Loc).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
}
