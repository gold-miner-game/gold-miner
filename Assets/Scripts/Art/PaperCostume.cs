using System.Collections.Generic;
using UnityEngine;

// Art: hero costumes. A costume is a few flat felt pieces (a hat, a scarf, a braid) laid on the hero's own
// drawing, in the same felt-and-stitch style; the hero's own parts are never changed.
//   - Only the hero you play wears one (PaperPuppet dresses each PlayerCharacter it finds), and only that
//     hero's pieces are ever loaded: other heroes' costumes stay on disk.
//   - Which costume a hero wears is the shop's to say: Wear(hero, id) / Worn(hero), kept in PlayerPrefs.
//     A change shows the next time the hero appears (the next scene), not on a hero already standing there.
//   - The pieces are children of the hero's drawing (Artwork, Frog Visuals, the squirrel's Head, else the
//     root) with no collider or body, so the root's flip, the frog's and penguin's turns and the puppet's
//     rock all carry them, and nothing in gameplay ever sees them.
//   - "-artcostume" on the command line (the art capture tool) dresses every hero in its first costume.
public static class PaperCostume
{
    // Where a piece sits on the hero's drawing: at = (-1..1, -1..1) across its box (left..right,
    // bottom..top, as the prefab faces); width = a share of the box's width; behind = under the hero
    public struct Piece
    {
        public string art; public Vector2 at; public float width, angle; public bool behind;
        public Piece(string art, float x, float y, float width, float angle = 0f, bool behind = false)
        { this.art = art; at = new Vector2(x, y); this.width = width; this.angle = angle; this.behind = behind; }
    }

    public sealed class Costume
    {
        public string hero, id; public Piece[] pieces;
        public Costume(string hero, string id, params Piece[] pieces) { this.hero = hero; this.id = id; this.pieces = pieces; }
    }

    public const string Pig = "MrHyde", Cat = "Cat", Rhino = "Rhino", Penguin = "Penguin", Frog = "Frog", Squirrel = "Squirrel";

    public static readonly Costume[] All =
    {
        new Costume(Pig, "miner",
            new Piece("Costumes/Pig_Helmet", 0f, 0.74f, 0.5f),
            new Piece("Costumes/Pig_Bandana", 0f, -0.8f, 0.6f)),
        new Costume(Cat, "racer",
            new Piece("Costumes/Cat_Goggles", 0f, 0.3f, 0.82f),
            new Piece("Costumes/Cat_Scarf", 0.12f, -1.12f, 0.62f)),
        new Costume(Rhino, "viking",
            new Piece("Costumes/Rhino_Helmet", 0.32f, 0.84f, 0.46f),
            new Piece("Costumes/Rhino_Braid", -0.15f, -1.0f, 0.17f)),
        new Costume(Penguin, "snowday",
            new Piece("Costumes/Penguin_Beanie", 0.1f, 0.88f, 0.62f)),
    };

    const string Key = "Costume.";
    static bool? testAll;
    static bool TestAll
    {
        get
        {
            if (testAll == null) testAll = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-artcostume") >= 0;
            return testAll.Value;
        }
    }

    // The costume this hero wears ("" for none)
    public static string Worn(string hero)
    {
        string first = "";
        foreach (Costume c in All) if (c.hero == hero) { first = c.id; break; }
        return PlayerPrefs.GetString(Key + hero, TestAll ? first : "");
    }

    // The shop's call: put this costume on the hero ("" takes it off); shows from the next scene
    public static void Wear(string hero, string id)
    {
        PlayerPrefs.SetString(Key + hero, id ?? "");
        PlayerPrefs.Save();
    }

    public static IEnumerable<Costume> For(string hero)
    {
        foreach (Costume c in All) if (c.hero == hero) yield return c;
    }

    public static string HeroOf(PlayerCharacter p)
    {
        if (p is MrHydeController) return Pig;
        if (p is CatController) return Cat;
        if (p is RhinoController) return Rhino;
        if (p is PenguinController) return Penguin;
        if (p is FrogController) return Frog;
        if (p is SquirrelController) return Squirrel;
        return null;
    }

    // Lay the worn costume on this hero, once. Call before anything lists the hero's parts (PaperPuppet.Scan)
    public static void Dress(PlayerCharacter p)
    {
        if (p == null) return;
        string hero = HeroOf(p);
        if (hero == null) return;
        string id = Worn(hero);
        if (string.IsNullOrEmpty(id)) return;
        Costume costume = null;
        foreach (Costume c in All) if (c.hero == hero && c.id == id) { costume = c; break; }
        if (costume == null) return;

        Transform drawing = DrawingOf(p.transform, hero);
        if (drawing.Find("Costume") != null) return;
        if (!Box(drawing, p.transform, out Rect box, out int layer, out int top, out int bottom)) return;

        var holder = new GameObject("Costume").transform;
        holder.SetParent(drawing, false);
        int n = 0;
        foreach (Piece piece in costume.pieces)
        {
            Sprite art = ArtLibrary.Get(piece.art);
            if (art == null) continue;
            var go = new GameObject("Costume " + n);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(box.center.x + piece.at.x * box.width * 0.5f,
                                                     box.center.y + piece.at.y * box.height * 0.5f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, piece.angle);
            float s = piece.width * box.width / Mathf.Max(0.0001f, art.bounds.size.x);
            go.transform.localScale = new Vector3(s, s, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = art;
            r.sortingLayerID = layer;
            r.sortingOrder = piece.behind ? bottom - 1 : top + 1 + n;
            n++;
        }
    }

    // The part of the hero the costume hangs on: what turns with it, and for the squirrel its head (not the tail)
    static Transform DrawingOf(Transform root, string hero)
    {
        Transform t = hero == Squirrel ? root.Find("Head") : null;
        if (t == null) t = root.Find("Artwork");
        if (t == null) t = root.Find("Frog Visuals");
        return t != null ? t : root;
    }

    // The hero's drawing box in the drawing's own space (tail, tongue, legs and eyes' shine left out),
    // and the sorting to sit over (or under) it
    static bool Box(Transform drawing, Transform root, out Rect box, out int layer, out int top, out int bottom)
    {
        bool any = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        layer = 0; top = int.MinValue; bottom = int.MaxValue;
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.sprite == null || Skip(r.transform, root)) continue;
            bool inDrawing = r.transform == drawing || r.transform.IsChildOf(drawing);
            if (r.sortingOrder > top) { top = r.sortingOrder; layer = r.sortingLayerID; }
            bottom = Mathf.Min(bottom, r.sortingOrder);
            if (!inDrawing || r.maskInteraction != SpriteMaskInteraction.None) continue;
            Bounds b = r.sprite.bounds;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                Vector2 at = drawing.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (!any) { min = max = at; any = true; }
                else { min = Vector2.Min(min, at); max = Vector2.Max(max, at); }
            }
        }
        box = new Rect(min, max - min);
        return any && box.width > 0f && box.height > 0f;
    }

    static bool Skip(Transform t, Transform root)
    {
        for (; t != null && t != root; t = t.parent)
        {
            string n = t.name;
            if (n.Contains("Tail") || n.Contains("Tongue") || n == "Catchlight" || n.Contains("Shield") || n.Contains("Bubble"))
                return true;
        }
        return false;
    }
}
