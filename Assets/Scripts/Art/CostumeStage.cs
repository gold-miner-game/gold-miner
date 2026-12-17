using UnityEngine;
using UnityEngine.Rendering;

// Art: the costume shop's stage. A live copy of a hero wearing one skin, performing it (PaperCostumeMotion's
// showcase loop: a few steps, the skill moment, a hat hop) and turning every 2.5 s to show both sides, drawn into
// a texture each frame for the shop screen (IMGUI). Made like HeroPortraits' pictures: the copy is stripped of
// scripts, physics and colliders before it wakes, sits far from the play area on its own layer, and is drawn
// unlit by a camera that sees only it. Real time throughout: the shop screen pauses the map behind it.
public class CostumeStage
{
    const int Layer = 31;
    static readonly Vector3 Away = new Vector3(-7000f, -5000f, 0f);
    const int Size = 512;

    public RenderTexture Picture { get; private set; }
    GameObject holder, copy;
    Camera cam;
    Vector3 copyBase;

    // null if the hero has no drawing here
    public static CostumeStage Make(GameObject prefab, string hero, string costume)
    {
        if (prefab == null) return null;
        var stage = new CostumeStage();
        stage.Build(prefab, hero, costume);
        return stage.copy != null ? stage : null;
    }

    void Build(GameObject prefab, string hero, string costume)
    {
        holder = new GameObject("Costume stage");
        holder.SetActive(false);
        holder.transform.position = Away;
        copy = Object.Instantiate(prefab, holder.transform);
        foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(m is SquirrelTailHeading)) Object.DestroyImmediate(m);
        foreach (Joint2D j in copy.GetComponentsInChildren<Joint2D>(true)) Object.DestroyImmediate(j);
        foreach (Collider2D c in copy.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c);
        foreach (Rigidbody2D r in copy.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (r.GetComponent<SquirrelTailHeading>() != null) { r.simulated = false; continue; }
            Object.DestroyImmediate(r);
        }
        copy.transform.localPosition = Vector3.zero;
        holder.SetActive(true);
        if (!string.IsNullOrEmpty(costume)) PaperCostume.DressAs(copy.transform, hero, costume, true);

        Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (s == null) s = Shader.Find("Sprites/Default");
        unlit = s != null ? new Material(s) : null;
        bool any = false;
        Bounds b = default;
        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        if (unlit != null)
            foreach (MeshRenderer m in copy.GetComponentsInChildren<MeshRenderer>(true)) m.sharedMaterial = unlit;   // a skin's bending felt (the tabby's tail)
        foreach (SpriteRenderer r in copy.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (unlit != null) r.sharedMaterial = unlit;
            if (!r.enabled || r.sprite == null || InCostume(r.transform)) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) { Dispose(); return; }
        copyBase = copy.transform.localPosition;

        // framed on the hero alone with room above for a hopping hat; its feet near the picture's bottom
        float half = Mathf.Max(b.extents.x, b.extents.y) * 1.55f;
        Picture = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { name = "Costume stage" };
        var camObject = new GameObject("Costume stage camera");
        camObject.transform.SetParent(holder.transform, false);
        cam = camObject.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = half;
        cam.transform.position = new Vector3(b.center.x, b.min.y + half * 0.88f, b.center.z - 10f);
        cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.targetTexture = Picture;
    }

    // a fresh picture: a little bounce on the stop-motion beat, a turn every 2.5 s. Call once a frame (Update)
    public void Draw()
    {
        if (copy == null || cam == null) return;
        int frame = StopMotion.Frame;
        copy.transform.localPosition = copyBase + new Vector3(0f, frame % 2 == 0 ? 0.04f : 0f, 0f);
        Vector3 sc = copy.transform.localScale;
        sc.x = Mathf.Abs(sc.x) * (Time.unscaledTime % 5f < 2.5f ? 1f : -1f);
        copy.transform.localScale = sc;
        var request = new RenderPipeline.StandardRequest { destination = Picture };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();
    }

    Material unlit;

    public void Dispose()
    {
        if (holder != null) Object.Destroy(holder);
        if (Picture != null) Picture.Release();
        holder = null; copy = null; cam = null;
    }

    static bool InCostume(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name == "Costume") return true;
        return false;
    }
}
