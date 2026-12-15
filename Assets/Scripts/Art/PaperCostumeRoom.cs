using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: dresses the costume shop's walkable room (CostumeRoom) in the item store's paper-craft look. The room's
// spots are plain named objects (Costume Counter, Mannequin, Fitting Booth); this adds the pictures and moves
// their labels under them, nothing else:
//   - the counter: the tailor's cabinet (Art/Store/CabinetTailor) with the costume on offer on its shelf, the
//     hero wearing it (HeroPortraits). One at a time, never every skin at once: with several, the room shows the
//     one it offers now
//   - the mannequin: a crate with your hero in the costume standing on it
//   - the fitting box: the paper booth (Art/Store/FittingBooth); when it puts a costume on or takes it off
//     (CostumeRoom.Changed) it rattles on the stop-motion beat with a puff of smoke and sparkles
// The props sit under the player (a top-down room: you walk in front of them). Art only: no colliders.
public class PaperCostumeRoom : MonoBehaviour
{
    static PaperCostumeRoom instance;
    CostumeRoom dressed;
    Transform booth, puff;
    SpriteRenderer smoke;
    readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    float changedAt = -10f;
    Vector3 smokeScale = Vector3.one;
    readonly List<(SpriteRenderer r, int champ, string id, float height)> waiting = new List<(SpriteRenderer, int, string, float)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Costume Room");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperCostumeRoom>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    void OnEnable() { CostumeRoom.Changed += OnChanged; }
    void OnDisable() { CostumeRoom.Changed -= OnChanged; }
    void OnChanged(string hero, string id) { changedAt = Time.time; }

    static int ChampionOf(string hero) => hero == PaperCostume.Pig ? 0 : hero == PaperCostume.Cat ? 1 : hero == PaperCostume.Squirrel ? 2
        : hero == PaperCostume.Frog ? 3 : hero == PaperCostume.Penguin ? 4 : hero == PaperCostume.Rhino ? 5 : -1;

    void Update()
    {
        CostumeRoom room = CostumeRoom.Active;
        if (room != null && room != dressed && GameObject.Find("Costume Counter") != null) Dress(room);
        // the hero pictures are made by HeroPortraits; they become sprites once rendered
        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            var w = waiting[i];
            if (w.r == null) { waiting.RemoveAt(i); continue; }
            Texture t = string.IsNullOrEmpty(w.id) ? HeroPortraits.GetBig(w.champ) : HeroPortraits.Get(w.champ, w.id);
            if (t is RenderTexture rt) { w.r.sprite = ToSprite(rt); Fit(w.r, w.height); waiting.RemoveAt(i); }
        }
        if (booth != null) Rattle();
    }

    void Dress(CostumeRoom room)
    {
        dressed = room;
        booth = null; puff = null; sparkles.Clear(); waiting.Clear();
        int champ = ChampionOf(room.Hero);
        // one costume in focus at a time (never every skin at once): the one the room offers now
        var mine = new List<CostumeShop.Offer>();
        if (room.Offer.HasValue) mine.Add(room.Offer.Value);

        // the counter: the tailor's cabinet, every costume of your hero on its shelf
        GameObject counter = GameObject.Find("Costume Counter");
        SpriteRenderer cab = Prop(counter, "Store/CabinetTailor", 1.6f, true, -4);   // by height: clear of the wall behind it
        if (cab != null)
        {
            float w = cab.bounds.size.x, h = cab.bounds.size.y;
            int n = Mathf.Max(1, Mathf.Min(mine.Count, 5));
            int perRow = n == 1 ? 1 : Mathf.Max(3, n);
            float shelfY = cab.bounds.max.y - h * PaperShop.ShelfTop;
            float size = h * (n == 1 ? 0.5f : n <= 3 ? 0.42f : 0.32f);
            for (int i = 0; i < mine.Count && i < 5; i++)
            {
                float x = cab.bounds.min.x + w * (PaperShop.InsideLeft + (i + (perRow - n) * 0.5f + 0.5f) * (PaperShop.InsideRight - PaperShop.InsideLeft) / perRow);
                SpriteRenderer hero = Child(counter.transform, "Costume on show", new Vector3(x, shelfY, 0f), -3);
                waiting.Add((hero, champ, mine[i].id, size));
            }
            Label(counter, cab.bounds.min.y - 0.25f);
        }

        // the mannequin: your hero in the costume, on a crate
        GameObject mannequin = GameObject.Find("Mannequin");
        SpriteRenderer crate = Prop(mannequin, "Props/Crate", 0.9f, false, -4);
        if (crate != null && mine.Count > 0)
        {
            SpriteRenderer hero = Child(mannequin.transform, "Mannequin hero", new Vector3(crate.bounds.center.x, crate.bounds.max.y - 0.08f, 0f), -3);
            waiting.Add((hero, champ, mine[0].id, 1.5f));
            Label(mannequin, crate.bounds.min.y - 0.25f);
        }

        // the fitting box: the paper booth, its puff and sparkles hidden until a change
        GameObject boothSpot = GameObject.Find("Fitting Booth");
        SpriteRenderer b = Prop(boothSpot, "Store/FittingBooth", 1.9f, true, -4);
        if (b != null)
        {
            booth = b.transform;
            Label(boothSpot, b.bounds.min.y - 0.25f);
            Sprite sm = ArtLibrary.Get("Fx/Smoke"), sp = ArtLibrary.Get("Fx/Sparkle");
            puff = new GameObject("Booth puff").transform;
            puff.SetParent(boothSpot.transform, false);
            puff.position = new Vector3(b.bounds.center.x, b.bounds.max.y - 0.1f, 0f);
            if (sm != null)
            {
                smoke = Child(puff, "Smoke", puff.position, 6);
                smoke.sprite = sm; Fit(smoke, 1.4f, true); smokeScale = smoke.transform.localScale;
                smoke.color = new Color(1f, 0.95f, 0.88f, 0.9f);
                smoke.enabled = false;
            }
            if (sp != null)
            {
                Vector2[] at = { new Vector2(-0.55f, -0.4f), new Vector2(0.55f, -0.8f), new Vector2(-0.4f, -1.4f), new Vector2(0.5f, -1.9f) };
                foreach (Vector2 a in at)
                {
                    SpriteRenderer s = Child(puff, "Sparkle", puff.position + (Vector3)a, 7);
                    s.sprite = sp; Fit(s, 0.45f, true);
                    s.color = new Color(1f, 0.9f, 0.5f);
                    s.enabled = false;
                    sparkles.Add(s);
                }
            }
        }
    }

    // the booth rattles for a few beats after a change, with the puff and the sparkles blinking
    void Rattle()
    {
        float since = Time.time - changedAt;
        int pose = Mathf.FloorToInt(since * StopMotion.Pose);
        bool on = pose >= 0 && pose < 6;
        booth.localRotation = Quaternion.Euler(0f, 0f, on ? (pose % 2 == 0 ? 3f : -3f) : 0f);
        if (smoke != null) { smoke.enabled = on; smoke.transform.localScale = smokeScale * (pose % 2 == 0 ? 1f : 1.15f); }
        for (int i = 0; i < sparkles.Count; i++) sparkles[i].enabled = on && (i + pose) % 2 == 0;
    }

    // a picture standing on its spot: `size` is its width (or height when tall), its bottom at the spot
    static SpriteRenderer Prop(GameObject spot, string art, float size, bool byHeight, int order)
    {
        if (spot == null) return null;
        Sprite s = ArtLibrary.Get(art);
        if (s == null) return null;
        SpriteRenderer r = Child(spot.transform, "Art", spot.transform.position, order);
        r.sprite = s;
        float k = size / Mathf.Max(0.0001f, byHeight ? s.bounds.size.y : s.bounds.size.x);
        r.transform.localScale = new Vector3(k, k, 1f);
        // stand it on the spot: its bottom edge at the spot's middle, a little below
        r.transform.position = spot.transform.position + new Vector3(0f, -s.bounds.min.y * k - 0.35f, 0f);
        return r;
    }

    static SpriteRenderer Child(Transform parent, string name, Vector3 at, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingOrder = order;
        return r;
    }

    // scale a sprite to a height (its feet stay where it stands)
    static void Fit(SpriteRenderer r, float height, bool centred = false)
    {
        if (r.sprite == null) return;
        float k = height / Mathf.Max(0.0001f, r.sprite.bounds.size.y);
        r.transform.localScale = new Vector3(k, k, 1f);
    }

    // the spot's own label, moved under its picture
    static void Label(GameObject spot, float y)
    {
        Transform label = spot.transform.Find("Label");
        if (label != null) label.position = new Vector3(spot.transform.position.x, y, label.position.z);
    }

    // a rendered portrait as a sprite, its feet near the bottom (HeroPortraits frames the hero with room around)
    static Sprite ToSprite(RenderTexture rt)
    {
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        RenderTexture was = RenderTexture.active;
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        t.Apply();
        RenderTexture.active = was;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.17f), t.width);
    }
}
