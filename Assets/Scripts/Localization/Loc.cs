using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Every piece of text the player reads lives in Assets/Resources/Localization/<language>/, not in
// code, scenes or level data. English is the folder "eng".
//
// A key is "<table>.<id>": the table is the file it lives in (Localization/eng/hud.json holds every
// "hud.*" key), so Loc.T("hud.money") reads "hud.money" from hud.json. A table may sit in a
// subfolder: "scenes/world_map.Canvas/Store" is in Localization/eng/scenes/world_map.json.
// A table is one flat JSON object of "key": "text" pairs.
//
//   Loc.T("hud.money")                       -> "MONEY"
//   Loc.F("hud.target", amount)              -> "TARGET $1,250"   (text "TARGET ${0}", string.Format)
//
// A key missing from the language falls back to English, then to the key itself (with a warning),
// so a missing line shows up on screen instead of failing silently.
public static class Loc
{
    public const string Root = "Localization";
    public const string English = "eng";
    // Localization/language.json picks the language: { "folder": "eng" }. To switch, put a copy of the
    // eng folder (same file names and keys, translated text) beside it and write its folder name there.
    public const string SettingsFile = Root + "/language";
    public const string PreferenceKey = "gm.language";
    public static event System.Action LanguageChanged;
    public static int Revision { get; private set; }

    static string language;
    static readonly Dictionary<string, Dictionary<string, string>> tables =
        new Dictionary<string, Dictionary<string, string>>();
    static readonly HashSet<string> warned = new HashSet<string>();
    public static bool HasManualLanguage => GameLanguages.Normalize(PlayerPrefs.GetString(PreferenceKey, "")) != null;

    // The language folder text is read from (language.json's "folder"); anything it lacks comes from English
    public static string Language
    {
        get
        {
            if (language != null) return language;
            string preference = GameLanguages.Normalize(PlayerPrefs.GetString(PreferenceKey, ""));
            if (preference != null) return language = preference;
            var settings = Resources.Load<TextAsset>(SettingsFile);
            string folder = null;
            if (settings != null) Parse(settings.text, SettingsFile).TryGetValue("folder", out folder);
            language = SelectLanguage(null, folder, Application.systemLanguage, SteamLanguage.Read);
            return language;
        }
    }

    // Explicit configuration folders remain useful to developers and localization smoke tests.
    // Automatic mode never writes a preference: the next launch can follow a new Steam language.
    public static string SelectLanguage(string manual, string configured, SystemLanguage system, System.Func<string> steam)
    {
        string selected = GameLanguages.Normalize(manual);
        if (selected != null) return selected;
        if (configured != "auto" && SafeFolder(configured)) return configured.Trim();
        selected = GameLanguages.Normalize(steam?.Invoke());
        return selected ?? GameLanguages.SystemDefault(system);
    }

    public static void UseAutomaticLanguage()
    {
        PlayerPrefs.DeleteKey(PreferenceKey);
        PlayerPrefs.Save();
        language = null;
        Revision++;
        tables.Clear();
        warned.Clear();
        LanguageChanged?.Invoke();
    }

    static bool SafeFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return false;
        foreach (char c in folder.Trim()) if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') return false;
        return true;
    }

    // Called from the title-screen language picker. Scene labels are reapplied on its reload;
    // persistent services invalidate their translated caches through LanguageChanged.
    public static bool SetLanguage(string folder)
    {
        string normalized = GameLanguages.Normalize(folder);
        if (normalized == null) return false;
        PlayerPrefs.SetString(PreferenceKey, normalized);
        PlayerPrefs.Save();
        language = normalized;
        Revision++;
        tables.Clear();
        warned.Clear();
        LanguageChanged?.Invoke();
        return true;
    }

    // Read language.json and the tables afresh on every play (also with domain reload off in the editor)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        language = null;
        Revision++;
        tables.Clear();
        warned.Clear();
        LanguageChanged = null;
    }

    // A dialogue script (a TextAsset in Localization/eng/Story) in the chosen language: the file of the
    // same name in Localization/<folder>/Story, else the one given
    public static string StoryText(TextAsset script)
    {
        if (script == null) return null;
        if (Language != English)
        {
            var translated = Resources.Load<TextAsset>(Root + "/" + Language + "/Story/" + script.name);
            if (translated != null && !string.IsNullOrWhiteSpace(translated.text)) return translated.text;
        }
        return script.text;
    }

    // The text for key
    public static string T(string key)
    {
        if (TryGet(key, out string text)) return text;
        if (warned.Add(key)) Debug.LogWarning("Loc: no text for \"" + key + "\" in " + Root + "/" + Language);
        return key;
    }

    // The text for key with {0}, {1}... filled in (string.Format, so a literal brace is written {{ or }})
    public static string F(string key, params object[] args)
    {
        try { return string.Format(T(key), args); }
        catch (System.FormatException)
        {
            if (warned.Add("format:" + key)) Debug.LogWarning("Loc: invalid format for " + key + " in " + Language);
            int dot = key.IndexOf('.');
            if (dot > 0 && Table(English, key.Substring(0, dot)).TryGetValue(key, out string fallback))
            {
                try { return string.Format(fallback, args); }
                catch (System.FormatException) { }
            }
            return key;
        }
    }

    public static bool Has(string key) => TryGet(key, out _);

    // For a value that may hold a key or the words themselves (a level file's "name", an Inspector
    // field a scene may have filled in): the key's text, else the value unchanged, without a warning
    public static string Resolve(string keyOrText) => TryGet(keyOrText, out string text) ? text : keyOrText;

    public static bool TryGet(string key, out string text)
    {
        text = null;
        if (string.IsNullOrEmpty(key)) return false;
        int dot = key.IndexOf('.');
        if (dot <= 0) return false;
        string table = key.Substring(0, dot);
        if (Table(Language, table).TryGetValue(key, out text) && !string.IsNullOrWhiteSpace(text)) return true;
        return Language != English && Table(English, table).TryGetValue(key, out text) && !string.IsNullOrWhiteSpace(text);
    }

    // Every key of a table in a language (empty when the file is missing); for tools and checks
    public static IReadOnlyDictionary<string, string> TableOf(string lang, string table) => Table(lang, table);

    static Dictionary<string, string> Table(string lang, string table)
    {
        string path = Root + "/" + lang + "/" + table;
        if (tables.TryGetValue(path, out Dictionary<string, string> found)) return found;
        var asset = Resources.Load<TextAsset>(path);
        found = asset != null ? Parse(asset.text, path) : new Dictionary<string, string>();
        tables[path] = found;
        return found;
    }

    // Reads one flat JSON object of string values: { "key": "text", ... }
    public static Dictionary<string, string> Parse(string json, string source = "")
    {
        var result = new Dictionary<string, string>();
        if (string.IsNullOrEmpty(json)) { Bad(source, 0); return result; }
        int i = 0;
        Skip(json, ref i);
        if (i >= json.Length || json[i] != '{') { Bad(source, i); return result; }
        i++;
        while (true)
        {
            Skip(json, ref i);
            if (i < json.Length && json[i] == '}')
            {
                i++;
                Skip(json, ref i);
                if (i != json.Length) { Bad(source, i); return new Dictionary<string, string>(); }
                return result;
            }
            string key = ReadString(json, ref i, source);
            Skip(json, ref i);
            if (key == null || i >= json.Length || json[i] != ':') { Bad(source, i); return new Dictionary<string, string>(); }
            i++;
            Skip(json, ref i);
            string value = ReadString(json, ref i, source);
            if (value == null || result.ContainsKey(key)) { Bad(source, i); return new Dictionary<string, string>(); }
            result[key] = value;
            Skip(json, ref i);
            if (i < json.Length && json[i] == ',')
            {
                i++; Skip(json, ref i);
                if (i >= json.Length || json[i] == '}') { Bad(source, i); return new Dictionary<string, string>(); }
                continue;
            }
            if (i < json.Length && json[i] == '}') continue;
            Bad(source, i);
            return new Dictionary<string, string>();
        }
    }

    static void Skip(string s, ref int i)
    {
        while (i < s.Length && (char.IsWhiteSpace(s[i]) || (i == 0 && s[i] == '\uFEFF'))) i++;
    }

    static string ReadString(string s, ref int i, string source)
    {
        if (i >= s.Length || s[i] != '"') return null;
        i++;
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '"') return sb.ToString();
            if (c < ' ') { Bad(source, i); return null; }
            if (c != '\\') { sb.Append(c); continue; }
            if (i >= s.Length) break;
            char e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u':
                    if (i + 4 <= s.Length && ushort.TryParse(s.Substring(i, 4), System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out ushort code)) { sb.Append((char)code); i += 4; }
                    else { Bad(source, i); return null; }
                    break;
                case '"': case '\\': case '/': sb.Append(e); break;
                default: Bad(source, i); return null;
            }
        }
        return null;
    }

    static void Bad(string source, int at) => Debug.LogError("Loc: " + source + " is not a flat JSON object of strings (near character " + at + ")");
}
