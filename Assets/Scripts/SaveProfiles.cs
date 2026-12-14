using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Owner: Butian (save slots)
// Up to three named players on one computer. The game keeps ONE live save in PlayerPrefs (ProgressStore,
// the wallet, the map, the music bought, the stories seen...). Each slot holds a snapshot of exactly those
// per-player keys. Picking a slot puts the current player's keys back into their slot and loads the
// picked one into the live save, so the rest of the game needs no change. Sound settings, the
// analytics and the Survival scoreboard are shared by everyone and stay out of the slots.
// The main menu uses it: New Game asks for a name, Continue lists the slots. The slot's name is the
// player's name on the Survival scoreboard.
public static class SaveProfiles
{
    public const int MaxSlots = 3;
    const string ListKey = "profiles.v1";
    const string ActiveKey = "profiles.active";

    // The per-player keys, by type (keep this in step with new saved data)
    static readonly string[] StringKeys =
    {
        "gm.progress.completed", "gm.progress.character", "gm.progress.revealed", "gm.progress.bestMargins",
        "gm.progress.mapGold", "gm.mazeHub.v1", "gm.music.owned",
    };
    static readonly string[] IntKeys = { "gm.wallet", "gm.map.hp", "gm.dev.unlockEverything", "gm.progress.singleWalletMigrated" };
    static readonly string[] FloatKeys = { "survival_best_time" };
    const string SongKey = "gm.music.selected";
    const string SeenListKey = "tutorial_seen_list";   // TutorialStep: the list, and an int key per seen step

    [Serializable] class Pair { public string key; public string text; public float number; }
    [Serializable] class Snapshot
    {
        public List<Pair> strings = new List<Pair>();
        public List<Pair> ints = new List<Pair>();
        public List<Pair> floats = new List<Pair>();
        public string song = "";
    }
    [Serializable] public class Slot
    {
        public string name;
        public string saved;      // when it was last played (local time, for the list)
        public string data;       // the Snapshot, as JSON
    }
    [Serializable] class SlotList { public List<Slot> slots = new List<Slot>(); }

    static SlotList list;

    public static IReadOnlyList<Slot> Slots => Load().slots;
    public static bool Full => Slots.Count >= MaxSlots;

    // The slot being played, -1 before one is picked
    public static int ActiveIndex
    {
        get { int i = PlayerPrefs.GetInt(ActiveKey, -1); return i >= 0 && i < Slots.Count ? i : -1; }
        private set { PlayerPrefs.SetInt(ActiveKey, value); PlayerPrefs.Save(); }
    }

    public static string ActiveName => ActiveIndex >= 0 ? Slots[ActiveIndex].name : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { list = null; }

    // Every scene change and quitting keep the active slot up to date
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded += (s, m) => SaveActive();
        Application.quitting += SaveActive;
    }

    static SlotList Load()
    {
        if (list != null) return list;
        try { list = JsonUtility.FromJson<SlotList>(PlayerPrefs.GetString(ListKey, "")); } catch (Exception) { list = null; }
        if (list == null || list.slots == null) list = new SlotList();
        return list;
    }

    static void Store()
    {
        PlayerPrefs.SetString(ListKey, JsonUtility.ToJson(Load()));
        PlayerPrefs.Save();
    }

    public static string Clean(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length > 16) name = name.Substring(0, 16);
        return name;
    }

    // A save from before the slots: it becomes slot 1, under the name it already used (or "Player")
    public static void AdoptOldSave(bool hasProgress)
    {
        if (Slots.Count > 0 || !hasProgress) return;
        Load().slots.Add(new Slot { name = Clean(PlayerPrefs.GetString("survival_player_name", Loc.T("common.player"))), saved = Now() });
        ActiveIndex = 0;
        SaveActive();
    }

    // The live save into the active slot
    public static void SaveActive()
    {
        int i = ActiveIndex;
        if (i < 0) return;
        Slots[i].data = JsonUtility.ToJson(Take());
        Slots[i].saved = Now();
        Store();
    }

    // New Game: a fresh save under this name. With three slots taken, `replace` is the one it overwrites
    public static bool Create(string name, int replace = -1)
    {
        name = Clean(name);
        if (name.Length == 0) return false;
        if (Full && (replace < 0 || replace >= Slots.Count)) return false;
        SaveActive();
        ProgressStore.ResetAll();
        PlayerPrefs.DeleteKey("survival_best_time");   // not part of ProgressStore's wipe
        var slot = new Slot { name = name, saved = Now(), data = JsonUtility.ToJson(new Snapshot()) };
        int index;
        if (Full) { Load().slots[replace] = slot; index = replace; }
        else { Load().slots.Add(slot); index = Slots.Count - 1; }
        ActiveIndex = index;
        Store();
        FreshRecord();
        return true;
    }

    // Continue: play as this slot's player
    public static void Pick(int index)
    {
        if (index < 0 || index >= Slots.Count) return;
        if (index != ActiveIndex)
        {
            SaveActive();
            ProgressStore.ResetAll();
        PlayerPrefs.DeleteKey("survival_best_time");   // not part of ProgressStore's wipe
            Put(Slots[index].data);
            ActiveIndex = index;
        }
        FreshRecord();
    }

    public static void Delete(int index)
    {
        if (index < 0 || index >= Slots.Count) return;
        int active = ActiveIndex;
        Load().slots.RemoveAt(index);
        if (index == active) { ProgressStore.ResetAll(); ActiveIndex = -1; }
        else if (index < active) ActiveIndex = active - 1;
        Store();
    }

    // ---- The snapshot ----

    static Snapshot Take()
    {
        var s = new Snapshot();
        foreach (string k in StringKeys) if (PlayerPrefs.HasKey(k)) s.strings.Add(new Pair { key = k, text = PlayerPrefs.GetString(k) });
        foreach (string k in CostumeShop.SaveKeys()) if (PlayerPrefs.HasKey(k)) s.strings.Add(new Pair { key = k, text = PlayerPrefs.GetString(k) });
        foreach (string k in IntKeys) if (PlayerPrefs.HasKey(k)) s.ints.Add(new Pair { key = k, number = PlayerPrefs.GetInt(k) });
        foreach (string k in FloatKeys) if (PlayerPrefs.HasKey(k)) s.floats.Add(new Pair { key = k, number = PlayerPrefs.GetFloat(k) });
        string seen = PlayerPrefs.GetString(SeenListKey, "");
        if (seen.Length > 0)
        {
            s.strings.Add(new Pair { key = SeenListKey, text = seen });
            foreach (string k in seen.Split('\n'))
                if (k.Length > 0 && PlayerPrefs.HasKey(k)) s.ints.Add(new Pair { key = k, number = PlayerPrefs.GetInt(k) });
        }
        s.song = PlayerPrefs.GetString(SongKey, "");
        return s;
    }

    // Into the live save, which ProgressStore.ResetAll has just emptied
    static void Put(string json)
    {
        Snapshot s = null;
        try { s = JsonUtility.FromJson<Snapshot>(json ?? ""); } catch (Exception) { }
        if (s == null) s = new Snapshot();
        foreach (Pair p in s.strings) PlayerPrefs.SetString(p.key, p.text ?? "");
        foreach (Pair p in s.ints) PlayerPrefs.SetInt(p.key, Mathf.RoundToInt(p.number));
        foreach (Pair p in s.floats) PlayerPrefs.SetFloat(p.key, p.number);
        PlayerPrefs.Save();
        MazeHubState.ForceReloadFromPrefs();
        if (!string.IsNullOrEmpty(s.song)) MusicLibrary.Select(s.song);   // also tells the music to switch
    }

    // The in-memory run record (wallet, goods) belongs to the old player: start one from the loaded save
    static void FreshRecord()
    {
        CrossLevelStatus.StartFresh(typeof(PigStatus));
    }

    static string Now() => DateTime.Now.ToString("MMM d, HH:mm");
}
