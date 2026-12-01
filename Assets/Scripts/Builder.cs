using System.Collections.Generic;
using UnityEngine;

// Owner: Butian (survival mode)
// "Builder": a survival enemy from the fourth minute on (LevelLoader "builder_after"), turning up close
// to the player. It doesn't attack: it builds walls in the player's way. Every Build Every seconds,
// with the player within Build Range, it picks a wall of Wall Length rocks across the player's way,
// Ahead units in front of them: across the widest gap the pack's net leaves (EnemyPack.GapAngle: the
// wall closes the net), else across the way they are running. It stops and shows the wall-to-be
// (blinking outlines) for Windup seconds, then the rocks go up: wall rocks, so they stop the player,
// the enemies path round them, and sight and hooks treat them like the map's walls. Nothing goes up on
// a spot the player, an enemy, gold or a rock stands on. Its walls crumble after Wall Life seconds,
// so nothing stays shut for good. Between walls it keeps its distance (Keep Min to Keep Max).
public class Builder : RedEnemy
{
    public static readonly Color Orange = new Color(0.95f, 0.6f, 0.15f);
    public static readonly Color WallColor = new Color(0.85f, 0.55f, 0.28f);

    [Tooltip("The rock it builds with (the level's Rock prefab)")]
    public GameObject rockPrefab;
    public float rockScale = 0.66f;
    public float buildEvery = 6f;
    public float firstBuild = 2.5f;
    public float buildRange = 12f;
    public float windup = 0.8f;
    public float wallLife = 10f;
    public int wallLength = 3;
    [Tooltip("How far in front of the player the wall goes up")]
    public float ahead = 2.5f;
    public float spacing = 0.7f;
    public float keepMin = 6f;
    public float keepMax = 10f;

    public override bool InPack => false;

    float nextBuild, buildAt;
    bool building;
    readonly List<Vector2> plan = new List<Vector2>();
    readonly List<SpriteRenderer> ghosts = new List<SpriteRenderer>();
    SpriteRenderer look;
    Color lookColor;

    protected override void Start()
    {
        base.Start();
        look = GetComponent<SpriteRenderer>();
        if (look != null) lookColor = look.color;
        nextBuild = Time.time + firstBuild;
        WakeUp();
    }

    void OnDestroy() { ClearGhosts(); }

    void FixedUpdate()
    {
        if (Pushed()) { CancelBuild(); return; }
        if (!Ready(out float d)) { CancelBuild(); return; }

        if (building)
        {
            if (Time.time >= buildAt) Build();
            return;   // it stands still while it builds
        }

        Vector2 me = body.position, p = target.position;
        bool knows = !EnemyPack.Enabled || EnemyPack.CanTarget || d <= 6f;
        if (knows && Time.time >= nextBuild && d <= buildRange && rockPrefab != null && PlanWall(me, p))
        {
            building = true;
            buildAt = Time.time + windup;
            nextBuild = Time.time + buildEvery;
            ShowGhosts();
            Sfx.Play("builder_cast", body.position);   // sound
            return;
        }

        // Its distance: back off when the player comes close, come nearer when they are far
        Vector2 away = d > 0.01f ? (me - p) / d : Vector2.up;
        if (d < keepMin) MoveTo(p + away * keepMax, moveSpeed * Time.fixedDeltaTime);
        else if (d > keepMax) MoveTo(p + away * (keepMin + keepMax) * 0.5f, moveSpeed * Time.fixedDeltaTime);
    }

    // The wall-to-be: across the net's widest gap, else across the player's run, else on the player's far side
    bool PlanWall(Vector2 me, Vector2 p)
    {
        plan.Clear();
        Vector2 velocity = EnemyPack.PlayerVelocity;
        Vector2 dir = EnemyPack.HasFreshGap ? new Vector2(Mathf.Cos(EnemyPack.GapAngle), Mathf.Sin(EnemyPack.GapAngle))
            : velocity.sqrMagnitude > 1f ? velocity.normalized
            : (p - me).sqrMagnitude > 0.01f ? (p - me).normalized : Vector2.up;
        Vector2 center = p + dir * ahead;
        Vector2 across = new Vector2(-dir.y, dir.x);
        for (int k = 0; k < wallLength; k++)
        {
            Vector2 spot = center + across * ((k - (wallLength - 1) * 0.5f) * spacing);
            if (Free(spot)) plan.Add(spot);
        }
        return plan.Count >= Mathf.Min(2, wallLength);
    }

    // Open ground inside the sector with nothing on it: no player, enemy, gold or rock
    bool Free(Vector2 spot)
    {
        if (EnemyPathfinder.HasSector)
        {
            Vector2Int c = EnemyPathfinder.CellAt(spot);
            if (!EnemyPathfinder.Open(0.05f)[c.x, c.y]) return false;
        }
        foreach (Collider2D col in Physics2D.OverlapCircleAll(spot, rockScale * 0.6f))
        {
            if (col == null) continue;
            if (col.GetComponentInParent<PlayerCharacter>() != null || col.GetComponentInParent<RedEnemy>() != null
                || col.GetComponentInParent<Rock>() != null || col.GetComponentInParent<Treasure>() != null) return false;
        }
        return true;
    }

    void ShowGhosts()
    {
        ClearGhosts();
        foreach (Vector2 spot in plan)
            ghosts.Add(EnemyFx.Shape("Wall To Be", EnemyFx.Square, spot, Vector2.one * rockScale, new Color(WallColor.r, WallColor.g, WallColor.b, 0.35f), -35));
    }

    void Update()
    {
        if (look == null) return;
        bool blink = building && Mathf.FloorToInt(Time.time * 10f) % 2 == 0;
        look.color = blink ? Color.Lerp(lookColor, Color.white, 0.5f) : lookColor;
        foreach (SpriteRenderer g in ghosts)
            if (g != null) g.color = new Color(WallColor.r, WallColor.g, WallColor.b, blink ? 0.6f : 0.3f);
    }

    void Build()
    {
        building = false;
        int built = 0;
        // Which spots are still free is decided before any rock goes up: checked one at a time, each new
        // rock blocked its neighbour (spacing 0.7 < the new rock's radius + the check radius), so a
        // three-rock wall always lost its middle rock
        var free = new List<Vector2>();
        foreach (Vector2 spot in plan)
            if (Free(spot)) free.Add(spot);   // the player (or someone) may have stepped onto it during the wind-up
        foreach (Vector2 spot in free)
        {
            GameObject go = Instantiate(rockPrefab, spot, Quaternion.identity);
            go.name = "Built Wall";
            go.transform.localScale = Vector3.one * rockScale;
            Rock rock = go.GetComponent<Rock>();
            if (rock != null) rock.MakeWall();
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = WallColor;
            go.AddComponent<BuiltWall>().life = wallLife;
            built++;
        }
        ClearGhosts();
        if (built > 0)
        {
            Vector2 center = Vector2.zero;
            foreach (Vector2 spot in free) center += spot;
            Sfx.Play("wall_rise", center / built);   // one sound for the whole wall
            EnemyPathfinder.WallsChanged();
        }
    }

    void CancelBuild()
    {
        if (!building) return;
        building = false;
        ClearGhosts();
    }

    void ClearGhosts()
    {
        foreach (SpriteRenderer g in ghosts) if (g != null) Destroy(g.gameObject);
        ghosts.Clear();
    }

    // An orange block with a yellow-and-black hazard band, one unit across
    public static Sprite CreateSprite()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                bool band = y >= 12 && y < 20;
                Color c = edge ? new Color(0.35f, 0.18f, 0.02f)
                    : band ? (((x + y) / 4) % 2 == 0 ? new Color(1f, 0.85f, 0.1f) : new Color(0.1f, 0.1f, 0.1f))
                    : Color.white;   // the body is tinted by the renderer
                pixels[y * size + x] = c;
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}

