using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Owner: Butian (costume shop)
// The costume shop as a small walkable room (the world map's Costume Shop node), loaded like the camp: a
// grid level with "costume_room": 1 (Resources/Hub/costume_room.json), you walking as your current hero.
// Only your own hero's costume is offered (CostumeShop.Offers narrowed to the walker's hero); the rules
// (price, owning, saves) are CostumeShop's. Stand at a spot and press Enter (RoomEntry):
//   - the counter: buy the costume (paid from the wallet)
//   - the fitting booth: put it on, or take it off (PaperCostume.Wear via CostumeShop)
//   - the mannequin: shows the costume (nothing to press)
//   - the door: back to the map, the node counted as visited
// A hint at the bottom says what Enter does where you stand. The spots are plain named objects with a
// label (Costume Counter, Fitting Booth, Mannequin, Costume Door) for the art to dress; Changed tells
// the art when the booth puts a costume on or takes it off (its shake and puff).
public class CostumeRoom : MonoBehaviour
{
    public const string RoomLevelPath = "Hub/costume_room";
    public static TextAsset RoomLevel => Resources.Load<TextAsset>(RoomLevelPath);
    public static CostumeRoom Active { get; private set; }

    // The booth changed what the hero wears: (hero, costume id, or "" when taken off). For the art
    public static event Action<string, string> Changed;

    public enum Spot { None, Counter, Booth, Mannequin, Door }

    const float Reach = 1.1f;   // world units from a spot's middle that count as standing at it

    public string Hero { get; private set; }          // PaperCostume hero key of the walker
    public bool HasCostume => offer.HasValue;           // false for a hero with no costume yet
    public CostumeShop.Offer? Offer => offer;           // the one costume on sale here
    public Spot At { get; private set; }                // where the walker stands now
    public Vector2 CounterAt => counterAt;              // the spots, for the art and tests
    public Vector2 BoothAt => boothAt;
    public Vector2 MannequinAt => mannequinAt;
    public Vector2 DoorAt => doorAt;

    PlayerCharacter player;
    CostumeShop.Offer? offer;
    Vector2 counterAt, boothAt, mannequinAt, doorAt;
    string message = "";
    float messageUntil;
    bool leaving;
    GUIStyle hintStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; Changed = null; }

    void Awake() { Active = this; }
    void OnDestroy() { if (Active == this) Active = null; }

    // Called by LevelLoader for a "costume_room" level, after the walls and the player are in place
    public void Build(LevelData level, TextAsset levelFile, PlayerCharacter walker)
    {
        player = walker;
        var data = levelFile != null ? LevelJson.Parse(levelFile.text) as Dictionary<string, object> : null;
        counterAt = CampHub.Cell(level, data, "costume_counter", new Vector2(3, 2));
        boothAt = CampHub.Cell(level, data, "costume_booth", new Vector2(9, 3));
        mannequinAt = CampHub.Cell(level, data, "costume_mannequin", new Vector2(6, 4));
        doorAt = CampHub.Cell(level, data, "costume_door", new Vector2(5.5f, 7.6f));

        var root = new GameObject("Costume Room").transform;
        Marker(root, "Costume Counter", counterAt, Loc.T("costume.counter"));
        Marker(root, "Fitting Booth", boothAt, Loc.T("costume.booth"));
        Marker(root, "Mannequin", mannequinAt, Loc.T("costume.mannequin"));
        Marker(root, "Costume Door", doorAt, Loc.T("costume.door"));

        // Heroes keep their battle sizes relative to each other, as in the camp
        int champion = ChampionSpawner.Chosen >= 0 ? ChampionSpawner.Chosen : ChampionSpawner.MrHyde;
        float scale = level.TileSize * level.Param("player_scale", 0.8f) / CampHub.HydeScale();
        if (player != null) player.transform.localScale = CampHub.PrefabScale(champion) * scale;
        CampHub.Place(player, level.pigStart);

        Hero = PaperCostume.HeroOf(player);
        offer = null;
        foreach (CostumeShop.Offer o in CostumeShop.Offers())
            if (o.hero == Hero) { offer = o; break; }   // one costume per hero today: the first one
    }

    // A spot: an empty named object with its name over it, for the art to dress
    static void Marker(Transform root, string objectName, Vector2 at, string text)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(root, false);
        go.transform.position = at;
        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.transform.SetParent(go.transform, false);
        label.text = text;
        label.fontSize = 2.6f;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
        label.sortingOrder = 40;
    }

    void Update()
    {
        if (player == null || leaving) return;
        At = Nearest(player.transform.position);
        if (At == Spot.None || At == Spot.Mannequin || !RoomEntry.Pressed) return;
        Use(At);
    }

    Spot Nearest(Vector2 me)
    {
        Spot best = Spot.None;
        float bestD = Reach;
        void Try(Spot s, Vector2 at) { float d = Vector2.Distance(me, at); if (d < bestD) { best = s; bestD = d; } }
        Try(Spot.Counter, counterAt);
        Try(Spot.Booth, boothAt);
        Try(Spot.Mannequin, mannequinAt);
        Try(Spot.Door, doorAt);
        return best;
    }

    // What Enter does at a spot; public so a test (or another input) can drive the room
    public void Use(Spot spot)
    {
        switch (spot)
        {
            case Spot.Door: StartCoroutine(Leave()); break;
            case Spot.Counter: Buy(); break;
            case Spot.Booth: TryOn(); break;
        }
    }

    void Buy()
    {
        if (!offer.HasValue) { Say(Loc.T("costume.none_yet")); Sfx.Ui("denied"); return; }
        CostumeShop.Offer o = offer.Value;
        CostumeShop.BuyResult result = CostumeShop.Buy(o.hero, o.id);
        Say(result == CostumeShop.BuyResult.Bought ? Loc.F("costume.bought_try_it_on", o.costumeName)
            : result == CostumeShop.BuyResult.AlreadyOwned ? Loc.T("costume.already_yours")
            : result == CostumeShop.BuyResult.NotEnoughGold ? Loc.F("costume.not_enough_money", o.price.ToString("N0"))
            : Loc.T("costume.cannot_buy"));
        Sfx.Ui(result == CostumeShop.BuyResult.Bought ? "buy" : "denied");   // sound
    }

    void TryOn()
    {
        if (!offer.HasValue) { Say(Loc.T("costume.none_yet")); Sfx.Ui("denied"); return; }
        CostumeShop.Offer o = offer.Value;
        if (!CostumeShop.Owns(o.hero, o.id)) { Say(Loc.T("costume.buy_it_first")); Sfx.Ui("denied"); return; }
        bool on = !CostumeShop.IsWorn(o.hero, o.id);
        if (on) CostumeShop.Wear(o.hero, o.id);
        else CostumeShop.TakeOff(o.hero);
        Say(on ? Loc.F("costume.wearing_now_name", o.costumeName) : Loc.T("costume.taken_off_short"));
        Sfx.Ui("costume_change");   // sound
        Changed?.Invoke(o.hero, on ? o.id : "");
    }

    // Through the door: back to the map, the shop counted as visited
    IEnumerator Leave()
    {
        leaving = true;
        Sfx.Ui("door_creak");   // sound
        yield return null;
        GameFlow flow = FindFirstObjectByType<GameFlow>();
        if (flow != null && flow.CurrentNode != null && flow.CurrentNode.type == NodeType.CostumeStore) flow.CompleteCurrentNode();
        else if (flow != null) flow.OpenMap();
        else SceneManager.LoadScene("Menu");
    }

    void Say(string text) { message = text ?? ""; messageUntil = Time.unscaledTime + 3f; }

    // The hint for where you stand, and the last message over it
    void OnGUI()
    {
        if (player == null || leaving || FilmScreen.Playing) return;
        ScreenFrame.BeginGUI();
        if (hintStyle == null) hintStyle = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        string hint = Hint();
        float y = ScreenFrame.GuiHeight - 24f;
        if (hint != "") y = Box(hint, y) - 8f;
        if (message != "" && Time.unscaledTime < messageUntil) Box(message, y);
    }

    public string Hint()
    {
        string name = offer.HasValue ? offer.Value.costumeName : "";
        bool owned = offer.HasValue && CostumeShop.Owns(offer.Value.hero, offer.Value.id);
        bool worn = owned && CostumeShop.IsWorn(offer.Value.hero, offer.Value.id);
        switch (At)
        {
            case Spot.Door: return Loc.T("costume.hint_door");
            case Spot.Counter:
                return !offer.HasValue ? Loc.T("costume.none_yet")
                     : owned ? Loc.T("costume.already_yours")
                     : Loc.F("costume.hint_buy", name, offer.Value.price.ToString("N0"));
            case Spot.Booth:
                return !owned ? (offer.HasValue ? Loc.T("costume.buy_it_first") : Loc.T("costume.none_yet"))
                     : worn ? Loc.T("costume.hint_take_off") : Loc.F("costume.hint_put_on", name);
            case Spot.Mannequin: return offer.HasValue ? Loc.F("costume.hint_mannequin", name, offer.Value.price.ToString("N0")) : Loc.T("costume.none_yet");
            default: return "";
        }
    }

    float Box(string text, float bottom)
    {
        Vector2 size = hintStyle.CalcSize(new GUIContent(text)) + new Vector2(32f, 14f);
        size.x = Mathf.Min(size.x, ScreenFrame.GuiWidth - 40f);
        GUI.Box(new Rect((ScreenFrame.GuiWidth - size.x) * 0.5f, bottom - size.y, size.x, size.y), text, hintStyle);
        return bottom - size.y;
    }
}
