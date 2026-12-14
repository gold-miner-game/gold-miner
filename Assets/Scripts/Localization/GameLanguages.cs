using System;
using UnityEngine;

// Folder ids are Steam's API language names, except the existing English folder (eng).
// Keep native names readable even before the player has selected a language.
public static class GameLanguages
{
    public struct Language
    {
        public readonly string Folder, NativeName, Font;
        public readonly SystemLanguage System;
        public Language(string folder, string name, SystemLanguage system, string font = "NotoSans-Regular")
        { Folder = folder; NativeName = name; System = system; Font = font; }
    }

    public static readonly Language[] All = {
        new Language("eng", "English", SystemLanguage.English),
        new Language("schinese", "简体中文", SystemLanguage.ChineseSimplified, "NotoSansCJKsc-Regular"),
        new Language("tchinese", "繁體中文", SystemLanguage.ChineseTraditional, "NotoSansCJKtc-Regular"),
        new Language("japanese", "日本語", SystemLanguage.Japanese, "NotoSansCJKjp-Regular"),
        new Language("koreana", "한국어", SystemLanguage.Korean, "NotoSansCJKkr-Regular"),
        new Language("french", "Français", SystemLanguage.French),
        new Language("german", "Deutsch", SystemLanguage.German),
        new Language("spanish", "Español (España)", SystemLanguage.Spanish),
        new Language("latam", "Español (Latinoamérica)", SystemLanguage.Spanish),
        new Language("brazilian", "Português (Brasil)", SystemLanguage.Portuguese),
        new Language("russian", "Русский", SystemLanguage.Russian),
        new Language("italian", "Italiano", SystemLanguage.Italian),
        new Language("polish", "Polski", SystemLanguage.Polish),
        new Language("turkish", "Türkçe", SystemLanguage.Turkish),
        new Language("ukrainian", "Українська", SystemLanguage.Ukrainian)
    };

    public static string Normalize(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = id.Trim().ToLowerInvariant();
        switch (id) {
            case "english": case "en": case "en-us": case "en-gb": return "eng";
            case "chs": case "zh": case "zh-cn": case "zh-hans": return "schinese";
            case "cht": case "zh-tw": case "zh-hk": case "zh-hant": return "tchinese";
            case "ja": return "japanese";
            case "ko": case "korean": return "koreana";
            case "fr": return "french";
            case "de": return "german";
            case "es": case "es-es": return "spanish";
            case "es-419": case "es-mx": return "latam";
            case "pt": case "pt-br": return "brazilian";
            case "ru": return "russian";
            case "it": return "italian";
            case "pl": return "polish";
            case "tr": return "turkish";
            case "uk": return "ukrainian";
        }
        foreach (var item in All) if (item.Folder == id) return id;
        return null;
    }

    public static Language Find(string id)
    {
        string normalized = Normalize(id);
        foreach (var item in All) if (item.Folder == normalized) return item;
        return All[0];
    }

    public static string SystemDefault(SystemLanguage system)
    {
        if (system == SystemLanguage.Chinese) return "schinese";
        foreach (var item in All) if (item.System == system) return item.Folder;
        return Loc.English;
    }
}
