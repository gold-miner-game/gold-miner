using UnityEngine;

// Owner: Butian (survival mode)
// Plain shapes for the survival enemies' warnings and effects (the missile, its target square, the
// blast, a Builder's wall-to-be): a white square and a white circle, one world unit across, tinted
// per use. Gameplay never reads them.
public static class EnemyFx
{
    static Sprite square, circle;

    public static Sprite Square => square != null ? square : (square = Make(false));
    public static Sprite Circle => circle != null ? circle : (circle = Make(true));

    static Sprite Make(bool round)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float a = round ? Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy)) : 1f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // A tinted shape `size` world units across at `at`
    public static SpriteRenderer Shape(string name, Sprite sprite, Vector2 at, Vector2 size, Color color, int order, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    // The outline of a `size` square at `at`, as four thin bars under `parent`
    public static SpriteRenderer[] Outline(Transform parent, Vector2 at, float size, float width, Color color, int order)
    {
        var bars = new SpriteRenderer[4];
        float h = size * 0.5f;
        bars[0] = Shape("Edge", Square, at + new Vector2(0f, h), new Vector2(size + width, width), color, order, parent);
        bars[1] = Shape("Edge", Square, at + new Vector2(0f, -h), new Vector2(size + width, width), color, order, parent);
        bars[2] = Shape("Edge", Square, at + new Vector2(h, 0f), new Vector2(width, size + width), color, order, parent);
        bars[3] = Shape("Edge", Square, at + new Vector2(-h, 0f), new Vector2(width, size + width), color, order, parent);
        return bars;
    }
}
