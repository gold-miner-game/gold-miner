using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// Art: key hints in IMGUI button labels ("New Game [N]", "[Enter] Play as Hulk", "Done [Enter]") drawn as
// small paper key caps with dark ink, beside the rest of the label in the button's own style, like the
// paper caps on the pause and end-card popups. The label text itself is unchanged, so the hint and its
// keyboard twin (KeyHotkeys) still say the same thing; without the paper art the label shows as written.
public static class KeyCaps
{
    static readonly Regex Token = new Regex(@"\[([^\[\]]{1,8})\]");
    static GUIStyle cap;
    static readonly Color Ink = new Color(0.24f, 0.16f, 0.1f);

    public static bool Has(string label) => label != null && ArtLibrary.Get("UI/PaperCard") != null && Token.IsMatch(label);

    // The label without its [Key] hints ("New Game [N]" -> "New Game"), for places that keep them quiet
    public static string Plain(string label) => label == null ? null : Regex.Replace(Token.Replace(label, ""), @"\s{2,}", " ").Trim();

    // A GUI.Button whose key hints are paper caps. Same click behaviour as GUI.Button(rect, label, style)
    public static bool Button(Rect rect, string label, GUIStyle style = null)
    {
        style = style ?? GUI.skin.button;
        if (!Has(label)) return GUI.Button(rect, label, style);
        bool pressed = GUI.Button(rect, GUIContent.none, style);
        Draw(rect, label, style);
        return pressed;
    }

    // How wide Draw lays `label` out at this height (so a key list can be lined up on an edge)
    public static float Width(string label, GUIStyle style, float height)
    {
        if (!Has(label)) return style.CalcSize(new GUIContent(label)).x;
        var text = new GUIStyle(style) { wordWrap = false, padding = new RectOffset(0, 0, 0, 0) };
        Cap(text.fontSize > 0 ? text.fontSize : 18, text.font);
        float total = -8f;
        int at = 0;
        foreach (Match m in Token.Matches(label))
        {
            string before = label.Substring(at, m.Index - at).Trim();
            if (before.Length > 0) total += text.CalcSize(new GUIContent(before)).x + 8f;
            total += Mathf.Max(cap.CalcSize(new GUIContent(m.Groups[1].Value)).x, height * 0.62f) + 8f;
            at = m.Index + m.Length;
        }
        string after = label.Substring(at).Trim();
        if (after.Length > 0) total += text.CalcSize(new GUIContent(after)).x + 8f;
        return total;
    }

    // Draws `label` centred in `rect` with each [Key] as a paper cap, in `style`'s font and current colour
    public static void Draw(Rect rect, string label, GUIStyle style)
    {
        if (Event.current.type != EventType.Repaint || !Has(label)) return;
        var text = new GUIStyle(style) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
        text.padding = new RectOffset(0, 0, 0, 0);
        // the label is bare lettering: none of the button's backgrounds (hover, pressed, focused) may show
        // behind it, or the words sit on dim grey boxes
        foreach (GUIStyleState st in new[] { text.normal, text.hover, text.active, text.focused, text.onNormal, text.onHover, text.onActive, text.onFocused })
            st.background = null;
        bool hot = rect.Contains(Event.current.mousePosition);
        if (hot && style.hover.textColor.a > 0f) text.normal.textColor = style.hover.textColor;
        Cap(text.fontSize > 0 ? text.fontSize : 18, text.font);
        // On a light button (dark lettering) a paper cap would vanish: there it is dark felt with cream lettering
        Color tc = text.normal.textColor;
        bool lightButton = tc.r * 0.3f + tc.g * 0.59f + tc.b * 0.11f < 0.45f;

        // the label as pieces: plain words and keys
        var pieces = new List<(string s, bool key, float w)>();
        int at = 0;
        foreach (Match m in Token.Matches(label))
        {
            string before = label.Substring(at, m.Index - at).Trim();
            if (before.Length > 0) pieces.Add((before, false, text.CalcSize(new GUIContent(before)).x));
            string key = m.Groups[1].Value;
            pieces.Add((key, true, Mathf.Max(cap.CalcSize(new GUIContent(key)).x, rect.height * 0.62f)));
            at = m.Index + m.Length;
        }
        string after = label.Substring(at).Trim();
        if (after.Length > 0) pieces.Add((after, false, text.CalcSize(new GUIContent(after)).x));

        const float gap = 8f;
        float total = -gap;
        foreach (var p in pieces) total += p.w + gap;
        float x = rect.center.x - total * 0.5f;
        float capH = Mathf.Min(rect.height - 8f, cap.fontSize + 14f);
        foreach (var p in pieces)
        {
            if (p.key)
            {
                Color bg = GUI.backgroundColor;
                if (lightButton) { GUI.backgroundColor = new Color(0.3f, 0.2f, 0.13f); cap.normal.textColor = ArtLibrary.Cream; }
                GUI.Box(new Rect(x, rect.center.y - capH * 0.5f, p.w, capH), p.s, cap);
                GUI.backgroundColor = bg;
                cap.normal.textColor = Ink;
            }
            else GUI.Label(new Rect(x, rect.y, p.w + 2f, rect.height), p.s, text);
            x += p.w + gap;
        }
    }

    static void Cap(int fontSize, Font font)
    {
        int size = Mathf.Max(13, Mathf.RoundToInt(fontSize * 0.75f));
        if (cap != null && cap.fontSize == size && cap.font == (PaperType.Body != null ? PaperType.Body : font)) return;
        cap = new GUIStyle(GUI.skin.box) { fontSize = size, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(9, 9, 2, 2) };
        ArtLibrary.PaperBox(cap);
        cap.border = new RectOffset(14, 14, 14, 14);   // the paper card's cut corner fits inside
        cap.font = PaperType.Body != null ? PaperType.Body : font;
        cap.normal.textColor = Ink;
    }
}
