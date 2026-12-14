using System.Collections.Generic;
using UnityEngine;

// Real bundled fonts: no dependence on fonts installed on the player's computer.
public static class LocalizationFonts
{
    public static Font Symbols => Resources.Load<Font>("Art/Fonts/Localization/NotoSansSymbols2-Regular");
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    public static Font ForLanguage(string language)
    {
        string name = GameLanguages.Find(language).Font;
        if (!fonts.TryGetValue(name, out Font font))
        {
            font = Resources.Load<Font>("Art/Fonts/Localization/" + name);
            fonts[name] = font;
            if (font == null) Debug.LogError("Localization: bundled font missing: " + name);
        }
        return font;
    }

    public static bool UsesLocalizedFace => Loc.Language == "schinese" || Loc.Language == "tchinese"
        || Loc.Language == "japanese" || Loc.Language == "koreana"
        || Loc.Language == "russian" || Loc.Language == "ukrainian" || Loc.Language == "turkish";
}
