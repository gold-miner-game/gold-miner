using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: Survival's Launchers and Builders, their missiles and their walls-to-be, in the felt villains' style.
// Each enemy has its own body, so the three Survival walkers read apart at a glance:
//   - Launcher: a tall, lanky grey tabby gunner in a purple cap with a long striped cardboard mortar
//     (Enemies/Launcher_Walk, Aim, Fire, Hit). Aims while it can see the player in range, kicks back with
//     smoke and sparks the moment a missile leaves (Launcher's own launch flash), dizzy when shoved.
//   - Builder: an earth-magic wizard, a short, round, ball-shaped calico in a pointed purple hat and mossy
//     cape with an amber-orb staff (Enemies/Builder_Walk, Windup = casting in a ring of runes, Slam = the
//     staff planted, the ground cracking, Hit). It casts while its wall-to-be blinks (faint magic stones),
//     plants the staff for the last part of the wind-up, and the wall rises out of the ground. Dizzy when
//     shoved. (The charcoal brawler is the stocky one; the lanky tabby is the Launcher.)
//   - Its wall: conjured rune stones (Objects/MagicStone0..3), not the map's rock, so they read as magic and
//     temporary: each pushes up out of the ground with a dust puff, then steps from whole (runes blazing) to
//     cracked, broken and crumbling as its life (BuiltWall.life) runs out, and crumbles away in dust.
//     PaperRocks leaves these rocks to this layer.
//   - Walking: a stop-motion gait on the shared beat, pivoting at the feet (the Launcher rocks and lifts,
//     the Builder waddles wide), with a puff of dust at each footfall, so they step instead of slide. The
//     painted cat is a child drawing ("Felt"): the enemy's own body never turns or tilts.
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
    static readonly MethodInfo FreeSpot = typeof(Builder).GetMethod("Free", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo PlanList = typeof(Builder).GetField("plan", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo BuildAt = typeof(Builder).GetField("buildAt", BindingFlags.Instance | BindingFlags.NonPublic);
    const float RockRadius = 0.47f;   // the Rock prefab's collider radius at scale 1 (Builder.Free checks rockScale * 0.6)
    // EnemyPathfinder's cell centre (private), for the open-floor test Builder.Free also makes
    static readonly MethodInfo CellCenter = typeof(EnemyPathfinder).GetMethod("Center", BindingFlags.Static | BindingFlags.NonPublic);
    readonly List<Builder> casting = new List<Builder>();   // this frame's Builders mid-cast

    class Foe
    {
        public RedEnemy enemy;
        public SpriteRenderer look;   // the enemy's own renderer: kept for HookHealth's blink and frost, drawn clear
        public SpriteRenderer felt;   // the painted cat, a child, so it can step and sway without moving the body
        public bool launcher;
        public Vector3 last;
        public int lastFrame = -1, step;
        public bool moving, wasBuilding;
        public float slamUntil, fireUntil, buildStart;
        public Sprite shown;
        public PaperArrival arrival;   // its first second: out of a crate (Launcher) or a swirl of smoke (Builder)
        public readonly List<Vector3> planned = new List<Vector3>();   // its wall-to-be, while it casts: every spot, lit or failed
        public float plannedSize;
    }

    // One stone of a Builder's wall, drawn as a conjured rune stone over the real (hidden) rock
    class WallStone
    {
        public BuiltWall wall;
        public SpriteRenderer rock, stone, shade;
        public Vector3 at;
        public float born, size;
        public int stage = -1;
    }
    readonly List<WallStone> wallStones = new List<WallStone>();
    Sprite[] magic;   // Objects/MagicStone0..3: whole, cracked, broken, crumbling
    Sprite runes;     // Fx/StoneRunes: the wall-to-be, the stone's own runes glowing on the floor, no stone
    Sprite[] runeSteps;   // Fx/StoneRunes_0..5: the same runes lit from the sigil out to the edge (the cast's progress)

    class Puff { public SpriteRenderer sr; public float born, size = 0.25f; public bool fizzle; public Color tint = Color.white; }
    static readonly Color Charred = new Color(0.13f, 0.1f, 0.09f, 0.9f);   // a failed spell: burnt-out black runes
    readonly List<Puff> puffs = new List<Puff>();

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
    readonly Dictionary<SpriteRenderer, Vector3> runeHome = new Dictionary<SpriteRenderer, Vector3>();
    readonly Dictionary<SpriteRenderer, float> runeBorn = new Dictionary<SpriteRenderer, float>();
    readonly Dictionary<SpriteRenderer, float> runeSize = new Dictionary<SpriteRenderer, float>();
    float runeScale(SpriteRenderer g)
    {
        if (!runeSize.TryGetValue(g, out float s)) runeSize[g] = s = g.transform.localScale.x;
        return s;
    }
    float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Survival Foes");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperSurvivalFoes>();
        SceneManager.sceneLoaded += (s, m) => { if (instance != null) { instance.nextScan = 0f; instance.foes.Clear(); instance.shots.Clear(); instance.stonedGhosts.Clear(); instance.puffs.Clear(); instance.wallStones.Clear(); } };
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
        var stages = new List<Sprite>();
        for (int i = 0; i < 4; i++)
        {
            Sprite m = Unit(ArtLibrary.Get("Objects/MagicStone" + i), 1.15f);
            if (m == null) { stages.Clear(); break; }
            stages.Add(m);
        }
        magic = stages.Count == 4 ? stages.ToArray() : null;
        runes = Unit(ArtLibrary.Get("Fx/StoneRunes"), 1.15f);   // the stone's own size: the runes it will carry
        var steps = new List<Sprite>();
        for (int i = 0; i < 6; i++)
        {
            Sprite st = Unit(ArtLibrary.Get("Fx/StoneRunes_" + i), 1.15f);
            if (st == null) { steps.Clear(); break; }
            steps.Add(st);
        }
        runeSteps = steps.Count == 6 ? steps.ToArray() : null;
    }

    // PaperRocks asks: is this rock a Builder's conjured stone (drawn here instead)?
    public static bool DrawsWall(Rock rock) => instance != null && instance.magic != null && rock.GetComponent<BuiltWall>() != null;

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

        casting.Clear();
        foreach (Foe c in foes)
            if (c.enemy is Builder cb && cb != null && Building != null && (bool)Building.GetValue(cb)) casting.Add(cb);
        for (int i = foes.Count - 1; i >= 0; i--)
        {
            Foe f = foes[i];
            if (f.enemy == null || f.look == null) { Drop(f); foes.RemoveAt(i); continue; }
            Mirror(f);
            if (f.launcher) PoseLauncher(f); else { Stones(f); PoseBuilder(f); }
            Arrive(f);
        }
        if (magic != null) Walls();
        Dust();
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
        var go = new GameObject("Felt");
        go.transform.SetParent(enemy.transform, false);
        var felt = go.AddComponent<SpriteRenderer>();
        var f = new Foe { enemy = enemy, look = look, felt = felt, launcher = launcher, last = enemy.transform.position };
        if (PaperArrival.Allowed) f.arrival = new PaperArrival(enemy.transform, launcher ? PaperArrival.Style.Crate : PaperArrival.Style.Smoke);
        foes.Add(f);
        EnemyArchive.Meet(launcher ? "launcher" : "builder");   // its archive page fills in
        Show(f, launcher ? lWalk : bWalk);
    }

    static void Drop(Foe f) { f.arrival?.Finish(); }

    // Its first second (PaperArrival): the felt is drawn clear while a stand-in bursts out of the crate or the
    // smoke; the moment it acts (walks, aims, fires, casts, is shoved, freezes) it is out at once
    void Arrive(Foe f)
    {
        if (f.arrival == null) return;
        // walking is fine: the crate (or the smoke) shuffles along with it, a little gag; aiming, firing,
        // casting or a shove end it at once
        bool act = f.enemy.BeingPushed || f.shown == lFire || f.shown == lAim || f.shown == bWindup || f.shown == bSlam;
        int k = f.enemy.IsFrozen ? -1 : f.arrival.Beat(act);        if (k < 0) { f.arrival.Finish(); f.arrival = null; return; }
        Color c = f.felt.color; c.a = 0f; f.felt.color = c;
        Sprite pose = f.launcher ? (k == 4 || k == 5 ? lAim : lWalk) : (k == 3 || k == 4 ? bSlam : bWalk);
        f.arrival.Draw(k, f.felt, pose);
    }

    // The enemy's own renderer keeps the current picture (frost reads its shape) but is drawn clear; the felt
    // child shows it, and blinks with it (HookHealth turns the own renderer off and on for a hit)
    static void Mirror(Foe f)
    {
        f.look.color = new Color(1f, 1f, 1f, 0f);   // after the enemy's own purple / orange / flash tint
        f.felt.enabled = f.look.enabled && !f.look.forceRenderingOff;
        f.felt.color = f.enemy.IsFrozen ? Ice : Color.white;
        f.felt.sortingLayerID = f.look.sortingLayerID;
        f.felt.sortingOrder = f.look.sortingOrder;
    }

    // --- The enemies ---------------------------------------------------------------------------------

    void PoseLauncher(Foe f)
    {
        var l = (Launcher)f.enemy;
        if (l.IsFrozen) return;   // held in its pose, ice-blue (Mirror)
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

    // The Builder's wall, told as earth magic: it casts (staff raised in a ring of runes) while the wall-to-be
    // blinks, plants the staff for the last third of its wind-up, and holds it a moment as the wall rises
    void PoseBuilder(Foe f)
    {
        var b = (Builder)f.enemy;
        if (b.IsFrozen) return;
        bool building = Building != null && (bool)Building.GetValue(b);
        if (building && !f.wasBuilding) f.buildStart = Time.time;
        if (!building && f.wasBuilding)
        {
            if (!b.BeingPushed) f.slamUntil = Time.time + 0.35f;   // the wall rose
            Fizzle(f);
        }
        f.wasBuilding = building;
        bool planted = building && Time.time - f.buildStart >= b.windup * 0.65f;
        Sprite pose;
        if (b.BeingPushed) pose = bHit;
        else if (planted || Time.time < f.slamUntil) pose = bSlam;
        else if (building) pose = bWindup;
        else pose = bWalk;
        Step(f, pose);
    }

    // Will this spot fail when the walls go up? The game raises each wall's rocks only on spots still free
    // at that moment, so a wall that goes up first claims every spot its rocks would block (rock radius +
    // the free-check radius). Art only: it reads the Builders' plans and times and changes nothing.
    bool Contested(Builder b, Vector2 spot)
    {
        if (PlanList == null || BuildAt == null) return false;
        float mine = (float)BuildAt.GetValue(b);
        foreach (Builder o in casting)
        {
            if (o == b || o == null) continue;
            float theirs = (float)BuildAt.GetValue(o);
            bool first = theirs < mine - 0.001f || (Mathf.Abs(theirs - mine) <= 0.001f && foes.FindIndex(x => x.enemy == o) < foes.FindIndex(x => x.enemy == b));
            if (!first || !(PlanList.GetValue(o) is List<Vector2> plan)) continue;
            // When the walls go up together, a rock made a moment ago still has its full-size collider
            // (radius 0.47: its scale reaches physics only at the next step), so it blocks a spot within
            // 0.47 + the free-check radius, and closes every pathfinder cell whose centre is within
            // 0.47 + 0.1 of it (the open-floor test Builder.Free also makes)
            float claim = RockRadius + b.rockScale * 0.6f;
            Vector2 cell = spot;
            if (EnemyPathfinder.HasSector && CellCenter != null)
            {
                Vector2Int c = EnemyPathfinder.CellAt(spot);
                cell = (Vector2)CellCenter.Invoke(null, new object[] { c.x, c.y });
            }
            foreach (Vector2 taken in plan)
                if ((taken - spot).sqrMagnitude < claim * claim
                    || (EnemyPathfinder.HasSector && (taken - cell).sqrMagnitude < (RockRadius + 0.1f) * (RockRadius + 0.1f)))
                    return true;
        }
        return false;
    }

    // The cast is over: every planned stone with no real rock on its spot (someone stood there, or the
    // Builder was shoved before the wall went up) cracks and crumbles where it was shown, so the shining
    // stones never just vanish or outnumber the wall for no reason
    void Fizzle(Foe f)
    {
        if (magic == null || f.planned.Count == 0) return;
        BuiltWall[] built = FindObjectsByType<BuiltWall>(FindObjectsSortMode.None);
        foreach (Vector3 at in f.planned)
        {
            bool rose = false;
            foreach (BuiltWall w in built)
                if (w != null && ((Vector2)(w.transform.position - at)).sqrMagnitude < 0.04f) { rose = true; break; }
            if (rose) continue;
            float size = Mathf.Max(0.3f, f.plannedSize);
            var go = new GameObject("Failed Runes");
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = runes != null ? runes : magic[3];   // all of its runes, burnt out
            sr.sortingOrder = f.felt.sortingOrder;
            puffs.Add(new Puff { sr = sr, born = Time.time, size = size, fizzle = true, tint = runes != null ? Charred : Color.white });
            MagicPuff(at, size, f.felt.sortingOrder + 1);   // and a puff of smoke: the spell failed here
        }
        f.planned.Clear();
    }

    // The conjured wall: each built rock is drawn as a rune stone that rises out of the ground, then cracks,
    // breaks and crumbles over its life; the real rock stays (hidden, still found by frost and physics)
    void Walls()
    {
        foreach (BuiltWall w in FindObjectsByType<BuiltWall>(FindObjectsSortMode.None))
        {
            if (wallStones.Exists(x => x.wall == w)) continue;
            SpriteRenderer rock = w.GetComponent<SpriteRenderer>();
            if (rock == null) continue;
            var go = new GameObject("Magic Stone");
            var stone = go.AddComponent<SpriteRenderer>();
            SpriteRenderer shade = null;
            if (shadow != null)
            {
                var sh = new GameObject("Magic Stone Shadow");
                shade = sh.AddComponent<SpriteRenderer>();
                shade.sprite = shadow;
                shade.color = new Color(0f, 0f, 0f, 0.4f);
            }
            float size = Mathf.Max(0.3f, Mathf.Abs(w.transform.lossyScale.x));   // the same scale as its planned stone
            wallStones.Add(new WallStone { wall = w, rock = rock, stone = stone, shade = shade, at = w.transform.position,
                                           born = Time.time, size = size });
            MagicPuff(w.transform.position + Vector3.down * size * 0.3f, size * 0.9f, rock.sortingOrder - 1);   // pushing up through the floor
        }
        for (int i = wallStones.Count - 1; i >= 0; i--)
        {
            WallStone w = wallStones[i];
            bool gone = w.wall == null || !w.wall.gameObject.activeInHierarchy || !w.wall.enabled;
            if (gone)
            {
                MagicPuff(w.at, w.size * 1.2f, 5);   // crumbled away
                if (w.stone != null) Destroy(w.stone.gameObject);
                if (w.shade != null) Destroy(w.shade.gameObject);
                wallStones.RemoveAt(i);
                continue;
            }
            Color c = w.rock.color;   // the real rock: drawn clear (the Builder tints it orange)
            if (c.a > 0f) { c.a = 0f; w.rock.color = c; }
            float age = Time.time - w.born;
            float k = Mathf.Clamp01(age / Mathf.Max(0.1f, w.wall.life));
            int stage = k < 0.55f ? 0 : k < 0.75f ? 1 : k < 0.9f ? 2 : 3;
            if (stage != w.stage) { w.stage = stage; w.stone.sprite = magic[stage]; }
            // rising: up out of the ground in held steps, a little overshoot, then settled
            float rise = age < 0.08f ? 0.35f : age < 0.16f ? 0.8f : age < 0.24f ? 1.12f : 1f;
            float tall = w.size * rise;   // grows up from its base line, so its footprint is the planned one
            w.stone.transform.position = w.at + Vector3.down * (w.size - tall) * 0.5f;
            w.stone.transform.localScale = new Vector3(w.size, tall, 1f);
            w.stone.color = FrostField2D.IsFrozen(w.rock) ? Ice : Color.white;
            w.stone.sortingLayerID = w.rock.sortingLayerID;
            w.stone.sortingOrder = w.rock.sortingOrder;
            if (w.shade != null)
            {
                w.shade.transform.position = w.at + new Vector3(0.05f, -0.06f, 0f) * w.size;
                w.shade.transform.localScale = new Vector3(w.size, w.size * 0.6f, 1f);
                w.shade.sortingLayerID = w.rock.sortingLayerID;
                w.shade.sortingOrder = w.rock.sortingOrder - 1;
            }
        }
    }

    void MagicPuff(Vector3 at, float size, int order)
    {
        if (smoke == null) return;
        var go = new GameObject("Magic Dust");
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = smoke;
        sr.sortingOrder = order;
        puffs.Add(new Puff { sr = sr, born = Time.time, size = size });
    }

    // A hit, launch, throw or slam shows at once. Walking is a stop-motion gait on the shared beat, pivoting
    // at the feet: the lanky Launcher rocks and lifts with a little squash as each foot lands; the round
    // Builder waddles wide and bounces. A puff of dust where each foot comes down.
    void Step(Foe f, Sprite pose)
    {
        bool walking = pose == lWalk || pose == bWalk || pose == lAim;   // it circles the player while aiming: a crouched walk
        bool urgent = pose != f.shown && !walking;
        int frame = StopMotion.Frame;
        if (!urgent && frame == f.lastFrame) return;
        bool newBeat = frame != f.lastFrame;
        f.lastFrame = frame;
        Vector3 now = f.enemy.transform.position;
        if (newBeat)
        {
            f.moving = (now - f.last).sqrMagnitude > 0.0004f;
            f.last = now;
            if (f.moving && walking) f.step++;
        }
        Show(f, pose);
        Transform target = f.enemy.target;   // face the player (the art faces right)
        if (target != null && Mathf.Abs(target.position.x - now.x) > 0.15f) f.felt.flipX = target.position.x < now.x;

        float tilt = 0f, lift = 0f;
        Vector2 squash = Vector2.one;
        if (f.moving && walking)
        {
            bool up = (f.step & 1) == 0;   // the passing pose (up, leaning into the step), then the contact pose
            float side = up ? 1f : -1f;
            if (f.launcher) { tilt = 6f * side; lift = up ? 0.07f : 0f; squash = up ? new Vector2(0.97f, 1.04f) : new Vector2(1.04f, 0.96f); }
            else { tilt = 10f * side; lift = up ? 0.06f : 0f; squash = up ? new Vector2(0.95f, 1.05f) : new Vector2(1.08f, 0.93f); }
            if (!up && newBeat) Footfall(f);
        }
        // pivot at the feet: the drawing's bottom, a little up from the canvas edge
        float h = f.felt.sprite != null ? f.felt.sprite.bounds.size.y : 1f;
        var feet = new Vector3(0f, -0.4f * h, 0f);
        Quaternion rot = Quaternion.Euler(0f, 0f, f.felt.flipX ? -tilt : tilt);
        var scale = new Vector3(squash.x, squash.y, 1f);
        f.felt.transform.localRotation = rot;
        f.felt.transform.localScale = scale;
        f.felt.transform.localPosition = feet + rot * Vector3.Scale(-feet, scale) + Vector3.up * lift;
    }

    void Footfall(Foe f)
    {
        if (smoke == null) return;
        float h = f.felt.sprite != null ? f.felt.sprite.bounds.size.y * f.enemy.transform.lossyScale.y : 1f;
        float back = f.felt.flipX ? 1f : -1f;   // behind the cat, the way it came from
        var go = new GameObject("Footstep Dust");
        go.transform.position = f.enemy.transform.position + new Vector3(0.15f * back, -0.38f * h, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = smoke;
        sr.sortingOrder = f.felt.sortingOrder - 1;
        puffs.Add(new Puff { sr = sr, born = Time.time });
    }

    void Dust()
    {
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            Puff p = puffs[i];
            float k = (Time.time - p.born) / (p.fizzle ? 1f : 0.4f);   // a failed spell fades out over a second
            if (p.sr == null || k >= 1f)
            {
                if (p.sr != null) Destroy(p.sr.gameObject);
                puffs.RemoveAt(i);
                continue;
            }
            if (p.fizzle)   // a planned stone that could not rise: it crumbles where it was shown
            {
                p.sr.transform.localScale = Vector3.one * p.size;   // at its full, grown size
                p.sr.color = new Color(p.tint.r, p.tint.g, p.tint.b, p.tint.a * (1f - k));
                continue;
            }
            p.sr.transform.localScale = Vector3.one * Mathf.Lerp(p.size * 0.7f, p.size * 1.3f, k);
            p.sr.color = new Color(1f, 1f, 1f, 0.7f * (1f - k));
        }
    }

    void Show(Foe f, Sprite s)
    {
        if (s == null || f.shown == s) return;
        f.shown = s;
        f.felt.sprite = s;
        f.look.sprite = s;   // the own renderer keeps the same shape (frost), drawn clear
    }

    // The Builder's wall-to-be: its blinking squares drawn as the paper stones about to go up (their
    // colour and blink are the Builder's own)
    void Stones(Foe f)
    {
        var b = (Builder)f.enemy;
        if (Ghosts == null || stones.Length == 0) return;
        if (!(Ghosts.GetValue(b) is List<SpriteRenderer> ghosts)) return;
        if (ghosts.Count > 0) f.planned.Clear();
        foreach (SpriteRenderer g in ghosts)
        {
            if (g == null || stonedGhosts.Contains(g)) continue;
            stonedGhosts.Add(g);
            if (runes != null) g.sprite = runeSteps != null ? runeSteps[0] : runes;   // a spell on the floor where a stone will rise
            else if (magic != null) g.sprite = magic[0];
            else
            {
                int pick = Mathf.Abs(Mathf.RoundToInt(g.transform.position.x * 7f + g.transform.position.y * 13f)) % stones.Length;
                g.sprite = stones[pick];
            }
        }
        int beat = StopMotion.Frame;
        foreach (SpriteRenderer g in ghosts)   // the Builder's own blink, brighter, in the runes' own amber
        {
            if (g == null || (runes == null && magic == null)) continue;
            g.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g.color.a * 1.6f));
            bool isRunes = g.sprite == runes || (runeSteps != null && System.Array.IndexOf(runeSteps, g.sprite) >= 0);
            if (isRunes)   // breathing on the beat: a pulse and a little lift, never turned, so the
            {              // stone that rises carries these same runes in this same place
                if (!runeHome.ContainsKey(g)) { runeHome[g] = g.transform.position; runeBorn[g] = Time.time; }
                // Only what will really rise: the Builder's own clear-spot test (the one its Build uses) on
                // this spot; someone standing on it, gold or a rock there: the runes go dark until it clears
                bool free = FreeSpot == null || (bool)FreeSpot.Invoke(b, new object[] { (Vector2)runeHome[g] });
                // a spell that will fail: someone, gold or a rock on the spot now, or a wall going up first that
                // will block it. It keeps growing with the others, but in burnt-out black
                bool doomed = !free || Contested(b, runeHome[g]);
                f.planned.Add(runeHome[g]);
                f.plannedSize = g.transform.lossyScale.x;
                if (doomed) g.color = Charred;
                if (runeSteps != null)   // lit from the sigil out, in held steps, reaching the edge as the stone rises
                {
                    float progress = (Time.time - runeBorn[g]) / Mathf.Max(0.1f, b.windup);
                    g.sprite = runeSteps[Mathf.Clamp(Mathf.FloorToInt(progress * runeSteps.Length), 0, runeSteps.Length - 1)];
                }
                bool up = ((beat + Mathf.RoundToInt(g.transform.position.x * 5f)) & 1) == 0;
                g.transform.position = runeHome[g] + Vector3.up * (up ? 0.04f : 0f);
                float k = up ? 1.06f : 0.97f;
                g.transform.localScale = new Vector3(runeScale(g) * k, runeScale(g) * k, 1f);
            }
        }
        stonedGhosts.RemoveWhere(g => g == null);
        var dead = new List<SpriteRenderer>();
        foreach (SpriteRenderer g in runeHome.Keys) if (g == null) dead.Add(g);
        foreach (SpriteRenderer g in dead) { runeHome.Remove(g); runeSize.Remove(g); runeBorn.Remove(g); }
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
