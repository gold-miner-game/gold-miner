using System.Collections.Generic;
using UnityEngine;

// Art: the Needle Meowmeow's thread trap, a red thread strung tight across the mine between two sewing
// pins. It is the look only: whoever writes the Needle's gameplay decides where traps go, what a snag does
// to the hero and when the hook snips one; this script only shows it (design in docs/roam-enemies.md).
//
// It must never read as the miners' hook aim (a thin red DASHED line on the floor) or a hook's twine, so:
// a solid, thicker red twine raised to ankle height (a soft shadow lies a little below it), a felt-headed
// sewing pin at each end, and little red knots along it that jiggle on the shared stop-motion beat.
//
// How a gameplay script drives it (it never moves anything but its own pieces):
//   var trap = ThreadTrapArt.Begin(pinPoint);   the cat pushes in the first pin; the thread starts there
//   trap.Pull(needleEye);                       each frame while it runs: the free end follows the needle
//                                                (NeedleMeowmeowArt.NeedleEye gives that point)
//   trap.Tie(secondPin);                        the second pin goes in: the thread pulls tight, knots appear
//   trap.Snag(point);                           something walked into it: it twangs, bent toward the point
//   trap.Snip(point);                           cut (the hook): the two halves curl back to their pins, the
//                                                pins pop out and fall, and it is gone (destroys itself)
//   trap.Clear();                               gone at once, no show (a level ending)
public class ThreadTrapArt : MonoBehaviour
{
    public enum State { Pulling, Tied, Snipped }
    public State state { get; private set; }
    public Vector2 From => from;
    public Vector2 To => to;

    public static readonly Color Red = new Color(0.85f, 0.12f, 0.12f);   // the needle's own thread
    const float Width = 0.035f;           // a sewing thread: fine. Solid, pinned and raised is what tells it from the aim stitch
    const float Lift = 0.09f;             // how far below the thread its shadow lies (ankle height)
    const float KnotSpacing = 1.7f;
    const float KnotSize = 0.17f;      // the picture's square; the knot itself is about 0.12
    const float PinHeight = 0.55f;     // the picture's square, centred on the head: the pin itself is about 0.35 tall
    const int Points = 13;                // along the thread, so a snag can bend it
    const float SnagTime = 0.45f;
    const float CurlTime = 0.4f, PopTime = 0.55f;

    Vector2 from, to;
    LineRenderer line, shadow, halfB, shadowB;
    SpriteRenderer pinA, pinB;
    readonly List<SpriteRenderer> knots = new List<SpriteRenderer>();
    SpriteRenderer curlA, curlB;
    Sprite pinArt, pinDown, knotArt, curlArt;
    float snagAt = -1f, snipAt = -1f;
    Vector2 snagPoint;
    float cutT;

    // --- driving ---------------------------------------------------------------------------------
    public static ThreadTrapArt Begin(Vector2 pin)
    {
        var go = new GameObject("Thread Trap");
        var t = go.AddComponent<ThreadTrapArt>();
        t.from = t.to = pin;
        t.state = State.Pulling;
        t.pinA.enabled = true;
        t.pinA.transform.position = pin;
        return t;
    }

    public void Pull(Vector2 end) { if (state == State.Pulling) to = end; }

    public void Tie(Vector2 pin)
    {
        if (state != State.Pulling) return;
        to = pin;
        state = State.Tied;
        pinB.enabled = true;
        pinB.transform.position = pin;
        Knots();
    }

    public void Snag(Vector2 point) { if (state == State.Tied) { snagAt = Time.time; snagPoint = point; } }

    public void Snip(Vector2 point)
    {
        if (state == State.Snipped) return;
        state = State.Snipped;
        snipAt = Time.time;
        cutT = Mathf.Clamp(Along(point), 0.1f, 0.9f);
        foreach (SpriteRenderer k in knots) k.enabled = false;
        if (!pinB.enabled) { pinB.enabled = true; pinB.transform.position = to; pinB.sprite = null; }   // cut mid-pull: no far pin
        halfB.enabled = shadowB.enabled = true;
        curlA.enabled = curlB.enabled = curlArt != null;
    }

    public void Clear() { Destroy(gameObject); }

    // --- pieces ----------------------------------------------------------------------------------
    void Awake()
    {
        pinArt = ArtLibrary.Get("Fx/Pin");
        pinDown = ArtLibrary.Get("Fx/Pin_Fallen");
        knotArt = ArtLibrary.Get("Fx/Thread_Knot");
        curlArt = ArtLibrary.Get("Fx/Thread_End");
        shadow = Line("Shadow", new Color(0f, 0f, 0f, 0.35f), 0);
        line = Line("Thread", Red, 1);
        shadowB = Line("Shadow B", new Color(0f, 0f, 0f, 0.35f), 0);
        halfB = Line("Thread B", Red, 1);
        halfB.enabled = shadowB.enabled = false;
        pinA = Sprite("Pin A", pinArt, PinHeight, 3);
        pinB = Sprite("Pin B", pinArt, PinHeight, 3);
        pinA.enabled = pinB.enabled = false;
        curlA = Sprite("Curl A", curlArt, 0.22f, 2);
        curlB = Sprite("Curl B", curlArt, 0.22f, 2);
        curlA.enabled = curlB.enabled = false;
    }

    LineRenderer Line(string name, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.material = new Material(Shader.Find("Sprites/Default"));
        l.widthMultiplier = Width;
        l.numCapVertices = 3;
        l.sortingOrder = order;
        l.alignment = LineAlignment.TransformZ;
        l.startColor = l.endColor = c;
        l.positionCount = 0;
        ArtLibrary.Twine(l, 28f, true);   // a fine twist: at the hooks' 9 a unit it reads as a ribbed bar
        return l;
    }

    SpriteRenderer Sprite(string name, Sprite art, float size, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;
        sr.sortingOrder = order;
        if (art != null) go.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, art.bounds.size.y));
        return sr;
    }

    // the knots, spread along a tied thread
    void Knots()
    {
        if (knotArt == null) return;
        int n = Mathf.Max(1, Mathf.FloorToInt(Vector2.Distance(from, to) / KnotSpacing));
        for (int i = 0; i < n; i++)
        {
            SpriteRenderer k = Sprite("Knot", knotArt, KnotSize, 2);
            k.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            knots.Add(k);
        }
    }

    float Along(Vector2 p)
    {
        Vector2 d = to - from;
        return d.sqrMagnitude < 0.0001f ? 0.5f : Vector2.Dot(p - from, d) / d.sqrMagnitude;
    }

    // --- drawing ---------------------------------------------------------------------------------
    void LateUpdate()
    {
        int frame = StopMotion.Frame;

        if (state == State.Snipped) { DrawSnip(); return; }

        // a snag bends the thread toward what hit it, then it springs back and settles, in held steps
        float bend = 0f;
        if (snagAt >= 0f)
        {
            float k = StopMotion.Snap(Time.time - snagAt, StopMotion.Pose) / SnagTime;
            if (k >= 1f) snagAt = -1f;
            else bend = (1f - k) * Mathf.Cos(k * Mathf.PI * 3f);
        }
        float at = snagAt >= 0f ? Mathf.Clamp(Along(snagPoint), 0.1f, 0.9f) : 0.5f;
        Vector2 dir = (to - from).sqrMagnitude > 0.0001f ? (to - from).normalized : Vector2.right;
        Vector2 normal = new Vector2(-dir.y, dir.x);
        float side = snagAt >= 0f ? Mathf.Sign(Vector2.Dot(snagPoint - from, normal)) : 0f;
        float depth = 0.45f * bend * side;

        DrawThread(line, shadow, from, to, i =>
        {
            float t = i / (float)(Points - 1);
            float w = t < at ? t / at : (1f - t) / (1f - at);   // a tent, peaked where it was hit
            float sag = 0.06f * 4f * t * (1f - t);   // thread hangs a little, a rod would not
            return normal * depth * w + Vector2.down * sag;
        });

        // the knots ride the thread and jiggle on the beat, so a still trap still reads as live
        for (int i = 0; i < knots.Count; i++)
        {
            float t = (i + 1f) / (knots.Count + 1f);
            Vector2 p = Vector2.Lerp(from, to, t);
            float w = t < at ? t / at : (1f - t) / (1f - at);
            p += normal * depth * w + Vector2.down * (0.06f * 4f * t * (1f - t));   // on the thread's sag
            float jig = ((frame + i) & 1) == 0 ? 0.025f : -0.025f;   // flips on each picture of the beat
            knots[i].transform.position = p + normal * jig;
        }
    }

    void DrawThread(LineRenderer l, LineRenderer s, Vector2 a, Vector2 b, System.Func<int, Vector2> offset)
    {
        if (l.positionCount != Points) { l.positionCount = Points; s.positionCount = Points; }
        for (int i = 0; i < Points; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (float)(Points - 1)) + offset(i);
            l.SetPosition(i, p);
            s.SetPosition(i, p + Vector2.down * Lift);
        }
    }

    // cut: each half shortens back toward its pin with a curled end, then the pins pop out and fall
    void DrawSnip()
    {
        float e = StopMotion.Snap(Time.time - snipAt, StopMotion.Pose);
        float k = Mathf.Clamp01(e / CurlTime);
        Vector2 cut = Vector2.Lerp(from, to, cutT);
        Vector2 endA = Vector2.Lerp(cut, from, k * 0.85f);
        Vector2 endB = Vector2.Lerp(cut, to, k * 0.85f);
        DrawThread(line, shadow, from, endA, i => Vector2.zero);
        DrawThread(halfB, shadowB, endB, to, i => Vector2.zero);
        curlA.transform.position = endA;
        curlB.transform.position = endB;
        curlB.flipX = true;

        if (e < CurlTime) return;
        float p = (e - CurlTime) / PopTime;
        if (p >= 1f) { Destroy(gameObject); return; }
        // the pins pop: lying on their side, a small hop, fading with the thread
        float hop = Mathf.Sin(Mathf.Min(1f, p * 2f) * Mathf.PI) * 0.18f;
        Color fade = new Color(1f, 1f, 1f, 1f - p);
        Pop(pinA, from, hop, fade, -1f);
        Pop(pinB, to, hop, fade, 1f);
        Color c = Red; c.a = 1f - p;
        line.startColor = line.endColor = halfB.startColor = halfB.endColor = c;
        Color sh = new Color(0f, 0f, 0f, 0.35f * (1f - p));
        shadow.startColor = shadow.endColor = shadowB.startColor = shadowB.endColor = sh;
        curlA.color = curlB.color = fade;
    }

    void Pop(SpriteRenderer pin, Vector2 at, float hop, Color fade, float side)
    {
        if (!pin.enabled || pin.sprite == null) return;
        if (pinDown != null && pin.sprite != pinDown) { pin.sprite = pinDown; pin.transform.localScale = Vector3.one * (PinHeight * 0.6f / Mathf.Max(0.01f, pinDown.bounds.size.y)); }
        pin.flipX = side < 0f;
        pin.transform.position = at + new Vector2(side * 0.12f, hop);
        pin.color = fade;
    }
}
