using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// Owner: Penny (Level map & tutorial)
// LevelRegister supplies the map order; the asset keeps layout and the fallback node list.
public enum NodeType
{
    Tutorial,   // tutorial replay portal; the first visit runs through WorldMap.tutorialLevels
    Battle,     // a normal Game-scene level; completed on win
    RolePick,   // the character picker; completed on leave
    Store,      // the shop (Zhan Li); completed on leave, re-enterable
    Survival,   // level-based waves when levelAsset is set; otherwise the standalone Survival scene
    MusicStore, // buy songs and pick one (MusicLibrary); opens on the world map itself, no scene change
    CostumeStore, // buy and wear hero costumes (CostumeShop); opens on the world map itself, like MusicStore
}

// One icon on the map.
[System.Serializable]
public class MapNode
{
    [Tooltip("Stable id, e.g. \"tut_basics\" or \"battle_03\". Used by the save file; don't rename.")]
    public string id;
    public NodeType type = NodeType.Battle;
    [Tooltip("Level JSON for Tutorial / Battle nodes (a TextAsset from Resources/Levels).")]
    public TextAsset levelAsset;
    public string displayName = "map.level";
    [Tooltip("Starting spot for this node's card (x = branch spread, y = depth, 0..1). Only used when " +
             "Build Map UI first creates the card; after that, move the card in the Map scene.")]
    public Vector2 mapPosition = new Vector2(0.5f, 0.5f);
    [Tooltip("Ids of the nodes that unlock this one (its parents in the tree). Empty = a start node. " +
             "Completing ANY one unlocks it, so a node can branch into two and two can merge back.")]
    public string[] prerequisites = new string[0];
    [Tooltip("Not open yet: stays locked whatever is cleared, and a hidden portal stays a rock in the wall")]
    public bool comingSoon;
    [System.NonSerialized] public Vector2Int? hubCell;
    [System.NonSerialized] public string[] unlocks;
    [Tooltip("Deprecated: unlock is ProgressStore completed prerequisites only. Kept for asset compatibility.")]
    public int unlockCost;

    public MapNode MemberwiseCopy() => (MapNode)MemberwiseClone();
}

[CreateAssetMenu(fileName = "WorldMap", menuName = "Gold Miner/World Map")]
public class WorldMap : ScriptableObject
{
    [Tooltip("Tutorial levels played back to back, in order, the first time the player opens the map. " +
             "They are not map nodes; finishing the last one opens the map.")]
    public List<TextAsset> tutorialLevels = new List<TextAsset>();

    [Tooltip("Optional node entered after the tutorial, by its id. Empty opens the map and reveals the first unlocked level.")]
    public string afterTutorialNode = "";

    [Tooltip("The world map as a walkable level: a \"grid\" level file whose portals are the nodes below " +
             "(MapHub). Empty = the card map in the Map scene.")]
    public TextAsset hubLevel;

    [SerializeField, FormerlySerializedAs("nodes")]
    private List<MapNode> savedNodes = new List<MapNode>();
    [System.NonSerialized] List<MapNode> cachedNodes;
    [System.NonSerialized] int nodesRevision = -1;

    public List<MapNode> nodes
    {
        get
        {
            if (cachedNodes == null || nodesRevision != Loc.Revision)
            {
                nodesRevision = Loc.Revision;
                cachedNodes = ReadNodes();
            }
            return cachedNodes;
        }
    }

    List<MapNode> ReadNodes()
    {
        TextAsset register = Resources.Load<TextAsset>("LevelRegister");
        if (register == null)
        {
            // the asset's own list, as copies whose names are the words (the asset holds keys)
            var copies = savedNodes.ConvertAll(n => n == null ? null : (MapNode)n.MemberwiseCopy());
            foreach (MapNode n in copies) if (n != null) n.displayName = Loc.Resolve(n.displayName);
            return copies;
        }
        var root = (Dictionary<string, object>)LevelJson.Parse(register.text);
        var result = new List<MapNode>();
        string previous = null;
        foreach (object entry in (List<object>)root["levels"])
        {
            var row = (Dictionary<string, object>)entry;
            var node = new MapNode
            {
                id = (string)row["id"],
                type = ReadNodeType(row.TryGetValue("type", out object type) ? type as string : null),
                displayName = row.TryGetValue("name", out object name) ? Loc.Resolve((string)name) : Loc.T("map.level"),
                prerequisites = row.TryGetValue("after", out object after) ? ReadStrings(after)
                    : previous != null ? new[] { previous } : new string[0],
                comingSoon = row.TryGetValue("coming_soon", out object soon) && soon is bool comingSoon && comingSoon,
                unlocks = row.TryGetValue("unlocks", out object unlocks) ? ReadStrings(unlocks) : new string[0],
            };
            MapNode saved = savedNodes.Find(n => n != null && n.id == node.id);
            if (saved != null) node.mapPosition = saved.mapPosition;
            if (row.TryGetValue("level", out object file) && file is string level && !string.IsNullOrEmpty(level))
            {
                node.levelAsset = Resources.Load<TextAsset>("Levels/" + level);
                if (node.levelAsset == null)
                    Debug.LogWarning("WorldMap: register row '" + node.id + "' is missing Levels/" + level);
            }
            if (row.TryGetValue("cell", out object cell) && cell is List<object> coords && coords.Count == 2)
                node.hubCell = new Vector2Int(Mathf.RoundToInt((float)(double)coords[0]), Mathf.RoundToInt((float)(double)coords[1]));
            result.Add(node);
            // A side branch depends on the main line but never becomes its next prerequisite.
            if (!(row.TryGetValue("branch", out object branch) && branch is bool side && side)) previous = node.id;
        }
        return result;
    }

    static string[] ReadStrings(object value)
    {
        return ((List<object>)value).ConvertAll(item => (string)item).ToArray();
    }

    static NodeType ReadNodeType(string type)
    {
        switch (type)
        {
            case "tutorial": return NodeType.Tutorial;
            case "role_pick": return NodeType.RolePick;
            case "store": return NodeType.Store;
            case "survival": return NodeType.Survival;
            case "music_store": return NodeType.MusicStore;
            case "costume_store": return NodeType.CostumeStore;
            default: return NodeType.Battle;
        }
    }

    public MapNode Find(string id)
    {
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i] != null && nodes[i].id == id) return nodes[i];
        return null;
    }

    public int IndexOf(MapNode node) => nodes.IndexOf(node);

    // A node is reachable if it is already cleared (so it can be replayed / the store revisited), or
    // it has no parents or ANY of its parents is cleared. "Any" is what
    // lets the tree branch (one parent -> two children) and merge (two parents -> one child).
    public bool IsUnlocked(int index)
    {
        if (index < 0 || index >= nodes.Count) return false;
        MapNode node = nodes[index];
        if (node == null) return false;
        if (GameUnlocks.EverythingUnlocked) return true;
        if (node.comingSoon) return false;
        // Old saves may have visited the Store when it started open. Its prerequisite still applies.
        if (node.type == NodeType.Store) return PrerequisiteCleared(node);
        if (ProgressStore.IsCompleted(node.id)) return true;
        return PrerequisiteCleared(node);
    }

    public bool IsUnlocked(MapNode node) => IsUnlocked(IndexOf(node));

    public bool PrerequisiteCleared(MapNode node)
    {
        if (GameUnlocks.EverythingUnlocked) return true;
        if (node.prerequisites == null || node.prerequisites.Length == 0) return true;
        for (int i = 0; i < node.prerequisites.Length; i++)
            if (node.prerequisites[i] == ProgressStore.TutorialDoneId
                ? ProgressStore.TutorialDone : ProgressStore.IsCompleted(node.prerequisites[i])) return true;
        return false;
    }

}
