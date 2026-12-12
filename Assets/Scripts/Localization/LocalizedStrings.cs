using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

// The words a scene shows (label texts, dialogue lines set in the Inspector...) come from
// Localization/<language>/scenes/<scene>.json instead of the scene file. Tools > Localization >
// Extract Scene Text fills this list: each entry names a component, the string field it fills and
// the key its text is read from. It runs before every other script in the scene (Awake at the very
// first execution order), so they all start with the text already in place.
[DefaultExecutionOrder(-32000)]
public class LocalizedStrings : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public UnityEngine.Object target;
        [Tooltip("The field as Unity's SerializedProperty path, e.g. m_text or lines.Array.data[2].text")]
        public string path;
        public string key;
    }

    public Entry[] entries = new Entry[0];

    void Awake() => Apply();

    public void Apply()
    {
        foreach (Entry e in entries)
        {
            if (e == null || e.target == null || string.IsNullOrEmpty(e.path)) continue;
            if (!Loc.TryGet(e.key, out string text))
            {
                Loc.T(e.key);   // warns once
                continue;
            }
            Set(e.target, e.path, text);
        }
    }

    public static void Set(UnityEngine.Object target, string path, string text)
    {
        // Text components: through .text, so they redraw
        if (path == "m_text" && target is TMPro.TMP_Text tmp) { tmp.text = text; return; }
        if (path == "m_Text" && target is UnityEngine.UI.Text ui) { ui.text = text; return; }

        string[] parts = path.Replace(".Array.data[", ".[").Split('.');
        object boxed = target;
        if (!SetIn(ref boxed, parts, 0, text))
            Debug.LogWarning("LocalizedStrings: could not set " + target.GetType().Name + "." + path, target);
    }

    // Walks parts from obj and sets the string at the end. Structs on the way are written back.
    static bool SetIn(ref object obj, string[] parts, int index, string text)
    {
        if (obj == null) return false;
        string part = parts[index];
        bool last = index == parts.Length - 1;

        if (part.StartsWith("[") && part.EndsWith("]"))
        {
            if (!(obj is IList list)) return false;
            int at = int.Parse(part.Substring(1, part.Length - 2));
            if (at < 0 || at >= list.Count) return false;
            if (last) { list[at] = text; return true; }
            object item = list[at];
            if (!SetIn(ref item, parts, index + 1, text)) return false;
            if (item != null && item.GetType().IsValueType) list[at] = item;
            return true;
        }

        FieldInfo field = Field(obj.GetType(), part);
        if (field == null) return false;
        if (last)
        {
            if (field.FieldType != typeof(string)) return false;
            field.SetValue(obj, text);
            return true;
        }
        object child = field.GetValue(obj);
        if (!SetIn(ref child, parts, index + 1, text)) return false;
        if (child != null && child.GetType().IsValueType) field.SetValue(obj, child);
        return true;
    }

    static FieldInfo Field(Type type, string name)
    {
        for (Type t = type; t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }
        return null;
    }
}
