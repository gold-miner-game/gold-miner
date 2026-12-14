using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Art: each hero's portrait as a small picture, for IMGUI lists (the Survival scoreboard). A hero is many
// sprite parts (body, eyes, ears, mouth, tail...), so its body sprite alone reads as a blank shape; this
// renders the whole hero once, the way the HUD's portrait shows it, and keeps the picture.
//   - The copy is made inside an inactive holder and stripped before it ever wakes (no scripts, physics or
//     colliders; the squirrel keeps its tail pose script on a non-simulated body), like the camp's heroes,
//     so nothing in the game sees a second player.
//   - It is drawn unlit, on its own layer, far from the play area, by a camera that sees only it, into a
//     transparent texture; then the copy and the camera are gone.
public static class HeroPortraits
{
    const int Size = 128;
    const int Layer = 31;   // an unused layer: the portrait camera sees only the copy
    static readonly Vector3 Away = new Vector3(-5000f, -5000f, 0f);
    static readonly Dictionary<int, Texture> made = new Dictionary<int, Texture>();
    static readonly Dictionary<(int, string), Texture> dressed = new Dictionary<(int, string), Texture>();
    static Material unlit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { made.Clear(); dressed.Clear(); unlit = null; }

    // An already made portrait, or null: safe to call while drawing GUI (making one is not)
    public static Texture Peek(int champion) => made.TryGetValue(champion, out Texture t) ? t : null;

    // The hero's portrait, or null if there is no such hero here (the caller keeps its fallback). Makes it
    // the first time: call it from Update, not from OnGUI
    public static Texture Get(int champion)
    {
        if (made.TryGetValue(champion, out Texture t) && t != null) return t;
        ChampionSpawner spawner = Object.FindFirstObjectByType<ChampionSpawner>();
        if (spawner == null || spawner.champions == null || champion < 0 || champion >= spawner.champions.Length) return null;
        GameObject prefab = spawner.champions[champion];
        if (prefab == null) return null;
        t = Render(prefab);
        if (t != null) made[champion] = t;
        return t;
    }

    // The hero wearing one of its costumes (PaperCostume ids), for the costume shop's cards: the same
    // picture as Get, with the costume on. Null if there is no such hero here. Call from Update, not OnGUI
    public static Texture Get(int champion, string costume)
    {
        if (string.IsNullOrEmpty(costume)) return Get(champion);
        if (dressed.TryGetValue((champion, costume), out Texture t) && t != null) return t;
        ChampionSpawner spawner = Object.FindFirstObjectByType<ChampionSpawner>();
        if (spawner == null || spawner.champions == null || champion < 0 || champion >= spawner.champions.Length) return null;
        GameObject prefab = spawner.champions[champion];
        if (prefab == null) return null;
        t = Render(prefab, costume);
        if (t != null) dressed[(champion, costume)] = t;
        return t;
    }

    // The plain hero as big as a costume's picture (the costume shop's pedestal); "" is its key in `dressed`
    public static Texture GetBig(int champion)
    {
        if (dressed.TryGetValue((champion, ""), out Texture t) && t != null) return t;
        ChampionSpawner spawner = Object.FindFirstObjectByType<ChampionSpawner>();
        if (spawner == null || spawner.champions == null || champion < 0 || champion >= spawner.champions.Length) return null;
        GameObject prefab = spawner.champions[champion];
        if (prefab == null) return null;
        t = Render(prefab, "");
        if (t != null) dressed[(champion, "")] = t;
        return t;
    }

    public static Texture PeekBig(int champion) => dressed.TryGetValue((champion, ""), out Texture t) ? t : null;

    public static Texture Peek(int champion, string costume) =>
        string.IsNullOrEmpty(costume) ? Peek(champion) : dressed.TryGetValue((champion, costume), out Texture t) ? t : null;

    static bool InCostume(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name == "Costume") return true;
        return false;
    }

    static Texture Render(GameObject prefab, string costume = null)
    {
        string hero = !string.IsNullOrEmpty(costume) ? PaperCostume.HeroOf(prefab.GetComponent<PlayerCharacter>()) : null;
        var holder = new GameObject("Portrait holder");
        holder.SetActive(false);
        GameObject copy = Object.Instantiate(prefab, holder.transform);
        foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(m is SquirrelTailHeading)) Object.DestroyImmediate(m);
        foreach (Joint2D j in copy.GetComponentsInChildren<Joint2D>(true)) Object.DestroyImmediate(j);
        foreach (Collider2D c in copy.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c);
        foreach (Rigidbody2D r in copy.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (r.GetComponent<SquirrelTailHeading>() != null) { r.simulated = false; continue; }
            Object.DestroyImmediate(r);
        }
        copy.transform.position = Away;
        if (unlit == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s != null) unlit = new Material(s) { name = "Portrait Unlit" };
        }
        bool any = false;
        Bounds b = new Bounds(Away, Vector3.zero);
        foreach (Transform tr in copy.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
        foreach (SpriteRenderer sr in copy.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (unlit != null) sr.sharedMaterial = unlit;
            if (!sr.enabled || sr.sprite == null) continue;
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }
        holder.SetActive(true);
        if (!any) { Object.DestroyImmediate(holder); return null; }
        if (hero != null)
        {
            PaperCostume.DressAs(copy.transform, hero, costume);
            foreach (Transform tr in copy.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
            if (unlit != null) foreach (SpriteRenderer sr in copy.GetComponentsInChildren<SpriteRenderer>(true)) sr.sharedMaterial = unlit;
        }
        // bounds again now it is awake (the squirrel's tail settles into its resting pose)
        any = false;
        foreach (SpriteRenderer sr in copy.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null) continue;
            // the costume shop's pictures are framed on the hero alone, so plain and dressed match in size
            if (costume != null && InCostume(sr.transform)) continue;
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }

        int size = costume != null ? Size * 2 : Size;   // a costume is shown big (the costume shop)
        float room = costume != null ? 1.5f : 1.08f;    // ... with room around for a hat, a scarf or a braid
        var rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32) { name = "Hero portrait " + prefab.name };
        var camObject = new GameObject("Portrait camera");
        var cam = camObject.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * room;
        cam.transform.position = new Vector3(b.center.x, b.center.y, b.center.z - 10f);
        cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.targetTexture = rt;
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();
        cam.targetTexture = null;
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(holder);
        return rt;
    }
}
