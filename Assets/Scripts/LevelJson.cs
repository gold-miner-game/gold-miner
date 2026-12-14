using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// A level file from tools/sim (gold_miner_heuristic.py levels), e.g.
//   { "pig_start": [0, -1], "hooks": [[0, 3.4], [5, -1.5]],
//     "items": [{"type": "Diamond", "x": 6.2, "y": 0.0}, ...],
//     "params": {"pig_speed": 5, "digest_time": 1.06, ...}, "level": {...},
//     "skills": {"block": true, "block_duration": 0.3, "block_cooldown": 1} }
// "skills" is optional and Unity-only (the simulator doesn't model it); it is read into the same
// parameter table as "params".
// "guide" is optional too: text shown on screen during the level (tutorial levels).
// "stages" (tutorials) is a list of steps played in order, each with its own guide and goal:
//   {"guide": "...", "goal": "block" | "steal", "count": 2, "pig_speed": 0, "items": [...]}
//   goal "none": the stage never ends by itself; something in the level scene wins it (SqueezePhase)
// "block" counts hooks bounced off the pig, "steal" counts treasure knocked off a hook. A stage's
// items are spawned when it starts, and again whenever none are left. Clearing the last stage wins.
// "grid" (the world-map hub, after Penny's maze on feature/penny-level-map) makes it a maze: a list of
// strings, row 0 at the top, one character per tile of "tile_size" world units:
//   # wall   R / Y / G red / yellow / green wall (the attack / survival / compete areas)
//   P player start   < > ^ v one-way tile (passable only
//   that way)   anything else floor
// plus "portals": [{"target": "battle_01", "x": col, "y": row, "hidden": true}], each a WorldMap
// node id. A hidden portal is a rock, coloured like the walls around it (or "stone": "G" / "R" / "Y"),
// until its node unlocks. And "labels": [{"text": "ATTACK", "x": col, "y": row}], words on the floor.
// "honeycomb": true shifts every odd row half a tile to the right, so the hexagon rocks pack like a
// honeycomb and slanted edges (the evil cat's ears, eyes and teeth) come out straight. A grid level
// has no hooks unless it lists some ("hooks" in world units, or "miners": [{"x": col, "y": row}]).
// "enemies" (big-map levels: attack and roam) places walking enemies, like a level scene's Enemies
// markers: [{"type": "hook" | "chaser" | "gold_hook", "x": 4, "y": 2}] (LevelLoader.AddEnemy).
// Positions are Unity world units. JsonUtility can't read the nested arrays, hence the small parser.
public class LevelData
{
    public struct Item
    {
        public string type;   // prefab name: Gold_Small, Gold_Medium, Gold_Large, Diamond, Rock, Life
        public Vector2 position;
        public float scale;   // 0 = leave the prefab's scale (grid rocks use tile_size)
    }

    public struct Enemy
    {
        public string type;   // "hook" (Red Round), "chaser" (Red Square), "gold_hook" (Gold Round)
        public Vector2 position;
    }
    public readonly List<Enemy> enemies = new List<Enemy>();

    public class Stage
    {
        public string guide = "";
        public string goal = "";
        public int count;
        public float pigSpeed = -1f;   // < 0: the level's pig_speed
        public readonly List<Item> items = new List<Item>();
    }

    // One placed thing in a grid maze (pig, gold, miner, gate, one-way).
    public class MazeEntity
    {
        public string id = "";
        public string type = "";
        public string hook = "";      // Red = attack pig, Yellow = grab treasure
        public string dir = "";       // OneWay: Left / Right / Up / Down
        public string target = "";    // Gate / LevelPortal → WorldMap node id (battle_01)
        public string requires = "";  // LevelPortal: previous battle id that reveals this stone
        public int unlockCost;        // Deprecated: portals unlock via ProgressStore completed nodes
        public bool autoFire;
        public float hookSpeed;
        public float windup;
        public int gridX;
        public int gridY;
        public Vector2 worldPos;
    }

    // A trigger rectangle in a grid maze (hint, miner zone, gate check, QTEs).
    public class MazeTrigger
    {
        public string id = "";
        public string type = "";
        public string text = "";
        public float param;
        public string[] targets = new string[0];
        public Vector2 worldCenter;
        public Vector2 worldSize;
    }

    public Vector2 pigStart = new Vector2(0f, -1f);
    public readonly List<Vector2> hooks = new List<Vector2>();
    public readonly List<string> hookTypes = new List<string>();
    public readonly List<Item> items = new List<Item>();
    public readonly Dictionary<string, double> parameters = new Dictionary<string, double>();
    public readonly Dictionary<string, object> info = new Dictionary<string, object>();   // the "level" summary
    public string guide = "";
    public readonly List<Stage> stages = new List<Stage>();
    public readonly List<MazeEntity> mazeEntities = new List<MazeEntity>();
    public readonly List<MazeTrigger> mazeTriggers = new List<MazeTrigger>();
    public readonly List<string> creditSources = new List<string>();
    public bool IsMaze;
    public bool Honeycomb;   // odd grid rows sit half a tile to the right
    public float TileSize = 1f;
    public int GridRows;
    public int EntryCredit;

    // Grid maze (the world-map hub)
    public struct Portal { public string target; public Vector2 position; public bool hidden; public bool labelAbove; public char stone; }
    public struct ColoredWall { public Vector2 position; public char color; }   // R red, Y yellow, G green
    public struct Label { public string text; public Vector2 position; }
    public struct OneWay { public Vector2 position; public Vector2 dir; }
    public Vector2 MazeSize;   // world units
    public readonly List<Vector2> walls = new List<Vector2>();
    public readonly List<ColoredWall> coloredWalls = new List<ColoredWall>();
    public readonly List<OneWay> oneWays = new List<OneWay>();
    public readonly List<Portal> portals = new List<Portal>();
    public readonly List<Label> labels = new List<Label>();
    public readonly List<Vector2> mapGold = new List<Vector2>();   // the hub's one-time gold ("gold" spots)

    // Scene hooks supply positions; the file still owns each miner's type, by child index.
    public void UseHookOrigins(List<Vector2> origins, string source)
    {
        if (origins.Count != hooks.Count || hookTypes.Count != hooks.Count)
        {
            Debug.LogWarning("LevelLoader: " + source + " has " + origins.Count + " scene hooks, but the file has "
                             + hooks.Count + " hooks / " + hookTypes.Count + " types; clearing types (indices do not match).");
            hookTypes.Clear();
            for (int i = 0; i < origins.Count; i++) hookTypes.Add("");
        }
        hooks.Clear();
        hooks.AddRange(origins);
    }

    public static LevelData Parse(string json)
    {
        var root = LevelJson.Parse(json) as Dictionary<string, object>;
        if (root == null) throw new System.FormatException("A level file must be a JSON object");

        var level = new LevelData();
        if (root.TryGetValue("params", out object ps)) level.AddParameters(ps);
        if (root.TryGetValue("skills", out object skills)) level.AddParameters(skills);
        if (root.TryGetValue("guide", out object guide) && guide is string text) level.guide = Loc.Resolve(text);
        if (root.TryGetValue("pigSpeed", out object pigSpeed) && pigSpeed is double spd)
            level.parameters["pig_speed"] = spd;
        if (root.TryGetValue("tileSize", out object tileSize) && tileSize is double ts && !level.Has("tile_size"))
            level.parameters["tile_size"] = ts;
        if (root.TryGetValue("pig_start", out object pig)) level.pigStart = ToVector(pig);
        // No "hooks" key: one default hook. An empty list: no miner at all (the eat tutorial)
        if (root.TryGetValue("hooks", out object hooks))
            foreach (object h in (List<object>)hooks)
            {
                if (h is Dictionary<string, object> hook)
                {
                    level.hooks.Add(new Vector2(ToFloat(hook["x"]), ToFloat(hook["y"])));
                    level.hookTypes.Add(hook.TryGetValue("type", out object type) && type is string name ? name : "");
                }
                else
                {
                    level.hooks.Add(ToVector(h));
                    level.hookTypes.Add("");
                }
            }
        else
        {
            level.hooks.Add(new Vector2(0f, 3.4f));
            level.hookTypes.Add("");
        }
        if (root.TryGetValue("items", out object items)) ReadItems(items, level.items);
        if (root.TryGetValue("enemies", out object enemies) && enemies is List<object> enemyList)
            foreach (object o in enemyList)
            {
                var e = (Dictionary<string, object>)o;
                level.enemies.Add(new Enemy { type = (string)e["type"], position = new Vector2(ToFloat(e["x"]), ToFloat(e["y"])) });
            }
        if (root.TryGetValue("grid", out object grid) && grid is List<object> rows)
        {
            if (!root.ContainsKey("hooks"))   // the hub has no miner, unless its "miners" place some
            {
                level.hooks.Clear();
                level.hookTypes.Clear();
            }
            ReadGrid(level, rows, root);
        }
        if (root.TryGetValue("stages", out object stages))
            foreach (object s in (List<object>)stages) level.stages.Add(ReadStage((Dictionary<string, object>)s));
        if (root.TryGetValue("level", out object info) && info is Dictionary<string, object> dict)
            foreach (var kv in dict) level.info[kv.Key] = kv.Value;
        return level;
    }

    // The grid is centred on the world origin, so it sits in the middle of the arena
    static void ReadGrid(LevelData level, List<object> rows, Dictionary<string, object> root)
    {
        float tile = level.Param("tile_size", 0.5f);
        int cols = 0;
        foreach (object r in rows) if (r is string line) cols = Mathf.Max(cols, line.Length);
        level.IsMaze = true;
        level.TileSize = tile;
        level.Honeycomb = root.TryGetValue("honeycomb", out object hc) && hc is bool hb2 && hb2;
        // a honeycomb's shifted rows reach half a tile further right
        level.MazeSize = new Vector2(cols + (level.Honeycomb && rows.Count > 1 ? 0.5f : 0f), rows.Count) * tile;

        for (int row = 0; row < rows.Count; row++)
        {
            if (!(rows[row] is string line)) continue;
            for (int col = 0; col < line.Length; col++)
            {
                Vector2 at = GridToWorld(level, col, row);
                switch (line[col])
                {
                    case '#': level.walls.Add(at); break;
                    case 'R': case 'Y': case 'G': level.coloredWalls.Add(new ColoredWall { position = at, color = line[col] }); break;
                    case 'P': level.pigStart = at; break;
                    case '<': level.oneWays.Add(new OneWay { position = at, dir = Vector2.left }); break;
                    case '>': level.oneWays.Add(new OneWay { position = at, dir = Vector2.right }); break;
                    case '^': level.oneWays.Add(new OneWay { position = at, dir = Vector2.up }); break;
                    case 'v': level.oneWays.Add(new OneWay { position = at, dir = Vector2.down }); break;
                }
            }
        }

        if (root.TryGetValue("portals", out object portals) && portals is List<object> list)
            foreach (object o in list)
            {
                if (!(o is Dictionary<string, object> p) || !(p.TryGetValue("target", out object t) && t is string target)) continue;
                int x = p.TryGetValue("x", out object xv) ? Mathf.RoundToInt(ToFloat(xv)) : 0;
                int y = p.TryGetValue("y", out object yv) ? Mathf.RoundToInt(ToFloat(yv)) : 0;
                level.portals.Add(new Portal
                {
                    target = target,
                    position = GridToWorld(level, x, y),
                    hidden = p.TryGetValue("hidden", out object h) && h is bool hb && hb,
                    labelAbove = p.TryGetValue("label_above", out object above) && above is bool ab && ab,
                    stone = p.TryGetValue("stone", out object st) && st is string s && s.Length > 0 ? s[0] : WallAround(rows, x, y),
                });
            }

        // "miners": [{"x": col, "y": row}]: a miner's hook origin on that tile (the evil cat's eyes)
        if (root.TryGetValue("miners", out object miners) && miners is List<object> spots)
            foreach (object o in spots)
            {
                if (!(o is Dictionary<string, object> m)) continue;
                float x = m.TryGetValue("x", out object mx) ? ToFloat(mx) : 0f;
                float y = m.TryGetValue("y", out object my) ? ToFloat(my) : 0f;
                level.hooks.Add(GridToWorld(level, x, y));
                level.hookTypes.Add("");
            }

        // "gold": [{"x": col, "y": row}]: one-time small gold on that tile (MapGold, baked into the scene)
        if (root.TryGetValue("gold", out object gold) && gold is List<object> pieces)
            foreach (object o in pieces)
            {
                if (!(o is Dictionary<string, object> g)) continue;
                float x = g.TryGetValue("x", out object gx) ? ToFloat(gx) : 0f;
                float y = g.TryGetValue("y", out object gy) ? ToFloat(gy) : 0f;
                level.mapGold.Add(GridToWorld(level, x, y));
            }

        if (root.TryGetValue("labels", out object labels) && labels is List<object> words)
            foreach (object o in words)
            {
                if (!(o is Dictionary<string, object> w) || !(w.TryGetValue("text", out object t) && t is string text)) continue;
                float x = w.TryGetValue("x", out object xv) ? ToFloat(xv) : 0f;
                float y = w.TryGetValue("y", out object yv) ? ToFloat(yv) : 0f;
                level.labels.Add(new Label { text = Loc.Resolve(text), position = GridToWorld(level, x, y) });
            }
    }

    // The coloured wall (R / Y / G) among the 8 tiles around (col, row), else '#'
    static char WallAround(List<object> rows, int col, int row)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int r = row + dy, x = col + dx;
                if ((dx != 0 || dy != 0) && r >= 0 && r < rows.Count && rows[r] is string line && x >= 0 && x < line.Length
                    && (line[x] == 'R' || line[x] == 'Y' || line[x] == 'G'))
                    return line[x];
            }
        return '#';
    }

    // Tile centre of (col, row); row 0 is the top. In a honeycomb, odd rows are half a tile to the right.
    public static Vector2 GridToWorld(LevelData level, float col, float row)
    {
        float tile = level.TileSize;
        if (level.Honeycomb && Mathf.RoundToInt(row) % 2 == 1) col += 0.5f;
        return new Vector2((col + 0.5f) * tile - level.MazeSize.x * 0.5f,
                           level.MazeSize.y * 0.5f - (row + 0.5f) * tile);
    }

    static void ReadItems(object list, List<Item> into)
    {
        foreach (object o in (List<object>)list)
        {
            var it = (Dictionary<string, object>)o;
            into.Add(new Item
            {
                type = (string)it["type"],
                position = new Vector2(ToFloat(it["x"]), ToFloat(it["y"])),
                scale = it.TryGetValue("scale", out object sc) ? ToFloat(sc) : 0f,
            });
        }
    }

    static Stage ReadStage(Dictionary<string, object> s)
    {
        var stage = new Stage();
        if (s.TryGetValue("guide", out object guide) && guide is string text) stage.guide = Loc.Resolve(text);
        if (s.TryGetValue("goal", out object goal) && goal is string g) stage.goal = g;
        if (s.TryGetValue("count", out object count) && count is double c) stage.count = (int)c;
        if (s.TryGetValue("pig_speed", out object speed) && speed is double v) stage.pigSpeed = (float)v;
        if (s.TryGetValue("items", out object items)) ReadItems(items, stage.items);
        return stage;
    }

    void AddParameters(object table)
    {
        foreach (var kv in (Dictionary<string, object>)table)
        {
            if (kv.Value is double d) parameters[kv.Key] = d;
            else if (kv.Value is bool b) parameters[kv.Key] = b ? 1.0 : 0.0;
        }
    }

    public float Param(string name, float fallback)
    {
        return parameters.TryGetValue(name, out double v) ? (float)v : fallback;
    }

    public bool Has(string name) => parameters.ContainsKey(name);

    static Vector2 ToVector(object o)
    {
        var list = (List<object>)o;
        return new Vector2(ToFloat(list[0]), ToFloat(list[1]));
    }

    static float ToFloat(object o) => (float)(double)o;
}

// Minimal JSON reader: objects -> Dictionary<string, object>, arrays -> List<object>,
// numbers -> double, plus string, bool and null.
public static class LevelJson
{
    public static object Parse(string text)
    {
        int i = 0;
        object value = ReadValue(text, ref i);
        SkipSpace(text, ref i);
        if (i != text.Length) throw Error(text, i, "unexpected text after the value");
        return value;
    }

    static object ReadValue(string s, ref int i)
    {
        SkipSpace(s, ref i);
        if (i >= s.Length) throw Error(s, i, "unexpected end");
        char c = s[i];
        if (c == '{') return ReadObject(s, ref i);
        if (c == '[') return ReadArray(s, ref i);
        if (c == '"') return ReadString(s, ref i);
        if (Match(s, ref i, "true")) return true;
        if (Match(s, ref i, "false")) return false;
        if (Match(s, ref i, "null")) return null;
        return ReadNumber(s, ref i);
    }

    static Dictionary<string, object> ReadObject(string s, ref int i)
    {
        var obj = new Dictionary<string, object>();
        i++;   // {
        SkipSpace(s, ref i);
        if (i < s.Length && s[i] == '}') { i++; return obj; }
        while (true)
        {
            SkipSpace(s, ref i);
            if (i >= s.Length || s[i] != '"') throw Error(s, i, "expected a key");
            string key = ReadString(s, ref i);
            SkipSpace(s, ref i);
            if (i >= s.Length || s[i] != ':') throw Error(s, i, "expected ':'");
            i++;
            obj[key] = ReadValue(s, ref i);
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == ',') { i++; continue; }
            if (i < s.Length && s[i] == '}') { i++; return obj; }
            throw Error(s, i, "expected ',' or '}'");
        }
    }

    static List<object> ReadArray(string s, ref int i)
    {
        var list = new List<object>();
        i++;   // [
        SkipSpace(s, ref i);
        if (i < s.Length && s[i] == ']') { i++; return list; }
        while (true)
        {
            list.Add(ReadValue(s, ref i));
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == ',') { i++; continue; }
            if (i < s.Length && s[i] == ']') { i++; return list; }
            throw Error(s, i, "expected ',' or ']'");
        }
    }

    static string ReadString(string s, ref int i)
    {
        var sb = new StringBuilder();
        i++;   // opening quote
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '"') return sb.ToString();
            if (c != '\\') { sb.Append(c); continue; }
            if (i >= s.Length) break;
            char e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u':
                    sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber));
                    i += 4;
                    break;
                default: sb.Append(e); break;   // \" \\ \/
            }
        }
        throw Error(s, i, "unterminated string");
    }

    static double ReadNumber(string s, ref int i)
    {
        int start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        if (start == i) throw Error(s, i, "unexpected character");
        return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    static bool Match(string s, ref int i, string word)
    {
        if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
        i += word.Length;
        return true;
    }

    static void SkipSpace(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
    }

    static System.FormatException Error(string s, int i, string what)
    {
        return new System.FormatException("Level JSON: " + what + " at character " + i);
    }
}
