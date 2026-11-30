using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: Survival's Launchers and Builders, their missiles and their walls-to-be, in the felt villains' style.
// Each enemy has its own body, so the three Survival walkers read apart at a glance:
//   - Launcher: a tall, lanky grey tabby gunner in a purple cap with a long striped cardboard mortar
//     (Enemies/Launcher_Walk, Aim, Fire, Hit). Aims while it can see the player in range, kicks back with
//     smoke and sparks the moment a missile leaves (Launcher's own launch flash), dizzy when shoved.
//   - Builder: a short, round, ball-shaped calico in an orange hard hat with a mallet
//     (Enemies/Builder_Walk, Windup, Slam, Hit). Mallet up while its wall-to-be blinks, slams as the rocks
//     go up, dizzy when shoved. (The charcoal brawler is the stocky one.)
//   - Missile: a striped paper firework rocket (Fx/Rocket) that turns along its arc over a soft shadow.
//     The landing square is sewn round at full size from the first moment with a bold running stitch
//     (Fx/DangerBorder, in place of the four ruler bars), so where it lands always shows; inside it a red
//     felt carpet with torn edges (Fx/DangerFill) unrolls from the middle over the missile's own flight, at
//     a steady red, reaching the stitches as it lands (a countdown you can read), and blinks with the
//     square at the end. A red felt target ring (Fx/Target) sits in the middle. The blast is a layered torn-paper burst
//     (Fx/Blast) over a cut-paper smoke puff (Fx/Smoke).
//   - Wall-to-be: the Builder's blinking squares become the paper stones about to go up.
// Read-only, like the brawler: sprites are swapped on the enemies' own renderers (HookHealth's blink and
// frost read those same renderers), every gameplay warning keeps its size, colour and timing (the landing
// square is still exactly the blast square, red, filling in and blinking on the game's own clock), and no
// collider, size or timing changes. The enemies repaint
// their tint each frame (purple, orange, a white launch flash), so the art sets plain felt after them.
public class PaperSurvivalFoes : MonoBehaviour
{
    static PaperSurvivalFoes instance;
    static readonly Color Ice = new Color(0.72f, 0.88f, 1f);   // the frozen villains' ice-blue

    Sprite lWalk, lAim, lFire, lHit, bWalk, bWindup, bSlam, bHit;
    Sprite rocket, blast, smoke, target, shadow, dangerFill, dangerBorder;
    Sprite[] stones;
    const float RocketAngle = 45f;   // Fx/Rocket points up and to the right

    static readonly FieldInfo KickUntil = typeof(Launcher).GetField("kickUntil", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo Building = typeof(Builder).GetField("building", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo Born = typeof(Missile).GetField("born", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo Flight = typeof(Missile).GetField("flight", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo Ghosts = typeof(Builder).GetField("ghosts", BindingFlags.Instance | BindingFlags.NonPublic);

    class Foe
    {
        public RedEnemy enemy;
        public SpriteRenderer look;
        public bool launcher;
        public Vector3 last;
        public int lastFrame = -1, step;
        public bool wasBuilding;
        public float slamUntil, fireUntil;
        public Sprite shown;
    }

    class Shot
    {
        public Missile missile;
        public SpriteRenderer body, zone, boom, ring, puff, seam;
        public Vector3 last;
        public bool dressed;
        public Vector3 zoneScale;   // the blast square's full size
    }

    readonly List<Foe> foes = new List<Foe>();
    readonly List<Shot> shots = new List<Shot>();
    readonly HashSet<SpriteRenderer> stonedGhosts = new HashSet<SpriteRenderer>();
    float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Survival Foes");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperSurvivalFoes>();
        SceneManager.sceneLoaded += (s, m) => { if (instance != null) { instance.nextScan = 0f; instance.foes.Clear(); instance.shots.Clear(); instance.stonedGhosts.Clear(); } };
    }

    void Start()
    {
        lWalk = ArtLibrary.Get("Enemies/Launcher_Walk"); lAim = ArtLibrary.Get("Enemies/Launcher_Aim");
        lFire = ArtLibrary.Get("Enemies/Launcher_Fire"); lHit = ArtLibrary.Get("Enemies/Launcher_Hit");
        bWalk = ArtLibrary.Get("Enemies/Builder_Walk"); bWindup = ArtLibrary.Get("Enemies/Builder_Windup");
        bSlam = ArtLibrary.Get("Enemies/Builder_Slam"); bHit = ArtLibrary.Get("Enemies/Builder_Hit");
        // the missile pieces at the sizes the plain shapes had: the shape sprites are one unit across
        rocket = Unit(ArtLibrary.Get("Fx/Rocket"), 2.3f);   // a 0.35 body draws a rocket about 0.8 long
        blast = Unit(ArtLibrary.Get("Fx/Blast"), 1f);
        smoke = Unit(ArtLibrary.Get("Fx/Smoke"), 1f);
        target = Unit(ArtLibrary.Get("Fx/Target"), 1f);
        dangerFill = Unit(ArtLibrary.Get("Fx/DangerFill"), 1f);       // edge to edge: exactly the blast square
        dangerBorder = Unit(ArtLibrary.Get("Fx/DangerBorder"), 1f);
        shadow = Unit(ArtLibrary.Get("Fx/SoftShadow"), 1.6f);
        var list = new List<Sprite>();
        foreach (string n in new[] { "Stone1", "Stone2", "Stone3", "Stone5", "Stone6", "Stone7", "Stone9" })
        {
            Sprite s = Unit(ArtLibrary.Get("Objects/" + n), 1.1f);
            if (s != null) list.Add(s);
        }
        stones = list.ToArray();
    }

    // The art as a sprite `across` units wide (before the object's own scale), centred
    static Sprite Unit(Sprite art, float across)
    {
        if (art == null) return null;
        Texture2D t = art.texture;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width / across, 0, SpriteMeshType.FullRect);
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.5f;
            if (lWalk != null) foreach (Launcher l in FindObjectsByType<Launcher>(FindObjectsSortMode.None)) Track(l, true);
            if (bWalk != null) foreach (Builder b in FindObjectsByType<Builder>(FindObjectsSortMode.None)) Track(b, false);
        }
        if (rocket != null)
            foreach (Missile m in FindObjectsByType<Missile>(FindObjectsSortMode.None))
                if (!shots.Exists(s => s.missile == m)) shots.Add(new Shot { missile = m, last = m.transform.position });

        for (int i = foes.Count - 1; i >= 0; i--)
        {
            Foe f = foes[i];
            if (f.enemy == null || f.look == null) { foes.RemoveAt(i); continue; }
            if (f.launcher) PoseLauncher(f); else { PoseBuilder(f); Stones((Builder)f.enemy); }
        }
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot s = shots[i];
            if (s.missile == null) { shots.RemoveAt(i); continue; }
            Dress(s);
        }
    }

    void Track(RedEnemy enemy, bool launcher)
    {
        if (foes.Exists(f => f.enemy == enemy)) return;
        SpriteRenderer look = enemy.GetComponent<SpriteRenderer>();
        if (look == null) return;
        foes.Add(new Foe { enemy = enemy, look = look, launcher = launcher, last = enemy.transform.position });
        Show(foes[foes.Count - 1], launcher ? lWalk : bWalk);
    }

    // --- The enemies ---------------------------------------------------------------------------------

    void PoseLauncher(Foe f)
    {
        var l = (Launcher)f.enemy;
        bool frozen = l.IsFrozen;
        f.look.color = frozen ? Ice : Color.white;   // after Launcher's own purple / launch-flash tint
        if (frozen) return;
        float kick = KickUntil != null ? (float)KickUntil.GetValue(l) : 0f;
        if (Time.time < kick) f.fireUntil = Time.time + 0.3f;   // the launch: held a beat, like the brawler's punch
        Sprite pose;
        if (l.BeingPushed) pose = lHit;
        else if (Time.time < f.fireUntil) pose = lFire;
        else if (Aiming(l)) pose = lAim;
        else pose = lWalk;
        Step(f, pose);
    }

    // Aiming while the player is in its range and its next missile is coming (reads only public range)
    static bool Aiming(Launcher l)
    {
        return l.target != null && Vector2.Distance(l.transform.position, l.target.position) <= l.range;
    }

    void PoseBuilder(Foe f)
    {
        var b = (Builder)f.enemy;
        bool frozen = b.IsFrozen;
        f.look.color = frozen ? Ice : Color.white;   // after Builder's own orange / wind-up blink tint
        if (frozen) return;
        bool building = Building != null && (bool)Building.GetValue(b);
        if (f.wasBuilding && !building && !b.BeingPushed) f.slamUntil = Time.time + 0.35f;   // the rocks went up
        f.wasBuilding = building;
        Sprite pose;
        if (b.BeingPushed) pose = bHit;
        else if (Time.time < f.slamUntil) pose = bSlam;
        else if (building) pose = bWindup;
        else pose = bWalk;
        Step(f, pose);
    }

    // A hit, launch or slam shows at once; walking waddles (a small tilt) on the shared stop-motion beat
    void Step(Foe f, Sprite pose)
    {
        bool urgent = pose != f.shown && pose != (f.launcher ? lWalk : bWalk);
        int frame = StopMotion.Frame;
        if (!urgent && frame == f.lastFrame) return;
        f.lastFrame = frame;
        Vector3 now = f.enemy.transform.position;
        bool moving = (now - f.last).sqrMagnitude > 0.0004f;
        f.last = now;
        if (moving) f.step++;
        Show(f, pose);
        float tilt = moving && (pose == lWalk || pose == bWalk) ? ((f.step & 1) == 0 ? 4f : -4f) : 0f;
        f.look.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        Transform t = f.enemy.target;   // face the player (the art faces right)
        if (t != null && Mathf.Abs(t.position.x - now.x) > 0.15f) f.look.flipX = t.position.x < now.x;
    }

    static void Show(Foe f, Sprite s)
    {
        if (s == null || f.shown == s) return;
        f.shown = s;
        f.look.sprite = s;
    }

    // The Builder's wall-to-be: its blinking squares drawn as the paper stones about to go up (their
    // colour and blink are the Builder's own)
    void Stones(Builder b)
    {
        if (Ghosts == null || stones.Length == 0) return;
        if (!(Ghosts.GetValue(b) is List<SpriteRenderer> ghosts)) return;
        foreach (SpriteRenderer g in ghosts)
        {
            if (g == null || stonedGhosts.Contains(g)) continue;
            stonedGhosts.Add(g);
            int pick = Mathf.Abs(Mathf.RoundToInt(g.transform.position.x * 7f + g.transform.position.y * 13f)) % stones.Length;
            g.sprite = stones[pick];
        }
        stonedGhosts.RemoveWhere(g => g == null);
    }

    // --- The missile ---------------------------------------------------------------------------------

    void Dress(Shot s)
    {
        Transform root = s.missile.transform;
        if (!s.dressed)
        {
            s.dressed = true;
            s.body = Child(root, "Missile Body");
            s.zone = Child(root, "Missile Target");
            SpriteRenderer shade = Child(root, "Missile Shadow");
            if (s.body != null) { s.body.sprite = rocket; s.body.color = Color.white; s.last = s.body.transform.position; }
            if (shade != null && shadow != null) shade.sprite = shadow;
            if (s.zone != null && dangerFill != null && dangerBorder != null)
            {
                s.zone.sprite = dangerFill;   // the felt carpet, unrolled from the middle (below)
                s.zoneScale = s.zone.transform.localScale;
                foreach (Transform child in root)
                    if (child.name == "Edge") { SpriteRenderer bar = child.GetComponent<SpriteRenderer>(); if (bar != null) bar.enabled = false; }
                var sewn = new GameObject("Sewn Edge");
                sewn.transform.SetParent(root, false);
                sewn.transform.position = s.zone.transform.position;
                sewn.transform.localScale = s.zone.transform.localScale;
                s.seam = sewn.AddComponent<SpriteRenderer>();
                s.seam.sprite = dangerBorder;
                s.seam.sortingOrder = s.zone.sortingOrder + 1;
            }
            if (s.zone != null && target != null)
            {
                // the red felt ring on the landing square, under the square's own red (which stays the warning)
                var go = new GameObject("Target Ring");
                go.transform.SetParent(root, false);
                go.transform.position = s.zone.transform.position;
                go.transform.localScale = Vector3.one * s.zone.transform.localScale.x * 0.72f;
                s.ring = go.AddComponent<SpriteRenderer>();
                s.ring.sprite = target;
                s.ring.sortingOrder = s.zone.sortingOrder + 2;
            }
        }
        // the rocket turns along its arc
        if (s.body != null && s.body.enabled)
        {
            Vector3 now = s.body.transform.position;
            Vector2 v = now - s.last;
            if (v.sqrMagnitude > 1e-6f) s.body.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg - RocketAngle);
            s.last = now;
        }
        if (s.zone != null && s.zone.sprite == dangerFill)
        {
            // how far through its flight: the missile's own clock (born, flight), so the carpet meets the
            // stitches exactly as it lands
            float t = 1f;
            if (Born != null && Flight != null)
                t = Mathf.Clamp01((Time.time - (float)Born.GetValue(s.missile)) / Mathf.Max(0.01f, (float)Flight.GetValue(s.missile)));
            float grow = Mathf.Lerp(0.12f, 1f, 1f - (1f - t) * (1f - t));   // quick to start, easing into the edge
            s.zone.transform.localScale = s.zoneScale * grow;
            // a steady red; the square's own end blink (its alpha jumps to 0.6) still flashes it
            bool flash = s.zone.color.a >= 0.59f;
            s.zone.color = new Color(1f, 1f, 1f, flash ? 0.85f : 0.6f);
        }
        if (s.seam != null && s.zone != null)
        {
            s.seam.enabled = s.zone.enabled;   // gone with the square when it blows
            s.seam.color = new Color(1f, 1f, 1f, 0.9f);
        }
        if (s.ring != null && s.zone != null)
        {
            s.ring.enabled = s.zone.enabled;
            s.ring.color = Color.white;   // always clear; the carpet carries the end blink
        }
        // the blast: Missile adds its flash when it lands and fades it; the paper burst follows its alpha and size
        if (s.boom == null)
        {
            s.boom = Child(root, "Missile Blast");
            if (s.boom != null)
            {
                s.boom.sprite = blast;
                s.boom.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                if (smoke != null)
                {
                    var go = new GameObject("Blast Smoke");
                    go.transform.SetParent(s.boom.transform, false);
                    go.transform.localScale = Vector3.one * 1.15f;
                    s.puff = go.AddComponent<SpriteRenderer>();
                    s.puff.sprite = smoke;
                    s.puff.sortingOrder = s.boom.sortingOrder - 1;
                }
            }
        }
        if (s.boom != null)
        {
            float a = s.boom.color.a;
            s.boom.color = new Color(1f, 1f, 1f, a);
            if (s.puff != null) s.puff.color = new Color(1f, 1f, 1f, a * 0.85f);
        }
    }

    static SpriteRenderer Child(Transform root, string name)
    {
        Transform t = root.Find(name);
        return t != null ? t.GetComponent<SpriteRenderer>() : null;
    }
}
