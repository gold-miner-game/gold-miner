using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: rocks and walls as flat 2D cut-paper stones: two or three torn paper layers seen from straight
// above, like the set's other cut-outs (Resources/Art/Objects/Stone1..9, painted with Meshy using the
// cover and the character sheet as style references, cut with slice_sheet.py). Each has registered boil
// frames (Stone*_b1/_b2, boil_frames.py), so each drawing re-lays its paper surface on threes like the
// gold: a stop-motion stone, never a still image.
// The hexagon (Assets/Sprites/HexagonFlatTop) stays on the gameplay renderer for frost geometry;
// an independent stone is picked and mirrored from its position so a layout always looks the same.
//   - Art only: loose rocks keep their fitted cut-out; sealed walls get independent paper stones
//     packed by path distance. Nothing here changes a Rock field, collider or gameplay transform.
//     Stones/shadows live under PaperRocks' own FrostIgnore2D root; covered rocks hide via alpha 0.
//   - Same meaning: the stones are light grey, so the renderer tint (green = rhino-proof, map area
//     colours) still colours them. Gameplay shards continue to use the original rock sprite.
//     Stones hold their boil and blend 60% ice tint while any covered rock is frozen.
//   - Walls keep a small paper gap: loose drawings fit the nearest centre; sealed walls use path packing.
//     Walls only get the chunky stones (the long oval and slab, Stone4 and Stone8, are kept for loose rocks).
public class PaperRocks : MonoBehaviour
{
    const int StoneBelow = 2;   // stones draw two steps under their rock's order: gold always lies over a stone
    const string Placeholder = "HexagonFlatTop";
    const float DenseSpacing = 0.48f, FillerMinimum = 0.40f, Gap = 0.04f;
    static readonly string[] Chunky = { "Stone1", "Stone2", "Stone3", "Stone5", "Stone6", "Stone7", "Stone9" };
    static readonly string[] Any = { "Stone1", "Stone2", "Stone3", "Stone4", "Stone5", "Stone6", "Stone7", "Stone8", "Stone9" };
    static readonly Vector3 ShadowOffset = new Vector3(0.05f, -0.075f, 0f);
    static PaperRocks instance;
    Sprite[] chunky, any;
    float nextScan;
    readonly Dictionary<Rock, Node> known = new Dictionary<Rock, Node>();
    readonly List<Node> tracked = new List<Node>();
    readonly Dictionary<int, WallScene> walls = new Dictionary<int, WallScene>();

    sealed class WallScene
    {
        public readonly List<Chain> chains = new List<Chain>();
    }
    sealed class Node
    {
        public Rock rock;
        public SpriteRenderer look;
        public Vector3 at;
        public float width;
        public int id;
        public bool active;
        public Color tint;
        public float alpha = 1f;      // the rock's real alpha, given back before gameplay runs (PaperRocksRestore)
        public bool hidden;
        public Sprite sprite;
        public bool flip, packed;
        public int seed;
        public Drawing drawing;
        public readonly List<Node> neighbours = new List<Node>();
    }
    sealed class Path
    {
        public readonly List<Node> nodes = new List<Node>();
        public bool closed;
    }
    sealed class Chain
    {
        public readonly List<Node> nodes = new List<Node>();
        public readonly List<Path> paths = new List<Path>();
        public readonly List<Drawing> drawings = new List<Drawing>();
        public readonly List<Plan> plans = new List<Plan>();
        public GameObject root;
    }
    // A stone planned along a path, settled against the others (and the treasure) before it is drawn
    sealed class Plan
    {
        public Vector3 at;
        public float diameter;
        public Node nearest;
        public List<Node> covers;
        public bool dropped;
    }
    sealed class Drawing
    {
        public SpriteRenderer stone, shadow;
        public Sprite[] frames;
        public Node[] covers;
        public int seed;
        public Color normalTint;
        public bool frozen;
        public int lastFrozenBoilFrame = int.MinValue;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Rocks");
        DontDestroyOnLoad(go);
        go.AddComponent<FrostIgnore2D>();
        instance = go.AddComponent<PaperRocks>();
        go.AddComponent<PaperRocksRestore>();
        SceneManager.sceneLoaded += instance.SceneLoaded;
        SceneManager.sceneUnloaded += instance.SceneUnloaded;
    }
    void SceneLoaded(Scene scene, LoadSceneMode mode) { nextScan = 0f; }
    void SceneUnloaded(Scene scene)
    {
        if (!walls.TryGetValue(scene.handle, out WallScene wall)) return;
        foreach (Chain chain in wall.chains) Retire(chain);
        walls.Remove(scene.handle);
    }
    static Sprite[] Load(string[] names)
    {
        var sprites = new Sprite[names.Length];
        for (int i = 0; i < names.Length; i++)
            if ((sprites[i] = ArtLibrary.Get("Objects/" + names[i])) == null) return null;
        return sprites;
    }
    void Start()
    {
        chunky = Load(Chunky);
        any = Load(Any);
        if (chunky == null || any == null) enabled = false;
    }
    void LateUpdate()
    {
        // All frame-path collections and boil frames are cached. Only discovery/rebuilds on the
        // half-second clock allocate. Query covered renderers once per boil tick: the Renderer
        // overload is a dictionary lookup, and the independent art root ignores automatic frost.
        int boilFrame = StopMotion.BoilFrame;
        for (int i = tracked.Count - 1; i >= 0; i--)
        {
            Node node = tracked[i];
            if (node.rock == null || node.look == null)
            {
                RetireIndividual(node);
                known.Remove(node.rock);
                tracked.RemoveAt(i);
                continue;
            }
            CaptureTint(node);
            if (!node.rock.gameObject.activeInHierarchy) { RetireIndividual(node); continue; }
            if (node.drawing == null) continue;
            PlaceIndividual(node);
            UpdateDrawing(node.drawing, boilFrame);
        }
        foreach (WallScene wall in walls.Values)
            foreach (Chain chain in wall.chains)
                foreach (Drawing drawing in chain.drawings) UpdateDrawing(drawing, boilFrame);
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.5f;
        foreach (WallScene wall in walls.Values)
            foreach (Chain chain in wall.chains)
            {
                bool changed = false;
                foreach (Node node in chain.nodes)
                {
                    bool active = node.rock != null && node.look != null && node.rock.gameObject.activeInHierarchy;
                    if (node.active != active) { node.active = active; changed = true; }
                }
                if (changed) Repack(chain);
            }

        Rock[] rocks = FindObjectsByType<Rock>(FindObjectsSortMode.None);
        System.Array.Sort(rocks, CompareRocks);
        var batches = new Dictionary<int, List<Node>>();
        foreach (Rock rock in rocks)
        {
            SpriteRenderer look = rock.GetComponent<SpriteRenderer>();
            if (known.TryGetValue(rock, out Node existing))
            {
                // Reactivation uses the original decision, even if neighbours or tint changed.
                if (!existing.packed && existing.drawing == null) CreateIndividual(existing);
                continue;
            }
            if (look == null || look.sprite == null || look.sprite.name.Replace(" ", "") != Placeholder) continue;
            if (PaperSurvivalFoes.DrawsWall(rock)) continue;   // a Builder's conjured stone: drawn by PaperSurvivalFoes
            Vector2 p = rock.transform.position;
            // Preserve the old individual hash, pool, flip and fitted ScaledBoil exactly, on art only.
            int rawHash = Mathf.RoundToInt(p.x * 7.13f) * 73856093 ^ Mathf.RoundToInt(p.y * 5.71f) * 19349663;
            int hash = rawHash == int.MinValue ? 0 : Mathf.Abs(rawHash);
            float scale = Mathf.Abs(rock.transform.lossyScale.x);
            // Measured from rock positions, not a physics query: walls built and scaled this frame have not
            // synced their colliders yet, and a missed neighbour drew the hub's stones full size, overlapping.
            float nearest = NearestCentre(rock, rocks);
            bool hasNeighbour = nearest <= 1.05f;
            Sprite[] pool = rock.isWall || hasNeighbour ? chunky : any;
            float factor = scale > 0f && nearest <= 1.2f * scale ? Mathf.Min(1f, 0.96f * nearest / scale) : 1f;
            // Green (MapHub.GreenRock) marks the unrevealed levels' set: one stone shape, one size, no flip,
            // so they read as a family (hidden portals use the same in PaperPortalStones).
            bool green = rock.RhinoProof;
            // The hub is the Evil Meowmeow's built trap: its rocks look picked, every one the same size. Its grid
            // spacing is uniform, so the spacing fit above already gives one size everywhere (the hexagons
            // overlapped by design, so a size taken from the rock's own scale would overlap).
            // Green tiles (unrevealed levels) share one shape on top of that.
            var node = new Node { rock = rock, look = look, at = rock.transform.position,
                width = scale, active = true, tint = new Color(look.color.r, look.color.g, look.color.b, 1f),
                sprite = ArtLibrary.ScaledBoil(green ? chunky[2] : pool[hash % pool.Length], factor),   // green: Stone3, a faceted stone that still reads as rock in green (Stone1 read as a felt dot)
                flip = !green && (hash / 7 & 1) == 1, seed = hash & 0xff };
            known.Add(rock, node);
            tracked.Add(node);
            CaptureTint(node);
            int scene = rock.gameObject.scene.handle;
            // Explicit tracking replaces the sprite-swap marker: NEVER change the rock's sprite
            // or flipX. Frost uses its original sprite/bounds for contact and coverage stamping.
            // Later spawns stay individual after the first eligible batch, just as before.
            if (walls.ContainsKey(scene) || !rock.isWall || scale <= 0f ||
                IsHub(rock) ||   // the hub's multi-row honeycomb walls: path packing assumes single-file walls
                rock.GetComponent<MapRockDamage>() != null || nearest >= DenseSpacing)
            {
                CreateIndividual(node);
                continue;
            }
            if (!batches.TryGetValue(scene, out List<Node> batch)) batches.Add(scene, batch = new List<Node>());
            node.packed = true;
            node.id = batch.Count;
            batch.Add(node);
        }
        foreach (var batch in batches)
        {
            var wall = new WallScene();
            walls.Add(batch.Key, wall);
            BuildChains(wall, batch.Value);
        }
    }

    static void CaptureTint(Node node)
    {
        Color tint = node.look.color;
        // Gameplay can restore an opaque colour (e.g. a blocked flash). Keep its RGB intact for
        // RhinoProof and copy it to the art, then hide again before PaperShadows.LateUpdate.
        node.tint = new Color(tint.r, tint.g, tint.b, 1f);
        if (tint.a == 0f) return;
        node.alpha = tint.a;
        node.hidden = true;
        tint.a = 0f;
        node.look.color = tint;
        // Do not disable/forceRenderingOff: frost must still see the original renderer.
    }
    static void UpdateDrawing(Drawing drawing, int boilFrame)
    {
        Color tint = new Color(0f, 0f, 0f, 1f);
        foreach (Node node in drawing.covers)
        { tint.r += node.tint.r; tint.g += node.tint.g; tint.b += node.tint.b; }
        tint.r /= drawing.covers.Length; tint.g /= drawing.covers.Length; tint.b /= drawing.covers.Length;
        drawing.normalTint = tint;
        if (drawing.lastFrozenBoilFrame != boilFrame)
        {
            drawing.lastFrozenBoilFrame = boilFrame;
            drawing.frozen = false;
            foreach (Node node in drawing.covers)
                if (node.rock != null && node.look != null && FrostField2D.IsFrozen(node.look))
                { drawing.frozen = true; break; }
        }
        // Reapply even between boil ticks so a flash shows immediately, including under ice.
        drawing.stone.color = drawing.frozen ? Color.Lerp(drawing.normalTint,
            new Color(0.72f, 0.9f, 1f, 1f), 0.6f) : drawing.normalTint;
        if (drawing.frozen || drawing.frames == null || drawing.frames.Length == 0) return;
        Sprite frame = drawing.frames[(boilFrame * 2 + drawing.seed) % drawing.frames.Length];
        if (drawing.stone.sprite != frame) drawing.stone.sprite = drawing.shadow.sprite = frame;
    }
    void CreateIndividual(Node node)
    {
        var go = new GameObject("Rock paper");
        go.transform.SetParent(transform, false);
        var stone = go.AddComponent<SpriteRenderer>();
        stone.sprite = node.sprite; stone.flipX = node.flip;
        var shadowObject = new GameObject("Rock paper shadow");
        shadowObject.transform.SetParent(transform, false);
        var shadow = shadowObject.AddComponent<SpriteRenderer>();
        shadow.sprite = node.sprite; shadow.flipX = node.flip;
        shadow.color = new Color(0.12f, 0.08f, 0.06f, 0.55f);
        node.drawing = new Drawing { stone = stone, shadow = shadow, covers = new[] { node },
            frames = ArtLibrary.BoilFrames(node.sprite), seed = node.seed, normalTint = node.tint };
        PlaceIndividual(node);
        UpdateDrawing(node.drawing, StopMotion.BoilFrame);
    }
    static void PlaceIndividual(Node node)
    {
        Drawing drawing = node.drawing;
        Transform source = node.look.transform;
        drawing.stone.transform.SetPositionAndRotation(source.position, source.rotation);
        drawing.shadow.transform.SetPositionAndRotation(source.position + ShadowOffset, source.rotation);
        drawing.stone.transform.localScale = drawing.shadow.transform.localScale = source.lossyScale;
        drawing.stone.sharedMaterial = drawing.shadow.sharedMaterial = node.look.sharedMaterial;
        drawing.stone.sortingLayerID = drawing.shadow.sortingLayerID = node.look.sortingLayerID;
        drawing.stone.sortingOrder = node.look.sortingOrder - StoneBelow;   // gold, characters and the rest at the rock's order lie on top
        drawing.shadow.sortingOrder = node.look.sortingOrder - StoneBelow - 1;
        // Follow gameplay visibility (e.g. staged smashing) without ever changing that renderer.
        drawing.stone.enabled = drawing.shadow.enabled = node.look.enabled && !node.look.forceRenderingOff;
    }
    void RetireIndividual(Node node)
    {
        if (node.drawing == null) return;
        node.drawing.stone.gameObject.SetActive(false);
        node.drawing.shadow.gameObject.SetActive(false);
        Destroy(node.drawing.stone.gameObject);
        Destroy(node.drawing.shadow.gameObject);
        node.drawing = null;
    }

    static int CompareRocks(Rock a, Rock b)
    {
        int order = a.transform.position.x.CompareTo(b.transform.position.x);
        if (order != 0) return order;
        order = a.transform.position.y.CompareTo(b.transform.position.y);
        return order != 0 ? order : a.GetInstanceID().CompareTo(b.GetInstanceID());
    }
    static int CompareNodes(Node a, Node b) { return a.id.CompareTo(b.id); }
    static ulong Edge(Node a, Node b)
    {
        return ((ulong)(uint)Mathf.Min(a.id, b.id) << 32) | (uint)Mathf.Max(a.id, b.id);
    }
    void BuildChains(WallScene wall, List<Node> nodes)
    {
        // Input is x/y sorted; neighbour lists inherit that order, including equal-distance ties.
        for (int i = 0; i < nodes.Count; i++)
            for (int j = i + 1; j < nodes.Count; j++)
                if (((Vector2)(nodes[i].at - nodes[j].at)).sqrMagnitude < DenseSpacing * DenseSpacing)
                { nodes[i].neighbours.Add(nodes[j]); nodes[j].neighbours.Add(nodes[i]); }
        DropShortcuts(nodes);
        statSamples = 0;
        statCaps.Clear();
        var seen = new HashSet<Node>();
        foreach (Node first in nodes)
        {
            if (!seen.Add(first)) continue;
            var chain = new Chain();
            chain.nodes.Add(first);
            for (int i = 0; i < chain.nodes.Count; i++)
                foreach (Node neighbour in chain.nodes[i].neighbours)
                    if (seen.Add(neighbour)) chain.nodes.Add(neighbour);
            chain.nodes.Sort(CompareNodes);
            BuildPaths(chain);
            wall.chains.Add(chain);
            Repack(chain);
        }
        // Most of the level's wall lines tight halls (a maze): note its stone size for the walls that could not
        // tell, and pack them again with it
        // (only a real maze, its halls 1.9 between wall centres: rooms and wider lanes keep their stones)
        if (nodes.Count > 0 && nodes[0].rock != null && statSamples > 0 && statCaps.Count * 2 >= statSamples)
        {
            statCaps.Sort();
            float cap = statCaps[statCaps.Count / 4];
            if (cap <= MazeWall)
            {
                mazeCap[nodes[0].rock.gameObject.scene.handle] = Mathf.Max(FillerMinimum, cap);
                foreach (Chain chain in wall.chains) Repack(chain);
            }
        }
    }
    // per scene: the maze stone size (see BuildChains), and the counts gathered while packing to find it
    readonly Dictionary<int, float> mazeCap = new Dictionary<int, float>();
    readonly List<float> statCaps = new List<float>();
    int statSamples, packScene;
    const float MazeWall = 0.5f;   // a tight hall's stone (LaneRoom: under 2.0 across, less 1.5 of floor)
    // Where rocks sit closer than the packing reach (a tight corner, a row end almost on a column), three of
    // them all link to each other. That triangle made a junction, the wall split into several paths over
    // the same ground, and their stones piled on each other (Level 1's rock boxes). A link is dropped when
    // a third rock is nearer to both its ends: the triangle's long side goes and the wall stays one chain.
    // Equal sides are kept (a strict test), so an even honeycomb keeps every link; the wall stays connected.
    static void DropShortcuts(List<Node> nodes)
    {
        var drop = new List<(Node, Node)>();
        foreach (Node a in nodes)
            foreach (Node b in a.neighbours)
            {
                if (a.id >= b.id) continue;
                float ab = ((Vector2)(a.at - b.at)).sqrMagnitude;
                foreach (Node c in a.neighbours)
                    if (c != b && b.neighbours.Contains(c)
                        && ((Vector2)(a.at - c.at)).sqrMagnitude < ab && ((Vector2)(b.at - c.at)).sqrMagnitude < ab)
                    { drop.Add((a, b)); break; }
            }
        foreach ((Node a, Node b) in drop) { a.neighbours.Remove(b); b.neighbours.Remove(a); }
    }
    static void BuildPaths(Chain chain)
    {
        var used = new HashSet<ulong>();
        // An edge walk avoids exponential longest-path searches at junctions. Prefer an end,
        // then a junction, then the first loop vertex, always x/y sorted. Continue along the
        // nearest UNUSED edge (x/y tie); remaining branches become their own sub-paths.
        // Each edge is drawn once. Keeping these original paths makes a missing rock a cut,
        // rather than allowing a later nearest-neighbour search to paint across its hole.
        while (true)
        {
            Node start = null;
            for (int pass = 0; pass < 3 && start == null; pass++)
                foreach (Node node in chain.nodes)
                {
                    if ((pass == 0 && node.neighbours.Count != 1) || (pass == 1 && node.neighbours.Count == 2)) continue;
                    bool available = node.neighbours.Count == 0 && chain.paths.Count == 0;
                    foreach (Node other in node.neighbours) if (!used.Contains(Edge(node, other))) { available = true; break; }
                    if (available) { start = node; break; }
                }
            if (start == null) break;
            var path = new Path();
            path.nodes.Add(start);
            Node current = start;
            while (true)
            {
                Node next = null;
                float best = float.PositiveInfinity;
                foreach (Node other in current.neighbours)
                {
                    if (used.Contains(Edge(current, other))) continue;
                    float distance = ((Vector2)(current.at - other.at)).sqrMagnitude;
                    if (distance < best) { best = distance; next = other; }
                }
                if (next == null) break;
                used.Add(Edge(current, next));
                if (next == start) { path.closed = true; break; }
                path.nodes.Add(next);
                current = next;
            }
            chain.paths.Add(path);
        }
    }
    void Retire(Chain chain)
    {
        // Destroy is deferred: hide the owned root now so a rebuild cannot draw both generations.
        if (chain.root != null) { chain.root.SetActive(false); Destroy(chain.root); }
        chain.drawings.Clear();
    }
    void Repack(Chain chain)
    {
        Retire(chain);
        chain.root = new GameObject("Packed wall paper");
        chain.root.transform.SetParent(transform, false);
        chain.root.AddComponent<FrostIgnore2D>();
        chain.plans.Clear();
        treasure.Clear();
        Scene scene = chain.nodes.Count > 0 && chain.nodes[0].rock != null ? chain.nodes[0].rock.gameObject.scene : default;
        packScene = scene.handle;
        laneRocks.Clear();
        foreach (Node other in tracked)
            if (other.rock != null && other.active && other.rock.gameObject.scene == scene) laneRocks.Add(other.at);
        foreach (Treasure t in FindObjectsByType<Treasure>(FindObjectsSortMode.None))
        {
            if (t == null || t.gameObject.scene != scene) continue;
            Renderer r = t.GetComponentInChildren<Renderer>();
            treasure.Add((t.transform.position, r != null ? Mathf.Min(r.bounds.extents.x, r.bounds.extents.y) * 0.85f : 0.2f));
        }
        foreach (Path path in chain.paths)
        {
            int missing = -1;
            for (int i = 0; i < path.nodes.Count; i++) if (!path.nodes[i].active) { missing = i; break; }
            if (missing < 0) { Pack(chain, path.nodes, path.closed); continue; }
            // Rotate a broken loop to a missing vertex before splitting, retaining the surviving
            // run across the original loop seam. Reactivation rebuilds the same original path.
            var run = new List<Node>();
            for (int step = 0; step < path.nodes.Count; step++)
            {
                int index = path.closed ? (missing + 1 + step) % path.nodes.Count : step;
                Node node = path.nodes[index];
                if (node.active) run.Add(node);
                else if (run.Count > 0) { Pack(chain, run, false); run.Clear(); }
            }
            if (run.Count > 0) Pack(chain, run, false);
        }
        Settle(chain.plans);
        foreach (Plan plan in chain.plans)
            if (!plan.dropped) CreateDrawing(chain, plan.at, plan.diameter, plan.nearest, plan.covers);
    }

    // Stones are spaced along their path, so round a corner, or where walls meet (a T or an H), two can sit
    // closer in a straight line than along the wall and overlap. So before drawing, a stone that overlaps a
    // bigger one shrinks in place (never below what covers its own rock); one lying
    // almost wholly inside a bigger one is merged into it (which takes over its rocks). Treasure is kept
    // clear while packing (Room).
    // Art only: which rocks a stone hides changes, never a rock.
    const float MinDiameter = 0.44f;   // a 0.4 rock and a little paper round it
    // the treasure lying in this wall's scene when it was packed: where it is, and its size
    readonly List<(Vector2 at, float radius)> treasure = new List<(Vector2, float)>();
    // every rock of the wall's scene when it was packed, to measure the lane across from a stone
    readonly List<Vector2> laneRocks = new List<Vector2>();
    const float MinLane = 1.3f;   // a lane between walls always shows at least this much floor: room for a 1.1 cart
    // The widest stone that fits at a point of a wall running along `along` without narrowing the lane to the
    // wall across below MinLane (a maze's 1.5 lanes read as lanes, not as cracks between boulders). Rocks
    // across the lane sit to the side of the wall, not along it; both walls' stones may swell, so each gets half
    float LaneRoom(Vector2 at, Vector2 along)
    {
        Vector2 side = new Vector2(-along.y, along.x);
        float across = float.PositiveInfinity;
        foreach (Vector2 r in laneRocks)
        {
            Vector2 v = r - at;
            float s = Mathf.Abs(Vector2.Dot(v, side));
            if (s < 0.45f || Mathf.Abs(Vector2.Dot(v, along)) > 0.6f) continue;
            across = Mathf.Min(across, s);
        }
        // only a walkable lane counts: a pen's inside (narrower than a hero can walk) keeps its stones
        if (across < 1.6f) return float.PositiveInfinity;
        // a tight hall (a maze's 1.9 between wall centres) shows its walls at the rocks' own size, so a cart in
        // it is drawn touching stone only where it really is; wider spaces keep MinLane of floor
        return across - (across < 2.0f ? 1.5f : MinLane);   // centre to centre minus the floor to keep
    }
    // The widest stone that fits at a point without covering any treasure
    float Room(Vector2 at)
    {
        float room = float.PositiveInfinity;
        foreach (var t in treasure) room = Mathf.Min(room, 2f * (Vector2.Distance(at, t.at) - t.radius - 0.05f));
        return room;
    }
    void Settle(List<Plan> plans)
    {
        if (plans.Count == 0) return;
        // bigger stones first: they stay, the smaller ones give way
        var order = new List<Plan>(plans);
        order.Sort((a, b) => b.diameter != a.diameter ? b.diameter.CompareTo(a.diameter) : PositionHash(a.at).CompareTo(PositionHash(b.at)));
        var placed = new List<Plan>();
        foreach (Plan p in order)
        {
            for (int pass = 0; pass < 2 && !p.dropped; pass++)
                foreach (Plan q in placed)
                {
                    Vector2 away = (Vector2)(p.at - q.at);
                    float distance = away.magnitude;
                    float allowed = 2f * (distance - q.diameter * 0.5f) - Gap;
                    if (allowed >= p.diameter) continue;
                    if (distance + p.diameter * 0.5f <= q.diameter * 0.5f + 0.08f)
                    {
                        // nearly inside the bigger one: that stone takes over this one's rocks
                        foreach (Node n in p.covers) if (!q.covers.Contains(n)) q.covers.Add(n);
                        p.dropped = true;
                        break;
                    }
                    // never below what still covers its own rock (a little overlap is kept instead), never grown
                    float next = Mathf.Min(p.diameter, Mathf.Max(MinDiameter, allowed));
                    if (next >= p.diameter) continue;
                    p.diameter = next;   // shrinks in place, over its own rocks
                }
            if (!p.dropped) placed.Add(p);
        }
    }

    static uint PositionHash(Vector2 p)
    {
        unchecked
        {
            uint h = (uint)Mathf.RoundToInt(p.x * 1000f) * 73856093u ^
                (uint)Mathf.RoundToInt(p.y * 1000f) * 19349663u ^ 0x9e3779b9u;
            h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu;
            return h ^ (h >> 16);
        }
    }
    static float HashedDiameter(uint hash)
    {
        float t = ((hash >> 8) & 0xffffu) / 65535f;
        uint bucket = hash % 4u;
        if (bucket == 0u) return Mathf.Lerp(1.00f, 1.35f, t);
        return bucket < 3u ? Mathf.Lerp(0.60f, 0.95f, t) : Mathf.Lerp(FillerMinimum, 0.55f, t);
    }
    static Vector3 PointAt(List<Vector3> points, float[] arc, float distance)
    {
        for (int i = 1; i < points.Count; i++)
            if (distance <= arc[i])
                return Vector3.Lerp(points[i - 1], points[i], Mathf.InverseLerp(arc[i - 1], arc[i], distance));
        return points[points.Count - 1];
    }
    void Pack(Chain chain, List<Node> nodes, bool closed)
    {
        var points = new List<Vector3>();
        // A rock's old world width is its scale. Half-width end caps preserve endpoint coverage.
        // Do not extend junctions: their other paths already meet here. Cut endpoints get caps
        // too, leaving a real missing-rock gap. Isolated survivors get a single width-long path.
        if (nodes.Count == 1)
        {
            // Keep an isolated survivor aligned to its original wall, including vertical walls.
            Vector3 direction = nodes[0].neighbours.Count == 0 ? Vector3.right :
                (nodes[0].neighbours[0].at - nodes[0].at).normalized;
            points.Add(nodes[0].at - direction * nodes[0].width * 0.5f);
            points.Add(nodes[0].at + direction * nodes[0].width * 0.5f);
        }
        else
        {
            if (!closed && nodes[0].neighbours.Count <= 2)
                points.Add(nodes[0].at + (nodes[0].at - nodes[1].at).normalized * nodes[0].width * 0.5f);
            foreach (Node node in nodes) points.Add(node.at);
            if (closed) points.Add(nodes[0].at);
            else if (nodes[nodes.Count - 1].neighbours.Count <= 2)
                points.Add(nodes[nodes.Count - 1].at + (nodes[nodes.Count - 1].at - nodes[nodes.Count - 2].at).normalized * nodes[nodes.Count - 1].width * 0.5f);
        }
        var arc = new float[points.Count];
        for (int i = 1; i < points.Count; i++) arc[i] = arc[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        float length = arc[arc.Length - 1];
        if (length <= 0.00001f) return;
        float usable = closed ? Mathf.Max(0f, length - Gap) : length;
        // A wall that mostly lines a tight hall (a maze) gets one stone size all along it, its corners and ends
        // too: there the lane test cannot tell which way is across, and a boulder left at a corner sat under a cart
        float wallCap = float.PositiveInfinity;
        {
            var caps = new List<float>();
            int samples = 0;
            for (float s = 0.15f; s < length; s += 0.3f, samples++)
            {
                Vector2 dir = (Vector2)(PointAt(points, arc, Mathf.Min(length, s + 0.1f)) - PointAt(points, arc, Mathf.Max(0f, s - 0.1f)));
                if (dir.sqrMagnitude < 0.0001f) continue;
                float c = LaneRoom(PointAt(points, arc, s), dir.normalized);
                if (!float.IsPositiveInfinity(c)) caps.Add(c);
            }
            statSamples += samples;
            statCaps.AddRange(caps);
            if (samples > 0 && caps.Count * 2 >= samples)
            {
                caps.Sort();
                wallCap = Mathf.Max(FillerMinimum, caps[caps.Count / 4]);
            }
            // a short piece by a junction or a loop in a maze level (Levels 9-11) cannot tell its lanes apart
            // either: it takes the level's maze size instead of a boulder
            else if (mazeCap.TryGetValue(packScene, out float levelCap)) wallCap = levelCap;
        }
        var diameters = new List<float>();
        float cursor = 0f;
        while (cursor < usable)
        {
            float remaining = usable - cursor;
            if (remaining < FillerMinimum && diameters.Count > 0)
            {
                // Distribute the tail equally, capped at 1.45. Include the already reserved gap:
                // the last stone's far edge must meet the end (or leave exactly the loop seam).
                float tail = remaining + Gap;
                for (int pass = 0; pass < diameters.Count && tail > 0.000001f; pass++)
                {
                    int count = 0;
                    foreach (float d in diameters) if (d < Mathf.Min(1.45f, wallCap)) count++;
                    if (count == 0) break;
                    float share = tail / count;
                    for (int i = 0; i < diameters.Count; i++)
                    {
                        float grow = Mathf.Max(0f, Mathf.Min(share, Mathf.Min(1.45f, wallCap) - diameters[i]));
                        diameters[i] += grow; tail -= grow;
                    }
                }
                if (tail > 0.00001f)
                {
                    // Rare short paths cannot absorb a tail under the cap. Split the last
                    // diameter plus residue into two legal fillers instead of exceeding 1.45.
                    int last = diameters.Count - 1;
                    float total = diameters[last] + tail - Gap;
                    diameters[last] = total * 0.5f;
                    diameters.Add(total * 0.5f);
                }
                break;
            }
            float diameter = Mathf.Min(HashedDiameter(PositionHash(PointAt(points, arc, cursor))), remaining);
            // in a small pen a big stone would swell over the treasure inside: take a smaller one there (the
            // path then simply gets more stones, so the wall stays covered)
            float room = Room(PointAt(points, arc, Mathf.Min(usable, cursor + diameter * 0.5f)));
            if (room < diameter) diameter = Mathf.Min(remaining, Mathf.Max(FillerMinimum, room));
            // and in a narrow lane (a maze) a big stone would make the lane look like a crack: keep it slimmer
            Vector2 here = PointAt(points, arc, Mathf.Min(usable, cursor + diameter * 0.5f));
            Vector2 along = (Vector2)(PointAt(points, arc, Mathf.Min(length, cursor + diameter * 0.5f + 0.1f)) - PointAt(points, arc, Mathf.Max(0f, cursor + diameter * 0.5f - 0.1f)));
            if (along.sqrMagnitude > 0.0001f)
            {
                float lane = LaneRoom(here, along.normalized);
                if (lane < diameter) diameter = Mathf.Min(remaining, Mathf.Max(FillerMinimum, lane));
            }
            if (wallCap < diameter) diameter = Mathf.Min(remaining, wallCap);
            diameters.Add(diameter);
            cursor += diameter;
            if (cursor >= usable) break;
            // If only a gap remains, absorb it too; don't strand an unpainted terminal sliver.
            if (usable - cursor <= Gap)
            {
                float tail = usable - cursor;
                int last = diameters.Count - 1;
                diameters[last] += tail;
                break;
            }
            cursor += Gap;
        }
        // Cells halfway between original centres define which rocks each arc interval covers.
        // Adjacent cells share boundaries; closed-loop cells wrap across the seam.
        var centres = new float[nodes.Count];
        if (nodes.Count == 1) centres[0] = length * 0.5f;
        else
        {
            centres[0] = closed || nodes[0].neighbours.Count > 2 ? 0f : nodes[0].width * 0.5f;
            for (int i = 1; i < nodes.Count; i++) centres[i] = centres[i - 1] + Vector2.Distance(nodes[i - 1].at, nodes[i].at);
        }
        cursor = 0f;
        Vector3 previousAt = default;
        float previousRadius = -1f;
        foreach (float diameter in diameters)
        {
            float middle = cursor + diameter * 0.5f;
            // Spaced along the path, two stones round a corner sit closer in a straight line than along the
            // wall and overlap: nudge this one on along the wall until it clears the one before
            if (previousRadius >= 0f)
            {
                Vector3 at = PointAt(points, arc, middle);
                for (int step = 0; step < 60 && middle < length
                    && Vector2.Distance(at, previousAt) < previousRadius + diameter * 0.5f + Gap * 0.5f; step++)
                    at = PointAt(points, arc, middle += 0.02f);
                cursor = middle - diameter * 0.5f;
            }
            previousAt = PointAt(points, arc, middle);
            previousRadius = diameter * 0.5f;
            var covers = new List<Node>();
            Node nearest = nodes[0];
            float best = float.PositiveInfinity;
            for (int i = 0; i < nodes.Count; i++)
            {
                float delta = Mathf.Abs(centres[i] - middle);
                if (closed) delta = Mathf.Min(delta, length - delta);
                if (delta < best) { best = delta; nearest = nodes[i]; }
                float left = i == 0 ? (closed ? -(length - centres[nodes.Count - 1]) * 0.5f : 0f) : (centres[i - 1] + centres[i]) * 0.5f;
                float right = i == nodes.Count - 1 ? (closed ? (centres[i] + length) * 0.5f : length) : (centres[i] + centres[i + 1]) * 0.5f;
                bool covered = right >= cursor && left <= cursor + diameter;
                if (closed) covered |= right + length >= cursor && left + length <= cursor + diameter;
                if (covered && !covers.Contains(nodes[i])) covers.Add(nodes[i]);
            }
            if (covers.Count == 0) covers.Add(nearest);
            chain.plans.Add(new Plan { at = PointAt(points, arc, middle), diameter = diameter, nearest = nearest, covers = covers });
            cursor += diameter + Gap;
        }
    }
    void CreateDrawing(Chain chain, Vector3 at, float diameter, Node nearest, List<Node> covers)
    {
        covers.Sort(CompareNodes);
        uint hash = PositionHash(at);
        Sprite sprite = chunky[hash % (uint)chunky.Length];
        Color tint = new Color(0f, 0f, 0f, 1f);
        foreach (Node node in covers) { Color c = node.tint; tint.r += c.r; tint.g += c.g; tint.b += c.b; }
        tint.r /= covers.Count; tint.g /= covers.Count; tint.b /= covers.Count;
        var go = new GameObject("Wall stone");
        go.transform.SetParent(chain.root.transform, false);
        go.transform.position = at;
        float scale = diameter / sprite.bounds.size.x;
        go.transform.localScale = new Vector3(scale, scale, scale);
        var stone = go.AddComponent<SpriteRenderer>();
        stone.sprite = sprite; stone.color = tint; stone.flipX = (hash / 7u & 1u) == 1u;
        // Sorting/material follow the closest covered rock when a path crosses authored layers.
        stone.sharedMaterial = nearest.look.sharedMaterial;
        stone.sortingLayerID = nearest.look.sortingLayerID; stone.sortingOrder = nearest.look.sortingOrder - StoneBelow;
        var shadowObject = new GameObject("Wall stone shadow");
        shadowObject.transform.SetParent(chain.root.transform, false);
        shadowObject.transform.position = at + ShadowOffset;
        shadowObject.transform.localScale = go.transform.localScale;
        var shadow = shadowObject.AddComponent<SpriteRenderer>();
        shadow.sprite = sprite; shadow.flipX = stone.flipX;
        shadow.sharedMaterial = stone.sharedMaterial;
        shadow.color = new Color(0.12f, 0.08f, 0.06f, 0.55f);
        shadow.sortingLayerID = stone.sortingLayerID; shadow.sortingOrder = stone.sortingOrder - 1;
        chain.drawings.Add(new Drawing { stone = stone, shadow = shadow, frames = ArtLibrary.BoilFrames(sprite),
            seed = (int)(hash & 0xffu), covers = covers.ToArray(), normalTint = tint });
    }
    // The world-map hub (MapHub is added by LevelLoader at runtime, possibly after the first scan, so the
    // scene itself is the reliable sign).
    static bool IsHub(Rock rock) => MapHub.Active != null || rock.gameObject.scene.name == "world_map";

    static float NearestCentre(Rock rock, Rock[] rocks)
    {
        float nearestSquared = float.PositiveInfinity;
        foreach (Rock other in rocks)
        {
            if (other == rock || other.gameObject.scene != rock.gameObject.scene) continue;
            Vector2 delta = other.transform.position - rock.transform.position;
            nearestSquared = Mathf.Min(nearestSquared, delta.sqrMagnitude);
        }
        return Mathf.Sqrt(nearestSquared);
    }
    // Before any gameplay: each rock gets its real alpha back, so whatever gameplay copies from it (the
    // pieces it shatters into, a charge-smashed block) is visible. LateUpdate hides it again for drawing only.
    internal void Restore()
    {
        foreach (Node node in tracked)
        {
            if (!node.hidden || node.look == null) continue;
            node.hidden = false;
            Color c = node.look.color;
            if (c.a == 0f) { c.a = node.alpha; node.look.color = c; }
        }
    }

    internal static void RestoreNow() { if (instance != null) instance.Restore(); }

    void OnDisable() { Restore(); }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneUnloaded -= SceneUnloaded;
    }
}
