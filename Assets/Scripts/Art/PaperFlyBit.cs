using UnityEngine;

// Art: one flung scrap of an arrival (a clod, a coin, a plank, half a torn sheet, a puff): it flies, spins,
// grows and fades on its own in held stop-motion steps, then removes itself. Collider-free, never gameplay.
public class PaperFlyBit : MonoBehaviour
{
    public Vector2 velocity;
    public float spin, grow, gravity = 6f, life = 0.5f;
    SpriteRenderer sr;
    float born, alpha;
    Vector3 baseScale;
    int lastFrame = int.MinValue;

    public static PaperFlyBit Spawn(Sprite art, Vector3 at, float across, Color tint, string layer, int order)
    {
        if (art == null) return null;
        var go = new GameObject("Arrival bit");
        go.AddComponent<FrostIgnore2D>();
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;
        sr.color = tint;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        go.transform.position = at;
        go.transform.localScale = Vector3.one * (across / Mathf.Max(0.001f, Mathf.Max(art.bounds.size.x, art.bounds.size.y)));
        var bit = go.AddComponent<PaperFlyBit>();
        bit.sr = sr;
        bit.alpha = tint.a;
        bit.born = Time.time;
        bit.baseScale = go.transform.localScale;
        return bit;
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        float t = Time.time - born;
        if (sr == null || t >= life) { Destroy(gameObject); return; }
        velocity += Vector2.down * gravity * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        if (StopMotion.Frame == lastFrame) return;   // the look changes a pose at a time
        lastFrame = StopMotion.Frame;
        transform.rotation = Quaternion.Euler(0f, 0f, spin * StopMotion.Snap(t, StopMotion.Pose));
        transform.localScale = baseScale * (1f + grow * t / life);
        Color c = sr.color;
        c.a = alpha * (1f - StopMotion.Snap(t, StopMotion.Pose) / life);
        sr.color = c;
    }
}
