using UnityEngine;

// Art: a costume's own little performance, on twos like the rest of the puppet (StopMotion.Pose a second).
// It only moves the costume's own pieces (children PaperCostume made), never the hero or anything gameplay
// reads, and it sets their pose from scratch each picture, so nothing builds up.
//   move   the hanging piece (bandana tip, scarf end, braid) trails behind the motion and swings past rest
//          when the hero stops, like the ears; the hat bobs with the step
//   hit    the hat jumps off the head and lands back with a squash
//   skill  Hulk's charge: the braid streams straight back. Elsa's breath: the bobble hat jolts back with
//          the recoil. Mr. Hyde's skill: the helmet lamp lights up. JK. Rolling's roll turns the whole
//          drawing already; the scarf trails it.
public class PaperCostumeMotion : MonoBehaviour
{
    public Transform hat, swing, lamp;   // pivots: the hat's at its brim, the swing's at its top
    public float hatHeight;              // the hat's height in the drawing's units, for the hop
    public string hero;

    PlayerCharacter player;
    Transform drawing;
    float boxWidth;
    Vector3 lastAt;
    Vector2 velocity;                    // the drawing's own units a second (its left/right as drawn)
    float swingAngle, swingSpeed, gait;
    float hitAt = -10f;
    int lastLives = -1, lastFrame = -1;
    SpriteRenderer lampLight;

    public void Init(PlayerCharacter p, Transform drawingRoot, float width)
    {
        player = p; drawing = drawingRoot; boxWidth = Mathf.Max(0.0001f, width);
        lastAt = drawing.position;
        if (lamp != null) lampLight = lamp.GetComponent<SpriteRenderer>();
    }

    void LateUpdate()
    {
        if (player == null || drawing == null) return;
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            if (lastLives >= 0 && gm.Lives < lastLives) hitAt = Time.time;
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
        if (walking) gait += 1f;
        bool skill = player.SkillActive;

        if (swing != null)
        {
            // a spring towards trailing the motion: overshoots when the hero stops, settles in a few pictures
            float target = Mathf.Clamp(-speed * 6f, -22f, 22f);
            if (skill && hero == PaperCostume.Rhino) target = 40f;   // the drawing faces left: its back is +x, where the braid streams
            swingSpeed += (target - swingAngle) * 0.55f;
            swingSpeed *= 0.55f;
            swingAngle += swingSpeed;
            float wobble = walking ? (gait % 2f < 1f ? 3f : -3f) : 0f;
            swing.localRotation = Quaternion.Euler(0f, 0f, swingAngle + wobble);
        }

        if (hat != null)
        {
            float since = Time.time - hitAt;
            int pose = Mathf.FloorToInt(since * StopMotion.Pose);
            // the hop: up, up, falling, down with a squash, back
            float[] lift = { 0.5f, 0.75f, 0.45f, 0f, 0f, 0f };
            float[] squashY = { 1.05f, 1.08f, 1f, 0.8f, 0.92f, 1f };
            float y = 0f, sy = 1f, tilt = 0f;
            if (pose >= 0 && pose < lift.Length) { y = lift[pose] * hatHeight; sy = squashY[pose]; tilt = pose < 3 ? (pose % 2 == 0 ? 8f : -6f) : 0f; }
            else if (walking) y = (gait % 2f < 1f ? 0.04f : 0f) * hatHeight;
            if (skill && hero == PaperCostume.Penguin) tilt -= 16f;   // jolted back by the breath's recoil (her back is +x as drawn)
            hat.localPosition = new Vector3(hat.localPosition.x, BaseY + y, 0f);
            hat.localScale = new Vector3(2f - sy, sy, 1f);
            hat.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        if (lampLight != null)
        {
            bool on = skill && hero == PaperCostume.Pig;
            Color c = lampLight.color;
            c.a = on ? (lastFrame % 2 == 0 ? 1f : 0.75f) : 0f;   // a flickering lamp while the skill is on
            lampLight.color = c;
            lamp.localRotation = Quaternion.Euler(0f, 0f, lastFrame % 2 == 0 ? 0f : 22f);
        }
    }

    float baseY = float.NaN;
    float BaseY
    {
        get { if (float.IsNaN(baseY)) baseY = hat.localPosition.y; return baseY; }
    }
}
