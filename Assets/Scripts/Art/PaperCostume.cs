using System.Collections.Generic;
using UnityEngine;

// Art: hero costumes (skins). A costume is the approved sketch's own felt pieces (hat, scarf, braid, blush,
// smile...), cut out of that sketch as one layer and laid on the hero's own drawing so the hero looks exactly
// like the sketch; the hero's own parts are never changed, so its eyes still blink and its skills still show.
//   - The layer's place was measured on the sketch against the plain hero's outline (tools: _claude_scratch
//     costumes/items.py), and here it is stretched onto the hero's visible outline (its sprites' tight shapes).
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
    // Where a piece sits on the hero's drawing: at = (-1..1, -1..1) across its outline box (left..right,
    // bottom..top, as the prefab faces); width / height = shares of the box's width and height
    public struct Piece
    {
        public string art; public Vector2 at; public float width, height;
        public Piece(string art, float x, float y, float width, float height)
        { this.art = art; at = new Vector2(x, y); this.width = width; this.height = height; }
    }

    public sealed class Costume
    {
        public string hero, id; public Piece[] pieces;
        public string[] hide = new string[0];   // the hero's own parts the sketch redraws (Elsa's happy eye, Mr. Hyde's smaller snout): made see-through
        public Costume(string hero, string id, params Piece[] pieces) { this.hero = hero; this.id = id; this.pieces = pieces; }
    }

    public const string Pig = "MrHyde", Cat = "Cat", Rhino = "Rhino", Penguin = "Penguin", Frog = "Frog", Squirrel = "Squirrel";

    public static readonly Costume[] All =
    {
        new Costume(Pig, "miner", new Piece("Costumes/Pig_Skin", 0f, -0.035f, 1.001f, 1.082f))
            { hide = new[] { "Snout", "NostrilL", "NostrilR" } },
        new Costume(Cat, "racer", new Piece("Costumes/Cat_Skin", 0.078f, -0.400f, 0.965f, 1.004f)),
        new Costume(Rhino, "viking", new Piece("Costumes/Rhino_Skin", 0.100f, -0.114f, 0.640f, 1.510f)),
        new Costume(Penguin, "snowday", new Piece("Costumes/Penguin_Skin", 0.285f, 0.632f, 0.663f, 0.745f))
            { hide = new[] { "Eye", "Gold Eye Ring", "Eye Catchlight" } },
    };

    const string Key = "Costume.";
    public static string WornKey(string hero) => Key + hero;   // the PlayerPrefs key Wear writes (the save slots copy it)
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
        DressAs(p.transform, hero, Worn(hero));
    }

    // Lay one costume on a hero's drawing (a playing hero, or a portrait copy whose scripts are gone).
    // The drawing must be awake (active), since only visible parts count towards its outline
    public static void DressAs(Transform root, string hero, string id)
    {
        if (root == null || hero == null || string.IsNullOrEmpty(id)) return;
        Costume costume = null;
        foreach (Costume c in All) if (c.hero == hero && c.id == id) { costume = c; break; }
        if (costume == null) return;

        Transform drawing = DrawingOf(root, hero);
        if (drawing.Find("Costume") != null) return;
        if (!Box(drawing, root, out Rect box, out int layer, out int top, out int bottom)) return;

        // Hidden by colour, never by enabled / forceRenderingOff (frost and hook scripts read those). Done before
        // PaperPuppet lists the parts, so its eye outputs keep the see-through colour as their truth
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (System.Array.IndexOf(costume.hide, r.name) >= 0) { Color c = r.color; c.a = 0f; r.color = c; }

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
            go.transform.localScale = new Vector3(piece.width * box.width / Mathf.Max(0.0001f, art.bounds.size.x),
                                                  piece.height * box.height / Mathf.Max(0.0001f, art.bounds.size.y), 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = art;
            r.sortingLayerID = layer;
            r.sortingOrder = top + 1 + n;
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
            if (r.sprite == null || !r.enabled || r.color.a < 0.05f || !r.gameObject.activeInHierarchy || Skip(r.transform, root)) continue;
            bool inDrawing = r.transform == drawing || r.transform.IsChildOf(drawing);
            if (r.sortingOrder > top) { top = r.sortingOrder; layer = r.sortingLayerID; }
            bottom = Mathf.Min(bottom, r.sortingOrder);
            if (!inDrawing || r.maskInteraction != SpriteMaskInteraction.None) continue;
            // the sprite's tight shape (its mesh follows the drawn pixels), not its padded rectangle
            Vector2[] shape = r.sprite.vertices;
            for (int i = 0; i < shape.Length; i++)
            {
                Vector3 corner = new Vector3(r.flipX ? -shape[i].x : shape[i].x, r.flipY ? -shape[i].y : shape[i].y, 0f);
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
