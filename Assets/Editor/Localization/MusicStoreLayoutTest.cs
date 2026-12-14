using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Regression for cropped CJK titles: test real catalogue names and real GUI font metrics.
public static class MusicStoreLayoutTest
{
    static int checks;
    static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }

    [MenuItem("Tools/Localization/Music Store Layout Test")]
    public static void Run()
    {
        int exit = 0;
        checks = 0;
        GameObject root = null;
        try
        {
            root = new GameObject("Music Store Layout Probe");
            var panel = root.AddComponent<MusicStorePanel>();
            var split = typeof(MusicStorePanel).GetMethod("Split", BindingFlags.Static | BindingFlags.NonPublic);
            var fit = typeof(MusicStorePanel).GetMethod("FitLabel", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var sample in new[] {
                new[] { "Nine Lives Tango (villain tango)", "Nine Lives Tango", "villain tango" },
                new[] { "九命探戈（恶棍探戈）", "九命探戈", "恶棍探戈" },
                new[] { "Evil Meowmeow(cabaret metal)", "Evil Meowmeow", "cabaret metal" },
                new[] { "歌名（爵士（现场））", "歌名", "爵士（现场）" },
                new[] { "歌名（未闭合", "歌名（未闭合", "" },
                new[] { "  Song  ", "Song", "" }
            })
            {
                object[] args = { sample[0], null, null };
                split.Invoke(null, args);
                Check((string)args[1] == sample[1] && (string)args[2] == sample[2], "Split: " + sample[0]);
            }
            foreach (var lang in GameLanguages.All)
            {
                bool native = lang.Font != "NotoSans-Regular" || lang.Folder == "russian"
                    || lang.Folder == "ukrainian" || lang.Folder == "turkish";
                Font font = native ? LocalizationFonts.ForLanguage(lang.Folder) : Resources.Load<Font>("Art/Fonts/Fredoka-SemiBold");
                Check(font != null, "Font: " + lang.Folder);
                var titleStyle = new GUIStyle { font = font, fontSize = 21, wordWrap = false, padding = new RectOffset() };
                var subStyle = new GUIStyle(titleStyle) { fontSize = 15 };
                var table = Loc.TableOf(lang.Folder, "music");
                CheckLabel(panel, fit, titleStyle, table["music.owned"], new Rect(0f, 0f, 110f, 72f), lang.Folder, 12);
                CheckLabel(panel, fit, subStyle, table["music.playing"], new Rect(0f, 0f, 116f, 28f), lang.Folder, 12);
                CheckLabel(panel, fit, subStyle, table["music.picked"], new Rect(0f, 0f, 116f, 28f), lang.Folder, 12);
                foreach (var entry in Loc.TableOf(lang.Folder, "music"))
                {
                    if (!entry.Key.StartsWith("music.store_title_")) continue;
                    object[] args = { entry.Value, null, null };
                    split.Invoke(null, args);
                    string title = (string)args[1], subtitle = (string)args[2];
                    Check(title.Length > 0 && subtitle.Length > 0, "Missing title/style: " + lang.Folder + "/" + entry.Key);
                    // Main's cabinet view uses the same fitter on its selected-record detail strip.
                    CheckLabel(panel, fit, titleStyle, title, new Rect(0f, 0f, 400f, 32f), lang.Folder, 14);
                    CheckLabel(panel, fit, subStyle, subtitle + "   ·   " + table["music.playing"], new Rect(0f, 0f, 400f, 24f), lang.Folder, 12);
                    // Same content width as the real 760-wide panel after icon, stamp, price and button.
                    foreach (float width in new[] { 244f, 224f })
                    {
                        CheckLabel(panel, fit, titleStyle, title, new Rect(0f, 0f, width, 34f), lang.Folder, 14);
                        CheckLabel(panel, fit, subStyle, subtitle, new Rect(0f, 0f, width - 1f, 26f), lang.Folder, 12);
                    }
                }
            }
            Debug.Log("MUSIC_STORE_LAYOUT_PASSED: " + checks + " checks");
        }
        catch (Exception error) { Debug.LogException(error); exit = 1; }
        finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
        Directory.CreateDirectory("artifacts/localization");
        File.WriteAllText("artifacts/localization/music-store-layout-report.txt", (exit == 0 ? "PASS" : "FAIL") + ": " + checks + " checks\n");
        if (Application.isBatchMode) EditorApplication.Exit(exit);
    }

    static void CheckLabel(MusicStorePanel panel, MethodInfo fit, GUIStyle source, string text, Rect rect, string lang, int minimum)
    {
        var style = (GUIStyle)fit.Invoke(panel, new object[] { source, text, rect });
        Vector2 size = style.CalcSize(new GUIContent(text));
        Check(!style.wordWrap && size.x <= rect.width - 1f && size.y <= rect.height - 1f,
            "Clipped text: " + lang + "/" + text);
        Check(style.fontSize >= minimum, "Unreadably small text: " + lang + "/" + text);
        Check(ReferenceEquals(style, fit.Invoke(panel, new object[] { source, text, rect })), "Layout style not cached");
    }
}
