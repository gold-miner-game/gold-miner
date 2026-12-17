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
    public enum Role { Face, Hat, Swing, Eye, Visor, Tail, Puff, Plume, Shield, Rattle, Dangle }
    // face marks sit still; a hat hops from its brim; a swing hangs from its top;
    // an eye the sketch redraws steps aside when the hero is hurt, so its own flinching eye shows;
    // a visor (goggles) rides on the hat and slides down over the eyes in the skill.
    // Each skin's own effect, each turning about its pivot (PaperCostumeMotion says how they move):
    //   Tail    a tail wrapped round the hero, drawn on a mesh so it bends smoothly from its root (most at the tip):
    //           it curls now and then, bobs with the steps, curls up in the roll, springs up on a hit
    //   Puff    a breath puff: unseen until the hero snorts (every few seconds, every few beats in the skill), then drifts off
    //   Plume   a plume or feather on the hat: springs with the steps, flails on a hit, bends back in the skill
    //   Shield  a shield: comes up and grows to cover the hero while it braces (shieldTo, shieldGrow)
    //   Rattle  a plate on the head: clatters with the steps, shakes in the charge, flies off on a hit like a hat
    //   Dangle  a monocle: pops out on a hit and swings upside down from its chain, then pops back

    public struct Piece
    {
        public string art; public Vector2 at; public float width, height; public Role role;
        public Vector2 pivot;   // where a moving piece turns, as shares of its picture from its left / top (0.5, 0.5 by default)
        public Piece(string art, float x, float y, float width, float height, Role role = Role.Face, float pivotX = 0.5f, float pivotY = 0.5f)
        { this.art = art; at = new Vector2(x, y); this.width = width; this.height = height; this.role = role; pivot = new Vector2(pivotX, pivotY); }
    }

    public sealed class Costume
    {
        public string hero, id; public Piece[] pieces;
        public string[] hide = new string[0];   // the hero's own parts the sketch redraws (Elsa's happy eye, Mr. Hyde's smaller snout): made see-through
        public bool lamp;                       // a hat with a lamp that lights while the skill is on (glow + sparkle)
        public Vector2 glint = new Vector2(float.NaN, float.NaN);   // or just a sparkle here on the hat (shares of its size from its middle), while the skill is on
        public bool flap;                       // its hanging piece is tied cloth: it flutters from a fixed top edge
        public float glintSize;                 // the glint's width as a share of the hero's box (0: 0.75 of the hat's width, as the Viking's)
        public string follow;
        public string[] cut = new string[0];    // the hero's own parts the sketch redraws whose colour gameplay sets every frame (Hulk's horns): masked out, not see-through
        public bool redrawBody;                 // its Face pieces redraw the body (the tabby's stripes): the hero's own body is masked out (its colour,
                                                // shadow and the cooldown fill above it keep working) and the pieces take its place in the drawing order                   // its Eye piece is a mark on the hero's own eye (a sparkle): it rides on this part, looking where it looks
        public Vector2 glintAt = new Vector2(float.NaN, float.NaN);   // a glint at this point of the box (-1..1) instead of on the hat
        public bool tipHat;                     // the hat is raised and tipped while the hero braces (a gentleman's greeting)
        public Vector2 shieldTo;                // where a Shield piece's middle goes while bracing (-1..1 across the box)
        public float shieldGrow = 1.1f;         // and how much bigger it gets there
        public Vector2 snowFrom = new Vector2(float.NaN, float.NaN), snowTo;   // frost flakes drift down from this line (-1..1): now and then, and all through the skill
        public Costume(string hero, string id, params Piece[] pieces) { this.hero = hero; this.id = id; this.pieces = pieces; }
    }

    public const string Pig = "MrHyde", Cat = "Cat", Rhino = "Rhino", Penguin = "Penguin", Frog = "Frog", Squirrel = "Squirrel";

    public static readonly Costume[] All =
    {
        // cut from the approved sketches (_claude_scratch/costumes/items.py) and placed by matching each sketch to
        // the hero in game (calib.py); Mr. Hyde is centred exactly, as he and his sketch are symmetric
        new Costume(Pig, "miner",
            new Piece("Costumes/Pig_Face", 0f, -0.204f, 0.759f, 0.290f),
            new Piece("Costumes/Pig_Swing", 0f, -0.739f, 1.001f, 0.378f, Role.Swing),
            new Piece("Costumes/Pig_Hat", 0.003f, 0.789f, 0.383f, 0.258f, Role.Hat))
            { hide = new[] { "Snout", "NostrilL", "NostrilR" }, lamp = true, flap = true },
        new Costume(Cat, "racer",
            new Piece("Costumes/Cat_Face", 0.264f, -0.457f, 0.130f, 0.113f),
            new Piece("Costumes/Cat_Swing", 0.615f, -0.816f, 0.427f, 0.588f, Role.Swing),
            new Piece("Costumes/Cat_Hat", 0.054f, 0.148f, 0.942f, 0.251f, Role.Hat),
            new Piece("Costumes/Cat_Visor", 0.024f, 0.382f, 0.478f, 0.293f, Role.Visor))
            { flap = true },
        new Costume(Rhino, "viking",
            new Piece("Costumes/Rhino_Face", 0.550f, -0.204f, 0.190f, 0.153f),
            new Piece("Costumes/Rhino_Swing", -0.331f, -1.271f, 0.209f, 0.353f, Role.Swing),
            new Piece("Costumes/Rhino_Hat", 0.297f, 0.957f, 0.399f, 0.439f, Role.Hat))
            { glint = new Vector2(0.42f, 0.47f) },   // the horn's tip glints in the charge
        new Costume(Penguin, "snowday",
            new Piece("Costumes/Penguin_Face", 0.186f, 0.244f, 0.436f, 0.356f),
            new Piece("Costumes/Penguin_Eye", -0.198f, 0.355f, 0.180f, 0.110f, Role.Eye),
            new Piece("Costumes/Penguin_Hat", 0.329f, 0.926f, 0.618f, 0.451f, Role.Hat))
            { hide = new[] { "Eye", "Gold Eye Ring", "Eye Catchlight" } },
        // batch 2 (_claude_scratch/costumes/items_more.py + calib_more.py), pieces named <Hero>_<id>_<Role>
        new Costume(Rhino, "brawler",
            new Piece("Costumes/Rhino_brawler_Face", 0.473f, -0.197f, 0.140f, 0.119f),   // the blush
            new Piece("Costumes/Rhino_brawler_Puff", -1.002f, -0.510f, 0.171f, 0.204f, Role.Puff, 0.99f, 0.5f),   // his snort: only now and then, often in the charge
            new Piece("Costumes/Rhino_brawler_Plaster", -0.902f, 0.594f, 0.141f, 0.208f),   // the tape plaster, over his horn's tip as the sketch has it (the horn in game is a touch longer)
            new Piece("Costumes/Rhino_brawler_Hat", 0.352f, 0.539f, 0.663f, 0.346f, Role.Hat))
            { glint = new Vector2(-0.04f, 0.13f), glintSize = 0.25f },   // the headband's lightning bolt flashes in the charge
        new Costume(Penguin, "princess",
            new Piece("Costumes/Penguin_princess_Eye", -0.168f, 0.243f, 0.069f, 0.075f, Role.Eye),
            new Piece("Costumes/Penguin_princess_Face", -0.050f, -0.035f, 0.158f, 0.106f),   // the light-blue blush
            new Piece("Costumes/Penguin_princess_Scarf", 0.122f, -0.625f, 0.700f, 0.360f, Role.Swing),   // the snowflake scarf flutters as she walks and blows back with her breath
            new Piece("Costumes/Penguin_princess_Hat", 0.213f, 0.942f, 0.347f, 0.275f, Role.Hat))
            { hide = new[] { "Scarf Front", "Scarf End", "Scarf Fold" }, follow = "Eye", flap = true, glint = new Vector2(-0.2f, 0.35f), glintSize = 0.2f },   // her pale scarf replaces her own; the tiara's tall crystal glints with her breath
        new Costume(Pig, "knight",
            new Piece("Costumes/Pig_knight_Face", 0.061f, -0.609f, 0.205f, 0.052f),   // the frown
            new Piece("Costumes/Pig_knight_Shield", -0.699f, -0.648f, 0.449f, 0.410f, Role.Shield),   // the round shield: it grows over his whole body while he braces, his helmet peeking over
            new Piece("Costumes/Pig_knight_Hat", 0.048f, 0.634f, 0.958f, 0.423f, Role.Hat),
            new Piece("Costumes/Pig_knight_Plume", 0.179f, 1.028f, 0.202f, 0.128f, Role.Plume, 0.198f, 0.987f))   // the helmet's red plume springs from its base
            { shieldTo = new Vector2(0f, -0.06f), shieldGrow = 2.35f, glint = new Vector2(0.18f, 0.12f), glintSize = 0.25f },   // the helmet's steel catches the light while he braces
        new Costume(Cat, "storyteller",
            new Piece("Costumes/Cat_storyteller_Eye", 0.098f, -0.361f, 0.502f, 0.189f, Role.Eye),   // the sketch's own eyes, where its glasses frame them
            new Piece("Costumes/Cat_storyteller_Face", 0.083f, -0.382f, 0.732f, 0.408f),   // round gold glasses, lilac blush, pink nose
            new Piece("Costumes/Cat_storyteller_Hat", 0.459f, 0.452f, 0.441f, 0.334f, Role.Hat),   // the beret
            new Piece("Costumes/Cat_storyteller_Feather", -0.664f, 0.590f, 0.189f, 0.278f, Role.Plume, 0.727f, 0.992f))   // the quill tucked by her ear bends with each step
            { hide = new[] { "EyeL", "EyeR", "Catchlight" }, glint = new Vector2(0.1f, 0.12f), glintSize = 0.2f },   // the beret's gold star glints in the roll
        new Costume(Rhino, "tank",
            new Piece("Costumes/Rhino_tank_Eye", 0.324f, 0.204f, 0.191f, 0.229f, Role.Eye),   // the angry eye under its brow
            new Piece("Costumes/Rhino_tank_Face", -0.394f, 0.008f, 0.595f, 0.757f),   // red armour on both horns, the white tooth
            new Piece("Costumes/Rhino_tank_PlateL", -0.065f, 0.634f, 0.148f, 0.162f, Role.Rattle, 0.529f, 0.989f),   // the brass plates clatter with his steps
            new Piece("Costumes/Rhino_tank_PlateR", 0.434f, 0.667f, 0.161f, 0.164f, Role.Rattle, 0.465f, 0.989f))    // and fly off on a hit
            { hide = new[] { "Eye", "Eye Catchlight" }, cut = new[] { "Large Horn", "Small Horn" }, glintAt = new Vector2(-0.962f, 0.742f), glintSize = 0.3f },   // the armoured horn's tip glints in the charge
        new Costume(Cat, "tabby",
            new Piece("Costumes/Cat_tabby_Face", 0.019f, 0.095f, 0.999f, 1.125f),   // her whole striped felt (ears, star, open mouth), under her eyes
            new Piece("Costumes/Cat_tabby_Marks", 0.019f, 0.095f, 0.999f, 1.125f),   // her stripes, star and mouth again, over the cooldown's blue fill
            new Piece("Costumes/Cat_tabby_Tail", -0.369f, -0.652f, 0.607f, 0.378f, Role.Tail, 0.05f, 0.06f),   // the striped tail: wrapped round her at rest, out behind her when she walks, up when startled
            new Piece("Costumes/Cat_tabby_Eye", 0.253f, -0.213f, 0.447f, 0.199f, Role.Eye))   // the sketch's eyes, where its face has them
            { hide = new[] { "EarL", "EarR", "EyeL", "EyeR" }, redrawBody = true, glint = new Vector2(0.346f, 0.014f), glintSize = 0.2f },   // the gold star glints in the roll
        new Costume(Pig, "gentleman",
            new Piece("Costumes/Pig_gentleman_Body", 0.033f, 0.002f, 1.004f, 1.021f),   // his whole redrawn felt: two-tone face, ears, snout, tooth
            new Piece("Costumes/Pig_gentleman_Eye", 0.068f, 0.115f, 0.497f, 0.171f, Role.Eye),   // the round eye and the half-closed one
            new Piece("Costumes/Pig_gentleman_Face", -0.330f, 0.011f, 0.301f, 0.325f, Role.Dangle, 0.265f, 0.996f),   // the gold monocle on its chain: pops out on a hit
            new Piece("Costumes/Pig_gentleman_Hat", 0.756f, 0.797f, 0.348f, 0.296f, Role.Hat))
            { hide = new[] { "EarL", "EarR", "Snout", "NostrilL", "NostrilR", "EyeL", "EyeR" }, redrawBody = true, tipHat = true,
              glint = new Vector2(-1.27f, -0.93f), glintSize = 0.15f },   // the monocle flashes while he braces
        new Costume(Penguin, "icemage",
            new Piece("Costumes/Penguin_icemage_Body", -0.006f, -0.041f, 1.014f, 1.111f),   // her whole redrawn felt: the hood and its icicles, beak, collar
            new Piece("Costumes/Penguin_icemage_Eye", -0.213f, 0.274f, 0.165f, 0.155f, Role.Eye),   // the heavy-lidded eye
            new Piece("Costumes/Penguin_icemage_Face", 0.328f, -0.607f, 0.074f, 0.124f))   // the ice gem at the collar
            { hide = new[] { "White Bib", "Mouth Interior", "Orange Head Patch", "Lower Beak", "Upper Beak", "Blue Tongue",
                             "Gold Eye Ring", "Eye", "Eye Catchlight", "Scarf Front", "Scarf End", "Scarf Fold" }, redrawBody = true,
              glint = new Vector2(0.165f, -0.255f), glintSize = 0.18f,   // the gem flares with her breath
              snowFrom = new Vector2(-0.444f, 0.419f), snowTo = new Vector2(0.292f, 0.223f) },   // frost falls from her hood's icicles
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

    // "-artcostumeid <id>" (capture.ps1 -CostumeId): the art capture tool dresses the hero that has this costume in it
    static string testId;
    static string TestId
    {
        get
        {
            if (testId == null)
            {
                testId = "";
                string[] args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-artcostumeid");
                if (i >= 0 && i + 1 < args.Length) testId = args[i + 1];
            }
            return testId;
        }
    }

    // The costume this hero wears ("" for none)
    public static string Worn(string hero)
    {
        if (TestId.Length > 0) foreach (Costume c in All) if (c.hero == hero && c.id == TestId) return c.id;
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
    public static void DressAs(Transform root, string hero, string id) => DressAs(root, hero, id, false);

    // showcase: a shop's display copy, which performs the costume's moves on a loop with no player behind it
    public static void DressAs(Transform root, string hero, string id, bool showcase)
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
        var hidden = new System.Collections.Generic.List<SpriteRenderer>();
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (Hidden(r.transform, root, costume.hide)) { hidden.Add(r); Color c = r.color; c.a = 0f; r.color = c; }

        var holder = new GameObject("Costume").transform;
        holder.SetParent(drawing, false);
        Transform hat = null, swing = null, lamp = null, lampGlow = null;
        var eyeMarks = new System.Collections.Generic.List<SpriteRenderer>();
        Transform visor = null; Vector3 visorDrop = Vector3.zero;
        float hatHeight = 0f;
        int n = 0;
        var movers = new List<PaperCostumeMotion.Mover>();
        // a redrawn body: the hero's own body is cut away by a mask of its own shape (never by colour: gameplay
        // sets its colour every frame, and its shadow follows that colour), and the new body takes its place
        SpriteRenderer ownBody = null;
        if (costume.redrawBody)
        {
            PlayerCharacter pc = root.GetComponent<PlayerCharacter>();
            ownBody = pc != null && pc.body != null ? pc.body : null;
            if (ownBody == null)
                foreach (SpriteRenderer b in root.GetComponentsInChildren<SpriteRenderer>(true)) if (b.name == "Body") { ownBody = b; break; }
            if (ownBody == null) ownBody = root.GetComponent<SpriteRenderer>();   // a portrait copy of Mr. Hyde: his body is the root's own sprite
            CutOut(ownBody);
        }
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (System.Array.IndexOf(costume.cut, r.name) >= 0) CutOut(r);
        var bodyPieces = new System.Collections.Generic.List<SpriteRenderer>();
        bool hasHat = false;
        foreach (Piece piece in costume.pieces) if (piece.role == Role.Hat) hasHat = true;
        bool glintPlaced = false;
        foreach (Piece piece in costume.pieces)
        {
            Sprite art = ArtLibrary.Get(piece.art);
            if (art == null) continue;
            float w = piece.width * box.width, h = piece.height * box.height;
            Vector3 centre = new Vector3(box.center.x + piece.at.x * box.width * 0.5f, box.center.y + piece.at.y * box.height * 0.5f, 0f);
            // a moving piece hangs from a pivot: a hat from its brim, a swing from its top
            Transform pivot = holder;
            Vector3 local = centre;
            if (piece.role == Role.Hat || piece.role == Role.Swing)
            {
                float edge = piece.role == Role.Hat ? -h * 0.5f : h * 0.5f;
                pivot = new GameObject(piece.role == Role.Hat ? "Costume Hat" : "Costume Swing").transform;
                pivot.SetParent(holder, false);
                pivot.localPosition = centre + new Vector3(0f, edge, 0f);
                local = new Vector3(0f, -edge, 0f);
                if (piece.role == Role.Hat) { hat = pivot; hatHeight = h; } else swing = pivot;
            }
            if (piece.role == Role.Visor && hat != null)
            {
                // the goggles sit on the hat (they hop with it); in the skill they slide down over the eyes
                pivot = hat;
                local = centre - hat.localPosition;
                Vector3 eyes = Vector3.zero; int found = 0;
                foreach (SpriteRenderer e in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (e.name == "EyeL" || e.name == "EyeR") { eyes += drawing.InverseTransformPoint(e.bounds.center); found++; }
                if (found > 0) visorDrop = eyes / found - hat.localPosition - local;
            }
            bool moves = piece.role >= Role.Tail;
            if (moves)
            {
                // a skin's own moving piece turns about its pivot; a plume rides on the hat (it hops with it)
                Vector3 at = centre + new Vector3((piece.pivot.x - 0.5f) * w, (0.5f - piece.pivot.y) * h, 0f);
                Transform parent = piece.role == Role.Plume && hat != null ? hat : holder;
                pivot = new GameObject("Costume " + piece.role).transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = at - (parent == hat ? hat.localPosition : Vector3.zero);
                local = centre - at;
                Vector3 shift = Vector3.zero;
                if (piece.role == Role.Shield)
                    shift = new Vector3(box.center.x + costume.shieldTo.x * box.width * 0.5f, box.center.y + costume.shieldTo.y * box.height * 0.5f, 0f) - centre;
                movers.Add(new PaperCostumeMotion.Mover { t = pivot, role = piece.role, rest = pivot.localPosition, shift = shift, size = h, width = w, index = movers.Count, grow = costume.shieldGrow });
            }
            if (piece.role == Role.Tail)
            {
                // a tail is felt laid along a line that can take any pose (wrapped round her, out behind, up): the
                // straight felt picture stretched along its middle line (PaperCostumeMotion poses it)
                var felt = new GameObject("Costume " + n);
                felt.transform.SetParent(pivot, false);
                felt.transform.localPosition = local;
                SpriteRenderer like = ownBody != null ? ownBody : root.GetComponentInChildren<SpriteRenderer>(true);
                int points = TailSpine.Length / 2;
                Mesh mesh = SpineMesh(felt, art, points - 1, layer, top + 1 + n, like != null ? like.sharedMaterial : null, out MeshRenderer fr);
                PaperCostumeMotion.Mover tm = movers[movers.Count - 1];
                tm.mesh = mesh; tm.felt = fr;
                tm.front = top + 1 + n;
                tm.back = (bodyPieces.Count > 0 ? bodyPieces[0].sortingOrder : ownBody != null ? ownBody.sortingOrder : top) - 1;
                tm.spine = new Vector2[points];
                for (int i = 0; i < points; i++)
                    tm.spine[i] = new Vector2(-w * 0.5f + TailSpine[2 * i] * w, h * 0.5f - TailSpine[2 * i + 1] * h);
                tm.halfWidth = h * TailHalfWidth;
                tm.behindRoot = tm.spine[0] + new Vector2(0.13f * w, -0.12f * h);   // her back, low: where the tail leaves her when it is out
                PaperCostumeMotion.LayTail(tm);
                n++;
                continue;
            }
            var go = new GameObject("Costume " + n);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(w / Mathf.Max(0.0001f, art.bounds.size.x), h / Mathf.Max(0.0001f, art.bounds.size.y), 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = art;
            r.sortingLayerID = layer;
            bool newBody = ownBody != null && piece.role == Role.Face && bodyPieces.Count == 0;   // the first face piece is the body; later ones sit on top
            r.sortingOrder = newBody ? ownBody.sortingOrder : top + 1 + n;   // a new body draws where the old one did: under the cooldown fill, ears and eyes
            if (moves) movers[movers.Count - 1].r = r;
            if (piece.role == Role.Puff) { Color pc = r.color; pc.a = 0f; r.color = pc; }   // unseen until a snort
            if (newBody) bodyPieces.Add(r);
            n++;
            if (piece.role == Role.Eye) eyeMarks.Add(r);
            if (piece.role == Role.Eye && !string.IsNullOrEmpty(costume.follow))
                foreach (SpriteRenderer own in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (own.name == costume.follow) { go.transform.SetParent(own.transform, true); break; }
            if (piece.role == Role.Visor) visor = go.transform;
            bool glints = !float.IsNaN(costume.glint.x);
            // the glint rides on the hat, or with no hat on the first face piece (the tabby's star)
            bool glintHere = piece.role == Role.Hat || (glints && !hasHat && piece.role == Role.Face && !glintPlaced);
            if (glintHere && (costume.lamp || glints) && ArtLibrary.Get("Fx/Sparkle") != null)
            {
                // the lamp: a warm glow behind a paper sparkle, at the helmet's lamp, hidden until the skill lights it.
                // A glint: the sparkle alone, smaller, at its spot on the hat
                Vector3 at = glints ? local + new Vector3(costume.glint.x * w, costume.glint.y * h, 0f) : local + new Vector3(0f, -h * 0.05f, 0f);
                Sprite pool = glints ? null : ArtLibrary.Get("Fx/LampPool");
                if (pool != null)
                {
                    var halo = new GameObject("Costume Lamp Glow");
                    halo.transform.SetParent(pivot, false);
                    halo.transform.localPosition = at;
                    float hs = w * 2.8f / Mathf.Max(0.0001f, pool.bounds.size.x);
                    halo.transform.localScale = new Vector3(hs, hs, 1f);
                    var hr = halo.AddComponent<SpriteRenderer>();
                    hr.sprite = pool; hr.sortingLayerID = layer; hr.sortingOrder = top + 1 + n++;
                    hr.color = new Color(1f, 0.85f, 0.3f, 0f);
                    lampGlow = halo.transform;
                }
                Sprite star = ArtLibrary.Get("Fx/Sparkle");
                var glow = new GameObject("Costume Lamp");
                glow.transform.SetParent(pivot, false);
                glow.transform.localPosition = at;
                float gs = (glints && costume.glintSize > 0f ? costume.glintSize * box.width : w * (glints ? 0.75f : 1.9f)) / Mathf.Max(0.0001f, star.bounds.size.x);
                glow.transform.localScale = new Vector3(gs, gs, 1f);
                var g = glow.AddComponent<SpriteRenderer>();
                g.sprite = star; g.sortingLayerID = layer; g.sortingOrder = top + 1 + n++;
                g.color = new Color(1f, 1f, 0.82f, 0f);
                lamp = glow.transform;
                glintPlaced = true;
            }
        }
        Sprite sparkle = ArtLibrary.Get("Fx/Sparkle");
        if (lamp == null && !float.IsNaN(costume.glintAt.x) && sparkle != null)
        {
            // a glint at a point of the box (the tank's armoured horn tip, which has no hat to ride on)
            var glow = new GameObject("Costume Lamp");
            glow.transform.SetParent(holder, false);
            glow.transform.localPosition = new Vector3(box.center.x + costume.glintAt.x * box.width * 0.5f, box.center.y + costume.glintAt.y * box.height * 0.5f, 0f);
            float gs = Mathf.Max(0.05f, costume.glintSize) * box.width / Mathf.Max(0.0001f, sparkle.bounds.size.x);
            glow.transform.localScale = new Vector3(gs, gs, 1f);
            var g = glow.AddComponent<SpriteRenderer>();
            g.sprite = sparkle; g.sortingLayerID = layer; g.sortingOrder = top + 1 + n++;
            g.color = new Color(1f, 1f, 0.82f, 0f);
            lamp = glow.transform;
        }
        // frost flakes (the ice mage's hood): a few paper sparkles, pale blue, that drift down from the icicles
        var flakes = new List<SpriteRenderer>();
        if (!float.IsNaN(costume.snowFrom.x) && sparkle != null)
            for (int i = 0; i < 5; i++)
            {
                var f = new GameObject("Costume Frost " + i);
                f.transform.SetParent(holder, false);
                float fs = box.width * 0.2f / Mathf.Max(0.0001f, sparkle.bounds.size.x);
                f.transform.localScale = new Vector3(fs, fs, 1f);
                var fr = f.AddComponent<SpriteRenderer>();
                fr.sprite = sparkle; fr.sortingLayerID = layer; fr.sortingOrder = top + 1 + n++;
                fr.color = new Color(0.35f, 0.68f, 1f, 0f);   // a deep ice blue: it reads on her cream face and on the dark
                flakes.Add(fr);
            }
        // only a playing hero performs (a shop card's copy stands still)
        PlayerCharacter player = root.GetComponent<PlayerCharacter>();
        if ((player != null || showcase) && (hat != null || swing != null || eyeMarks.Count > 0 || lamp != null || bodyPieces.Count > 0 || movers.Count > 0 || flakes.Count > 0))
        {
            var motion = holder.gameObject.AddComponent<PaperCostumeMotion>();
            if (bodyPieces.Count > 0) { motion.tintFrom = ownBody; motion.tintTo = bodyPieces.ToArray(); }
            motion.hat = hat; motion.swing = swing; motion.lamp = lamp; motion.lampGlow = lampGlow; motion.flap = costume.flap; motion.hatHeight = hatHeight; motion.hero = hero;
            if (eyeMarks.Count > 0)
            {
                // only the hero's own eye parts come back when hurt (a hidden scarf stays hidden)
                motion.eyeMarks = eyeMarks.ToArray();
                // (an eye may be a group of plain-named pieces: Hulk's Eye is Middle + Left Cap + Right Cap)
                motion.ownEyes = hidden.FindAll(r => IsEyePart(r.transform, root)).ToArray();
                // the cat's tired eyes (after a roll) are a cue the player reads: a redrawn eye steps aside for them
                var tired = new System.Collections.Generic.List<GameObject>();
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("TiredEye")) tired.Add(t.gameObject);
                motion.tiredEyes = tired.ToArray();
            }
            if (visor != null) { motion.visor = visor; motion.visorDrop = visorDrop; }
            motion.movers = movers.ToArray();
            motion.tipHat = costume.tipHat;
            if (flakes.Count > 0)
            {
                motion.flakes = flakes.ToArray();
                motion.snowFrom = new Vector3(box.center.x + costume.snowFrom.x * box.width * 0.5f, box.center.y + costume.snowFrom.y * box.height * 0.5f, 0f);
                motion.snowTo = new Vector3(box.center.x + costume.snowTo.x * box.width * 0.5f, box.center.y + costume.snowTo.y * box.height * 0.5f, 0f);
                motion.snowFall = box.height * 0.45f;
            }
            motion.showcase = showcase;
            motion.Init(player, drawing, box.width);
        }
    }

    // The part of the hero the costume hangs on: what turns or spins with it, and for the squirrel its head (not the tail)
    static Transform DrawingOf(Transform root, string hero)
    {
        Transform t = hero == Squirrel ? root.Find("Head") : null;
        if (t == null) t = root.Find("Cat Roll Visuals");   // the cat's spinning pivot: the costume rolls with her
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

    // Hide a hero part by a mask of its own shape (its colour, set by gameplay, and its shadow keep working)
    static void CutOut(SpriteRenderer part)
    {
        if (part == null || part.sprite == null || part.transform.Find("Costume Mask") != null) return;
        var cut = new GameObject("Costume Mask");
        cut.transform.SetParent(part.transform, false);
        var mask = cut.AddComponent<SpriteMask>();
        mask.sprite = part.sprite;
        mask.isCustomRangeActive = true;   // cuts this part's sorting order only
        mask.frontSortingLayerID = mask.backSortingLayerID = part.sortingLayerID;
        mask.frontSortingOrder = part.sortingOrder;
        mask.backSortingOrder = part.sortingOrder - 1;
        part.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
    }

    // the tabby's tail: its middle line from root to tip as fractions of its old curved picture (x right, y down), and
    // half its felt's width as a share of that picture's height. The felt itself is drawn straight
    // (Costumes/Cat_tabby_Tail, root at the left) and laid along this line, so at rest it is the sketch's tail
    static readonly float[] TailSpine = {
        0.0264f, -0.1559f, 0.0238f, -0.0964f, 0.0211f, -0.0369f, 0.0189f, 0.0226f, 0.0185f, 0.0823f, 0.0201f, 0.1420f,
        0.0239f, 0.2011f, 0.0300f, 0.2595f, 0.0385f, 0.3164f, 0.0493f, 0.3716f, 0.0623f, 0.4245f, 0.0776f, 0.4748f,
        0.0949f, 0.5219f, 0.1141f, 0.5658f, 0.1349f, 0.6061f, 0.1572f, 0.6429f, 0.1806f, 0.6760f, 0.2051f, 0.7057f,
        0.2305f, 0.7320f, 0.2565f, 0.7553f, 0.2830f, 0.7758f, 0.3100f, 0.7936f, 0.3372f, 0.8090f, 0.3648f, 0.8223f,
        0.3925f, 0.8335f, 0.4204f, 0.8429f, 0.4484f, 0.8506f, 0.4765f, 0.8567f, 0.5046f, 0.8613f, 0.5328f, 0.8643f,
        0.5610f, 0.8659f, 0.5893f, 0.8661f, 0.6175f, 0.8649f, 0.6457f, 0.8624f, 0.6739f, 0.8585f, 0.7020f, 0.8534f,
        0.7301f, 0.8470f, 0.7581f, 0.8394f, 0.7860f, 0.8306f, 0.8139f, 0.8206f, 0.8416f, 0.8094f, 0.8692f, 0.7969f,
        0.8967f, 0.7833f, 0.9241f, 0.7685f, 0.9513f, 0.7525f, 0.9783f, 0.7352f, 1.0051f, 0.7167f, 1.0319f, 0.6979f,
        1.0587f, 0.6791f };
    const float TailHalfWidth = 24.5f / 147f;

    // a straight picture on a strip mesh (`segments` along, 2 across), drawn like a sprite in the same sorting order, so
    // it can be laid along any line (a tail). Its points are set by PaperCostumeMotion.LayTail
    static Mesh SpineMesh(GameObject go, Sprite art, int segments, int layer, int order, Material like, out MeshRenderer mr)
    {
        Rect tr = art.textureRect; Texture2D tex = art.texture;
        var verts = new Vector3[(segments + 1) * 3];
        var uv = new Vector2[verts.Length];
        var colors = new Color[verts.Length];
        for (int i = 0; i <= segments; i++)
            for (int j = 0; j < 3; j++)
            {
                int k = i * 3 + j;
                uv[k] = new Vector2((tr.x + tr.width * i / segments) / tex.width, (tr.y + tr.height * j * 0.5f) / tex.height);
                colors[k] = Color.white;
            }
        var tris = new int[segments * 2 * 6];
        for (int i = 0, t = 0; i < segments; i++)
            for (int j = 0; j < 2; j++)
            {
                int a = i * 3 + j, b = a + 1, c = a + 3, d = c + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
        var mesh = new Mesh { name = "Costume felt" };
        mesh.vertices = verts; mesh.uv = uv; mesh.colors = colors; mesh.triangles = tris;
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        mr = go.AddComponent<MeshRenderer>();
        if (like != null) mr.sharedMaterial = like;
        mr.sortingLayerID = layer; mr.sortingOrder = order;
        var block = new MaterialPropertyBlock();
        block.SetTexture("_MainTex", tex);
        mr.SetPropertyBlock(block);
        return mesh;
    }

    // an eye, or a piece of one
    static bool IsEyePart(Transform t, Transform root)
    {
        for (; t != null && t != root; t = t.parent) if (t.name.Contains("Eye") || t.name == "Catchlight") return true;
        return false;
    }

    // a part the costume redraws, or a piece of one (Elsa's scarf is drawn by its caps and middle)
    static bool Hidden(Transform t, Transform root, string[] hide)
    {
        for (; t != null && t != root; t = t.parent) if (System.Array.IndexOf(hide, t.name) >= 0) return true;
        return false;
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
