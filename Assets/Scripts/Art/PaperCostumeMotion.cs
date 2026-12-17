using UnityEngine;

// Art: a costume's own little performance, on twos like the rest of the puppet (StopMotion.Pose a second).
// It only moves the costume's own pieces (children PaperCostume made), never the hero or anything gameplay
// reads, and it sets their pose from scratch each picture, so nothing builds up.
//   move   the hanging piece (bandana tip, scarf end, braid) trails behind the motion and swings past rest
//          when the hero stops, like the ears; the hat bobs with the step
//   hit    the hat jumps off the head and lands back with a squash; a redrawn happy eye gives way to the hero's own
//   skill  Hulk's charge: the braid streams straight back. Elsa's breath: the bobble hat jolts back with
//          the recoil. Mr. Hyde's skill: the helmet lamp lights up. JK. Rolling's roll turns the whole
//          drawing (the costume rides it), her goggles snap down over her eyes and her scarf streams out.
public class PaperCostumeMotion : MonoBehaviour
{
    public Transform hat, swing, lamp, lampGlow;   // pivots: the hat's at its brim, the swing's at its top
    public bool flap;                    // the hanging piece is tied cloth (bandana, scarf): it flutters from a fixed top edge, never turns
    public float hatHeight;              // the hat's height in the drawing's units, for the hop
    public string hero;
    public SpriteRenderer[] eyeMarks, ownEyes;   // a redrawn eye (Elsa's happy eye) and the hero's own eye parts under it
    public SpriteRenderer tintFrom;      // a redrawn body takes the hero's own body tint (blocking blue...), every frame
    public SpriteRenderer[] tintTo;
    public GameObject[] tiredEyes;       // the cat's tired eyes: while they show, the redrawn eyes step aside
    public Transform visor;          // goggles on the hat: down over the eyes while the skill is on
    public Vector3 visorDrop;        // from their place on the hat to over the eyes
    public bool showcase;            // a shop's display copy (no player): it performs on a loop, a few steps, the skill, a hop
    float Now => showcase ? Time.unscaledTime : Time.time;   // a shop screen pauses the map: the showcase keeps real time

    // a skin's own moving piece (PaperCostume.Role Tail..Dangle): its pivot, where it rests, how big it is
    public class Mover
    {
        public Transform t; public PaperCostume.Role role; public Vector3 rest, shift; public float size, width; public int index;
        public SpriteRenderer r; public Vector3 scale = Vector3.one; public float up, grow = 1.1f;
        // a tail: its felt strip, drawn in front of her (wrapped) or behind her (out); its middle line at rest, where it
        // leaves her when out, half its width; and the pose it is in
        public Mesh mesh; public MeshRenderer felt; public int front, back;
        public Vector2[] spine; public Vector2 behindRoot; public float halfWidth;
        public float[] length, heading; public Vector3[] verts;
        public int pose = -1, beat = int.MinValue, still = 99;
    }
    public Mover[] movers;
    public bool tipHat;                  // the hat is raised and tipped while the hero braces
    public SpriteRenderer[] flakes;      // frost flakes drifting down from snowFrom..snowTo
    public Vector3 snowFrom, snowTo;
    public float snowFall;
    static readonly float[] hopLift = { 0.9f, 1.6f, 2.0f, 2.1f, 1.7f, 0.9f, 0f, 0f, 0f };
    static readonly float[] hopSpin = { 12f, -6f, 16f, -10f, 10f, -6f, 0f, 0f, 0f };
    Vector3 visorRest; float visorDown;

    PlayerCharacter player;
    Transform drawing;
    float boxWidth;
    Vector3 lastAt;
    Vector2 velocity;                    // the drawing's own units a second (its left/right as drawn)
    float swingAngle, swingSpeed, gait;
    float hitAt = -10f;
    int lastLives = -1, lastFrame = -1;
    SpriteRenderer lampLight, glowLight;
    float lampOnAt = -10f;
    Vector3 lampScale, glowScale;

    Color tintRest = Color.white;
    static float Ratio(float now, float rest) => rest > 0.01f ? Mathf.Clamp(now / rest, 0f, 1.5f) : 1f;

    public void Init(PlayerCharacter p, Transform drawingRoot, float width)
    {
        if (tintFrom != null) tintRest = tintFrom.color;
        player = p; drawing = drawingRoot; boxWidth = Mathf.Max(0.0001f, width);
        lastAt = drawing.position;
        if (visor != null) visorRest = visor.localPosition;
        if (lamp != null) { lampLight = lamp.GetComponent<SpriteRenderer>(); lampScale = lamp.localScale; }
        if (lampGlow != null) { glowLight = lampGlow.GetComponent<SpriteRenderer>(); glowScale = lampGlow.localScale; }
    }

    void LateUpdate()
    {
        if ((player == null && !showcase) || drawing == null) return;
        if (tintFrom != null && tintTo != null)
        {
            // only the change from the body's resting colour (its felt colour is its tint; the new body has its own)
            Color now = tintFrom.color;
            Color k = new Color(Ratio(now.r, tintRest.r), Ratio(now.g, tintRest.g), Ratio(now.b, tintRest.b), 1f);
            foreach (SpriteRenderer t in tintTo) if (t != null) { k.a = t.color.a; t.color = k; }
        }
        // the showcase loop (5 s): two seconds of walking on the spot, the skill from 2.5 s to 4 s, a hat hop at 4.2 s
        float loop = Now % 5f;
        if (showcase && loop >= 4.2f && Now - hitAt > 1f) hitAt = Now;
        GameManager gm = player != null ? GameManager.Instance : null;
        if (gm != null)
        {
            if (lastLives >= 0 && gm.Lives < lastLives) hitAt = Now;
            lastLives = gm.Lives;
        }
        if (StopMotion.Enabled)
        {
            int frame = StopMotion.Frame;
            if (frame == lastFrame) return;      // hold the picture between beats
            lastFrame = frame;
        }
        float dt = StopMotion.Enabled ? 1f / StopMotion.Pose : Time.deltaTime;
        Vector3 at = drawing.position;
        Vector2 moved = drawing.InverseTransformVector(at - lastAt) / Mathf.Max(0.0001f, dt);
        lastAt = at;
        velocity = Vector2.Lerp(velocity, moved, 0.6f);
        float speed = velocity.x / boxWidth;     // widths a second, signed along the drawing's left/right
        bool walking = velocity.magnitude / boxWidth > 0.4f;
        if (showcase) { walking = loop < 2f; speed = walking ? 0.9f : 0f; }
        if (walking) gait += 1f;
        bool skill = showcase ? loop >= 2.5f && loop < 4f : player.SkillActive;

        if (swing != null)
        {
            if (flap)
            {
                // tied cloth: its top edge stays put; the loose tip stretches out with speed and flutters each
                // step, and springs back past rest when the hero stops
                float target = Mathf.Clamp01(Mathf.Abs(speed) * 0.5f);
                if (skill && hero == PaperCostume.Cat) target = 1.6f;   // her roll: the scarf streams right out
                if (skill && hero == PaperCostume.Penguin) target = 1.1f;   // her breath: the scarf blows back
                swingSpeed += (target - swingAngle) * 0.55f;
                swingSpeed *= 0.55f;
                swingAngle += swingSpeed;
                float flutter = walking ? (gait % 2f < 1f ? 0.07f : -0.03f) : 0f;
                float sy = 1f + 0.16f * swingAngle + flutter;
                swing.localScale = new Vector3(1f - (sy - 1f) * 0.35f, sy, 1f);
                swing.localRotation = Quaternion.identity;
            }
            else
            {
                // hanging from one point (a braid): trails the motion, overshoots when the hero stops
                float target = Mathf.Clamp(-speed * 6f, -22f, 22f);
                if (skill && hero == PaperCostume.Rhino) target = 40f;   // the drawing faces left: its back is +x, where the braid streams
                swingSpeed += (target - swingAngle) * 0.55f;
                swingSpeed *= 0.55f;
                swingAngle += swingSpeed;
                float wobble = walking ? (gait % 2f < 1f ? 3f : -3f) : 0f;
                swing.localRotation = Quaternion.Euler(0f, 0f, swingAngle + wobble);
            }
        }

        if (hat != null)
        {
            float since = Now - hitAt;
            int pose = Mathf.FloorToInt(since * StopMotion.Pose);
            // the hop: knocked high off the head, spinning a little, a short hang at the top, then down with a squash
            float[] lift = { 0.9f, 1.6f, 2.0f, 2.1f, 1.7f, 0.9f, 0f, 0f, 0f };
            float[] squashY = { 1.1f, 1.06f, 1f, 1f, 1f, 1.04f, 0.72f, 0.9f, 1f };
            float[] spin = { 12f, -6f, 16f, -10f, 10f, -6f, 0f, 0f, 0f };
            float y = 0f, sy = 1f, tilt = 0f;
            // on the shop's stage a lower hop, so the hat never flies into the skin's name above
            if (pose >= 0 && pose < lift.Length) { y = lift[pose] * hatHeight * (showcase ? 0.3f : 1f); sy = squashY[pose]; tilt = spin[pose]; }
            else if (skill && tipHat) { y = 0.35f * hatHeight; tilt = 18f; }   // raised and tipped while he braces: "good day"
            else if (walking) y = (gait % 2f < 1f ? 0.04f : 0f) * hatHeight;
            if (skill && hero == PaperCostume.Penguin) tilt -= 16f;   // jolted back by the breath's recoil (her back is +x as drawn)
            hat.localPosition = new Vector3(hat.localPosition.x, BaseY + y, 0f);
            hat.localScale = new Vector3(2f - sy, sy, 1f);
            hat.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        if (visor != null)
        {
            // snap down in two pictures as the roll starts, back up in two after
            visorDown = Mathf.MoveTowards(visorDown, skill ? 1f : 0f, 0.5f);
            visor.localPosition = visorRest + visorDrop * visorDown;
        }

        if (eyeMarks != null)
        {
            // hurt: the happy eye steps aside and her own eye shows, squeezing shut with the puppet's flinch
            bool hurt = !showcase && Now - hitAt < 1.1f;   // the shop's pretend hit only hops the hat: no puppet squeezes the own eyes there
            bool tired = false;
            if (tiredEyes != null) foreach (GameObject t in tiredEyes) if (t != null && t.activeInHierarchy) tired = true;
            foreach (SpriteRenderer m in eyeMarks) if (m != null) { Color c = m.color; c.a = hurt || tired ? 0f : 1f; m.color = c; }
            if (ownEyes != null) foreach (SpriteRenderer e in ownEyes) if (e != null) { Color c = e.color; c.a = hurt ? 1f : 0f; e.color = c; }
        }

        if (lampLight != null)
        {
            // the lamp blazes while the skill is on: a warm glow and a pulsing, turning sparkle, fading over a few pictures after
            if (skill) lampOnAt = Now;   // Mr. Hyde's lamp while he braces; Hulk's horn glint in the charge
            float after = Now - lampOnAt;
            float strength = after <= 0.01f ? 1f : Mathf.Clamp01(1f - after / 0.4f);
            strength = Mathf.Round(strength * 3f) / 3f;               // fades in steps, like paper cut-outs
            bool beat = lastFrame % 2 == 0;
            Color c = lampLight.color; c.a = strength; lampLight.color = c;
            lamp.localScale = lampScale * (beat ? 1.25f : 0.95f);
            lamp.localRotation = Quaternion.Euler(0f, 0f, beat ? 0f : 22f);
            if (glowLight != null)
            {
                Color g = glowLight.color; g.a = strength * (beat ? 0.85f : 0.65f); glowLight.color = g;
                lampGlow.localScale = glowScale * (beat ? 1.1f : 1f);
            }
        }

        Perform(walking, skill);
    }

    // each skin's own effect, one pose a beat (see PaperCostume.Role)
    void Perform(bool walking, bool skill)
    {
        int b = Mathf.FloorToInt(Now * StopMotion.Pose);           // the beat (real time in the shop, game time in play)
        float since = Now - hitAt;
        int hit = Mathf.FloorToInt(since * StopMotion.Pose);       // pictures since the last hit
        bool tired = player is CatController cat && cat.IsTired;
        bool step = gait % 2f < 1f;
        if (movers != null)
            foreach (Mover m in movers)
            {
                if (m.t == null) continue;
                float a = 0f; Vector3 p = m.rest; float s = 1f;
                switch (m.role)
                {
                    case PaperCostume.Role.Tail:
                        PoseTail(m, b, hit, skill, tired, walking);
                        break;
                    case PaperCostume.Role.Puff:
                    {
                        // a snort: the puff blows out of the nose, swells and drifts off, then is gone
                        int every = skill ? 3 : 22;
                        int k = (b + 7) % every;
                        float[] grow = { 0.55f, 0.9f, 1.1f, 1.2f }, fade = { 1f, 1f, 0.65f, 0.3f }, off = { 0f, 0.3f, 0.6f, 0.9f };
                        bool on = k < 4;
                        if (m.r != null) { Color c = m.r.color; c.a = on ? fade[k] : 0f; m.r.color = c; }
                        if (on) { s = grow[k]; p += new Vector3(-off[k] * m.width, off[k] * 0.3f * m.size, 0f); }
                        break;
                    }
                    case PaperCostume.Role.Plume:
                        // springs from its base: flails on a hit, bends with the steps, pinned back in the skill
                        if (hit >= 0 && hit < 6) a = new[] { 18f, -14f, 12f, -8f, 5f, -2f }[hit];
                        else if (skill) a = hero == PaperCostume.Cat ? 24f : -10f;
                        else if (walking) a = step ? 9f : -5f;
                        else { int k = b % 20; a = k < 3 ? new[] { 4f, 6f, 2f }[k] : 0f; }
                        break;
                    case PaperCostume.Role.Shield:
                        // up and over him in three pictures while he braces (he hides behind it, his helmet peeking over), down in three after
                        m.up = Mathf.MoveTowards(m.up, skill ? 1f : 0f, 0.34f);
                        p += m.shift * m.up; s = 1f + (m.grow - 1f) * m.up; a = -6f * m.up;
                        break;
                    case PaperCostume.Role.Rattle:
                    {
                        // knocked off with a hit like a hat; otherwise clattering, the two plates out of step
                        bool odd = m.index % 2 == 1;
                        if (hit >= 0 && hit < hopLift.Length && hopLift[hit] > 0f)
                        { p += new Vector3(0f, hopLift[hit] * m.size * (showcase ? 0.6f : 1.2f), 0f); a = hopSpin[hit] * (odd ? -1.4f : 1.4f); }
                        else if (skill) a = (b % 2 == 0) != odd ? 12f : -10f;
                        else if (walking) a = step != odd ? 7f : -4f;
                        break;
                    }
                    case PaperCostume.Role.Dangle:
                        // popped out by a hit: it falls and swings upside down from its chain, then pops back
                        if (since >= 0f && since < 1.6f) a = new[] { 35f, 95f, 160f, 205f, 170f, 192f, 176f, 184f, 180f }[Mathf.Min(hit, 8)];
                        else if (since >= 1.6f && since < 2f) a = new[] { 120f, 50f, 10f, 0f }[Mathf.Min(3, Mathf.FloorToInt((since - 1.6f) * StopMotion.Pose))];
                        else if (walking) a = step ? 3f : -2f;
                        break;
                }
                m.t.localPosition = p;
                m.t.localRotation = Quaternion.Euler(0f, 0f, a);
                m.t.localScale = new Vector3(s, s, 1f);
            }

        if (flakes != null)
        {
            // frost: five flakes, two beats apart, fall from the icicles over eight beats, swaying, then fade;
            // a short flurry now and then, a steady fall all through her breath
            int cycle = skill ? 10 : 36;
            float[] along = { 0.15f, 0.62f, 0.38f, 0.85f, 0.5f };
            for (int i = 0; i < flakes.Length; i++)
            {
                SpriteRenderer f = flakes[i];
                if (f == null) continue;
                int age = ((b - i * 2) % cycle + cycle) % cycle;
                bool on = age < 8;
                Color c = f.color; c.a = on ? (age < 5 ? 1f : (8 - age) / 4f) : 0f; f.color = c;
                if (!on) continue;
                Vector3 from = Vector3.Lerp(snowFrom, snowTo, along[i % along.Length]);
                float sway = (age % 2 == 0 ? 1f : -1f) * snowFall * 0.06f;
                f.transform.localPosition = from + new Vector3(sway, -snowFall * age / 8f, 0f);
                f.transform.localRotation = Quaternion.Euler(0f, 0f, age * 25f);
            }
        }
    }

    // a tail's poses. Wrapped: round her front, as the sketch has it, the tip flicking now and then (and curled into a
    // hook while she rolls). Up: when she walks it comes out behind her and stands in a soft question mark, swaying
    // with her steps, until she has sat a moment. Startled: on a hit it shoots straight up behind her, bristling.
    // Between wrapped and out it passes one picture laid along the floor behind her, the way a cat unwraps its tail
    const int Wrapped = 0, Floor = 1, Up = 2, Startled = 3;
    void PoseTail(Mover m, int b, int hit, bool skill, bool tired, bool walking)
    {
        if (m.mesh == null || b == m.beat) return;               // one pose a beat, like the rest of the puppet
        m.beat = b;
        m.still = walking ? 0 : m.still + 1;
        int want; float flick = 0f;
        if (skill) { want = Wrapped; flick = b % 2 == 0 ? 85f : 100f; }
        else if (hit >= 0 && hit < 8) want = Startled;
        else if (tired) want = Wrapped;
        else if (m.still < 5) want = Up;
        else { want = Wrapped; int k = b % 26; flick = k < 6 ? new[] { 30f, 70f, 45f, 75f, 35f, 10f }[k] : 0f; }
        int show = want;
        if (m.pose >= 0 && m.pose != Floor && (m.pose == Wrapped) != (want == Wrapped) && want != Startled) show = Floor;
        m.pose = show;
        if (m.felt != null) m.felt.sortingOrder = show == Wrapped ? m.front : m.back;

        int n = m.length.Length;
        var head = new float[n];
        for (int i = 0; i < n; i++)
        {
            float s = (i + 0.5f) / n;
            switch (show)
            {
                case Wrapped: head[i] = m.heading[i] + flick * Mathf.Pow(Mathf.Max(0f, (s - 0.55f) / 0.45f), 1.6f); break;
                case Floor: head[i] = 183f - 75f * Mathf.Pow(Mathf.Clamp01((s - 0.55f) / 0.45f), 1.5f); break;
                case Up:
                    head[i] = 195f - 155f * Mathf.Pow(s, 1.15f) + (m.still == 0 ? 10f : 4f) * Mathf.Sin(b * 0.9f - 3f * s) * s;
                    break;
                default:
                    float e = Mathf.SmoothStep(0f, 1f, s / 0.35f);
                    head[i] = 150f - 45f * e + 12f * Mathf.Sin(b * 2.1f) * Mathf.Clamp01((s - 0.6f) / 0.4f);
                    break;
            }
        }
        float wide = show == Startled ? (hit < 3 ? 1.35f : 1.2f) : 1f;   // bristling
        Lay(m, show == Wrapped ? m.spine[0] : m.behindRoot, head, wide);
    }

    // measure a tail's line at rest and lay it there
    public static void LayTail(Mover m)
    {
        int n = m.spine.Length - 1;
        m.length = new float[n]; m.heading = new float[n];
        float last = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector2 d = m.spine[i + 1] - m.spine[i];
            m.length[i] = d.magnitude;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (i > 0) a = last + Mathf.DeltaAngle(last, a);     // no jumps of 360
            m.heading[i] = last = a;
        }
        Lay(m, m.spine[0], m.heading, 1f);
    }

    // walk the line out from its root, segment by segment at the given headings, and set the felt across it
    static void Lay(Mover m, Vector2 root, float[] head, float wide)
    {
        int n = head.Length;
        var pts = new Vector2[n + 1];
        pts[0] = root;
        for (int i = 0; i < n; i++)
        {
            float a = head[i] * Mathf.Deg2Rad;
            pts[i + 1] = pts[i] + m.length[i] * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
        if (m.verts == null) m.verts = new Vector3[(n + 1) * 3];
        float hw = m.halfWidth * wide;
        for (int i = 0; i <= n; i++)
        {
            Vector2 t = pts[Mathf.Min(n, i + 1)] - pts[Mathf.Max(0, i - 1)];
            t = t.sqrMagnitude > 1e-12f ? t.normalized : Vector2.right;
            Vector2 left = new Vector2(-t.y, t.x);
            for (int j = 0; j < 3; j++) m.verts[i * 3 + j] = pts[i] + (j - 1) * hw * left;
        }
        m.mesh.vertices = m.verts;
        m.mesh.RecalculateBounds();
    }

    float baseY = float.NaN;
    float BaseY
    {
        get { if (float.IsNaN(baseY)) baseY = hat.localPosition.y; return baseY; }
    }
}
