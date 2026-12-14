using System.Collections.Generic;
using UnityEngine;

// Owner: Butian (costume shop)
// The costume shop, opened on the world map when the player goes into its portal (MapHub.Enter), like the
// music store: the map stays loaded and frozen while it is open. One row per costume (CostumeShop.Offers):
// the hero, the costume, its price or "Owned", and the row's action: Buy, Wear or Take off. A costume
// shows on its hero from the next level or map visit (PaperCostume), which the card says after a change.
// Keys: Up / Down (or W / S) pick a row, Enter (or E) does its action, Esc leaves. A click does the same.
// Plain IMGUI for now: its look is the art's to dress later.
public class CostumeShopPanel : MonoBehaviour
{
    public static CostumeShopPanel Open { get; private set; }
    public static bool IsOpen => Open != null;

    const float RowH = 46f, RowGap = 6f;

    MapNode node;
    float timeScaleBefore = 1f;
    float openedAt;      // keys wait a moment, so the Enter that opened the card doesn't act on it
    int keyRow;
    string message = "";
    Vector2 scroll;
    List<CostumeShop.Offer> offers;
    GUIStyle titleStyle, rowStyle, noteStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Open = null; }

    public static CostumeShopPanel Show(MapNode node, Transform parent)
    {
        if (Open != null) return Open;
        var go = new GameObject("Costume Shop");
        if (parent != null) go.transform.SetParent(parent, false);
        var panel = go.AddComponent<CostumeShopPanel>();
        panel.node = node;
        panel.offers = CostumeShop.Offers();
        panel.timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        panel.openedAt = Time.unscaledTime;
        Time.timeScale = 0f;
        Open = panel;
        PlayAnalytics.NodeEnter(node != null ? node.id : "costume_store");
        return panel;
    }

    // Leaving counts as a visit (like the stores), so the portal shows as cleared and what follows it opens
    public void Leave()
    {
        if (node != null) ProgressStore.MarkCompleted(node.id);
        Close();
    }

    void Close()
    {
        if (Open == this) Open = null;
        Time.timeScale = timeScaleBefore > 0f ? timeScaleBefore : 1f;
        Destroy(gameObject);
    }

    // Keep the map frozen even if the pause popup opens and closes on top of the shop
    void Update() { if (Open == this) Time.timeScale = 0f; }

    void OnDestroy()
    {
        if (Open != this) return;
        Open = null;
        Time.timeScale = timeScaleBefore > 0f ? timeScaleBefore : 1f;
    }

    // What the row's button does now: buy it, put it on, or take it off
    enum Action { Buy, Wear, TakeOff }

    static Action ActionOf(CostumeShop.Offer o)
        => !CostumeShop.Owns(o.hero, o.id) ? Action.Buy : CostumeShop.IsWorn(o.hero, o.id) ? Action.TakeOff : Action.Wear;

    // The row's action; public so a test (or another input) can drive the card
    public void Act(int row)
    {
        if (offers == null || row < 0 || row >= offers.Count) return;
        CostumeShop.Offer o = offers[row];
        switch (ActionOf(o))
        {
            case Action.Buy:
                CostumeShop.BuyResult result = CostumeShop.Buy(o.hero, o.id);
                message = result == CostumeShop.BuyResult.Bought ? Loc.F("costume.bought", o.costumeName, o.heroName)
                        : result == CostumeShop.BuyResult.NotEnoughGold ? Loc.F("costume.not_enough_money", o.price.ToString("N0"))
                        : Loc.T("costume.cannot_buy");
                Sfx.Ui(result == CostumeShop.BuyResult.Bought ? "buy" : "denied");   // sound
                break;
            case Action.Wear:
                CostumeShop.Wear(o.hero, o.id);
                message = Loc.F("costume.wearing", o.heroName, o.costumeName);
                Sfx.Ui("ui_click");
                break;
            case Action.TakeOff:
                CostumeShop.TakeOff(o.hero);
                message = Loc.F("costume.taken_off", o.heroName);
                Sfx.Ui("ui_click");
                break;
        }
    }

    void OnGUI()
    {
        if (offers == null) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -10;
        if (titleStyle == null) Styles();

        // Keyboard twins of the clicks
        if (Time.unscaledTime - openedAt >= 0.2f)
        {
            if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
            if (KeyHotkeys.Pressed(KeyCode.UpArrow, KeyCode.W)) keyRow = Mathf.Max(0, keyRow - 1);
            else if (KeyHotkeys.Pressed(KeyCode.DownArrow, KeyCode.S)) keyRow = Mathf.Min(offers.Count - 1, keyRow + 1);
            else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) Act(keyRow);
        }

        float arenaWidth = ScreenFrame.GuiWidth * (1f - HUDLayout.SidebarWidth);
        float width = Mathf.Min(720f, arenaWidth - 40f);
        float height = Mathf.Min(560f, ScreenFrame.GuiHeight - 30f);
        var box = new Rect((arenaWidth - width) * 0.5f, (ScreenFrame.GuiHeight - height) * 0.5f, width, height);
        GUI.Box(box, GUIContent.none);

        float x = box.x + 24f, w = box.width - 48f, y = box.y + 14f;
        GUI.Label(new Rect(x, y, w, 40f), node != null ? node.displayName : Loc.T("costume.title"), titleStyle);
        y += 42f;
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        GUI.Label(new Rect(x, y, w, 24f), Loc.F("costume.wallet", wallet != null ? wallet.WalletLabel() : "$0"), noteStyle);
        y += 30f;

        float listHeight = box.yMax - 96f - y;
        var view = new Rect(0f, 0f, w - 16f, offers.Count * (RowH + RowGap));
        float top = keyRow * (RowH + RowGap);
        scroll.y = Mathf.Clamp(scroll.y, top + RowH - listHeight, top);   // keep the keyboard's row in view
        scroll = GUI.BeginScrollView(new Rect(x, y, w, listHeight), scroll, view);
        for (int i = 0; i < offers.Count; i++) Row(new Rect(0f, i * (RowH + RowGap), view.width, RowH), i);
        GUI.EndScrollView();

        GUI.Label(new Rect(x, box.yMax - 88f, w, 26f), message, noteStyle);
        GUI.Label(new Rect(x, box.yMax - 30f, w, 22f), Loc.T("costume.keys"), noteStyle);
        if (GUI.Button(new Rect(box.center.x - 90f, box.yMax - 60f, 180f, 30f), Loc.T("costume.leave_esc"))) { Sfx.Ui("ui_click"); Leave(); }
    }

    void Row(Rect r, int i)
    {
        CostumeShop.Offer o = offers[i];
        GUI.Box(r, GUIContent.none);
        if (i == keyRow) GUI.Box(new Rect(r.x, r.y, 6f, r.height), GUIContent.none);   // the keyboard's row
        bool owned = CostumeShop.Owns(o.hero, o.id);
        bool worn = owned && CostumeShop.IsWorn(o.hero, o.id);
        GUI.Label(new Rect(r.x + 14f, r.y, r.width * 0.5f, r.height), o.heroName + "  -  " + o.costumeName, rowStyle);
        string state = worn ? Loc.T("costume.wearing_now") : owned ? Loc.T("costume.owned") : "$" + o.price.ToString("N0");
        GUI.Label(new Rect(r.x + r.width * 0.5f, r.y, 140f, r.height), state, rowStyle);
        Action action = ActionOf(o);
        string label = action == Action.Buy ? Loc.T("costume.buy") : action == Action.Wear ? Loc.T("costume.wear") : Loc.T("costume.take_off");
        if (GUI.Button(new Rect(r.xMax - 136f, r.y + 7f, 128f, r.height - 14f), label)) { keyRow = i; Act(i); }
    }

    void Styles()
    {
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
        noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
    }
}
