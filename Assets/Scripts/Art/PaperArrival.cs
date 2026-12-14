using UnityEngine;
using UnityEngine.SceneManagement;

// Art: an enemy's arrival, its first second on stage, like the miner cats' hatch and the Bandits' burst.
// Each kind arrives its own way, in held stop-motion poses (7 poses, under a second at 8 a second):
//   Drop ... (the mine carts) lowered onto the set like a puppet: a shadow grows on the floor, the cart
//            drops in, lands squashed in a puff of dust (a Gold Round's coins jump), overshoots, glares
//   Burst .. (the Red Square brawler) a cartoon scuffle: a felt dust cloud jostles with paper stars popping
//            out, then the brawler punches out of it and the cloud bursts into puffs
//   Crate .. (the Launcher) a crate rattles and hops, bursts into planks and smoke, the gunner pops up
//   Smoke .. (the Builder) a swirl of smoke turns on its runes, puffs away, the mage rises out of it
// Art only. The enemy itself is never moved or scaled: its own picture is drawn clear for the arrival
// (the caller hides it) and a stand-in copy, a collider-free child, acts it out. Whatever gameplay does
// runs from the first frame: the moment the enemy acts (aims, rolls, winds up, is hit) the arrival jumps to
// its reveal, so nothing ever attacks from behind a cover. Not on the world map, where everyone is home.
// For gameplay: Arriving(enemy) is true while that enemy's entrance still plays (the curtain wait included),
// so an enemy can hold its first aim or attack until it has fully arrived. It is never true for more than
// MaxArrival seconds, so nothing can stall on it.
public class PaperArrival
{
    public enum Style { Drop, Gloves, Crate, Smoke }
    public const int Reveal = 3, Poses = 7;

    static int staggered;
    static Sprite shadowArt, smokeArt, glovesArt, pebblesArt, crateArt, plankArt, coinArt, runesArt;

    readonly Transform owner;
    readonly Style style;
    readonly bool coins;
    int start;
    bool seen;
    bool heard;   // sound: the reveal (landing, slam, crate burst, smoke) plays once
    SpriteRenderer standIn, cover, shadow;

    public bool Done { get; private set; }

    public const float MaxArrival = 2f;
    static readonly System.Collections.Generic.Dictionary<Transform, float> arriving = new System.Collections.Generic.Dictionary<Transform, float>();
    static readonly System.Collections.Generic.List<Transform> gone = new System.Collections.Generic.List<Transform>();

    // True while this enemy (or one of its parts) is still making its entrance
    public static bool Arriving(Transform enemy)
    {
        if (enemy == null || arriving.Count == 0) return false;
        bool any = false;
        gone.Clear();
        foreach (var a in arriving)
        {
            if (a.Key == null || Time.time - a.Value > MaxArrival) { gone.Add(a.Key); continue; }
            if (a.Key == enemy || a.Key.IsChildOf(enemy) || enemy.IsChildOf(a.Key)) any = true;
        }
        foreach (Transform t in gone) arriving.Remove(t);
        return any;
    }

    // in a level, not on the world map or the camp
    public static bool Allowed => MapHub.Active == null && SceneManager.GetActiveScene().name != "world_map";

    public PaperArrival(Transform owner, Style style, bool coins = false)
    {
        this.owner = owner;
        this.style = style;
        this.coins = coins;
        start = staggered++ % 3;   // a ripple, not everyone at once
        if (Allowed && owner != null) arriving[owner] = Time.time;
        if (shadowArt == null)
        {
            shadowArt = ArtLibrary.Get("Fx/SoftShadow"); smokeArt = ArtLibrary.Get("Fx/Smoke");
            glovesArt = ArtLibrary.Get("Enemies/Brawler_Gloves"); pebblesArt = ArtLibrary.Get("Props/Pebbles");
            crateArt = ArtLibrary.Get("Props/Crate"); plankArt = ArtLibrary.Get("Props/Plank");
            coinArt = ArtLibrary.Get("Objects/Coin"); runesArt = ArtLibrary.Get("Fx/StoneRunes");
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { arriving.Clear(); staggered = 0; shadowArt = smokeArt = glovesArt = pebblesArt = crateArt = plankArt = coinArt = runesArt = null; }

    // The arrival's pose now (0..Poses-1), or -1 once it is over. `act`: the enemy has started doing something.
    public int Beat(bool act)
    {
        if (Done) return -1;
        if (!seen)
        {
            // still behind the scene-change curtain: wait in pose 0 (an enemy already busy then bursts out the
            // moment the set can be seen, rather than unseen behind the curtain)
            if (!PaperCurtain.Lifted) return 0;
            seen = true;
            start += StopMotion.Frame;
        }
        int k = StopMotion.Frame - start;
        if (act && k < Reveal) { start = StopMotion.Frame - Reveal; k = Reveal; }
        if (k < 0) k = 0;   // its stagger: waits in the first pose
        if (k >= Poses) { Finish(); return -1; }
        if (k >= Reveal && !heard && owner != null)   // sound: the enemy lands / bursts out
        {
            heard = true;
            Sfx.Play(style == Style.Drop ? "cart_land" : style == Style.Gloves ? "brawler_slam"
                     : style == Style.Crate ? "crate_burst" : "smoke_puff", owner.position);
        }
        return k;
    }

    // Draw pose k: `look` is the enemy's own picture (hidden by the caller), `pose` the sprite the stand-in shows
    public void Draw(int k, SpriteRenderer look, Sprite pose)
    {
        if (Done || look == null || pose == null) return;
        if (standIn == null) standIn = Child("Arrival", pose);
        Bounds b = look.bounds;
        float w = Mathf.Max(0.2f, b.size.x), h = Mathf.Max(0.2f, b.size.y);
        Vector3 feet = new Vector3(b.center.x, b.min.y, look.transform.position.z);
        string layer = SortingLayer.IDToName(look.sortingLayerID);
        int order = look.sortingOrder;

        standIn.sprite = pose;
        standIn.flipX = look.flipX;
        standIn.sortingLayerID = look.sortingLayerID;
        standIn.sortingOrder = order;
        standIn.color = Color.white;
        // `near`: how high above the floor it is. The camera looks straight down, so height is drawn as size
        // (nearer the lens, bigger) over a shadow that grows as it comes down, never as a move up the screen,
        // which would read as coming in along the floor from the north
        float sx = 1f, sy = 1f, near = 1f;
        bool shown = k >= Reveal;
        switch (style)
        {
            case Style.Drop:
                shown = k >= 1;
                near = k == 1 ? 1.75f : k == 2 ? 1.3f : 1f;
                sx = k == 3 ? 1.22f : k == 4 ? 0.94f : 1f;
                sy = k == 3 ? 0.72f : k == 4 ? 1.1f : 1f;
                break;
            case Style.Gloves:
                shown = k >= 2;                       // it leaps in on the second thump
                near = k == 2 ? 1.6f : 1f;            // high above, tucked behind its gloves
                sx = k == 3 ? 1.12f : k == 4 ? 0.95f : 1f;   // the crouched landing pose is already low: a lighter squash
                sy = k == 3 ? 0.82f : k == 4 ? 1.08f : 1f;
                break;
            case Style.Crate:
            case Style.Smoke:
                sx = k == 3 ? 1.18f : k == 4 ? 0.94f : 1f;
                sy = k == 3 ? 0.6f : k == 4 ? 1.12f : 1f;
                break;
        }
        standIn.enabled = shown;
        // the stand-in is the enemy's child, the same size as its picture (the root's own, or a felt child's
        // local scale), squashed from the feet so they stay on the floor
        Transform t = standIn.transform;
        Vector3 own = look.transform == owner ? Vector3.one : look.transform.localScale;
        t.localScale = new Vector3(own.x * sx * near, own.y * sy * near, 1f);
        Vector3 centre = look.transform.position;
        // in the air: centred over its spot and drawn over everything (it is above it all); on the floor:
        // squashed from the feet
        t.position = near > 1f ? centre : feet + (centre - feet) * sy;
        t.rotation = Quaternion.identity;
        if (near > 1f) standIn.sortingOrder = order + 20;

        DrawCover(k, w, h, b.center, feet, layer, order);
        if (k >= Reveal)
        {
            if (!scattered) { scattered = true; Scatter(w, h, b.center, feet, layer, order); }
            RemoveCover();
        }
    }
    bool scattered;

    void DrawCover(int k, float w, float h, Vector3 centre, Vector3 feet, string layer, int order)
    {
        if (k >= Reveal) return;
        int wobble = StopMotion.Frame & 1;
        switch (style)
        {
            case Style.Drop:
                // the shadow of a cart being lowered: small and soft, then wider and darker
                if (shadow == null) shadow = World("Arrival shadow", shadowArt);
                if (shadow == null) return;
                float grow = k == 0 ? 0.45f : k == 1 ? 0.65f : 0.9f;
                Place(shadow, feet + Vector3.up * 0.05f, w * grow, w * grow * 0.35f, 0f);
                shadow.color = new Color(0f, 0f, 0f, 0.25f + 0.12f * k);
                shadow.sortingLayerName = layer; shadow.sortingOrder = order - 4;
                return;
            case Style.Gloves:
                // the gloves wait on the floor and thump on poses 1 and 2 (a hop and a tilt), itching for a fight;
                // under the leaping brawler, his shadow on them on pose 2
                if (cover == null) cover = World("Arrival gloves", glovesArt);
                if (cover == null) return;
                float gw = w * 0.8f;
                Vector2 art = cover.sprite.bounds.size;
                float gh = gw * art.y / Mathf.Max(0.001f, art.x);
                bool thump = k == 1 || k == 2;
                Place(cover, feet + Vector3.up * (gh * 0.5f + (thump ? 0.12f : 0f)), gw * (thump ? 1.06f : 1f), gh, thump ? (k == 1 ? 14f : -14f) : 0f);
                cover.color = Color.white;
                cover.sortingLayerName = layer;
                cover.sortingOrder = order - 1;   // under the brawler as he lands on them
                if (k >= 1)   // his shadow, small and faint while he is high up, wider as he comes down
                {
                    if (shadow == null) shadow = World("Arrival shadow", shadowArt);
                    if (shadow != null)
                    {
                        float sw = k == 1 ? 0.5f : 0.85f;
                        Place(shadow, feet + Vector3.up * 0.05f, w * sw, w * sw * 0.35f, 0f);
                        shadow.color = new Color(0f, 0f, 0f, k == 1 ? 0.22f : 0.38f);
                        shadow.sortingLayerName = layer; shadow.sortingOrder = order - 2;
                    }
                }
                return;
            case Style.Crate:
                if (cover == null) cover = World("Arrival crate", crateArt);
                if (cover == null) return;
                float side = Mathf.Max(w, h) * 0.95f;
                float rattle = k >= 1 ? (wobble == 0 ? 6f : -6f) : 0f;
                Place(cover, feet + Vector3.up * (side * 0.5f + (k == 2 ? 0.06f : 0f)), side, side, rattle);
                cover.color = Color.white;
                break;
            case Style.Smoke:
                if (cover == null) cover = World("Arrival smoke", smokeArt);
                if (shadow == null) shadow = World("Arrival runes", runesArt);
                if (shadow != null)
                {
                    Place(shadow, feet, w * 1.4f, w * 0.7f, 0f);
                    shadow.color = new Color(0.62f, 0.9f, 0.75f, 0.4f + 0.2f * k);   // the Builder's earth magic, waking
                    shadow.sortingLayerName = layer; shadow.sortingOrder = order - 4;
                }
                if (cover == null) return;
                float puff = 0.9f + 0.1f * k;
                Place(cover, centre, Mathf.Max(w, h) * 1.3f * puff, Mathf.Max(w, h) * 1.3f * puff, k * 25f);
                cover.color = new Color(0.82f, 0.8f, 0.76f, 1f);
                break;
        }
        cover.sortingLayerName = layer;
        cover.sortingOrder = order + 3;
    }

    // the cover comes apart: what flies off depends on the kind of arrival
    void Scatter(float w, float h, Vector3 centre, Vector3 feet, string layer, int order)
    {
        switch (style)
        {
            case Style.Drop:
                for (int i = 0; i < 2; i++)   // dust from under the wheels, left and right
                {
                    float s = i == 0 ? -1f : 1f;
                    var p = PaperFlyBit.Spawn(smokeArt, feet + Vector3.right * s * w * 0.35f, w * 0.4f, new Color(0.8f, 0.7f, 0.58f, 0.8f), layer, order + 1);
                    if (p != null) { p.velocity = new Vector2(s * 1.2f, 0.2f); p.gravity = 0f; p.grow = 0.8f; p.life = 0.45f; }
                }
                if (coins)
                    for (int i = 0; i < 3; i++)   // a Gold Round's heap jumps as it lands
                    {
                        var c = PaperFlyBit.Spawn(coinArt, centre + Vector3.up * h * 0.25f, w * 0.18f, Color.white, layer, order + 2);
                        if (c != null) { c.velocity = new Vector2((i - 1) * 0.9f, 2.6f + 0.3f * i); c.spin = 360f; c.life = 0.5f; }
                    }
                break;
            case Style.Gloves:
                for (int i = 0; i < 4; i++)   // he slams down into the gloves: pebbles of the floor fly out both ways
                {
                    float s = i < 2 ? -1f : 1f;
                    var p = PaperFlyBit.Spawn(pebblesArt, feet + Vector3.right * s * w * 0.3f, w * 0.18f, new Color(0.75f, 0.62f, 0.5f, 1f), layer, order + 1);
                    if (p != null) { p.velocity = new Vector2(s * (1.4f + 0.6f * (i % 2)), 1.6f + 0.5f * (i % 2)); p.spin = s * 260f; p.life = 0.4f; }
                }
                break;
            case Style.Crate:
                for (int i = 0; i < 4; i++)   // the crate's planks, flung out in a fan
                {
                    float ang = (30f + i * 40f) * Mathf.Deg2Rad;
                    var p = PaperFlyBit.Spawn(plankArt, feet + Vector3.up * h * 0.4f, w * 0.6f, Color.white, layer, order + 3);
                    if (p != null) { p.velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 2.4f; p.spin = (i % 2 == 0 ? 1f : -1f) * 300f; }
                }
                var dust = PaperFlyBit.Spawn(smokeArt, centre, Mathf.Max(w, h) * 0.9f, new Color(0.82f, 0.8f, 0.76f, 0.9f), layer, order + 2);
                if (dust != null) { dust.gravity = 0f; dust.grow = 0.7f; dust.life = 0.4f; }
                break;
            case Style.Smoke:
                var swirl = PaperFlyBit.Spawn(smokeArt, centre, Mathf.Max(w, h) * 1.4f, new Color(0.82f, 0.8f, 0.76f, 1f), layer, order + 3);
                if (swirl != null) { swirl.gravity = 0f; swirl.grow = 0.6f; swirl.spin = 60f; swirl.velocity = Vector2.up * 0.4f; swirl.life = 0.45f; }
                break;
        }
    }

    void RemoveCover()
    {
        if (cover != null) { Object.Destroy(cover.gameObject); cover = null; }
        if (shadow != null) { Object.Destroy(shadow.gameObject); shadow = null; }
    }

    public void Finish()
    {
        if (Done) return;
        Done = true;
        if (owner != null) arriving.Remove(owner);
        RemoveCover();
        if (standIn != null) { Object.Destroy(standIn.gameObject); standIn = null; }
    }

    SpriteRenderer Child(string name, Sprite art)
    {
        var go = new GameObject(name);
        go.transform.SetParent(owner, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;
        sr.enabled = false;
        return sr;
    }

    // a cover lives in the world (not a child), so the enemy's own scale and flip never bend it
    SpriteRenderer World(string name, Sprite art)
    {
        if (art == null) return null;
        var go = new GameObject(name);
        go.AddComponent<FrostIgnore2D>();
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;
        return sr;
    }

    static void Place(SpriteRenderer sr, Vector3 at, float width, float height, float angle)
    {
        Vector2 size = sr.sprite.bounds.size;
        sr.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, angle));
        sr.transform.localScale = new Vector3(width / Mathf.Max(0.001f, size.x), height / Mathf.Max(0.001f, size.y), 1f);
    }
}
