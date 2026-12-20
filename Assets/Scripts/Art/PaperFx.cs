using System.Collections.Generic;
using UnityEngine;

// Art: small papercraft effects that only listen to gameplay events (never change them).
//   - Treasure eaten: gold-leaf (or blue gem) flakes burst out, a paper ring pops, a warm flash
//     the bloom picks up.
//   - Life picked up: felt-heart scraps; treasure reeled in: dust puff; rock smashed: paper crumbs
//     (PaperShadows notices those objects disappearing mid-scene).
//   - Light catch: every few seconds one visible treasure catches the light: a paper star pops
//     small, full, held, half, gone.
// Stop-motion rules (docs/art-style.md): the bits simulate smoothly but are only re-posed on twos
// (StopMotion.Frame), so they move like cut-outs shot frame by frame. Scaled time: pause = still.
// Flakes are plain sprites under this object; nothing is spawned under gameplay objects.
public class PaperFx : MonoBehaviour
{
    static readonly Color[] GoldLeaf = { new Color(1f, 0.86f, 0.3f), new Color(0.95f, 0.7f, 0.15f), new Color(1f, 0.95f, 0.65f) };
    static readonly Color[] GemLeaf = { new Color(0.6f, 0.88f, 1f), new Color(0.85f, 0.97f, 1f), new Color(0.45f, 0.7f, 0.95f) };
    static readonly Color[] HeartFelt = { new Color(0.95f, 0.25f, 0.3f), new Color(1f, 0.55f, 0.65f), new Color(1f, 0.92f, 0.9f) };
    // pale sandy felt: reads against the dark mine floor (the darker Dust vanishes on it)
    static readonly Color[] KickDust = { new Color(0.9f, 0.8f, 0.64f), new Color(0.78f, 0.66f, 0.5f), new Color(0.96f, 0.9f, 0.78f) };
    static readonly Color[] Dust = { new Color(0.55f, 0.42f, 0.32f), new Color(0.42f, 0.32f, 0.24f), new Color(0.68f, 0.58f, 0.48f) };
    static readonly Color[] StoneCrumbs = { new Color(0.62f, 0.6f, 0.58f), new Color(0.45f, 0.43f, 0.42f), new Color(0.78f, 0.76f, 0.72f) };
    static readonly float[] CatchPoses = { 0.3f, 1f, 0.6f, 0.2f };   // the twinkle: pops up, then shrinks away

    enum Kind { Flake, Ring, Catch, Strip }

    // A running character leaves thin cream paper strips along its path (Swift).
    public static void Strip(Vector3 at, Vector2 velocity)
    {
        if (instance == null || instance.flake == null) return;
        Bit b = instance.Spawn(Kind.Strip, instance.flake, at, Vector3.zero, 0f, 0.3f, 2.2f, 0f, new Color(0.97f, 0.9f, 0.74f, 0.8f), 3);
        b.angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        instance.Pose(b);
    }

    class Bit
    {
        public SpriteRenderer look;
        public Kind kind;
        public Vector3 at, velocity;
        public float angle, spin, age, life, size, grow;
        public Color color;
        public int bornFrame;
    }

    static PaperFx instance;
    readonly List<Bit> live = new List<Bit>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    readonly HashSet<int> eaten = new HashSet<int>();   // treasure the player ate (not reeled in)
    Sprite flake, disc, ring, sparkle;
    int shownFrame = -1;
    Material litMaterial, glowMaterial;   // the sparkle glows: unlit, so the mine's dark lighting can't dim it

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Fx");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperFx>();
    }

    void OnEnable() { Treasure.Eaten += OnEaten; }
    void OnDisable() { Treasure.Eaten -= OnEaten; }

    void Start()
    {
        flake = ArtLibrary.Get("Fx/Flake");
        disc = ArtLibrary.Get("Fx/SoftShadow");
        ring = ArtLibrary.Get("Fx/Ring");
        sparkle = ArtLibrary.Get("Fx/Sparkle");
        Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s != null) glowMaterial = new Material(s) { name = "Sparkle Unlit" };
    }

    void OnEaten(Treasure treasure)
    {
        if (treasure == null) return;
        eaten.Add(treasure.GetInstanceID());
        float size = Mathf.Clamp(treasure.transform.lossyScale.x, 0.3f, 1.5f);
        Burst(treasure.transform.position, size, treasure.type == TreasureType.Diamond ? GemLeaf : GoldLeaf,
            new Color(1f, 0.93f, 0.7f, 0.9f), new Color(1f, 0.85f, 0.4f, 0.55f));
    }

    public static bool WasEaten(int treasureId) => instance != null && instance.eaten.Remove(treasureId);

    // A Life was picked up: felt-heart scraps and a pink pop.
    public static void HeartPop(Vector3 at, float size)
    {
        if (instance != null) instance.Burst(at, size, HeartFelt, new Color(1f, 0.6f, 0.7f, 0.9f), new Color(1f, 0.4f, 0.5f, 0.45f));
    }

    // Treasure reeled into a hole by a miner: a small dusty puff, no glow.
    public static void Puff(Vector3 at, float size)
    {
        if (instance != null) instance.Burst(at, size * 0.7f, Dust, new Color(0.6f, 0.48f, 0.36f, 0.6f), null, 0.6f);
    }

    // Dust kicked up behind something that just turned (the cat's roll): two soft pale dust clouds that
    // swell and fade, and felt crumbs thrown back in a fan away from where it is going. No ring.
    public static void Kick(Vector3 at, Vector2 back, float size)
    {
        if (instance == null || instance.flake == null) return;
        float aim = Mathf.Atan2(back.y, back.x);
        if (instance.disc != null)
            for (int i = 0; i < 2; i++)
                instance.Spawn(Kind.Ring, instance.disc, at + (Vector3)(back * size * 0.18f * i), Vector3.zero, 0f, 0.45f,
                    size * (0.38f - 0.08f * i), size * 0.9f, new Color(0.88f, 0.78f, 0.62f, 0.45f), 399);
        int count = Mathf.RoundToInt(Mathf.Lerp(6, 10, Mathf.InverseLerp(0.3f, 1.2f, size)));
        for (int i = 0; i < count; i++)
        {
            float a = aim + ArtLibrary.Range(-0.85f, 0.85f);
            float speed = ArtLibrary.Range(1.2f, 2.6f) * (0.6f + size * 0.4f);
            instance.Spawn(Kind.Flake, instance.flake, at, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * speed, ArtLibrary.Range(-540f, 540f),
                ArtLibrary.Range(0.35f, 0.55f), ArtLibrary.Range(0.5f, 0.9f) * (0.7f + size * 0.4f), 0f,   // flake art is 0.25 units
                KickDust[ArtLibrary.Range(0, KickDust.Length)], 400);
        }
    }

    // A rock smashed: grey paper crumbs and dust on top of the rock's own pieces.
    public static void Crumbs(Vector3 at, float size)
    {
        if (instance != null) instance.Burst(at, size, StoneCrumbs, new Color(0.55f, 0.45f, 0.36f, 0.5f), null, 0.8f);
    }

    void Burst(Vector3 at, float size, Color[] palette, Color ringColor, Color? glow, float amount = 1f)
    {
        if (flake == null) return;
        int count = Mathf.RoundToInt(Mathf.Lerp(8, 18, Mathf.InverseLerp(0.3f, 1.2f, size)) * amount);
        for (int i = 0; i < count; i++)
        {
            float a = ArtLibrary.Value * Mathf.PI * 2f;
            float speed = ArtLibrary.Range(1.6f, 3.4f) * (0.6f + size * 0.5f);
            Spawn(Kind.Flake, flake, at, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * speed, ArtLibrary.Range(-720f, 720f),
                ArtLibrary.Range(0.4f, 0.65f), ArtLibrary.Range(0.09f, 0.16f) * (0.7f + size * 0.4f), 0f,
                palette[ArtLibrary.Range(0, palette.Length)], 400);
        }
        if (ring != null) Spawn(Kind.Ring, ring, at, Vector3.zero, 0f, 0.33f, size * 0.8f, size * 3.2f, ringColor, 400);
        if (disc != null && glow.HasValue) Spawn(Kind.Ring, disc, at, Vector3.zero, 0f, 0.25f, size * 1.6f, size * 1.5f, glow.Value, 400);
    }

    Bit Spawn(Kind kind, Sprite sprite, Vector3 at, Vector3 velocity, float spin, float life, float size, float grow, Color color, int order)
    {
        SpriteRenderer look = pool.Count > 0 ? pool.Pop() : NewLook();
        look.gameObject.SetActive(true);
        look.sprite = sprite;
        look.sortingOrder = order;
        look.sortingLayerID = 0;
        if (litMaterial == null) litMaterial = look.sharedMaterial;
        Material want = kind == Kind.Catch && glowMaterial != null ? glowMaterial : litMaterial;   // pooled looks are reused: reset
        if (want != null && look.sharedMaterial != want) look.sharedMaterial = want;
        var b = new Bit
        {
            look = look, kind = kind, at = at, velocity = velocity, spin = spin, life = life, size = size,
            grow = grow, color = color, angle = ArtLibrary.Value * 360f, bornFrame = StopMotion.Frame,
        };
        live.Add(b);
        Pose(b);   // the first pose shows at once
        return b;
    }

    SpriteRenderer NewLook()
    {
        var go = new GameObject("Fx");
        go.transform.SetParent(transform, false);
        return go.AddComponent<SpriteRenderer>();
    }

    void Update()
    {
        CatchLight();
        float dt = Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Bit b = live[i];
            b.age += dt;
            if (b.age >= b.life || b.look == null)
            {
                if (b.look != null) { b.look.gameObject.SetActive(false); pool.Push(b.look); }
                live.RemoveAt(i);
                continue;
            }
            if (b.kind == Kind.Flake)
            {
                b.velocity *= Mathf.Exp(-5f * dt);
                b.at += b.velocity * dt;
                b.angle += b.spin * dt;
            }
        }
        if (StopMotion.Frame == shownFrame) return;   // hold the pose until the next twos
        shownFrame = StopMotion.Frame;
        foreach (Bit b in live) Pose(b);
    }

    void Pose(Bit b)
    {
        if (b.look == null) return;
        Transform t = b.look.transform;
        float k = Mathf.Clamp01(b.age / b.life);
        switch (b.kind)
        {
            case Kind.Flake:
                // paper flakes flutter: edge-on and back as they spin
                float flutter = Mathf.Max(0.25f, Mathf.Abs(Mathf.Cos(b.age * 14f + b.spin)));
                t.SetPositionAndRotation(b.at, Quaternion.Euler(0f, 0f, b.angle));
                t.localScale = new Vector3(b.size * flutter, b.size, 1f);
                b.look.color = new Color(b.color.r, b.color.g, b.color.b, 1f - k * k);
                break;
            case Kind.Ring:
                t.SetPositionAndRotation(b.at, Quaternion.identity);
                t.localScale = Vector3.one * (b.size + b.grow * b.age);
                b.look.color = new Color(b.color.r, b.color.g, b.color.b, b.color.a * (1f - k) * (1f - k));
                break;
            case Kind.Strip:
                t.SetPositionAndRotation(b.at, Quaternion.Euler(0f, 0f, b.angle));
                t.localScale = new Vector3(b.size * (1f - 0.5f * k), 0.16f, 1f);   // flake art is 0.25 units: a long thin strip
                b.look.color = new Color(b.color.r, b.color.g, b.color.b, b.color.a * (1f - k));
                break;
            case Kind.Catch:
                int pose = Mathf.Clamp(StopMotion.Frame - b.bornFrame, 0, CatchPoses.Length - 1);
                t.SetPositionAndRotation(b.at, Quaternion.Euler(0f, 0f, b.angle + pose * 15f));   // turns a little as it pops
                t.localScale = Vector3.one * b.size * CatchPoses[pose];
                b.look.color = b.color;
                break;
        }
    }

    // The collectible shine, the way games usually mark a pickup: every treasure and heart on the floor, on its own
    // clock (every 2-3.5 s from a random start, so never all at once), has a band of light sweep across it, clipped
    // to its own outline like light running over gold foil, and as the band passes the top a small four-point
    // twinkle pops at the edge (grows, turns a little, shrinks). Both step on the stop-motion beat. Subtle by design:
    // small and brief, never a white blob over the piece. Frozen pieces and pieces in a claw don't shine; a Needle
    // decoy never does (it isn't a collectible), which is one of its tells.
    readonly Dictionary<int, float> nextGlint = new Dictionary<int, float>();
    readonly List<SpriteRenderer> glinters = new List<SpriteRenderer>();
    float nextGlintScan;

    class Sweep
    {
        public GameObject root;
        public SpriteMask mask;
        public SpriteRenderer band, target;
        public float born;
        public bool twinkled;
        public Color tint;
        public int order;
    }
    readonly List<Sweep> sweeps = new List<Sweep>();
    readonly Stack<Sweep> sweepPool = new Stack<Sweep>();
    Sprite bandArt;
    int nextBandOrder;
    const float SweepTime = 0.5f;          // seconds the band takes to cross (4 poses at 8 a second)
    const float SweepAngle = -28f;         // the band leans like a light from the top left

    static Sprite MakeBand()
    {
        // a soft vertical stripe: bright core, feathered edges, 1 unit wide and 1 tall
        const int w = 32, h = 32;   // square, so the sprite is 1 x 1 unit and its scale is its size
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int x = 0; x < w; x++)
        {
            float d = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            for (int y = 0; y < h; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
    }

    void CatchLight()
    {
        UpdateSweeps();
        if (Time.time >= nextGlintScan)
        {
            nextGlintScan = Time.time + 0.5f;
            glinters.Clear();
            foreach (Treasure t in Treasure.Active)
                if (t != null && !t.IsFrozen && !Treasure.OnHooks.Contains(t)) { var r = t.GetComponent<SpriteRenderer>(); if (r != null) glinters.Add(r); }
            foreach (LifePickup l in FindObjectsByType<LifePickup>(FindObjectsSortMode.None))
                if (l != null) { var r = l.GetComponent<SpriteRenderer>(); if (r != null) glinters.Add(r); }
        }
        Camera cam = Camera.main;
        foreach (SpriteRenderer look in glinters)
        {
            if (look == null || !look.enabled || !look.isVisible || look.sprite == null) continue;
            int id = look.GetInstanceID();
            if (!nextGlint.TryGetValue(id, out float due)) { nextGlint[id] = Time.time + ArtLibrary.Range(0.2f, 3f); continue; }
            if (Time.time < due) continue;
            nextGlint[id] = Time.time + ArtLibrary.Range(2f, 3.5f);
            if (cam != null && !cam.pixelRect.Contains(cam.WorldToScreenPoint(look.bounds.center))) continue;
            Treasure tr = look.GetComponent<Treasure>();
            Color tint = tr != null && tr.type == TreasureType.Diamond ? new Color(0.9f, 0.98f, 1f, 0.85f)
                       : tr == null ? new Color(1f, 0.88f, 0.9f, 0.55f) : new Color(1f, 0.96f, 0.8f, 0.8f);   // felt heart: a softer sheen
            StartSweep(look, tint);
        }
    }

    void StartSweep(SpriteRenderer target, Color tint)
    {
        if (bandArt == null) bandArt = MakeBand();
        Sweep w = sweepPool.Count > 0 ? sweepPool.Pop() : null;
        if (w == null || w.root == null)
        {
            w = new Sweep { root = new GameObject("Shine") };
            w.mask = w.root.AddComponent<SpriteMask>();
            w.mask.isCustomRangeActive = true;
            var b = new GameObject("Band");
            b.transform.SetParent(w.root.transform, false);
            w.band = b.AddComponent<SpriteRenderer>();
            w.band.sprite = bandArt;
            w.band.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (glowMaterial != null) w.band.sharedMaterial = glowMaterial;
        }
        w.root.SetActive(true);
        // the mask is the piece itself: same sprite, same place and size, following it while the band crosses
        w.root.transform.SetParent(target.transform, false);
        w.root.transform.localPosition = Vector3.zero;
        w.root.transform.localRotation = Quaternion.identity;
        w.root.transform.localScale = Vector3.one;
        w.mask.sprite = target.sprite;
        w.mask.alphaCutoff = 0.5f;
        // each shine gets its own sorting slot over the piece, and its mask clips only that slot, so two shines
        // side by side never cut each other
        w.order = target.sortingOrder + 1 + (nextBandOrder++ % 40);
        w.mask.frontSortingLayerID = w.mask.backSortingLayerID = target.sortingLayerID;
        w.mask.frontSortingOrder = w.order;
        w.mask.backSortingOrder = w.order - 1;
        w.band.sortingLayerID = target.sortingLayerID;
        w.band.sortingOrder = w.order;
        w.target = target;
        w.tint = tint;
        w.born = Time.time;
        w.twinkled = false;
        sweeps.Add(w);
        PoseSweep(w);
    }

    void UpdateSweeps()
    {
        for (int i = sweeps.Count - 1; i >= 0; i--)
        {
            Sweep w = sweeps[i];
            float t = Time.time - w.born;
            if (w.root == null) { sweeps.RemoveAt(i); continue; }
            if (w.target == null || t >= SweepTime || !w.target.enabled)
            {
                w.root.transform.SetParent(transform, false);
                w.root.SetActive(false);
                sweepPool.Push(w);
                sweeps.RemoveAt(i);
                continue;
            }
            PoseSweep(w);
        }
    }

    void PoseSweep(Sweep w)
    {
        // held poses: the band jumps across in 4 steps, as a stop-motion light would
        float k = StopMotion.Snap(Time.time - w.born, StopMotion.Pose) / SweepTime;
        Vector2 size = w.target.sprite.bounds.size;   // local units of the piece
        float reach = (size.x + size.y) * 0.5f;
        Vector2 dir = new Vector2(1f, 0.35f).normalized;   // crosses left to right, rising a little
        Vector2 at = (Vector2)w.target.sprite.bounds.center + dir * Mathf.Lerp(-0.75f, 0.75f, k) * reach;
        Transform bt = w.band.transform;
        bt.localPosition = new Vector3(at.x, at.y, 0f);
        bt.localRotation = Quaternion.Euler(0f, 0f, SweepAngle);
        bt.localScale = new Vector3(reach * 0.22f, reach * 2.2f, 1f);
        w.band.color = w.tint;
        // the twinkle, once, as the band passes the piece's upper right
        if (!w.twinkled && k >= 0.5f && sparkle != null)
        {
            w.twinkled = true;
            Bounds b = w.target.bounds;
            Vector3 tip = b.center + new Vector3(b.extents.x * 0.45f, b.extents.y * 0.55f, 0f);
            Bit c = Spawn(Kind.Catch, sparkle, tip, Vector3.zero, 0f, CatchPoses.Length / StopMotion.Pose,
                Mathf.Clamp(b.size.y * 1.5f, 0.5f, 1.0f), 0f, new Color(w.tint.r, w.tint.g, w.tint.b, 1f), 401);
            c.angle = ArtLibrary.Range(0, 2) * 22f;
            Pose(c);
        }
    }
}
