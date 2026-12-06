using System;
using UnityEngine;

// The same enemy construction is used by levels and the standalone Survival console.
public sealed class EnemyFactory
{
    readonly LevelData level;
    readonly PlayerCharacter player;
    readonly Func<Vector2, float, SurvivalHookAI> AddHole;
    readonly GameObject rockPrefab;
    readonly float gameSpeed;
    static Sprite redHole, redSquare, goldHole, launcherSprite, builderSprite;
    static int serial;

    public EnemyFactory(LevelData level, PlayerCharacter player,
        Func<Vector2, float, SurvivalHookAI> addHole, GameObject rockPrefab, float gameSpeed)
    {
        this.level = level;
        this.player = player;
        AddHole = addHole;
        this.rockPrefab = rockPrefab;
        this.gameSpeed = gameSpeed;
    }

    public bool Create(string kind, Vector2 at)
    {
        if (player == null) return false;
        serial++;
        switch (kind)
        {
            case "hook": return AddRound(at);
            case "chaser": return AddSquare(at);
            case "gold_hook": return AddGoldRound(at);
            case "launcher": return AddLauncher(at);
            case "builder": return AddBuilder(at);
            default: return false;
        }
    }

    bool AddRound(Vector2 at)
    {
        SurvivalHookAI ai = AddHole(at, level.Param("start_delay", 1f));
        if (ai == null) return false;
        ai.transform.parent.name = LevelLoader.RoundName + " " + serial;
        if (redHole == null) redHole = HookHole.CreateSprite(new Color(0.35f, 0.04f, 0.04f), new Color(0.9f, 0.2f, 0.18f));
        SpriteRenderer look = ai.GetComponent<SpriteRenderer>();
        if (look != null) { look.sprite = redHole; look.sortingOrder = 2; }
        ai.transform.localScale = Vector3.one * level.Param("round_size", 1.1f);
        HookHealth health = ai.GetComponent<HookHealth>();
        if (health == null) health = ai.gameObject.AddComponent<HookHealth>();
        health.hp = Mathf.RoundToInt(level.Param("round_hp", 4f));
        health.parts = new[] { ai.transform.parent.gameObject };
        RedRound walker = ai.gameObject.AddComponent<RedRound>();
        walker.target = player != null ? player.transform : null;
        walker.moveSpeed = level.Param("round_speed", 1.2f);
        walker.wakeRange = level.Param("enemy_wake", walker.wakeRange);
        walker.shootRange = level.Param("round_range", walker.shootRange);
        walker.keepDistance = level.Param("round_keep", walker.keepDistance);
        // "round_through_rocks": its hook flies through the wall rocks, so it shoots over walls (no clear line needed)
        walker.throughWalls = level.Param("round_through_rocks", 0f) > 0.5f;
        ai.hook.passRocks = walker.throughWalls;
        if (EnemyPack.Enabled) ai.aimer = ai.gameObject.AddComponent<PackLeadAimer>();   // its hook leads the player
        return true;
    }

    bool AddSquare(Vector2 at)
    {
        if (player == null) return false;
        var go = new GameObject(LevelLoader.SquareName + " " + serial);
        go.transform.position = at;
        go.transform.localScale = Vector3.one * level.Param("square_size", 0.8f);
        if (redSquare == null) redSquare = RedSquare.CreateSprite();
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = redSquare;
        sr.color = RedSquare.Red;
        sr.sortingOrder = 2;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
        // "square_hp": 0 makes it unkillable (survival): no HookHealth, so no HP bar and nothing hurts it
        int squareHp = Mathf.RoundToInt(level.Param("square_hp", 2f));
        if (squareHp > 0) go.AddComponent<HookHealth>().hp = squareHp;
        RedSquare walker = go.AddComponent<RedSquare>();
        walker.target = player.transform;
        walker.moveSpeed = level.Param("square_speed", 2.64f);
        // "square_rush": a dash like the cat's roll, after a wind-up (RedSquare)
        walker.rush = level.Param("square_rush", 0f) > 0.5f;
        walker.rushSpeed = level.Param("square_rush_speed", walker.rushSpeed);
        walker.rushTime = level.Param("square_rush_time", walker.rushTime);
        walker.rushWindup = level.Param("square_rush_windup", walker.rushWindup);
        walker.rushCooldown = level.Param("square_rush_cooldown", walker.rushCooldown);
        walker.rushRange = level.Param("square_rush_range", walker.rushRange);
        walker.wakeRange = level.Param("enemy_wake", walker.wakeRange);
        return true;
    }

    GameObject EnemyBody(string name, Vector2 at, Sprite sprite, Color color, float size, int hp)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        go.transform.localScale = Vector3.one * size;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = 2;
        go.AddComponent<BoxCollider2D>().size = Vector2.one;
        if (hp > 0) go.AddComponent<HookHealth>().hp = hp;
        return go;
    }

    bool AddLauncher(Vector2 at)
    {
        if (player == null) return false;
        if (launcherSprite == null) launcherSprite = Launcher.CreateSprite();
        GameObject go = EnemyBody("Launcher " + serial, at, launcherSprite, Launcher.Purple,
            level.Param("launcher_size", 0.85f), Mathf.RoundToInt(level.Param("launcher_hp", 2f)));
        Launcher walker = go.AddComponent<Launcher>();
        walker.target = player.transform;
        walker.moveSpeed = level.Param("launcher_speed", 2.2f);
        walker.range = level.Param("launcher_range", walker.range);
        walker.cooldown = level.Param("launcher_cooldown", walker.cooldown);
        walker.flightTime = level.Param("launcher_flight", walker.flightTime);
        walker.blastSize = level.Param("launcher_blast", walker.blastSize);
        walker.damage = Mathf.RoundToInt(level.Param("launcher_damage", walker.damage));
        return true;
    }

    bool AddBuilder(Vector2 at)
    {
        if (player == null || rockPrefab == null) return false;
        if (builderSprite == null) builderSprite = Builder.CreateSprite();
        GameObject go = EnemyBody("Builder " + serial, at, builderSprite, Builder.Orange,
            level.Param("builder_size", 0.85f), Mathf.RoundToInt(level.Param("builder_hp", 2f)));
        Builder walker = go.AddComponent<Builder>();
        walker.target = player.transform;
        walker.moveSpeed = level.Param("builder_speed", 2f);
        walker.rockPrefab = rockPrefab;
        walker.rockScale = level.Param("builder_rock_size", walker.rockScale);
        walker.buildEvery = level.Param("builder_build_every", walker.buildEvery);
        walker.wallLife = level.Param("builder_wall_life", walker.wallLife);
        walker.wallLength = Mathf.RoundToInt(level.Param("builder_wall_length", walker.wallLength));
        walker.windup = level.Param("builder_windup", walker.windup);
        return true;
    }

    bool AddGoldRound(Vector2 at)
    {
        SurvivalHookAI ai = AddHole(at, level.Param("gold_start_delay", 0.5f));
        if (ai == null) return false;
        ai.transform.parent.name = LevelLoader.GoldRoundName + " " + serial;
        if (goldHole == null) goldHole = HookHole.CreateSprite(new Color(0.35f, 0.26f, 0.04f), GoldRound.Gold);
        SpriteRenderer look = ai.GetComponent<SpriteRenderer>();
        if (look != null) { look.sprite = goldHole; look.sortingOrder = 2; }
        ai.transform.localScale = Vector3.one * level.Param("gold_round_size", 1.0f);
        ai.hook.grabsTreasure = true;
        ai.hook.defaultColor = GoldRound.Gold;
        ai.hook.hitsPig = level.Param("gold_hook_hurts", 0f) > 0.5f;
        // "gold_hook_through_rocks" (default on): its hook flies through the wall rocks, going and coming back
        bool throughRocks = level.Param("gold_hook_through_rocks", 1f) > 0.5f;
        ai.hook.passRocks = throughRocks;
        // Its own hook speeds (the Red Rounds keep hook_extend / hook_retract)
        ai.hook.extendSpeed = level.Param("gold_hook_extend", ai.hook.extendSpeed / gameSpeed) * gameSpeed;
        ai.hook.retractSpeed = level.Param("gold_hook_retract", ai.hook.retractSpeed / gameSpeed) * gameSpeed;
        ai.telegraphMin = level.Param("gold_telegraph_min", 0.6f);
        ai.telegraphMax = level.Param("gold_telegraph_max", 0.9f);
        ai.cooldown = level.Param("gold_cooldown", 1.0f);
        // "gold_round_hp" > 0: the cat can damage it by rolling; 0: it has no damageable health.
        int hp = Mathf.RoundToInt(level.Param("gold_round_hp", 3f));
        HookHealth health = ai.GetComponent<HookHealth>();
        if (hp > 0)
        {
            if (health == null) health = ai.gameObject.AddComponent<HookHealth>();
            health.hp = hp;
            health.parts = new[] { ai.transform.parent.gameObject };
        }
        else if (health != null) UnityEngine.Object.Destroy(health);
        GoldRound walker = ai.gameObject.AddComponent<GoldRound>();
        walker.moveSpeed = level.Param("gold_speed", 1.6f);
        walker.reach = level.Param("gold_reach", walker.reach);
        walker.throughWalls = throughRocks;
        return true;
    }
}
