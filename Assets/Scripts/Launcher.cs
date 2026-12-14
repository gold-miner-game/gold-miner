using UnityEngine;

// Owner: Butian (survival mode)
// "Launcher": a survival enemy from the first minute on (LevelLoader "launcher_after"), turning up
// close to the player to unsettle them. It keeps its distance (Keep Min to Keep Max from the player,
// circling round them, backing off when they come at it) and fires a Missile every Cooldown seconds
// while the player is within Range: aimed a little ahead of their run, landing after Flight seconds,
// blowing up a Blast Size square for Damage Lives and clearing every rock in it. It needs to know where
// the player is (the pack seeing them, or the player close by). Not part of the pack's net: it plays
// its own game. With HP it dies like the other enemies (Mr. Hyde's block up close, the cat's roll).
public class Launcher : RedEnemy
{
    public static readonly Color Purple = new Color(0.55f, 0.25f, 0.75f);
    public static readonly Color MissileColor = new Color(1f, 0.45f, 0.2f);

    [Tooltip("It fires while the player is this close")]
    public float range = 11f;
    public float keepMin = 5f;
    public float keepMax = 8.5f;
    [Tooltip("Seconds between missiles")]
    public float cooldown = 4f;
    [Tooltip("Seconds before its first missile")]
    public float firstShot = 2f;
    [Tooltip("Seconds a missile takes to land")]
    public float flightTime = 1.2f;
    [Tooltip("The blast: a square this many world units across")]
    public float blastSize = 2f;
    [Tooltip("Lives a blast costs")]
    public int damage = 1;

    public override bool InPack => false;

    float readyAt, turnAt, kickUntil;
    int side = 1;
    SpriteRenderer look;
    Color lookColor;

    protected override void Start()
    {
        base.Start();
        look = GetComponent<SpriteRenderer>();
        if (look != null) lookColor = look.color;
        readyAt = Time.time + firstShot;
        WakeUp();
    }

    void FixedUpdate()
    {
        if (Pushed()) return;
        if (!Ready(out float d)) return;
        Vector2 me = body.position, p = target.position;

        bool knows = !EnemyPack.Enabled || EnemyPack.CanTarget || d <= 6f;
        if (knows && d <= range && Time.time >= readyAt)
        {
            Fire(p);
            readyAt = Time.time + cooldown;
        }

        // Its distance: back off when the player comes close, come nearer when they are far,
        // and in between circle round them, now one way, now the other
        Vector2 away = d > 0.01f ? (me - p) / d : Vector2.up;
        if (Time.time >= turnAt) { side = -side; turnAt = Time.time + Random.Range(1.5f, 3f); }
        Vector2 goal;
        if (d < keepMin) goal = p + away * keepMax;
        else if (d > keepMax) goal = p + away * (keepMin + keepMax) * 0.5f;
        else goal = p + (Vector2)(Quaternion.Euler(0f, 0f, 30f * side) * away) * d;
        MoveTo(goal, moveSpeed * Time.fixedDeltaTime);
    }

    void Fire(Vector2 p)
    {
        Vector2 aim = p + EnemyPack.PlayerVelocity * flightTime * Random.Range(0.3f, 0.9f);
        Missile.Launch(body.position, aim, flightTime, blastSize, damage, MissileColor, this);
        Sfx.Play("launcher_fire", body.position);   // sound
        kickUntil = Time.time + 0.15f;
    }

    // The launch kick: a quick bright flash
    void Update()
    {
        if (look == null) return;
        look.color = Time.time < kickUntil ? Color.Lerp(lookColor, Color.white, 0.6f) : lookColor;
    }

    // A purple disc with a dark rim and an orange warhead dot, one unit across
    public static Sprite CreateSprite()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r, d = Mathf.Sqrt(dx * dx + dy * dy);
                Color c = d > r ? Color.clear
                    : d > r - 3f ? new Color(0.2f, 0.05f, 0.3f)
                    : d < 5f ? new Color(1f, 0.55f, 0.2f)
                    : Color.white;   // the body is tinted by the renderer
                pixels[y * size + x] = c;
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
