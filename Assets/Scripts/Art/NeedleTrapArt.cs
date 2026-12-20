using System.Collections.Generic;
using UnityEngine;

// Art: one of the Needle Meowmeow's needle traps (the hunter redesign, docs/art-requests-gameplay.md).
// Look only: gameplay (Butian) owns when a needle flies, plants, catches and is cut, and calls this.
//
// The cat's own needle and thread are the source of truth, so a trap is drawn from the same pieces:
// the needle cut from the cat's painting (Fx/NeedleFly), and every bit of thread (trail, stitch ring, snare,
// snap) a hairline in the crimson painted in its pictures: its painted thread, not a rope.
//
// How a gameplay script drives it (it never moves the root; place the root where the needle is):
//   art.Fly(direction)            the needle in flight, a red thread trailing behind it
//   art.Plant()                   it lands: a felt puff, then the red stitch ring sews itself in
//   art.progress = 0..1           while State.Sewing: how much of the ring is sewn (1 = armed)
//   art.Arm()                     the finished trap; with a decoy it looks like a pickup and blinks
//                                 back to the trap (3 quick flickers) every revealEvery seconds
//   art.DisguiseAs(kind, scale)   pick the pickup it pretends to be (scale: the real one's lossyScale)
//   art.Unpick()                  the player is holding J on it: progress 0..1 pulls stitches out,
//                                 the rest loosen
//   art.Spring()                  it caught the pig: the thread snare wraps the feet (put the root there)
//   art.Cut()                     cut or unpicked: the thread snaps, a puff, then it is gone (Done)
// Revealed tells gameplay whether the trap shows as a trap right now (always true without a decoy).
[DisallowMultipleComponent]
public class NeedleTrapArt : MonoBehaviour
{
    public enum State { Flying, Sewing, Armed, Unpicking, Sprung, Cut }
    public enum Decoy { None, GoldSmall, GoldMedium, GoldLarge, Diamond, Heart }

    [Header("Driven by gameplay")]
    public State state = State.Armed;
    [Range(0f, 1f)] public float progress = 1f;
    public Decoy decoy = Decoy.None;
    public Vector2 flyDirection = Vector2.right;

    [Header("Look")]
    [Tooltip("The crimson of the thread painted in the cat's own pictures (sampled from Needle_Prowl)")]
    public Color threadColor = new Color(0.6f, 0.16f, 0.18f);
    [Tooltip("World radius of the stitch ring")]
    public float ringRadius = 0.42f;
    [Tooltip("Seconds between the decoy's blinks back to the trap")]
    public float revealEvery = 3f;
    [Tooltip("Seconds each blink lasts: it flickers trap / decoy on the pose beat, 3 flickers in 0.6 s")]
    public float revealFor = 0.6f;

    [Header("Review")]
    [Tooltip("Plays fly, sew, armed (with blinks), unpick, cut in a loop by itself")]
    public bool previewCycle;

    public bool Revealed { get; private set; } = true;
    public bool Done { get; private set; }

    // world sizes, matched to the cat: its needle is about 1.0 unit long in the prowl pose
    const float NeedleLength = 0.62f;     // a thrown needle, a little shorter than the one it fences with
    const float PlantedSize = 0.52f;      // the needle and its torn dent, tinted into the floor
    const float PoofSize = 0.6f;
    const int RingStitches = 22;   // a dense running stitch, so the thin ring still reads as a line
    // The cat's painted thread is a hairline (2-3 px in its 576 px poses, about 0.01 units): the trap's thread is
    // as thin as still reads on screen, so it is the same thread, not a rope
    const float ThreadWidth = 0.03f;   // a hair over the painted one: the ring sits on the dark floor, not on the cat's cream outline
    static readonly Vector2 StitchSize = new Vector2(0.09f, ThreadWidth);

    SpriteRenderer needle, planted, decoyLook, poof;
    LineRenderer tail, snare, snapA, snapB;
    readonly List<SpriteRenderer> ring = new List<SpriteRenderer>();
    readonly List<Vector3> trail = new List<Vector3>();
    Sprite stitchArt;
    State shown = (State)(-1);
    float enteredAt, poofAt = -1f;
    int lastFrame = int.MinValue;
    float seed;

    public void Fly(Vector2 direction) { if (direction.sqrMagnitude > 0.0001f) flyDirection = direction.normalized; state = State.Flying; }
    public void Plant() { state = State.Sewing; progress = 0f; }
    public void Arm() { state = State.Armed; progress = 1f; }
    public void Unpick() { state = State.Unpicking; progress = 0f; }
    public void Spring() { state = State.Sprung; }
    public void Cut() { state = State.Cut; }

    public void DisguiseAs(Decoy kind, Vector3 scale)
    {
        decoy = kind;
        EnsureParts();
        decoyLook.sprite = kind == Decoy.None ? null : ArtLibrary.Get("Objects/Decoy_" + kind);
        decoyLook.transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);
    }

    void Awake()
    {
        EnsureParts();
        stitchArt = ArtLibrary.Get("Fx/Stitch");
        seed = Random.value * 10f;
        if (decoy != Decoy.None && decoyLook.sprite == null) DisguiseAs(decoy, Vector3.one * 0.5f);
    }

    SpriteRenderer Part(string name, string art, float worldSize, int order)
    {
        Transform t = transform.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(transform, false); }
        var sr = t.GetComponent<SpriteRenderer>();
        if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        if (art != null && sr.sprite == null) sr.sprite = ArtLibrary.Get(art);
        if (sr.sprite != null && worldSize > 0f)
            t.localScale = Vector3.one * (worldSize / Mathf.Max(0.001f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y)));
        sr.enabled = false;
        return sr;
    }

    public void EnsureParts()
    {
        if (needle != null) return;
        planted = Part("Planted", "Fx/NeedlePlanted", PlantedSize, 1);
        planted.color = new Color(0.7f, 0.58f, 0.5f);   // the torn dent takes the mine floor's colour; the steel stays readable
        decoyLook = Part("Decoy", null, 0f, 1);
        needle = Part("Needle", "Fx/NeedleFly", NeedleLength, 3);
        poof = Part("Poof", "Fx/FeltPoof", PoofSize, 4);
        tail = Thread("Tail", 2);
        snare = Thread("Snare", 3);
        snapA = Thread("SnapA", 3);
        snapB = Thread("SnapB", 3);
    }

    // every bit of thread is a line of the same hairline width and crimson
    LineRenderer Thread(string name, int order)
    {
        Transform t = transform.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(transform, false); }
        var line = t.GetComponent<LineRenderer>();
        if (line == null)
        {
            line = t.gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = ThreadWidth;
            line.numCapVertices = 1;
            line.numCornerVertices = 1;
            line.sortingOrder = order;
            line.alignment = LineAlignment.TransformZ;
            line.material = new Material(Shader.Find("Sprites/Default"));
        }
        line.positionCount = 0;
        return line;
    }

    static void Lay(LineRenderer line, Vector3[] pts, Color c)
    {
        int n = pts == null ? 0 : pts.Length;
        if (line.positionCount != n) line.positionCount = n;
        for (int i = 0; i < n; i++) line.SetPosition(i, pts[i]);
        line.startColor = line.endColor = c;
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        if (previewCycle) Preview();
        if (state != shown) Enter();
        int frame = StopMotion.Frame;
        bool beat = frame != lastFrame;
        lastFrame = frame;
        Draw(beat);
    }

    void Enter()
    {
        State was = shown;
        shown = state;
        enteredAt = Time.time;
        Done = false;
        if (state == State.Flying) trail.Clear();
        if (state == State.Sewing || state == State.Cut || (state == State.Sprung && was != State.Sprung)) poofAt = Time.time;
    }

    void Draw(bool beat)
    {
        float t = Time.time - enteredAt;
        bool flying = state == State.Flying;
        bool cut = state == State.Cut;
        bool sprung = state == State.Sprung;

        // the decoy: shows while armed, except for a blink every revealEvery seconds (on the pose clock)
        bool disguised = decoy != Decoy.None && decoyLook.sprite != null && state == State.Armed;
        bool blink = false;
        if (disguised)
        {
            float cyc = StopMotion.Snap((Time.time + seed) % Mathf.Max(0.5f, revealEvery), StopMotion.Pose);
            blink = cyc < revealFor && Mathf.FloorToInt(cyc * StopMotion.Pose) % 2 == 0;
        }
        Revealed = !disguised || blink;
        decoyLook.enabled = disguised && !blink;

        bool trapShown = (state == State.Sewing || state == State.Armed || state == State.Unpicking) && Revealed;
        planted.enabled = trapShown;

        // flight: the needle points along its path; the thread trails from its eye
        needle.enabled = flying;
        if (flying)
        {
            float ang = Mathf.Atan2(flyDirection.y, flyDirection.x) * Mathf.Rad2Deg;
            needle.transform.localPosition = Vector3.zero;
            needle.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            Vector3 eye = transform.position - (Vector3)(flyDirection * NeedleLength * 0.48f);
            if (trail.Count == 0 || (trail[trail.Count - 1] - eye).sqrMagnitude > 0.004f)
            {
                trail.Add(eye);
                if (trail.Count > 40) trail.RemoveAt(0);
            }
        }
        // thread trails only in flight; once planted the stitch ring is the thread
        SetTail(flying ? trail : null, 1f);

        DrawRing(trapShown, beat);

        // sprung: the thread wraps the pig's feet in a figure eight, pulling tighter and looser on the beat
        if (sprung)
        {
            if (beat || snare.positionCount == 0)
            {
                float tug = (StopMotion.Frame & 1) == 0 ? 1f : 0.86f;
                var pts = new Vector3[25];
                for (int i = 0; i < pts.Length; i++)
                {
                    float a = i / (float)(pts.Length - 1) * Mathf.PI * 2f;
                    pts[i] = transform.position + new Vector3(Mathf.Cos(a) * 0.2f * tug, Mathf.Sin(2f * a) * 0.07f, 0f);
                }
                Lay(snare, pts, threadColor);
            }
        }
        else if (snare.positionCount > 0) snare.positionCount = 0;

        // cut: the thread snaps, two frayed ends springing apart and fading
        if (cut && t < 0.5f)
        {
            float k = StopMotion.Snap(t, StopMotion.Pose) / 0.5f;
            float d = 0.03f + k * 0.12f;
            Color c = threadColor; c.a = 1f - k;
            Vector3 o = transform.position;
            Lay(snapA, new[] { o + new Vector3(-0.3f - d, -0.02f), o + new Vector3(-0.15f - d, 0.03f), o + new Vector3(-d, 0f), o + new Vector3(-d + 0.02f, 0.04f + k * 0.05f) }, c);
            Lay(snapB, new[] { o + new Vector3(0.3f + d, 0.02f), o + new Vector3(0.15f + d, -0.03f), o + new Vector3(d, 0f), o + new Vector3(d - 0.02f, -0.04f - k * 0.05f) }, c);
        }
        else { snapA.positionCount = 0; snapB.positionCount = 0; }

        float pt = poofAt >= 0f ? StopMotion.Snap(Time.time - poofAt, StopMotion.Pose) : 99f;
        poof.enabled = pt < 0.35f;
        if (poof.enabled)
        {
            float k = 0.6f + pt / 0.35f * 0.6f;
            poof.transform.localScale = Vector3.one * (PoofSize / Mathf.Max(0.001f, poof.sprite.bounds.size.y)) * k;
            poof.color = new Color(1f, 1f, 1f, 1f - pt / 0.35f);
        }
        if (cut && t > 0.55f) Done = true;
    }

    void SetTail(List<Vector3> pts, float alpha)
    {
        int n = pts == null ? 0 : pts.Count;
        if (tail.positionCount != n) tail.positionCount = n;
        for (int i = 0; i < n; i++) tail.SetPosition(i, pts[i]);
        Color c = threadColor; c.a = alpha;
        tail.startColor = tail.endColor = c;
    }

    // The ring: sewn in stitch by stitch while Sewing; pulled out from the last stitch while Unpicking,
    // the stitches still in place working loose (bigger wobble) as the unpick goes on
    void DrawRing(bool on, bool beat)
    {
        if (stitchArt == null) return;
        while (ring.Count < RingStitches)
        {
            var go = new GameObject("RingStitch");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = stitchArt;
            sr.sortingOrder = 2;
            ring.Add(sr);
        }
        int count = RingStitches;
        float loose = 0f;
        if (state == State.Sewing) count = Mathf.RoundToInt(RingStitches * Mathf.Clamp01(progress));
        else if (state == State.Unpicking)
        {
            count = Mathf.RoundToInt(RingStitches * (1f - Mathf.Clamp01(progress)));
            loose = Mathf.Clamp01(progress);
        }
        Vector2 size = stitchArt.bounds.size;
        Vector3 lossy = transform.lossyScale;
        Vector3 scale = new Vector3(StitchSize.x / Mathf.Max(0.001f, size.x) / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                                    StitchSize.y / Mathf.Max(0.001f, size.y) / Mathf.Max(0.001f, Mathf.Abs(lossy.y)), 1f);
        int frame = StopMotion.Frame;
        for (int i = 0; i < ring.Count; i++)
        {
            SpriteRenderer s = ring[i];
            bool show = on && i < count;
            s.enabled = show;
            if (!show) continue;
            float a = (90f - i * 360f / RingStitches) * Mathf.Deg2Rad;   // sewn clockwise from the top
            float r = ringRadius;
            float wob = 0f;
            if (loose > 0f)
            {
                float h = Mathf.Sin(i * 12.9898f + frame * 1.7f + seed);
                r += h * 0.05f * loose;
                wob = h * 25f * loose;
            }
            // rings are seen from above, a little squashed like the floor
            s.transform.position = transform.position + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.78f, 0f);
            s.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f + wob);
            s.transform.localScale = scale;
            s.color = threadColor;
        }
    }

    // --- Review: the whole life of a trap by itself ----------------------------------------------
    float previewAt;
    int previewStep;
    bool previewStarted;
    Vector3 previewHome;
    static readonly State[] PreviewStates = { State.Flying, State.Sewing, State.Armed, State.Unpicking, State.Cut };
    static readonly float[] PreviewHolds = { 0.5f, 0.9f, 4.2f, 1.0f, 0.8f };

    void Preview()
    {
        if (!previewStarted) { previewStarted = true; previewAt = Time.time; previewStep = 0; previewHome = transform.position; }
        float t = Time.time - previewAt;
        if (t >= PreviewHolds[previewStep])
        {
            previewAt = Time.time; t = 0f;
            previewStep = (previewStep + 1) % PreviewStates.Length;
            if (previewStep == 0) transform.position = previewHome;
        }
        state = PreviewStates[previewStep];
        float k = t / PreviewHolds[previewStep];
        if (state == State.Flying) transform.position = previewHome - (Vector3)(flyDirection * 2.2f * (1f - k));
        else transform.position = previewHome;
        if (state == State.Sewing || state == State.Unpicking) progress = StopMotion.Snap(k, 12f);
        if (state == State.Armed) progress = 1f;
    }
}
