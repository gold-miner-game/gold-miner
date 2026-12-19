using System.Collections.Generic;
using UnityEngine;

// Owner: D (Hook & UI)
// ExecuteAlways: the claw is also drawn in edit mode, so the scene shows the real look before Play
[ExecuteAlways]
public class Hook : MonoBehaviour
{
    [Header("Speed")]
    public float extendSpeed = 12f;
    public float retractSpeed = 16f;

    [Header("Weight (retract speed multiplier)")]
    public float smallGoldSpeed = 1.0f;
    public float mediumGoldSpeed = 0.7f;
    public float largeGoldSpeed = 0.45f;
    public float diamondSpeed = 1.1f;

    [Header("Collision")]
    public float hitRadius = 0.2f;
    public bool hitsPig = true;      // false: the hook passes through the pig (no-kill levels)
    public bool grabsTreasure = true;   // false: the hook passes through treasure (survival hunts only the player)
    public bool passRocks;           // true: stones do not stop or break the hook
    [Tooltip("Rocks touched within this distance of the shot's start are ignored for the rest of the shot " +
             "(a maze miner's neighbouring walls). 0: every rock stops the hook (the world map's eye miners)")]
    public float wallGrace = 0.25f;
    [Tooltip("The Bandit's grapple (set by LevelLoader for the \"bandit\" type): an outgoing claw that catches the " +
             "player hurts them as any claw does, then hauls them toward the miner (docs/art-requests-gameplay.md)")]
    public bool hauls;

    // The resolved rock rule chooses the artwork (docs/roam-enemies.md): a hook that a rock
    // here would stop is the Burrow Bandit's iron grapple on a chain; one that flies over rocks (or a
    // level with no blocking rocks) is the mine-shaft miner's brass claw. PaperMiners / PaperClaws read
    // this once, when they first dress the hook, so every hook looks like the kind it plays as.
    public bool StopsAtRocks
    {
        get
        {
            if (passRocks) return false;
            foreach (Rock rock in FindObjectsByType<Rock>(FindObjectsSortMode.None))
                if (rock != null && rock.isActiveAndEnabled && !rock.hookPasses) return true;
            return false;
        }
    }

    [Header("Look")]
    public Color defaultColor = Color.yellow;
    public Material lineMaterial;    // defaults to the material of this object's sprite
    public float ropeWidth = 0.05f;
    public Color outlineColor = new Color(0.15f, 0.12f, 0.1f);
    public float outlineWidth = 0.03f;   // extra width on each side

    [Header("Claw")]
    public float clawLength = 0.35f;
    public float clawWidth = 0.06f;
    public float clawOpenAngle = 40f;    // degrees from the center line
    public float clawClosedAngle = 12f;
    public float clawCloseSpeed = 10f;   // how fast it opens/closes

    [Header("Cut")]
    public float cutReach = 0.5f;     // a cutting character this close to the rope (from its body's edge) can cut it
    public float cutFadeTime = 0.8f;  // seconds the claw's half takes to fade out

    public bool IsBusy => state != State.Idle;
    public bool IsFrozen => !cut && ((clawLeft != null && clawLeft.IsFrozen) || (clawRight != null && clawRight.IsFrozen));
    public bool ControllerFrozen => MinerAI.ControllerFrozen(this) || SurvivalHookAI.ControllerFrozen(this);

    // J checks all busy hooks without opening a lasting IsBlocking window.
    static readonly List<Hook> Active = new List<Hook>();
    // Shared J ability; scene loaders enable it for every character.
    public static bool RopeCuts = true;
    public bool HitPlayer { get; private set; }   // this shot touched the player (a block doesn't count)
    public bool Defended { get; private set; }    // the player blocked this shot or cut its rope
    [HideInInspector] public bool AimedAtPlayer;  // set by MinerAI before each shot: a red shot

    // Held in place (by the squirrel's firm tail): nothing moves, then the shot carries on
    public bool IsStalled => Time.time < stallUntil;

    // Counts shots. A new shot jumps the hook to its start, which isn't movement along a path
    public int ShotCount { get; private set; }

    // The treasure this hook is pulling home, if any
    public Treasure Carried => carried;

    // The Bandit's haul: after its hit, the player this grapple is reeling in now (null when none). For the art: the claws
    // closed round the pig, the heels dug in. HaulStarted / HaulEnded mark its start and end (cut: freed by J)
    public PlayerCharacter HauledPlayer => hauled;
    public static event System.Action<Hook, PlayerCharacter> HaulStarted;
    public static event System.Action<Hook, PlayerCharacter, bool> HaulEnded;
    public const float HaulDistance = 2.5f;   // the most ground one haul takes
    public const float HaulSafeAfter = 0.5f;  // no hit from anything for this long after a haul ends
    const float HaulStopGap = 0.6f;           // stop this far (beyond the player's own size) from the miner

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { HaulStarted = null; HaulEnded = null; }

    PlayerCharacter hauled;
    Vector2 haulFrom, haulLast;
    float haulMovedAt;   // the last time the hauled player got anywhere (a rock or wall in the way: they don't)

    private enum State { Idle, Extending, Retracting }
    private State state = State.Idle;

    private Vector2 origin;
    private Vector2 dir = Vector2.down;
    private float maxLength;
    private float traveled;
    private Treasure carried;
    private float holdUntil;   // PullBack: the hook waits on its treasure until then
    private float stallUntil;  // Hold: the hook is stopped until then

    private Stroke rope;
    private Stroke clawLeft;
    private Stroke clawRight;
    private float clawAngle;
    private Color color;
    private bool cut;   // the rope was cut: only the miner's half winds home, with no claw
    bool chargeDeflected;
    private Material strokeMaterial;
    private int strokeLayer;
    private int strokeOrder;

    // Colliders this shot has already reacted to, so nothing is handled twice
    private readonly HashSet<Collider2D> touched = new HashSet<Collider2D>();

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);

        // The placeholder sprite is hidden and only lends its material and sorting.
        // forceRenderingOff is not serialized, so the scene file is left untouched.
        SpriteRenderer sprite = GetComponent<SpriteRenderer>();
        Material material = lineMaterial;
        int sortingLayer = 0;
        int sortingOrder = 5;
        if (sprite != null)
        {
            if (material == null) material = sprite.sharedMaterial;
            sortingLayer = sprite.sortingLayerID;
            sortingOrder = sprite.sortingOrder;
            sprite.forceRenderingOff = true;
        }

        // A copied hook (Instantiate copies the hidden lines too) would keep the original's lines,
        // frozen where they were drawn: a second claw on the hook, or one stuck where the copy was
        // made. Only the lines made below may exist
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if ((child.hideFlags & HideFlags.DontSave) == 0 || child.GetComponent<LineRenderer>() == null) continue;
            child.SetActive(false);
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        strokeMaterial = material;
        strokeLayer = sortingLayer;
        strokeOrder = sortingOrder;

        // Back to front: rope outline, rope, claw outlines, claws (all above treasure at 0)
        rope = new Stroke(transform, "Rope", 2, material, sortingLayer, sortingOrder - 3);
        clawLeft = new Stroke(transform, "ClawLeft", 3, material, sortingLayer, sortingOrder - 1);
        clawRight = new Stroke(transform, "ClawRight", 3, material, sortingLayer, sortingOrder - 1);

        clawAngle = clawOpenAngle;
        color = defaultColor;
        UpdateRope();
        UpdateClaw();
    }

    void OnDisable()
    {
        Active.Remove(this);
        if (Application.isPlaying) EndHaul(false);

        SpriteRenderer sprite = GetComponent<SpriteRenderer>();
        if (sprite != null) sprite.forceRenderingOff = false;

        rope?.Destroy();
        clawLeft?.Destroy();
        clawRight?.Destroy();
        rope = clawLeft = clawRight = null;
    }

    // One J press cuts every rope in reach, including at the tip.
    // Returns true when at least one rope was cut.
    public static bool TrySpaceCut(PlayerCharacter player)
    {
        if (!GameUnlocks.IsUnlocked(RopeCuts) || player == null || !player.CanCutRope) return false;
        Collider2D body = player.GetComponent<Collider2D>();
        Vector2 centre = body != null ? (Vector2)body.bounds.center : (Vector2)player.transform.position;
        bool anyCut = false;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Hook hook = Active[i];
            if (hook == null) { Active.RemoveAt(i); continue; }
            if (hook.TrySpaceCutBy(player, body, centre)) anyCut = true;
        }
        return anyCut;
    }

    bool TrySpaceCutBy(PlayerCharacter player, Collider2D body, Vector2 centre)
    {
        if (!IsBusy || cut) return false;
        Vector2 tip = transform.position;
        Vector2 delta = tip - origin;
        float length = delta.magnitude;
        if (length < 0.05f) return false;

        Vector2 probe = body != null ? body.ClosestPoint(ClosestOnRope(centre)) : centre;
        Vector2 onRope = ClosestOnRope(probe);
        if ((probe - onRope).sqrMagnitude > cutReach * cutReach) return false;

        // Anywhere along it counts, the tip too, on the way out or back. (J is only the cut, so nothing
        // else needs that key near the tip; the `cut` flag stops a second cut of the same rope)

        Defended = true;
        if (carried != null)
        {
            PlayAnalytics.Steal();
            ReportCut();
            DropCarried();
            player.OnTreasureKnocked();
        }
        else
        {
            Report("cut");
            player.OnHookBlocked();
        }
        CutRope(onRope, player);
        return true;
    }

    public void Fire(Vector2 from, Vector2 direction, float length)
    {
        Fire(from, direction, length, defaultColor);
    }

    // Called by MinerAI when the telegraph ends. Yellow = treasure shot, red = player shot.
    public void Fire(Vector2 from, Vector2 direction, float length, Color shotColor)
    {
        if (IsBusy || ControllerFrozen) return;

        origin = from;
        dir = direction.normalized;
        maxLength = length;
        traveled = 0f;
        carried = null;
        touched.Clear();
        HitPlayer = false;
        Defended = false;
        chargeDeflected = false;
        reported = false;
        stallUntil = 0f;
        cut = false;
        ShotCount++;

        transform.position = origin;
        // The sprite points up by default; turn it along the trajectory
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        color = shotColor;
        state = State.Extending;
        Sfx.Play("hook_fire", origin);   // sound
    }

    // Tutorial: the rope is already out and still extending. `already` is how far it has traveled.
    public void BeginExtended(Vector2 from, Vector2 direction, float length, float already, Color shotColor)
    {
        if (ControllerFrozen) return;
        Fire(from, direction, length, shotColor);
        already = Mathf.Clamp(already, 0f, Mathf.Max(0f, length - 0.05f));
        traveled = already;
        transform.position = origin + dir * already;
    }

    // Drop a Hold() so the shot moves again on the next frame.
    public void ClearHold()
    {
        stallUntil = 0f;
    }

    // Keep this shot reaching toward a point. An idle or returning hook starts outward again
    // from wherever the head is, instead of snapping back to the miner.
    public void KeepExtendingToward(Vector2 from, Vector2 point, float extra, Color shotColor)
    {
        if (ControllerFrozen) return;
        color = shotColor;
        if (state == State.Idle)
        {
            Vector2 direction = point - from;
            if (direction.sqrMagnitude < 0.04f) direction = Vector2.down;
            Fire(from, direction, direction.magnitude + extra, shotColor);
            return;
        }
        if (carried != null) return;
        traveled = Vector2.Distance(transform.position, origin);
        state = State.Extending;
        Vector2 next = point - origin;
        if (next.sqrMagnitude < 0.04f) next = Vector2.down;
        dir = next.normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        transform.position = origin + dir * traveled;
        float need = next.magnitude + extra;
        if (maxLength < need) maxLength = need;
        stallUntil = 0f;
    }

    // Recolor the rope and claw of the shot that is already out.
    public void Tint(Color fill)
    {
        color = fill;
        UpdateRope();
        UpdateClaw();
    }

    // The head stops reaching and the rope winds back to the miner.
    public void SendHome()
    {
        if (state == State.Idle) return;
        stallUntil = 0f;
        holdUntil = 0f;
        if (state == State.Extending) state = State.Retracting;
    }

    // End the current shot without delivering anything, so a new one can start.
    public void StopShot()
    {
        EndHaul(false);
        chargeDeflected = false;
        if (carried != null) DropCarried();
        carried = null;
        cut = false;
        stallUntil = 0f;
        holdUntil = 0f;
        reported = false;
        HitPlayer = false;
        state = State.Idle;
        traveled = 0f;
    }

    // A scripted hit that does not bounce off a block. The tutorial uses this when the head reaches the pig.
    public void ApplyHit(PlayerCharacter player)
    {
        if (chargeDeflected) return;
        Vector2 at = transform.position;
        if (HulkChargeGuard.TryDeflectHook(this, at, at)) return;
        if (ControllerFrozen) return;
        if (IsFrozen) { BreakClawIce(); SendHome(); return; }
        if (player == null || GameManager.Instance == null) return;
        hitsPig = true;
        HitPlayer = true;
        Report("hit");
        GameManager.Instance.PlayerHit();
    }

    // Hostile miner: black head stays put; the rope and claw switch to this color immediately.
    public void Paint(Color fill)
    {
        defaultColor = fill;
        color = fill;
        outlineColor = new Color(fill.r * 0.4f, fill.g * 0.08f, fill.b * 0.06f, 1f);
        UpdateRope();
        UpdateClaw();
    }

    // Start a shot that has already caught `treasure`: the hook appears on it, holds still for
    // `hold` seconds with the rope out, then pulls it home (the steal tutorial)
    public void PullBack(Vector2 from, Treasure treasure, Color shotColor, float hold)
    {
        if (IsBusy || ControllerFrozen || treasure == null || treasure.IsTaken || treasure.IsFrozen) return;

        Vector2 at = treasure.transform.position;
        Fire(from, at - from, Vector2.Distance(from, at), shotColor);
        transform.position = at;
        traveled = maxLength;

        Collider2D col = treasure.GetComponent<Collider2D>();
        if (col != null) touched.Add(col);   // don't grab it again once knocked loose
        if (!treasure.GrabByHook(transform)) { SendHome(); return; }
        carried = treasure;
        grabbedAt = Time.time;
        HoldInClaw();
        holdUntil = Time.time + hold;
        state = State.Retracting;
    }

    // Keep the hook where it is. Called every frame while something holds it (the squirrel's firm tail
    // touching it): it can't get past for as long as that lasts, and carries on with its shot
    // `afterSeconds` after the last call
    public void Hold(float afterSeconds)
    {
        if (!IsBusy) return;
        stallUntil = Mathf.Max(stallUntil, Time.time + afterSeconds);
    }

    void Update()
    {
        if (Application.isPlaying)
        {
            Vector2 at = transform.position;
            HulkChargeGuard.TryDeflectHook(this, at, at);
            rope?.TrackFrostRope();
            if (carried != null && (IsFrozen || carried.IsFrozen)) DropCarried();
            // When the round ends mid-shot, the hook still comes home but stops reacting
            bool roundOver = GameManager.Instance != null && !GameManager.Instance.IsPlaying;
            // a frozen or held claw lets the hauled player go
            if (hauled != null && (roundOver || IsFrozen || ControllerFrozen || IsStalled)) EndHaul(false);

            if ((!chargeDeflected && ControllerFrozen) || (IsStalled && !roundOver))
            {
                // Held in place: only redraw
            }
            else if (state == State.Extending)
            {
                if (roundOver) state = State.Retracting;
                else Extend();
            }
            else if (state == State.Retracting && (roundOver || Time.time >= holdUntil))
            {
                Retract(!roundOver && !chargeDeflected);
            }
        }

        UpdateRope();
        UpdateClaw();
    }

    void Extend()
    {
        float step = Mathf.Min(extendSpeed * Time.deltaTime, maxLength - traveled);
        Vector2 start = transform.position;

        foreach (RaycastHit2D hit in CastAhead(dir, step))
        {
            // Preserve nearer wall/rock impacts; only intercept the unobstructed
            // portion of this step before each physical collision.
            if (HulkChargeGuard.TryDeflectHook(this, start, start + dir * hit.distance)) return;
            if (!HandleHit(hit.collider)) continue;

            // First valid object on the path: stop here and pull back
            transform.position += (Vector3)(dir * hit.distance);
            if (carried != null) HoldInClaw();
            state = State.Retracting;
            return;
        }

        if (HulkChargeGuard.TryDeflectHook(this, start, start + dir * step)) return;
        transform.position += (Vector3)(dir * step);
        traveled += step;
        if (traveled >= maxLength - 0.001f) state = State.Retracting;
    }

    void Retract(bool react)
    {
        if (hauled != null && Haul(react)) return;
        Vector2 pos = transform.position;
        float remaining = Vector2.Distance(pos, origin);
        float step = Mathf.Min(retractSpeed * RetractMultiplier() * Time.deltaTime, remaining);
        if (rope != null && !chargeDeflected) step = rope.LimitReelStep(step);
        Vector2 nextHead = Vector2.MoveTowards(pos, origin, step);
        if (HulkChargeGuard.TryDeflectHook(this, pos, nextHead)) return;
        if (remaining > .0001f && step <= .000001f) return;

        // An empty hook still catches treasure on the way back. A carrying hook ignores everything except
        // a blocking player at the claw, which drops its treasure without cutting the rope.
        // Neither hurts the player while retracting. A cut rope's stub touches nothing.
        if (react && !cut && remaining > 0.0001f)
        {
            Vector2 back = (origin - pos) / remaining;
            foreach (RaycastHit2D hit in CastAhead(back, step))
            {
                if (TryFrostImpact(hit.collider))
                {
                    transform.position = pos + back * hit.distance;
                    return;
                }
                if (carried != null)
                {
                    PlayerCharacter player = hit.collider.GetComponent<PlayerCharacter>();
                    if (player != null && player.IsBlocking && touched.Add(hit.collider))
                    {
                        PlayAnalytics.Steal();
                        Defended = true;
                        Report("blocked");
                        DropCarried();
                        player.OnTreasureKnocked();
                        player.OnHookBlocked();
                        ShowBlock(hit.collider);
                        return;
                    }
                    continue;
                }
                // On the way back it never hurts the player (empty or carrying): only treasure is caught
                if (hit.collider.GetComponent<PlayerCharacter>() != null) continue;
                HandleHit(hit.collider);
                if (carried != null) { HoldInClaw(); break; }
            }
        }

        Vector2 next = Vector2.MoveTowards(pos, origin, step);
        transform.position = next;
        if ((next - origin).sqrMagnitude > 0.0001f) return;

        // Back at the miner: now the treasure counts
        Report(carried != null ? "banked" : AimedAtPlayer ? "dodge" : "empty");
        if (carried != null)
        {
            if (react) PlayAnalytics.ItemBanked(carried);
            carried.DeliverToMiner();
        }
        carried = null;
        cut = false;
        state = State.Idle;

        // Rest pointing down, ready for the next shot
        dir = Vector2.down;
        transform.rotation = Quaternion.identity;
    }

    Vector2 ClosestOnRope(Vector2 point)
    {
        Vector2 delta = (Vector2)transform.position - origin;
        if (delta.sqrMagnitude < 0.0001f) return origin;
        float t = Mathf.Clamp01(Vector2.Dot(point - origin, delta) / delta.sqrMagnitude);
        return origin + delta * t;
    }

    // A visual slash points toward the cut; it does no damage. The claw's half stays behind to fade
    // out, and the miner's half winds home from the cut. Drop the treasure first: it rides the
    // hook's transform
    void CutRope(Vector2 at, PlayerCharacter by)
    {
        if (Application.isPlaying)
        {
            new GameObject("CutRope").AddComponent<CutPiece>().Init(this, at, transform.position);
            if (by != null)
            {
                Collider2D body = by.GetComponent<Collider2D>();
                Vector2 centre = body != null ? (Vector2)body.bounds.center : (Vector2)by.transform.position;
                float radius = body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.y) : 0.5f;
                Vector2 toward = at - centre;
                if (toward.sqrMagnitude < 0.0001f) toward = new Vector2(-dir.y, dir.x);
                AttackSwing.Show(by.transform, toward, Mathf.Max(radius + 0.45f, toward.magnitude + 0.3f), 0.12f, 90f);
            }
        }
        EndHaul(true);
        cut = true;
        Sfx.Play("rope_cut", at);   // sound
        transform.position = at;
        holdUntil = 0f;
        state = State.Retracting;
    }

    // Everything the hook would touch moving this far, nearest first, excluding itself
    List<RaycastHit2D> CastAhead(Vector2 direction, float distance)
    {
        RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, hitRadius, direction, distance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        List<RaycastHit2D> result = new List<RaycastHit2D>(hits.Length);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            result.Add(hit);
        }
        return result;
    }

    // Returns true if this object is a valid stop (treasure, rock or pig)
    bool HandleHit(Collider2D col)
    {
        if (TryFrostImpact(col)) return true;
        // The pig is checked before the touched set, so a hook that passed through it can still be
        // bounced by a block later in the same shot
        PlayerCharacter player = col.GetComponent<PlayerCharacter>();
        if (player != null) return HandlePlayer(player, col);

        if (!touched.Add(col)) return false;

        Treasure treasure = col.GetComponent<Treasure>();
        if (treasure != null)
        {
            if (treasure.IsTaken || !grabsTreasure) return false;
            if (!treasure.GrabByHook(transform)) return false;
            carried = treasure;
            grabbedAt = Time.time;
            Sfx.Play("hook_grab", transform.position);   // sound
            return true;
        }

        Rock rock = col.GetComponent<Rock>();
        if (rock != null)
        {
            // Pass only when this hook or this rock allows it; otherwise stone stops the outgoing claw.
            if (passRocks || rock.hookPasses) return false;
            // Maze walls sit on neighboring tiles; ignore them until the hook has left its spawn cell
            // so E/M are not instantly blocked by the rocks beside them (wallGrace, 0.25 by default).
            if (traveled < wallGrace) return false;
            rock.OnHookBlocked();
            return true;
        }

        return false; // walls, Life items: the hook passes through
    }

    void BreakClawIce()
    {
        clawLeft?.BreakIce(); clawRight?.BreakIce();
    }

    // Ice consumes this impact. Nothing is grabbed, damaged, blocked, or shattered by it.
    bool TryFrostImpact(Collider2D col)
    {
        if (col == null || cut) return false;
        Treasure treasure = col.GetComponent<Treasure>();
        Rock rock = col.GetComponent<Rock>();
        bool itemFrozen = (treasure != null && treasure.IsFrozen) || (rock != null && rock.IsFrozen);
        if (!IsFrozen && !itemFrozen) return false;
        if (col.isTrigger && col.GetComponentInChildren<Renderer>() == null) return false;
        touched.Add(col);
        BreakClawIce();
        Sfx.Play("ice_break", transform.position);   // sound
        if (itemFrozen) FrostField2D.BreakIce(col.transform);
        SendHome();
        return true;
    }

    // The block's flash: a white half sphere where the hook head meets the player's body, facing the hook
    void ShowBlock(Collider2D body)
    {
        Vector2 head = transform.position;
        Vector2 centre = body.bounds.center;
        Vector2 surface = body.ClosestPoint(head);
        if ((surface - head).sqrMagnitude < 0.0001f)   // the head is already inside: step out along the line to it
            surface = centre + (head - centre).normalized * body.bounds.extents.magnitude * 0.7f;
        float width = Mathf.Max(body.bounds.size.x, body.bounds.size.y) * 1.1f;
        BlockFlash.Show(surface, head - centre, width);
    }

    bool HandlePlayer(PlayerCharacter player, Collider2D col)
    {
        if (chargeDeflected) return true;
        Vector2 at = transform.position;
        if (HulkChargeGuard.TryDeflectHook(this, at, at)) return true;
        // Blocking: the hook bounces off and goes home empty, even in no-kill levels
        if (player.IsBlocking)
        {
            if (!touched.Add(col)) return false;
            Defended = true;
            Report("blocked");
            player.OnHookBlocked();
            ShowBlock(col);
            return true;
        }
        // A rolling cat can't be hit: the hook passes through (it can still hit once the roll ends)
        if (player.IsInvulnerable) return false;
        if (!hitsPig) return false;
        if (!touched.Add(col)) return false;

        // The Bandit's grapple hurts like any claw (below), then also hooks the player and reels them in
        bool haul = hauls && player.isActiveAndEnabled;

        // No color check: an outgoing claw with hitsPig hurts an unprotected player.
        // GameManager decides the outcome (lose a Life, or end the round).
        HitPlayer = true;
        Report("hit");
        if (GameManager.Instance != null) GameManager.Instance.PlayerHit();
        // the hit first (the haul's protection would stop it); no haul once that hit ends the round
        if (haul && (GameManager.Instance == null || GameManager.Instance.IsPlaying)) StartHaul(player);
        return true;
    }

    void StartHaul(PlayerCharacter player)
    {
        hauled = player;
        haulFrom = haulLast = player.transform.position;
        haulMovedAt = Time.time;
        player.HaulBy(this, Vector2.zero);   // caught: no more walking from this moment
        GameManager.Instance?.Protect(Time.time + HaulSafeAfter);
        HaulStarted?.Invoke(this, player);
    }

    // One frame of the haul: the claw stays on the player, who is pulled toward the miner at the reel speed.
    // Ends after HaulDistance, short of the miner's body, against a rock or wall (the player stops moving),
    // or when the round ends. Returns false once it has ended, so the empty hook winds home from there
    bool Haul(bool react)
    {
        Vector2 at = hauled.transform.position;
        Collider2D body = hauled.GetComponent<Collider2D>();
        float size = body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.y) : 0.3f;
        Vector2 toMiner = origin - at;
        if ((at - haulLast).sqrMagnitude > 0.02f * 0.02f) { haulLast = at; haulMovedAt = Time.time; }
        bool stuck = Time.time - haulMovedAt > 0.15f;
        float left = Mathf.Min(HaulDistance - Vector2.Distance(haulFrom, at), toMiner.magnitude - size - HaulStopGap);
        if (!react || !hauled.isActiveAndEnabled || left <= 0.001f || stuck)
        {
            EndHaul(false);
            return false;
        }
        GameManager.Instance?.Protect(Time.time + HaulSafeAfter);
        hauled.HaulBy(this, toMiner.normalized * Mathf.Min(retractSpeed, left / Mathf.Max(Time.deltaTime, 0.0001f)));
        transform.position = at;
        traveled = Vector2.Distance(origin, at);
        return true;
    }

    void EndHaul(bool cutFree)
    {
        if (hauled == null) return;
        PlayerCharacter player = hauled;
        hauled = null;
        player.EndHaul(this);
        GameManager.Instance?.Protect(Time.time + HaulSafeAfter);
        HaulEnded?.Invoke(this, player, cutFree);
    }

    bool reported;
    float grabbedAt;

    // One outcome per shot, the first that happens. Sent before PlayerHit, so a hit that ends the round still counts
    void Report(string outcome)
    {
        if (reported) return;
        reported = true;
        PlayAnalytics.HookShot(AimedAtPlayer, outcome);
    }

    void ReportCut()
    {
        Report("cut");
        PlayAnalytics.ItemCut(carried, Time.time - grabbedAt);
    }

    // Heavier treasure is pulled back more slowly
    float RetractMultiplier()
    {
        return carried == null ? 1f : RetractMultiplier(carried.type);
    }

    // Also used by MinerAI to estimate how long a shot takes
    public float RetractMultiplier(TreasureType type)
    {
        switch (type)
        {
            case TreasureType.SmallGold:  return smallGoldSpeed;
            case TreasureType.MediumGold: return mediumGoldSpeed;
            case TreasureType.LargeGold:  return largeGoldSpeed;
            case TreasureType.Diamond:    return diamondSpeed;
            default:                      return 1f;
        }
    }

    // Let go of the treasure this hook carries (the frog's tongue takes it): it is free again where it
    // is, and the hook carries on home empty. Returns false if this hook doesn't hold it
    public bool Release(Treasure treasure)
    {
        if (treasure == null || carried != treasure) return false;
        ReportCut();
        DropCarried();
        return true;
    }

    // Release the treasure where it is so the player can collect it.
    void DropCarried()
    {
        if (carried == null) return;
        carried.DropFromHook();
        carried = null;
    }

    public static void RepelFrom(HulkChargeGuard guard)
    {
        foreach (Hook hook in Active)
            if (hook != null) guard.TryDeflect(hook, hook.transform.position, hook.transform.position);
    }

    public void DeflectFromCharge(PlayerCharacter defender, Vector2 contact)
    {
        if (!IsBusy || cut || chargeDeflected) return;
        EndHaul(false);
        bool hadTreasure = carried != null;
        DropCarried(); BreakClawIce();
        transform.position = contact;
        traveled = Vector2.Distance(origin, contact);
        holdUntil = stallUntil = 0f;
        Defended = chargeDeflected = true;
        state = State.Retracting;
        Report("blocked");
        defender.OnHookBlocked();
        if (hadTreasure) defender.OnTreasureKnocked();
        BlockFlash.Show(contact, contact - (Vector2)defender.transform.position, .3f);
    }

    void HoldInClaw()
    {
        float radius = 0f;
        SpriteRenderer sr = carried.GetComponent<SpriteRenderer>();
        if (sr != null) radius = Mathf.Min(sr.bounds.extents.x, sr.bounds.extents.y);

        float edge = clawLength * 0.8f;   // a little short of the closed tips
        carried.transform.position = (Vector2)transform.position + dir * (edge + radius);
    }

    void UpdateRope()
    {
        if (rope == null) return;

        Vector2 tip = transform.position;
        bool visible = Application.isPlaying && state != State.Idle && (tip - origin).sqrMagnitude > 0.0001f;

        rope.SetVisible(visible);
        if (!visible) return;

        rope.SetStyle(ropeWidth, ropeWidth, outlineWidth, color, outlineColor);
        rope.SetPosition(0, origin);
        rope.SetPosition(1, tip);
    }

    void UpdateClaw()
    {
        if (clawLeft == null) return;

        // Closed while holding treasure, open otherwise
        float target = carried != null ? clawClosedAngle : clawOpenAngle;
        clawAngle = Application.isPlaying
            ? Mathf.Lerp(clawAngle, target, 1f - Mathf.Exp(-clawCloseSpeed * Time.deltaTime))
            : target;

        clawLeft.SetVisible(!cut);
        clawRight.SetVisible(!cut);
        DrawArm(clawLeft, 1f);
        DrawArm(clawRight, -1f);
    }

    void DrawArm(Stroke arm, float side)
    {
        arm.SetStyle(clawWidth, clawWidth * 0.6f, outlineWidth, color, outlineColor);
        PlaceArm(arm, side);
    }

    // One arm: out from the pivot at clawAngle, then bent back toward the center line
    void PlaceArm(Stroke arm, float side)
    {
        Vector2 pivot = transform.position;
        Vector2 outward = Rotate(dir, side * clawAngle);
        Vector2 inward = Rotate(dir, -side * clawAngle * 0.8f);

        Vector2 elbow = pivot + outward * (clawLength * 0.6f);
        Vector2 tip = elbow + inward * (clawLength * 0.5f);

        arm.SetPosition(0, pivot);
        arm.SetPosition(1, elbow);
        arm.SetPosition(2, tip);
    }

    static Vector2 Rotate(Vector2 v, float degrees)
    {
        return Quaternion.Euler(0f, 0f, degrees) * v;
    }

    // The claw's half of a cut rope: frozen where it was cut, fading out, then gone. A white
    // slash flashes across the rope at the cut
    class CutPiece : MonoBehaviour
    {
        const float Gap = 0.12f;          // space between the two halves at the cut
        const float SlashLength = 0.7f;
        const float SlashTime = 0.25f;

        private Stroke rope;
        private Stroke clawLeft;
        private Stroke clawRight;
        private Stroke slash;
        private Hook hook;
        private Color fill;
        private Color border;
        private float born;

        public void Init(Hook source, Vector2 from, Vector2 tip)
        {
            hook = source;
            fill = source.color;
            border = source.outlineColor;
            born = Time.time;

            rope = new Stroke(transform, "Rope", 2, source.strokeMaterial, source.strokeLayer, source.strokeOrder - 3);
            clawLeft = new Stroke(transform, "ClawLeft", 3, source.strokeMaterial, source.strokeLayer, source.strokeOrder - 1);
            clawRight = new Stroke(transform, "ClawRight", 3, source.strokeMaterial, source.strokeLayer, source.strokeOrder - 1);
            slash = new Stroke(transform, "Slash", 2, source.strokeMaterial, source.strokeLayer, source.strokeOrder + 2);

            Vector2 along = tip - from;
            Vector2 forward = along.sqrMagnitude > 0.0001f ? along.normalized : source.dir;
            Vector2 start = along.magnitude > Gap ? from + forward * Gap : from;
            rope.SetPosition(0, start);
            rope.SetPosition(1, tip);
            source.PlaceArm(clawLeft, 1f);
            source.PlaceArm(clawRight, -1f);

            // Slanted across the rope, like a blade stroke
            Vector2 across = Rotate(forward, 65f) * (SlashLength * 0.5f);
            slash.SetPosition(0, from - across);
            slash.SetPosition(1, from + across);
            Paint(1f);
        }

        void Update()
        {
            float alpha = 1f - (Time.time - born) / Mathf.Max(0.01f, hook != null ? hook.cutFadeTime : 0.8f);
            if (alpha <= 0f) { Destroy(gameObject); return; }
            Paint(alpha);
        }

        void PaintSlash()
        {
            float k = Mathf.Clamp01((Time.time - born) / SlashTime);
            slash.SetVisible(k < 1f);
            if (k >= 1f) return;
            Color white = new Color(1f, 1f, 1f, 1f - k);
            Color edge = new Color(0.1f, 0.1f, 0.1f, 0.6f * (1f - k));
            float width = Mathf.Lerp(0.12f, 0.02f, k);
            slash.SetStyle(width, width * 0.3f, 0.02f, white, edge);
        }

        void Paint(float alpha)
        {
            Color f = new Color(fill.r, fill.g, fill.b, fill.a * alpha);
            Color b = new Color(border.r, border.g, border.b, border.a * alpha);
            float rw = hook != null ? hook.ropeWidth : 0.05f;
            float cw = hook != null ? hook.clawWidth : 0.06f;
            float ow = hook != null ? hook.outlineWidth : 0.03f;
            rope.SetStyle(rw, rw, ow, f, b);
            clawLeft.SetStyle(cw, cw * 0.6f, ow, f, b);
            clawRight.SetStyle(cw, cw * 0.6f, ow, f, b);
            PaintSlash();
        }
    }

    // A colored line drawn over a slightly wider dark line, so it reads on any background
    class Stroke
    {
        private readonly LineRenderer fill;
        private readonly LineRenderer outline;
        public bool IsFrozen => FrostField2D.IsFrozen(fill) || FrostField2D.IsFrozen(outline);
        public void BreakIce() { FrostField2D.BreakIce(fill); FrostField2D.BreakIce(outline); }
        public void TrackFrostRope() { FrostField2D.TrackRope(fill); FrostField2D.TrackRope(outline); }
        public float LimitReelStep(float step)
            => Mathf.Min(FrostField2D.LimitReelStep(fill, step), FrostField2D.LimitReelStep(outline, step));

        public Stroke(Transform parent, string name, int points, Material material, int sortingLayer, int sortingOrder)
        {
            outline = CreateLine(parent, name + "Outline", points, material, sortingLayer, sortingOrder);
            fill = CreateLine(parent, name, points, material, sortingLayer, sortingOrder + 1);
            if (name == "Rope") ArtLibrary.Twine(fill);   // art: twisted twine, still tinted by the hook's colour
            else if (name.StartsWith("Claw")) ArtLibrary.Wire(fill);   // art: rolled tin wire, same tint
        }

        static LineRenderer CreateLine(Transform parent, string name, int points, Material material, int sortingLayer, int sortingOrder)
        {
            // Generated at runtime and in edit mode; never saved into the scene
            GameObject go = new GameObject(name);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(parent, false);

            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = points;
            line.sharedMaterial = material;
            line.sortingLayerID = sortingLayer;
            line.sortingOrder = sortingOrder;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            return line;
        }

        public void SetStyle(float startWidth, float endWidth, float border, Color fillColor, Color borderColor)
        {
            fill.startWidth = startWidth;
            fill.endWidth = endWidth;
            fill.startColor = fill.endColor = fillColor;

            outline.startWidth = startWidth + border * 2f;
            outline.endWidth = endWidth + border * 2f;
            outline.startColor = outline.endColor = borderColor;
        }

        public void SetPosition(int index, Vector2 position)
        {
            fill.SetPosition(index, position);
            outline.SetPosition(index, position);
        }

        public void SetVisible(bool visible)
        {
            fill.enabled = visible;
            outline.enabled = visible;
        }

        public void Destroy()
        {
            DestroyLine(fill);
            DestroyLine(outline);
        }

        static void DestroyLine(LineRenderer line)
        {
            if (line == null) return;
            if (Application.isPlaying) Object.Destroy(line.gameObject);
            else Object.DestroyImmediate(line.gameObject);
        }
    }
}
