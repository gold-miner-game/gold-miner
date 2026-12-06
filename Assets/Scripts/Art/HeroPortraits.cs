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
    static Material unlit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { made.Clear(); unlit = null; }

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

    static Texture Render(GameObject prefab)
    {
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
        // bounds again now it is awake (the squirrel's tail settles into its resting pose)
        any = false;
        foreach (SpriteRenderer sr in copy.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null) continue;
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }

        var rt = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { name = "Hero portrait " + prefab.name };
        var camObject = new GameObject("Portrait camera");
        var cam = camObject.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.08f;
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
