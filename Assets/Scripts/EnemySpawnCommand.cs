using System;
using System.Globalization;
using UnityEngine;

public static class EnemySpawnCommand
{
    public static readonly string[] Names = { "hook", "gold_hook", "chaser", "launcher", "builder" };
    public const string Usage = "Usage: spawn <enemy> [count]. Enemies: hook, gold_hook, chaser, launcher, builder. Count: 1-20 (default 1).";

    public static string Execute(string argument)
    {
        string[] words = argument.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || (words.Length == 1 && words[0].Equals("help", StringComparison.OrdinalIgnoreCase))) return Usage;
        string kind = words[0].ToLowerInvariant().Replace('-', '_');
        int count = 1;
        if (Array.IndexOf(Names, kind) < 0 || words.Length > 2 ||
            (words.Length == 2 && !int.TryParse(words[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count)) ||
            count < 1 || count > 20) return Usage;

        LevelLoader level = UnityEngine.Object.FindFirstObjectByType<LevelLoader>();
        SurvivalLoader survival = UnityEngine.Object.FindFirstObjectByType<SurvivalLoader>();
        GameManager round = GameManager.Instance;
        if (round == null || !round.IsPlaying || MapHub.Active != null ||
            (level == null && survival == null) || (level != null && (level.IsMazeLevel || LevelLoader.Tutorial)))
            return "spawn requires an active level or survival run. It is unavailable in tutorials, menus, and the world map.";

        Physics2D.SyncTransforms();
        int made = level != null ? level.SpawnConsoleEnemies(kind, count) : survival.SpawnConsoleEnemies(kind, count);
        if (made == 0) return "No enemies spawned. No clear ground nearby, or a required enemy asset is missing.";
        return "Spawned " + made + " " + kind + (made < count ? " (requested " + count + "; no more clear ground or required assets)." : ".") +
            " Close the console to continue.";
    }

    // The ring leaves reaction room. Check both colliders and fresh enemies (whose Start may
    // not have run yet), so a batch cannot stack bodies or place them inside walls/treasure.
    public static bool FindSpot(Vector2 player, Rect? bounds, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 160; attempt++)
        {
            spot = player + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 8f);
            const float clearance = 1.1f;
            if (bounds.HasValue)
            {
                Rect area = bounds.Value;
                if (spot.x < area.xMin + clearance || spot.x > area.xMax - clearance ||
                    spot.y < area.yMin + clearance || spot.y > area.yMax - clearance) continue;
            }
            if (Physics2D.OverlapCircleAll(spot, clearance).Length > 0) continue;
            bool crowded = false;
            foreach (RedEnemy enemy in RedEnemy.All)
                if (enemy != null && Vector2.Distance(enemy.transform.position, spot) < 2.2f) { crowded = true; break; }
            if (!crowded)
                foreach (SurvivalHookAI hole in UnityEngine.Object.FindObjectsByType<SurvivalHookAI>(FindObjectsSortMode.None))
                    if (Vector2.Distance(hole.transform.position, spot) < 2.2f) { crowded = true; break; }
            if (!crowded) return true;
        }
        spot = default;
        return false;
    }
}
