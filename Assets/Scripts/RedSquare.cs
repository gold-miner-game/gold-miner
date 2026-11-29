using UnityEngine;

// Owner: Butian (attack mode)
// "Red Square": a red block with no hook. Faster than a Red Round; it runs at the player and rams
// them. A ram costs a Life (GameManager.PlayerHit) unless the player is blocking (Mr. Hyde holding
// his Space block): then it bounces off with the block's flash and no harm done. Either way it is
// knocked back and needs a moment before it charges again. A rolling cat is untouchable and passes
// through. With HP (square_hp > 0, attack mode) it dies like any HookHealth enemy: Mr. Hyde's Space up
// close, or the cat rolling into it. With square_hp 0 (survival) nothing can kill it.
public class RedSquare : RedEnemy
{
    [Tooltip("How far a ram knocks it back, in world units")]
    public float knockback = 2.5f;
    [Tooltip("Seconds the knock-back takes")]
    public float knockTime = 0.3f;
    [Tooltip("Seconds it waits after a ram before it charges again")]
    public float recover = 0.8f;
    [Tooltip("It rams when its box is this close to the player's body")]
    public float contactGap = 0.1f;

    public static readonly Color Red = new Color(0.86f, 0.16f, 0.16f);

    [Header("Rush (like the cat's roll)")]
    [Tooltip("Off: it never rushes (LevelLoader turns it on with \"square_rush\")")]
    public bool rush;
    [Tooltip("Rush speed, world units a second")]
    public float rushSpeed = 10f;
    [Tooltip("How long the rush lasts (its length is speed x this)")]
    public float rushTime = 0.4f;
    [Tooltip("Seconds of wind-up before it goes: it stops, glows and shows where it will go")]
    public float rushWindup = 0.4f;
    [Tooltip("Seconds after a rush before the next one")]
    public float rushCooldown = 5f;
    [Tooltip("It rushes when the player is this close, with nothing solid in between")]
    public float rushRange = 7f;

    enum Move { Walk, WindUp, Rushing }
    Move move;
    Vector2 rushDir;
    float rushAt, rushUntil, rushReadyAt;
    LineRenderer rushLine;
    SpriteRenderer look, glow;
    Color lookColor;

    Collider2D box;
    Collider2D playerBody;
    PlayerCharacter player;
    Vector2 knockDir;
    float knockUntil = -1f, waitUntil = -1f;

    // Read-only state for the art (PaperBrawler); nothing here changes how it plays
    public bool Rammed => Time.time < knockUntil;          // the ram and its knock-back
    public bool Recovering => Time.time < waitUntil;       // knock-back plus the wait before the next charge
    public bool LastRamBlocked { get; private set; }       // the last ram bounced off a block
    public Transform Target => target;
    public bool WindingUp => move == Move.WindUp;            // the rush's wind-up
    public bool IsRushing => move == Move.Rushing;           // the rush itself

    protected override void Start()
    {
        base.Start();
        box = GetComponent<Collider2D>();
        if (GetComponent<PaperBrawler>() == null) gameObject.AddComponent<PaperBrawler>();   // art only
        look = GetComponent<SpriteRenderer>();
        rushReadyAt = Time.time + Random.Range(1f, rushCooldown);   // not all at once at the start
    }

    void FixedUpdate()
    {
        if (Pushed()) { EndRush(false); return; }
        if (!Ready(out float distance)) { EndRush(false); return; }
        if (player == null)
        {
            player = target.GetComponent<PlayerCharacter>();
            playerBody = target.GetComponent<Collider2D>();
        }

        // Knocked back: slide away, stopped by walls
        if (Time.time < knockUntil)
        {
            EndRush(true);
            float speed = knockback / Mathf.Max(0.01f, knockTime);
            if (!Blocked(knockDir, speed * Time.fixedDeltaTime + 0.05f))
                body.MovePosition(body.position + knockDir * speed * Time.fixedDeltaTime);
            return;
        }
        if (!Hunting || Time.time < waitUntil) return;

        if (move == Move.WindUp) { WindUp(); return; }
        if (move == Move.Rushing) { Rushing(); return; }

        if (Touching()) { Ram(); return; }
        if (CanRush(distance)) { StartWindUp(); return; }
        Chase(moveSpeed * Time.fixedDeltaTime);
    }

    // --- The rush ---------------------------------------------------------------------------------------
    // Like the cat's roll: a straight dash at Rush Speed for Rush Time. First a WIND-UP (Rush Windup
    // seconds): it stops, crouches with its glove cocked back (PaperBrawler), blinks red, a red glow swells round it, and a line shows the way it will go,
    // aimed a little ahead of the player's run and fixed from then on, so the player can see it coming
    // and get out of the way. It rushes only with the player within Rush Range and nothing solid in
    // between, whatever the pack has it doing (a gap in the net, a post by the gold: the player in
    // reach is worth it). A wall or a ram ends the rush; the next one waits Rush Cooldown.

    bool CanRush(float distance)
    {
        if (!rush || Time.time < rushReadyAt || distance > rushRange || distance < 1.2f) return false;
        if (player != null && player.IsInvulnerable) return false;
        return EnemyPathfinder.Clear(body.position, target.position, 0.3f);
    }

    void StartWindUp()
    {
        move = Move.WindUp;
        if (look != null) lookColor = look.color;   // now, not at Start: the brawler art repaints it
        rushAt = Time.time + rushWindup;
        // Aimed where the player will be when it arrives, at their (smoothed) run
        Vector2 to = (Vector2)target.position - body.position;
        float travel = to.magnitude / Mathf.Max(0.1f, rushSpeed);
        Vector2 lead = Vector2.ClampMagnitude(EnemyPack.PlayerVelocity * (rushWindup * 0.5f + travel), 2.5f);
        Vector2 aim = (Vector2)target.position + lead - body.position;
        rushDir = aim.sqrMagnitude > 0.0001f ? aim.normalized : (to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.up);
        ShowWindUp(0f);
    }

    void WindUp()
    {
        float t = 1f - (rushAt - Time.time) / Mathf.Max(0.01f, rushWindup);
        if (t < 1f) { ShowWindUp(t); return; }
        HideWindUp();
        move = Move.Rushing;
        rushUntil = Time.time + rushTime;
    }

    void Rushing()
    {
        float step = rushSpeed * Time.fixedDeltaTime;
        // It reaches the player within this step: the ram (the player's body would otherwise stop it just short)
        if (box != null && playerBody != null)
        {
            ColliderDistance2D gap = box.Distance(playerBody);
            if (gap.isValid && gap.distance <= step + contactGap) { EndRush(true); Ram(); return; }
        }
        if (Time.time >= rushUntil || Blocked(rushDir, step + 0.05f)) { EndRush(true); return; }
        body.MovePosition(body.position + rushDir * step);
    }

    // Back to walking; `spent`: the rush happened (or was cut short), so the cooldown starts
    void EndRush(bool spent)
    {
        if (move == Move.Walk) return;
        move = Move.Walk;
        HideWindUp();
        if (spent) rushReadyAt = Time.time + rushCooldown;
    }

    // The wind-up look at `t` (0 to 1): blinking white, a swelling red glow, the line of the rush
    void ShowWindUp(float t)
    {
        if (look != null)
        {
            // Blinking hot: a red-orange flash on the felt brawler (white on the plain block)
            bool flash = Mathf.FloorToInt(t * rushWindup * 12f) % 2 == 0;
            Color hot = lookColor.g > 0.8f ? new Color(1f, 0.45f, 0.3f) : Color.white;
            look.color = flash ? Color.Lerp(lookColor, hot, 0.7f) : lookColor;
            if (glow == null)
            {
                var go = new GameObject("Rush Glow");
                go.transform.SetParent(transform, false);
                glow = go.AddComponent<SpriteRenderer>();
                glow.sprite = look.sprite;
                glow.sharedMaterial = look.sharedMaterial;
                glow.sortingOrder = look.sortingOrder - 1;
            }
            glow.sprite = look.sprite;   // the brawler art changes poses
            glow.flipX = look.flipX;
            glow.enabled = true;
            glow.transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 1.8f, t);
            glow.color = new Color(1f, 0.25f, 0.15f, Mathf.Lerp(0.15f, 0.6f, t));
        }

        if (rushLine == null)
        {
            var go = new GameObject("Rush Line");
            go.transform.SetParent(transform, false);
            rushLine = go.AddComponent<LineRenderer>();
            rushLine.useWorldSpace = true;
            rushLine.positionCount = 2;
            rushLine.numCapVertices = 2;
            if (look != null) { rushLine.sharedMaterial = look.sharedMaterial; rushLine.sortingOrder = look.sortingOrder - 2; }
        }
        float length = rushSpeed * rushTime;
        if (EnemyPathfinder.HasSector) length = Mathf.Min(length, MapAnalysis.WallDistance(body.position, rushDir, length));
        rushLine.enabled = true;
        rushLine.SetPosition(0, body.position);
        rushLine.SetPosition(1, body.position + rushDir * length);
        float width = Mathf.Lerp(0.06f, 0.22f, t);
        rushLine.startWidth = width;
        rushLine.endWidth = width * 0.4f;
        Color c = new Color(1f, 0.2f, 0.15f, Mathf.Lerp(0.25f, 0.7f, t));
        rushLine.startColor = c;
        rushLine.endColor = new Color(c.r, c.g, c.b, 0.1f);
    }

    void HideWindUp()
    {
        if (look != null) look.color = lookColor;
        if (glow != null) glow.enabled = false;
        if (rushLine != null) rushLine.enabled = false;
    }

    bool Touching()
    {
        if (box == null || playerBody == null) return false;
        ColliderDistance2D gap = box.Distance(playerBody);
        return gap.isValid && gap.distance <= contactGap;
    }

    void Ram()
    {
        if (IsFrozen) return;
        if (player != null && HulkChargeGuard.TryBlockEnemy(player, this))
        {
            LastRamBlocked = true;
            return;
        }
        Vector2 toMe = (body.position - (Vector2)target.position);
        if (toMe.sqrMagnitude < 0.0001f) toMe = Vector2.up;
        toMe.Normalize();
        knockDir = toMe;
        knockUntil = Time.time + knockTime;
        waitUntil = knockUntil + recover;
        LastRamBlocked = player != null && !player.IsInvulnerable && player.IsBlocking;

        if (player != null && player.IsInvulnerable) return;   // a rolling cat: passes through
        if (player != null && player.IsBlocking)
        {
            // Bounced off the block: the block's flash on the player, facing the square
            Vector2 surface = playerBody != null ? playerBody.ClosestPoint(body.position) : (Vector2)target.position;
            float width = playerBody != null ? playerBody.bounds.size.x : 1f;
            BlockFlash.Show(surface, toMe, width);
            Sfx.Play("enemy_hit", body.position); Sfx.Play("enemy_yowl", body.position);   // sound: bounced off the block
            player.OnHookBlocked();
            return;
        }
        if (GameManager.Instance != null) GameManager.Instance.PlayerHit();
    }

    // A solid red square with a dark rim, one unit across
    public static Sprite CreateSprite()
    {
        // Art: a red felt block with a stitched seam, dark cut rim and an angry ink face
        // (Resources/Art/Objects/RedSquare; light felt, so Red still tints it). Full rect, one unit
        // across, so its bounds (and any box fitted to them) are exactly the old square's.
        Sprite art = ArtLibrary.Get("Objects/RedSquare");
        if (art != null)
        {
            Texture2D t = art.texture;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width, 0, SpriteMeshType.FullRect);
        }
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        Color rim = new Color(0.35f, 0.05f, 0.05f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                pixels[y * size + x] = edge ? rim : Color.white;   // the fill is tinted by the renderer
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
