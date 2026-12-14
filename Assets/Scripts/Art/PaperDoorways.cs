using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: a walk-in cave reads as a way in. Where a stone wall has a doorway into a cave that holds treasure
// (Level 5 "Slit Caves": cave 1, the island's two niches, the vault), the doorway is dressed like the
// Mine landmark's entrance: a short mine-cart track runs in through it (Props/Rail), a timber post stands
// at each side of the opening (Props/Plank), and a lantern hangs at one side (Props/Lantern, with its warm
// pool). Art only: no colliders, nothing is moved, the pieces draw on the floor or just over the stones.
//
// A doorway is found from the rocks, so it follows the level designer's layout: a wall end, and another
// rock across a walkable gap (0.9 - 2.8 units) with no rock between them, where some treasure behind the
// gap is enclosed by that cave's own walls (a small stand-alone set, within 2.6 units): every way out of it
// runs into them except through that gap. Sealed pens (Level 2 "Hold the Line"), plain gaps between walls
// and a maze's dead ends and alcoves (they open onto a narrow hall, not open floor; Level 8 "Maze") are left alone.
public class PaperDoorways : MonoBehaviour
{
    const float Reach = 0.48f;          // rocks this close are one wall (PaperRocks' packing reach)
    const float RockRadius = 0.27f;     // what a ray treats as stone round a rock centre
    const float MinGap = 0.9f, MaxGap = 2.8f;
    const int MaxCaveRocks = 80;        // a cave is a small set of walls of its own (Slit Caves' biggest is about 60)
    static readonly Color TrackTint = new Color(0.72f, 0.67f, 0.6f, 0.9f);

    static PaperDoorways instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Doorways");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperDoorways>();
        SceneManager.sceneLoaded += (s, m) => { if (instance != null && m == LoadSceneMode.Single) instance.StartCoroutine(instance.Dress(s)); };
        instance.StartCoroutine(instance.Dress(SceneManager.GetActiveScene()));
    }

    struct Door { public Vector2 a, b, inward; public int order, layer; }

    IEnumerator Dress(Scene scene)
    {
        yield return new WaitForSeconds(0.6f);   // levels spawn their pieces after loading
        if (!scene.IsValid() || !scene.isLoaded || scene.name == "world_map" || MapHub.Active != null) yield break;

        var rocks = new List<Rock>();
        foreach (Rock r in FindObjectsByType<Rock>(FindObjectsSortMode.None))
            if (r != null && r.gameObject.scene == scene && r.isWall && r.GetComponent<MapRockDamage>() == null) rocks.Add(r);
        var treasure = new List<Vector2>();
        foreach (Treasure t in FindObjectsByType<Treasure>(FindObjectsSortMode.None))
            if (t != null && t.gameObject.scene == scene) treasure.Add(t.transform.position);
        if (rocks.Count < 3 || treasure.Count == 0) yield break;

        List<Door> doors = Find(rocks, treasure);
        if (doors.Count == 0) yield break;
        var root = new GameObject("Doorways");
        SceneManager.MoveGameObjectToScene(root, scene);
        foreach (Door d in doors) Build(root.transform, d);
    }

    // --- finding the doorways ----------------------------------------------------------------------
    static List<Door> Find(List<Rock> rocks, List<Vector2> treasure)
    {
        int n = rocks.Count;
        var at = new Vector2[n];
        for (int i = 0; i < n; i++) at[i] = rocks[i].transform.position;
        var near = new List<int>[n];
        for (int i = 0; i < n; i++) near[i] = new List<int>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if ((at[i] - at[j]).sqrMagnitude < Reach * Reach) { near[i].Add(j); near[j].Add(i); }
        // a triangle's long side is not a wall link (as PaperRocks packs it), so a wall's last rock is an end
        var drop = new List<(int, int)>();
        for (int a = 0; a < n; a++)
            foreach (int b in near[a])
            {
                if (a >= b) continue;
                float ab = (at[a] - at[b]).sqrMagnitude;
                foreach (int c in near[a])
                    if (c != b && near[b].Contains(c) && (at[a] - at[c]).sqrMagnitude < ab && (at[b] - at[c]).sqrMagnitude < ab)
                    { drop.Add((a, b)); break; }
            }
        foreach ((int a, int b) in drop) { near[a].Remove(b); near[b].Remove(a); }
        // the walls (connected rocks), and how many rocks each has: a cave is a small stand-alone set of
        // walls; a maze's walls are one big net, and its dead ends are not caves
        var comp = new int[n];
        var compSize = new List<int>();
        for (int i = 0; i < n; i++) comp[i] = -1;
        for (int i = 0; i < n; i++)
        {
            if (comp[i] >= 0) continue;
            int id = compSize.Count, size = 0;
            var stack = new Stack<int>();
            stack.Push(i); comp[i] = id;
            while (stack.Count > 0)
            {
                int k = stack.Pop(); size++;
                foreach (int m in near[k]) if (comp[m] < 0) { comp[m] = id; stack.Push(m); }
            }
            compSize.Add(size);
        }

        var doors = new List<Door>();
        for (int e = 0; e < n; e++)
        {
            if (near[e].Count != 1 || compSize[comp[e]] > MaxCaveRocks) continue;
            Vector2 outward = (at[e] - at[near[e][0]]).normalized;
            // partners across a walkable gap, nearest first; the first that opens into an enclosed cave wins
            var partners = new List<int>();
            for (int p = 0; p < n; p++)
            {
                if (p == e || near[e].Contains(p)) continue;
                Vector2 gap = at[p] - at[e];
                float length = gap.magnitude;
                if (length < MinGap || length > MaxGap || Vector2.Dot(gap, outward) < -0.25f * length) continue;
                if (Blocked(at, e, p)) continue;
                partners.Add(p);
            }
            partners.Sort((x, y) => (at[x] - at[e]).sqrMagnitude.CompareTo((at[y] - at[e]).sqrMagnitude));
            foreach (int p in partners)
            {
                Vector2 mid = (at[e] + at[p]) * 0.5f;
                bool dup = false;
                foreach (Door d in doors) if (((d.a + d.b) * 0.5f - mid).sqrMagnitude < 0.25f) { dup = true; break; }
                if (dup) break;
                Vector2 u = (at[p] - at[e]).normalized, normal = new Vector2(-u.y, u.x);
                Vector2? inward = null;
                foreach (Vector2 t in treasure)
                {
                    float side = Vector2.Dot(t - mid, normal);
                    if ((t - mid).sqrMagnitude > 9f || Mathf.Abs(side) < 0.2f) continue;
                    if (Enclosed(t, at, comp, comp[e], at[e], at[p])) { inward = side > 0f ? normal : -normal; break; }
                }
                if (inward == null || !OpenOutside(mid, -inward.Value, at)) continue;
                SpriteRenderer look = rocks[e].GetComponent<SpriteRenderer>();
                doors.Add(new Door { a = at[e], b = at[p], inward = inward.Value,
                    order = look != null ? look.sortingOrder : 0, layer = look != null ? look.sortingLayerID : 0 });
                break;
            }
        }
        return doors;
    }

    // another rock sits in the gap between rocks e and p
    static bool Blocked(Vector2[] at, int e, int p)
    {
        Vector2 a = at[e], b = at[p], ab = b - a;
        float l2 = ab.sqrMagnitude;
        for (int i = 0; i < at.Length; i++)
        {
            if (i == e || i == p) continue;
            float t = Vector2.Dot(at[i] - a, ab) / l2;
            if (t <= 0.08f || t >= 0.92f) continue;
            if ((a + ab * t - at[i]).sqrMagnitude < 0.3f * 0.3f) return true;
        }
        return false;
    }

    // Treasure at t is inside a cave whose only way out is the gap a-b: rays from it run into stone,
    // except those that leave through the gap
    static bool Enclosed(Vector2 t, Vector2[] at, int[] comp, int cave, Vector2 a, Vector2 b)
    {
        const int Rays = 32;
        const float Far = 2.6f, Step = 0.06f;
        int throughDoor = 0, open = 0;
        for (int r = 0; r < Rays; r++)
        {
            float ang = r * Mathf.PI * 2f / Rays;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            bool done = false;
            for (float s = Step; s <= Far && !done; s += Step)
            {
                Vector2 p = t + dir * s, q = t + dir * (s - Step);
                if (Crosses(q, p, a, b)) { throughDoor++; done = true; break; }
                for (int c = 0; c < at.Length && !done; c++)
                    if ((p - at[c]).sqrMagnitude < RockRadius * RockRadius) { if (comp[c] != cave) open++; done = true; }
            }
            if (!done) open++;
        }
        return throughDoor > 0 && open <= 1;
    }

    // A cave's doorway opens onto open floor; a maze's alcove opens onto a narrow hall with a wall across.
    // Most rays fanning out from the doorway (within 60 degrees of straight out) must run 2.4 units clear
    static bool OpenOutside(Vector2 mid, Vector2 outward, Vector2[] at)
    {
        const int Rays = 13;
        const float Far = 2.4f, Step = 0.08f;
        float baseAngle = Mathf.Atan2(outward.y, outward.x);
        int clear = 0;
        for (int r = 0; r < Rays; r++)
        {
            float ang = baseAngle + Mathf.Lerp(-60f, 60f, r / (Rays - 1f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            bool hit = false;
            for (float s = 0.3f; s <= Far && !hit; s += Step)
            {
                Vector2 p = mid + dir * s;
                foreach (Vector2 c in at) if ((p - c).sqrMagnitude < RockRadius * RockRadius) { hit = true; break; }
            }
            if (!hit) clear++;
        }
        return clear >= Rays * 0.7f;
    }

    static bool Crosses(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
    {
        float Cross(Vector2 o, Vector2 x, Vector2 y) => (x.x - o.x) * (y.y - o.y) - (x.y - o.y) * (y.x - o.x);
        float d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
        return d1 * d2 < 0f && d3 * d4 < 0f;
    }

    // --- dressing one doorway ----------------------------------------------------------------------
    static void Build(Transform root, Door d)
    {
        Vector2 mid = (d.a + d.b) * 0.5f, u = (d.b - d.a).normalized, n = d.inward;
        float inAngle = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg;

        // a short mine-cart track running in through the doorway, from just outside to just inside
        Sprite rail = ArtLibrary.Get("Props/Rail");
        if (rail != null)
        {
            const float Gauge = 0.62f;
            float tile = Gauge / Mathf.Max(0.01f, rail.bounds.size.x) * rail.bounds.size.y;
            for (float s = -0.7f; s <= 0.3f; s += tile * 0.98f)
                Piece(root, rail, mid + n * s, Gauge / rail.bounds.size.x, inAngle - 90f, TrackTint, short.MinValue + 3, 0);
        }

        // timber posts at both sides of the opening, lying along the way in, over the stones
        Sprite plank = ArtLibrary.Get("Props/Plank");
        if (plank != null)
        {
            float scale = 0.6f / Mathf.Max(0.01f, plank.bounds.size.x);
            Piece(root, plank, d.a + u * 0.14f, scale, inAngle, Color.white, d.order - 1, d.layer);
            Piece(root, plank, d.b - u * 0.14f, scale, inAngle + 180f, Color.white, d.order - 1, d.layer);
        }

        // a lantern hung at one side, just outside, lighting the way in
        Sprite lantern = ArtLibrary.Get("Props/Lantern");
        if (lantern != null)
        {
            SpriteRenderer lamp = Piece(root, lantern, d.a - n * 0.32f - u * 0.18f, 0.42f / Mathf.Max(0.01f, lantern.bounds.size.y), 0f, Color.white, d.order - 1, d.layer);
            PaperLamps.Lantern(lamp.transform);
        }
    }

    static SpriteRenderer Piece(Transform root, Sprite art, Vector2 at, float scale, float angle, Color tint, int order, int layer)
    {
        var go = new GameObject(art.name);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, angle));
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;
        sr.color = tint;
        if (layer != 0) sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }
}
