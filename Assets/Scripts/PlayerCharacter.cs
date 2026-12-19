using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Shared by every character the player can be: Mr. Hyde, the cat (JK. Rolling), the squirrel (Scrat) and
// the frog (Rero Rero). Hook, Treasure, LifePickup and LevelLoader only talk to this class, so any character
// works in any level. It moves with WASD or arrow keys, eats treasure and blinks while
// invincible. Space does not start a skill. Each character adds its own skill.
// After the tutorial, the cross-level record (CrossLevelStatus, Zhan Li's) is the player: its speed
// multiplier (swift water), no-digest (ration) and shield work for every character, and each champion's
// own record (PigStatus, CatStatus, SquirrelStatus, FrogStatus) holds its skill numbers for the store.
[RequireComponent(typeof(Rigidbody2D))]
public abstract class PlayerCharacter : MonoBehaviour
{
    [Header("Settings")]
    public float moveSpeed = 5f;        // set per level by LevelLoader: pig_speed x game speed x speedScale
    [Tooltip("This character's speed relative to the level's speed (1 = Mr. Hyde's). Skills that change " +
             "the speed (the cat's roll, the squirrel's firm tail) multiply the result")]
    [Min(0f)] public float speedScale = 1f;

    [Header("Digest (0 = off)")]
    public float digestTime = 0f;       // after eating, it can't eat for digestTime + digestPerValue * value
    public float digestPerValue = 0f;
    [Tooltip("Cap on digest length in seconds (level param digest_max).")]
    [Min(0f)] public float digestMaxTime = 3f;
    public Color digestTint = new Color(0.65f, 0.9f, 0.55f);
    [Tooltip("A \"Digesting\" label floats this high (world units) above the character while it can't eat.")]
    public float digestLabelHeight = 0.95f;
    public Color digestLabelColor = new Color(0.25f, 0.8f, 0.3f);

    [Header("Look")]
    [Tooltip("The sprite the cooldown colors are drawn on. Empty: this object's own SpriteRenderer")]
    public SpriteRenderer body;

    // Treasure asks this before letting the character eat it
    public bool CanEat => Time.time >= digestUntil;
    public virtual bool CanEatFrozenTreasure => false;

    public bool UsesDigest => digestTime > 0f || digestPerValue > 0f;
    public float DigestLeft => Mathf.Max(0f, digestUntil - Time.time);
    public float DigestLength { get; private set; }
    public bool IsDigesting => !CanEat && DigestLength > 0f;
    public float DigestProgress01 => IsDigesting ? 1f - DigestLeft / DigestLength : 0f;

    [Header("Block (Mr. Hyde, K)")]
    public bool canBlock = false;
    public float blockDuration = 0.8f;
    public float blockCooldown = 1f;
    public Color blockTint = new Color(0.45f, 0.75f, 1f);
    float blockUntil;
    float blockReadyAt;

    public virtual bool CanBlock => false;
    public virtual bool HasSkill => CanBlock;
    public virtual string SkillName => Loc.T("skills.block");
    public float BlockDuration => Record != null ? Record.getBlockDuration() : blockDuration;
    public float BlockCooldown => (Record != null ? Record.getBlockCooldown() : blockCooldown) * CooldownScale;
    // Every character's K skill cooldown is multiplied by this: the level's "skill_cooldown_scale" (LevelLoader)
    public static float CooldownScale = 1f;
    public float BlockLeft => Mathf.Max(0f, blockUntil - Time.time);
    public float BlockReadyIn => Mathf.Max(0f, blockReadyAt - Time.time);
    public virtual bool IsBlocking => Time.time < blockUntil || (Record != null && Record.isBracing());

    public bool TryBlock()
    {
        if (!CanBlock || Time.time < blockReadyAt) return false;
        blockUntil = Time.time + BlockDuration;
        blockReadyAt = blockUntil + BlockCooldown;
        return true;
    }

    public void CancelBlock() { blockUntil = 0f; }

    // J cuts every rope within reach. Cutting does not open a block window.
    public virtual bool CanCutRope => GameUnlocks.IsUnlocked(Hook.RopeCuts);

    // J is independent of the character's K skill, its active state, and its cooldown.
    public bool TryCutRopes() => IsPlaying && CanCutRope && Hook.TrySpaceCut(this);

    // Hook asks this too: while true, hooks pass through without hurting it (the cat's roll)
    public virtual bool IsInvulnerable => false;

    // Shown in the level label, e.g. "[K] block". Empty: no skill on this level
    public virtual string SkillHint => (HasSkill ? Loc.F("skills.k", SkillName) : "") + (CanCutRope ? Loc.T("skills.j_cut_ropes") : "");

    // For the HUD's skill row: the skill is running right now (a block, a roll, the tongue out),
    // seconds until K works again (0 = ready), and the whole wait after a use (0 = no cooldown)
    public virtual bool SkillActive => IsBlocking;
    public virtual float SkillReadyIn => BlockReadyIn;
    public virtual float SkillWait => BlockDuration + BlockCooldown;

    // Hooks bounced off a block, and treasure knocked off a hook, this round (the tutorial's goals)
    public int HooksBlocked { get; private set; }
    public int TreasureStolen { get; private set; }
    public int Eaten { get; private set; }
    public void OnHookBlocked() { HooksBlocked++; TutorialEvents.Fire("hook_blocked"); }
    public void OnTreasureKnocked() { TreasureStolen++; TutorialEvents.Fire("treasure_stolen"); }
    public void OnTreasureEaten() { Eaten++; }

    // The first time they touch another bite while this digest is still running.
    bool notedDigestBlock;
    // First time the "Digesting…" label appears: a short flash, then it stays plain.
    float digestCueUntil = -1f;
    public void OnEatWhileDigesting()
    {
        if (notedDigestBlock || !IsDigesting) return;
        notedDigestBlock = true;
        TutorialEvents.Fire("digest_blocked");
    }

    // WASD this frame (not normalized)
    public Vector2 MoveInput { get; private set; }

    // No GameManager in the scene = always playing (handy in Dev scenes)
    // Not while the HUD's pause popup has time stopped, so K can't queue a skill behind it
    public static bool IsPlaying => !DeveloperConsole.CapturesInput && (GameManager.Instance == null || GameManager.Instance.IsPlaying) && Time.timeScale > 0f;

    // The cross-level record, or null in the tutorial (which never touches it) or a Dev scene without one
    public static CrossLevelStatus Record => LevelLoader.Tutorial ? null : CrossLevelStatus.Active;

    // Speed right now: moveSpeed times the record's multiplier (swift water doubles it for a level)
    public float CurrentSpeed => Mathf.Max(0f, moveSpeed) * (Record != null ? Record.getSpeedMultiplier() : 1f);

    protected Rigidbody2D Body { get; private set; }
    protected Color BaseColor { get; private set; }

    // Mirror the whole character when it turns left or right
    protected virtual bool FlipsWhenTurning => true;
    protected virtual bool UsesSharedCooldownTint => true;

    private bool facingRight = true; // Default facing is right
    private float digestUntil;
    private SpriteRenderer[] parts;  // every sprite of the character, for blinking
    private bool[] partShown;        // which of them are switched on in the prefab

    // Cooldowns are drawn on the body: a tinted copy of it, cut by a mask that shrinks from the top
    // down to the bottom as the cooldown runs out, so the normal color comes back top first
    private SpriteRenderer cooldownTint;
    private SpriteMask cooldownMask;
    private SpriteRenderer shieldBubble;
    private Bounds bodyBounds;   // the body sprite, in the character's local space
    private GUIStyle digestLabelStyle;
    private GUIStyle digestTagStyle;   // art: the paper tag behind the "Digesting" cue

    protected virtual void Awake()
    {
        // Move through physics so solid objects (rocks, walls) block the character
        Body = GetComponent<Rigidbody2D>();
        Body.bodyType = RigidbodyType2D.Dynamic;
        Body.gravityScale = 0f;
        Body.freezeRotation = true; // Don't spin when bumping into things
        Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        Body.interpolation = RigidbodyInterpolation2D.Interpolate;
        // Never sleep: Treasure re-checks every physics step while touched, so a character standing
        // on gold eats it as soon as its digest ends
        Body.sleepMode = RigidbodySleepMode2D.NeverSleep;

        if (body == null) body = GetComponent<SpriteRenderer>();
        if (GetComponent<PlayerLifeBar>() == null) gameObject.AddComponent<PlayerLifeBar>();   // the Lives over the head
        if (body != null)
        {
            BaseColor = body.color;
            if (UsesSharedCooldownTint) CreateCooldownTint();
            CreateShieldBubble();
        }

        parts = GetComponentsInChildren<SpriteRenderer>(true);
        partShown = new bool[parts.Length];
        for (int i = 0; i < parts.Length; i++) partShown[i] = parts[i].enabled;
    }

    void CreateCooldownTint()
    {
        // Sort the parts among themselves, then make room for the tint just above the body
        // (under the ears, eyes and snout)
        if (GetComponent<SortingGroup>() == null) gameObject.AddComponent<SortingGroup>();
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>(true))
            if (part != body && part.sortingOrder > body.sortingOrder) part.sortingOrder++;
        // The character's own masks (the frog's legs) move with the parts they cut
        foreach (SpriteMask own in GetComponentsInChildren<SpriteMask>(true))
        {
            if (!own.isCustomRangeActive) continue;
            if (own.frontSortingOrder > body.sortingOrder) own.frontSortingOrder++;
            if (own.backSortingOrder > body.sortingOrder) own.backSortingOrder++;
        }
        int order = body.sortingOrder + 1;

        // The tint sits on the body itself, so it has the body's exact shape, turn and size
        var tint = new GameObject("CooldownTint");
        tint.transform.SetParent(body.transform, false);
        cooldownTint = tint.AddComponent<SpriteRenderer>();
        cooldownTint.sprite = body.sprite;
        cooldownTint.sharedMaterial = body.sharedMaterial;
        cooldownTint.sortingLayerID = body.sortingLayerID;
        cooldownTint.sortingOrder = order;
        cooldownTint.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        cooldownTint.enabled = false;

        // A 1x1 unit square pivoted at its bottom edge: scaling y grows it upward from the bottom
        Texture2D white = Texture2D.whiteTexture;
        var mask = new GameObject("CooldownMask");
        mask.transform.SetParent(transform, false);
        cooldownMask = mask.AddComponent<SpriteMask>();
        cooldownMask.sprite = ArtLibrary.MaskShape("Fx/TornFill", new Vector2(0.5f, 0f))   // art: a torn-paper fill line
                              ?? Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                                            new Vector2(0.5f, 0f), white.width);
        cooldownMask.isCustomRangeActive = true;   // only cut the tint, nothing else
        cooldownMask.frontSortingLayerID = cooldownMask.backSortingLayerID = body.sortingLayerID;
        cooldownMask.frontSortingOrder = order;
        cooldownMask.backSortingOrder = order - 1;

        // The body's box in the character's own space (the body can be a turned or scaled child)
        bodyBounds = LocalBounds(transform, body);
        mask.transform.localPosition = new Vector3(bodyBounds.center.x, bodyBounds.min.y, 0f);
    }

    // Drawn over everything while the record's shield is up (art: a flat kraft box worn on the head)
    void CreateShieldBubble()
    {
        int top = body.sortingOrder;
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>(true))
            top = Mathf.Max(top, part.sortingOrder);
        var bubble = new GameObject("ShieldBubble");
        bubble.transform.SetParent(body.transform, false);
        bubble.transform.localScale = Vector3.one * 1.45f;
        shieldBubble = bubble.AddComponent<SpriteRenderer>();
        shieldBubble.sprite = body.sprite;
        shieldBubble.sharedMaterial = body.sharedMaterial;
        shieldBubble.sortingLayerID = body.sortingLayerID;
        shieldBubble.sortingOrder = top + 1;
        shieldBubble.color = new Color(0.45f, 0.85f, 1f, 0.4f);
        // Art: a flat kraft box worn on the head (Resources/Art/Fx/PaperHelmet, cut from the Meshy bag's cuff):
        // it covers just the part above the eyes (ears and horns too, so it reads as worn), its front edge resting
        // just above them, and adds almost nothing to the character's outline. Eyes, the face below and the digest/cooldown hints stay in view; PaperSkillFx tears it
        // when the shield runs out. Sized from the whole cut-out (every part's box in the body's space), so it
        // fits any character. Look only: no collider, same enable rule.
        Sprite helmet = ArtLibrary.Get("Fx/PaperHelmet");
        if (helmet != null && body.sprite != null)
        {
            Bounds box = LocalBounds(body.transform, body);
            float eyeTop = float.NegativeInfinity;
            foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (part == body || part == shieldBubble || part.sprite == null || part.maskInteraction != SpriteMaskInteraction.None) continue;
                string n = part.name;
                if (n.Contains("Breath") || n.Contains("Life") || n.Contains("Shadow") || n.Contains("Frost") || n.Contains("Cooldown")) continue;
                Bounds local = LocalBounds(body.transform, part);
                box.Encapsulate(local);
                bool eye = false;
                for (Transform t = part.transform; t != null && t != transform; t = t.parent)
                    if (t.name.Contains("Eye") && !t.name.Contains("Catchlight") && !t.name.Contains("Ring")) { eye = true; break; }
                if (eye && part.gameObject.activeInHierarchy) eyeTop = Mathf.Max(eyeTop, local.max.y);
            }
            if (float.IsNegativeInfinity(eyeTop)) eyeTop = box.center.y + box.extents.y * 0.2f;   // no eye parts: the upper face
            Vector2 art = helmet.bounds.size;
            float rim = eyeTop + box.size.y * 0.03f;                // the rim just clears the eyes
            float wide = box.size.x * 1.03f / art.x;                // the cut-out's own width, barely wider
            float tall = (box.max.y - rim) * 1.04f / art.y;          // flat: just over the ears and horns (the life pips lift above it)
            shieldBubble.sprite = helmet;
            shieldBubble.color = Color.white;
            bubble.transform.localScale = new Vector3(wide, tall, 1f);
            bubble.transform.localPosition = new Vector3(box.center.x, rim + art.y * tall * 0.5f, 0f);
        }
        shieldBubble.enabled = false;
    }

    // A sprite's box in another transform's local space, from the sprite and the transforms only.
    // Renderer.bounds can still be stale in Awake right after Instantiate (a spawned character)
    public static Bounds LocalBounds(Transform space, SpriteRenderer renderer)
    {
        Bounds sprite = renderer.sprite.bounds;
        Bounds box = new Bounds();
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = new Vector3(i % 2 == 0 ? sprite.min.x : sprite.max.x,
                                         i < 2 ? sprite.min.y : sprite.max.y, 0f);
            Vector3 local = space.InverseTransformPoint(renderer.transform.TransformPoint(corner));
            local.z = 0f;
            if (i == 0) box = new Bounds(local, Vector3.zero);
            else box.Encapsulate(local);
        }
        return box;
    }

    // Digest shows green, else the character's skill cooldown (if it shows one); each drains from
    // the top down
    void UpdateCooldownTint()
    {
        if (cooldownTint == null) return;

        float left = 0f;
        if (!CanEat)
        {
            left = DigestLength > 0f ? DigestLeft / DigestLength : 0f;
            cooldownTint.color = digestTint;
        }
        else if (SkillCooldown(out float skillLeft, out Color skillTint))
        {
            left = skillLeft;
            cooldownTint.color = skillTint;
        }

        cooldownTint.enabled = body.enabled && left > 0f;
        cooldownMask.transform.localScale = new Vector3(bodyBounds.size.x, bodyBounds.size.y * Mathf.Clamp01(left), 1f);
    }

    // Maze BlockQTE watches digest progress for a named treasure (e.g. D2).
    public string LastEatenId { get; private set; }

    // Virtual digest path: the cat can defer this during a roll.
    // Ground pickups use DigestTreasure and start digestion immediately.
    public virtual void Digest(int value)
    {
        StartDigest(value);
    }

    public void DigestTreasure(Treasure treasure, int value)
    {
        LastEatenId = treasure != null ? treasure.name : "";
        // Preserve the original pickup behavior: touching treasure starts digestion immediately,
        // including during a cat roll. The separate virtual Digest path remains unchanged.
        StartDigest(value);
        if (MazeRuntime.Active != null) MazeRuntime.Active.NotifyEatStart(treasure);
    }

    // Maze BlockQTE miss: stop the digest so the pig can try the diamond again.
    public void CancelDigest()
    {
        DigestLength = 0f;
        digestUntil = Time.time;
        LastEatenId = "";
    }

    // Start digesting `value` worth of treasure now. The record's ration skill means no digest at all
    protected void StartDigest(int value)
    {
        if (Record != null && Record.hasNoDigest())
        {
            DigestLength = 0f;
            digestUntil = Time.time;
            return;
        }
        // digestTime + digestPerValue * value, capped by digestMaxTime (level param digest_max).
        float cap = digestMaxTime > 0f ? digestMaxTime : float.MaxValue;
        DigestLength = Mathf.Min(cap, digestTime + digestPerValue * value);
        digestUntil = Time.time + DigestLength;
    }

    protected virtual void Update()
    {
        UpdateTutorialDigest();
        ReadInput();
        UpdateBlink();
        if (body != null) body.color = BodyColor;
        UpdateCooldownTint();
        if (shieldBubble != null) shieldBubble.enabled = Record != null && Record.isShielded();
        if (MazeRuntime.Active != null && !CanEat && DigestLength > 0f && !string.IsNullOrEmpty(LastEatenId))
        {
            float progress = 1f - DigestLeft / DigestLength;
            MazeRuntime.Active.NotifyEatProgress(LastEatenId, progress);
        }
        if (TutorialFrozen()) MoveDuringTutorialFreeze();
    }

    void UpdateTutorialDigest()
    {
        if (DeveloperConsole.CapturesInput || !IsDigesting || Time.timeScale >= 1f) return;
        if (!LevelLoader.Tutorial && !Level1Tutorial.Running && !TutorialStep.HoldingTime) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying) return;
        HUDController hud = FindFirstObjectByType<HUDController>();
        if (hud != null && hud.IsPaused) return;

        // Keep the configured duration: compensate only for the time lost to tutorial slow motion.
        // Time.time already accounts for scaled time, so subtracting the full real delta would
        // count it twice. This also handles fully frozen teaching prompts.
        float missingTime = Mathf.Max(0f, Time.unscaledDeltaTime - Time.deltaTime);
        digestUntil = Mathf.Max(Time.time, digestUntil - missingTime);
    }

    // A tutorial step has stopped time so the hooks stay put. Physics does not run at time scale 0,
    // so the pig walks and eats from here. Digestion is updated separately at normal speed.
    bool TutorialFrozen()
    {
        if (DeveloperConsole.CapturesInput || Time.timeScale > 0f || !TutorialStep.AnyShowing) return false;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying) return false;
        HUDController hud = FindFirstObjectByType<HUDController>();
        return hud == null || !hud.IsPaused;
    }

    void MoveDuringTutorialFreeze()
    {
        if (Body != null) Body.linearVelocity = Vector2.zero;

        Vector2 delta = Velocity(MoveInput) * Time.unscaledDeltaTime;
        Collider2D body = GetComponent<Collider2D>();
        if (delta.sqrMagnitude > 0.0000001f && body != null)
        {
            Vector2 origin = body.bounds.center;
            float radius = Mathf.Min(body.bounds.extents.x, body.bounds.extents.y) * 0.9f;
            var solid = new ContactFilter2D { useTriggers = false, useLayerMask = false };
            var hits = new RaycastHit2D[8];
            int count = Physics2D.CircleCast(origin, Mathf.Max(0.05f, radius), delta.normalized, solid, hits, delta.magnitude);
            float allowed = delta.magnitude;
            for (int i = 0; i < count; i++)
            {
                Collider2D other = hits[i].collider;
                if (other == null || other == body || other.transform.IsChildOf(transform)) continue;
                if (Physics2D.GetIgnoreCollision(body, other)) continue;
                allowed = Mathf.Min(allowed, hits[i].distance);
            }
            if (allowed > 0.001f) transform.position += (Vector3)(delta.normalized * allowed);
        }

        if (body == null) return;
        var triggers = new ContactFilter2D { useTriggers = true, useLayerMask = false };
        var overlaps = new Collider2D[8];
        int n = body.Overlap(triggers, overlaps);
        for (int i = 0; i < n; i++)
        {
            Treasure treasure = overlaps[i] != null ? overlaps[i].GetComponent<Treasure>() : null;
            if (treasure != null) treasure.TryEat(this);
        }
    }

    // A "Digesting" label over the character's head while it can't eat. The green tint shows the
    // cooldown draining; this spells out why eating is blocked, so the digest rule actually reads.
    // Tutorial only: it is a teaching aid, so once the player knows the rule we drop it in battles.
    void OnGUI()
    {
        if (!LevelLoader.Tutorial || !UsesDigest || CanEat) return;

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * digestLabelHeight);
        if (screen.z <= 0f) return;   // behind the camera

        if (digestLabelStyle == null)
        {
            digestLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
        }
        float pulse = 0f;
        float now = Time.unscaledTime;
        if (digestCueUntil < 0f) digestCueUntil = now + 1.8f;
        if (now < digestCueUntil) pulse = 0.5f + 0.5f * Mathf.Sin(now * 16f);
        digestLabelStyle.fontSize = Mathf.RoundToInt(Mathf.Lerp(16f, 24f, pulse));
        digestLabelStyle.normal.textColor = Color.Lerp(digestLabelColor, Color.white, pulse);

        // In ScreenFrame's 1280x720 space, so the label keeps its size next to the character on any screen
        ScreenFrame.BeginGUI();
        Vector2 at = ScreenFrame.ScreenToGui(screen);
        float grow = 8f * pulse;
        Rect rect = new Rect(at.x - 70f - grow, at.y - 24f - grow * 0.4f, 140f + grow * 2f, 22f + grow * 0.8f);
        if (pulse > 0.02f)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.75f, 1f, 0.45f, 0.22f + 0.5f * pulse);
            Rect tag = new Rect(rect.x - 8f, rect.y - 4f, rect.width + 16f, rect.height + 8f);
            if (digestTagStyle == null)
            {
                digestTagStyle = new GUIStyle();
                if (!ArtLibrary.PaperBox(digestTagStyle)) digestTagStyle = GUIStyle.none;
            }
            // Art: a paper tag (same tint and pulse) instead of a flat white box
            if (digestTagStyle != GUIStyle.none) GUI.Box(tag, GUIContent.none, digestTagStyle);
            else GUI.DrawTexture(tag, Texture2D.whiteTexture);
            GUI.color = prev;
        }
        GUI.Label(rect, Loc.T("skills.digesting"), digestLabelStyle);
    }

    void ReadInput()
    {
        Keyboard keyboard = DeveloperConsole.CapturesInput ? null : Keyboard.current;
        Vector2 input = Vector2.zero;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
        }
        MoveInput = input;

        // Dispatch K to the selected character; held skills also receive release/pause.
        HandleSkillInput(keyboard != null && keyboard.kKey.wasPressedThisFrame,
            keyboard != null && keyboard.kKey.isPressed);
        if (keyboard != null && keyboard.jKey.wasPressedThisFrame) TryCutRopes();

        // Flip only when the horizontal direction changes; keep facing when moving vertically
        if (!FlipsWhenTurning) return;
        if (input.x < 0f && facingRight)
        {
            Flip();
        }
        else if (input.x > 0f && !facingRight)
        {
            Flip();
        }
    }

    // Blink while invincible (right after losing a Life)
    int blinkPose = int.MinValue;
    void UpdateBlink()
    {
        if (StopMotion.Enabled && blinkPose == StopMotion.Frame) return;
        blinkPose = StopMotion.Enabled ? StopMotion.Frame : int.MinValue;
        bool invincible = GameManager.Instance != null && GameManager.Instance.IsInvincible;

        // Toggle visible/hidden 10 times per second (art: in stop-motion mode, once per held pose instead)
        float rate = StopMotion.Enabled ? StopMotion.Pose : 10f;
        bool visible = !invincible || Mathf.FloorToInt(Time.time * rate) % 2 == 0;
        for (int i = 0; i < parts.Length; i++)
            if (parts[i] != null) parts[i].enabled = partShown[i] && visible;
    }

    // The Bandit's grapple has this player (Hook.HaulBy each frame while it reels them in): they're pulled, not
    // walking. Physics still stops them at rocks and walls; J still cuts the rope
    public Hook HauledBy { get; private set; }
    Vector2 haulVelocity;
    float haulSetAt;
    public void HaulBy(Hook hook, Vector2 velocity) { HauledBy = hook; haulVelocity = velocity; haulSetAt = Time.time; }
    public void EndHaul(Hook hook) { if (HauledBy != hook) return; HauledBy = null; haulVelocity = Vector2.zero; if (Body != null) Body.linearVelocity = Vector2.zero; }

    void FixedUpdate()
    {
        if (!IsPlaying)
        {
            // Round is over: stand still
            Body.linearVelocity = Vector2.zero;
            OnStopped();
            return;
        }
        if (HauledBy != null && Time.time - haulSetAt > 0.1f) HauledBy = null;   // its hook went quiet: let go
        if (HauledBy != null)
        {
            Body.linearVelocity = haulVelocity;
            return;
        }

        Vector2 velocity = Velocity(MoveInput);
        // Tutorial prompts slow the hooks, not the player's controls. Full freezes use the
        // unscaled movement path above; partial freezes still use collision-aware physics.
        if (TutorialStep.HoldingTime && Time.timeScale < 1f)
            velocity /= Time.timeScale;
        Body.linearVelocity = velocity;
    }

    // Mirror the whole character (and its children) horizontally
    void Flip()
    {
        facingRight = !facingRight;
        Vector3 scale = transform.localScale;
        scale.x = -scale.x;
        transform.localScale = scale;
    }

    // The velocity for this physics step. Normalize so diagonals are not faster; physics stops us at colliders
    protected virtual Vector2 Velocity(Vector2 input)
    {
        return CurrentSpeed * input.normalized;
    }

    // One gate for pressed and held abilities; console, pause, and round-end all use IsPlaying.
    void HandleSkillInput(bool pressed, bool held)
    {
        bool canUse = IsPlaying && HasSkill;
        SetSkillHeld(canUse && held);
        if (canUse && pressed) UseSkill();
    }

    // K was pressed during a round. Held skills receive false on release or pause.
    protected virtual void UseSkill() { }
    protected virtual void SetSkillHeld(bool held) { }

    // The round is over: cancel whatever the skill is doing
    protected virtual void OnStopped() { }

    // The body's color right now (Mr. Hyde turns blue while blocking)
    protected virtual Color BodyColor => IsBlocking ? blockTint : BaseColor;

    // A skill cooldown to draw on the body: left is 1 just after use and 0 when ready
    protected virtual bool SkillCooldown(out float left, out Color tint)
    {
        tint = blockTint;
        left = !IsBlocking && BlockReadyIn > 0f && BlockCooldown > 0f ? BlockReadyIn / BlockCooldown : 0f;
        return left > 0f;
    }
}
