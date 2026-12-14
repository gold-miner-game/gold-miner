using System.Collections.Generic;
using UnityEngine;

// Owner: Butian (costume shop)
// The costume shop, opened on the world map when the player goes into its portal (MapHub.Enter), like the
// music store: the map stays loaded and frozen while it is open. One row per costume (CostumeShop.Offers):
// the hero, the costume, its price or "Owned", and the row's action: Buy, Wear or Take off. A costume
// shows on its hero from the next level or map visit (PaperCostume), which the card says after a change.
// Keys: Up / Down (or W / S) pick a row, Enter (or E) does its action, Esc leaves. A click does the same.
// Art: a fitting room in the item store's paper-craft look (PaperShop's frame: the mine floor, the felt bar with
// the wallet, the name and Leave). The tailor's cabinet (Art/Store/CabinetTailor) shows every costume of the hero
// you play along its shelf, the hero wearing each (HeroPortraits), one to five of them; the chosen one has the gold
// mark and its price tag hangs under the shelf. You stand before the paper fitting booth (Art/Store/FittingBooth)
// beside it. [T] try the chosen costume on, free: you hop into the booth, it rattles with a puff and sparkles, and
// out you hop wearing it (once more to change back). Buying is a burst of sparkles at the tag.
// Only the current hero's costumes are on show (no buying for other heroes); with more, Up / Down flips them.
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
    GUIStyle card, paper, hintStyle, heroStyle, nameStyle, tagStyle, actionStyle, stripInk, tagName, inkSmall, smallAction;   // art
    Texture cabinet, booth, smoke, sparkle;
    bool dressed, lookSet; int lookFor = -1;   // art: the look on the pedestal (tried on, or as worn)
    float changeAt = -10f, boughtAt = -10f;
    const int ChangePoses = 9;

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
        // art: only the hero you play shops here (with no hero in the scene, all are shown)
        string mine = PaperCostume.HeroOf(Object.FindFirstObjectByType<PlayerCharacter>());
        if (mine != null && panel.offers.Exists(o => o.hero == mine)) panel.offers.RemoveAll(o => o.hero != mine);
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
    void Update()
    {
        if (Open == this) Time.timeScale = 0f;
        // art: the hero's costumed picture is rendered here, not in OnGUI (HeroPortraits makes it once and keeps it)
        if (offers != null && offers.Count > 0)
        {
            int champ = ChampionOf(offers[Mathf.Clamp(keyRow, 0, offers.Count - 1)].hero);
            if (champ >= 0) { HeroPortraits.GetBig(champ); foreach (CostumeShop.Offer each in offers) HeroPortraits.Get(champ, each.id); }
        }
    }

    static int ChampionOf(string hero) => hero == PaperCostume.Pig ? 0 : hero == PaperCostume.Cat ? 1 : hero == PaperCostume.Squirrel ? 2
        : hero == PaperCostume.Frog ? 3 : hero == PaperCostume.Penguin ? 4 : hero == PaperCostume.Rhino ? 5 : -1;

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
            else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) Do(keyRow);
        }

        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        Rect cab = PaperShop.Frame(node != null ? node.displayName : Loc.T("costume.title"),
            wallet != null ? wallet.WalletLabel() : "$0", cabinet, out bool leave, 0.4f, 0.6f);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        int shown = Mathf.Clamp(keyRow, 0, Mathf.Max(0, offers.Count - 1));
        if (offers.Count == 0) return;
        CostumeShop.Offer o = offers[shown];
        int champ = ChampionOf(o.hero);
        bool owned = CostumeShop.Owns(o.hero, o.id);
        bool worn = owned && CostumeShop.IsWorn(o.hero, o.id);
        if (!lookSet || lookFor != shown) { dressed = worn; lookSet = true; lookFor = shown; }   // a new choice: you as you are

        // keys of the room: T tries the chosen costume on (or off), free; Left / Right choose along the shelf
        if (Time.unscaledTime - openedAt >= 0.2f)
        {
            if (KeyHotkeys.Pressed(KeyCode.T)) TryOn(!dressed);
            else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A)) keyRow = Mathf.Max(0, keyRow - 1);
            else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D)) keyRow = Mathf.Min(offers.Count - 1, keyRow + 1);
        }

        // the paper fitting booth, standing on the floor beside the cabinet
        float bh = cab.height * 0.94f, bw = bh * 0.57f;
        var booth = new Rect(cab.xMax + 26f, cab.yMax - bh, bw, bh);
        int pose = Mathf.FloorToInt((Time.unscaledTime - changeAt) * StopMotion.Pose);
        bool changing = pose >= 0 && pose < ChangePoses;
        Booth(booth, changing && pose >= 2 && pose < 6 ? pose : -1);

        // the shelf: every costume, the hero wearing it; the chosen one marked, its price tag under the shelf
        int n = offers.Count;
        int perRow = n == 1 ? 1 : Mathf.Max(3, Mathf.Min(n, 5));
        float display = cab.height * (n == 1 ? 0.5f : n <= 3 ? 0.42f : 0.32f);
        int first = (perRow - Mathf.Min(n, perRow)) / 2;
        Rect chosenSpot = default;
        for (int i = 0; i < n && i < 5; i++)
        {
            Rect spot = PaperShop.Spot(cab, 0, first + i, perRow, display);
            Texture suit = champ >= 0 ? HeroPortraits.Peek(champ, offers[i].id) : null;
            if (i == shown) { spot.y -= 6f; chosenSpot = spot; }
            if (suit != null) GUI.DrawTexture(spot, suit, ScaleMode.ScaleToFit, true);
            if (GUI.Button(spot, GUIContent.none, GUIStyle.none) && i != shown) { keyRow = i; Sfx.Ui("ui_click"); }
            if (i == shown) PaperShop.Mark(spot);
        }
        PriceTag(o, owned, worn, cab, chosenSpot);
        Hero(champ, o, cab, booth, pose, changing);

        // what you can do, under the cabinet: buy / wear / take off, and try it on (free)
        Action action = ActionOf(o);
        string label = (action == Action.Buy ? Loc.T("costume.buy") : action == Action.Wear ? Loc.T("costume.wear") : Loc.T("costume.take_off")) + " [Enter]";
        float by = cab.yMax + 18f;
        bool tryButton = action == Action.Buy;
        float bx = tryButton ? cab.center.x - 240f : cab.center.x - 115f;
        if (KeyCaps.Button(new Rect(bx, by, 230f, 54f), label, actionStyle)) Do(keyRow);
        if (tryButton && KeyCaps.Button(new Rect(bx + 250f, by, 230f, 54f),
                (dressed ? Loc.T("costume.change_back") : Loc.T("costume.try_on")) + " [T]", actionStyle)) TryOn(!dressed);
        if (message != "") Note(message, new Rect(W * 0.5f - 330f, by + 64f, 660f, 46f));
        GUI.Label(new Rect(0f, H - 26f, W, 22f), Loc.T("costume.keys_room"), hintStyle);
    }

    // --- the fitting room (art) -----------------------------------------------------------------------

    // you: standing before the booth, or hopping into it and back out changed
    void Hero(int champ, CostumeShop.Offer o, Rect cab, Rect booth, int pose, bool changing)
    {
        Texture plain = champ >= 0 ? HeroPortraits.PeekBig(champ) : null;
        Texture suit = champ >= 0 ? HeroPortraits.Peek(champ, o.id) : null;
        float size = cab.height * 0.5f;
        Vector2 shelf = new Vector2(booth.center.x, booth.yMax + 6f);   // you: standing before the booth's curtain
        Vector2 door = new Vector2(booth.center.x, booth.yMax - booth.height * 0.08f);
        bool showDressed = dressed;
        Vector2 feet = shelf; float scale = 1f, lift = 0f; bool hidden = false;
        if (changing)
        {
            showDressed = pose < 5 ? !dressed : dressed;                  // the change happens behind the curtain
            if (pose < 2) { float t = (pose + 1) / 3f; feet = Vector2.Lerp(shelf, door, t); lift = cab.height * 0.1f; }
            else if (pose < 6) hidden = true;
            else { float t = (pose - 5) / 3f; feet = Vector2.Lerp(door, shelf, t); lift = pose < 8 ? cab.height * 0.1f : 0f; }
        }
        Texture look = showDressed && suit != null ? suit : plain != null ? plain : suit;
        if (!hidden && look != null)
        {
            float s = size * scale;
            float squash = changing && pose == ChangePoses - 1 ? 0.9f : 1f;   // lands with a little squash
            GUI.DrawTexture(new Rect(feet.x - s * 0.5f / squash, feet.y - lift - s * squash, s / squash, s * squash), look, ScaleMode.ScaleToFit, true);
        }
        if (GUI.Button(new Rect(shelf.x - size * 0.5f, shelf.y - size, size, size), GUIContent.none, GUIStyle.none)) TryOn(!dressed);
    }

    // the booth: still, or rattling with a puff and sparkles while the hero changes inside
    void Booth(Rect r, int pose)
    {
        if (booth == null) return;
        if (pose < 0) { GUI.DrawTexture(r, booth, ScaleMode.ScaleToFit, true); return; }
        Matrix4x4 was = GUI.matrix;
        GUIUtility.RotateAroundPivot(pose % 2 == 0 ? 3f : -3f, new Vector2(r.center.x, r.yMax));
        float hop = pose % 2 == 0 ? 6f : 0f;
        GUI.DrawTexture(new Rect(r.x, r.y - hop, r.width, r.height), booth, ScaleMode.ScaleToFit, true);
        GUI.matrix = was;
        Color c = GUI.color;
        float s = r.width * (pose % 2 == 0 ? 0.9f : 1.05f);
        if (smoke != null)
        {
            GUI.color = new Color(1f, 0.95f, 0.88f, 0.9f);
            GUI.DrawTexture(new Rect(r.center.x - s * 0.5f, r.y - s * 0.45f, s, s * 0.8f), smoke, ScaleMode.ScaleToFit, true);
        }
        if (sparkle != null)
        {
            GUI.color = new Color(1f, 0.9f, 0.5f);
            float k = r.width * 0.22f;
            Vector2[] at = { new Vector2(0.1f, 0.15f), new Vector2(0.85f, 0.25f), new Vector2(0.2f, 0.5f), new Vector2(0.8f, 0.6f) };
            for (int i = 0; i < at.Length; i++)
                if ((i + pose) % 2 == 0) GUI.DrawTexture(new Rect(r.x + at[i].x * r.width - k * 0.5f, r.y + at[i].y * r.height - k * 0.5f, k, k), sparkle, ScaleMode.ScaleToFit, true);
        }
        GUI.color = c;
    }

    // the price tag of the chosen costume, hanging on a string from the shelf's front, under it
    void PriceTag(CostumeShop.Offer o, bool owned, bool worn, Rect cab, Rect spot)
    {
        float tw = Mathf.Max(spot.width * 1.1f, cab.width * 0.22f), th = cab.height * 0.17f;
        var tag = new Rect(spot.center.x - tw * 0.5f, cab.y + cab.height * (PaperShop.ShelfTop + 0.07f), tw, th);
        Color was = GUI.color; GUI.color = new Color(0.86f, 0.78f, 0.62f);
        GUI.DrawTexture(new Rect(tag.center.x - 1f, cab.y + cab.height * (PaperShop.ShelfTop + 0.02f), 2f, tag.y - cab.y - cab.height * (PaperShop.ShelfTop + 0.02f) + 6f), Texture2D.whiteTexture);
        GUI.color = was;
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(-4f, new Vector2(tag.center.x, tag.y));   // hangs a little crooked, like a real tag
        GUI.Box(tag, GUIContent.none, paper);
        GUI.Label(new Rect(tag.x, tag.y + 4f, tag.width, th * 0.5f), o.costumeName, tagName);
        string state = worn ? Loc.T("costume.wearing_now") : owned ? Loc.T("costume.owned") : "$" + o.price.ToString("N0");
        GUI.Label(new Rect(tag.x, tag.y + th * 0.48f, tag.width, th * 0.5f), state, tagStyle);
        GUI.matrix = m;
        if (Time.unscaledTime - boughtAt < 0.6f) Coins(tag);
    }

    // a little burst of coins and sparkles at the tag when you buy
    void Coins(Rect tag)
    {
        if (sparkle == null) return;
        int pose = Mathf.FloorToInt((Time.unscaledTime - boughtAt) * StopMotion.Pose);
        Color was = GUI.color; GUI.color = new Color(1f, 0.85f, 0.35f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad, r = 30f + pose * 18f;
            GUI.DrawTexture(new Rect(tag.center.x + Mathf.Cos(a) * r - 14f, tag.center.y + Mathf.Sin(a) * r * 0.6f - 14f, 28f, 28f), sparkle, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    static void Strings(Rect r, float fromY)
    {
        Color was = GUI.color; GUI.color = new Color(0.86f, 0.78f, 0.62f);
        GUI.DrawTexture(new Rect(r.x + r.width * 0.2f, fromY, 2f, r.y - fromY + 6f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - r.width * 0.2f, fromY, 2f, r.y - fromY + 6f), Texture2D.whiteTexture);
        GUI.color = was;
    }


    void Note(string text, Rect r)
    {
        GUI.Box(r, GUIContent.none, paper);
        GUI.Label(new Rect(r.x + 10f, r.y, r.width - 20f, r.height), text, inkSmall);
    }

    // try on / take off, free: the booth plays and the look changes inside it
    public void TryOn(bool on)
    {
        if (Time.unscaledTime - changeAt < ChangePoses / StopMotion.Pose) return;   // one change at a time
        dressed = on;
        lookSet = true; lookFor = Mathf.Clamp(keyRow, 0, Mathf.Max(0, offers != null ? offers.Count - 1 : 0));   // the look is now this, whatever it was
        changeAt = Time.unscaledTime;
        Sfx.Ui("ui_click");
    }

    // Enter: the row's action; buying keeps what you tried on, wearing / taking off plays the booth
    void Do(int row)
    {
        if (offers == null || row < 0 || row >= offers.Count) return;
        CostumeShop.Offer o = offers[row];
        Action before = ActionOf(o);
        Act(row);
        if (before == Action.Buy && CostumeShop.Owns(o.hero, o.id)) boughtAt = Time.unscaledTime;
        else if (before == Action.Wear) TryOn(true);
        else if (before == Action.TakeOff) TryOn(false);
    }

    void Styles()
    {
        Color gold = new Color(1f, 0.84f, 0.42f), cream = new Color(0.97f, 0.9f, 0.74f), ink = new Color(0.24f, 0.16f, 0.1f);
        card = new GUIStyle(GUI.skin.box); ArtLibrary.FeltBox(card);
        paper = new GUIStyle(GUI.skin.box); ArtLibrary.PaperBox(paper);
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
        if (PaperType.Display != null) titleStyle.font = PaperType.Display;
        titleStyle.normal.textColor = gold;
        rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
        noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        noteStyle.normal.textColor = cream;
        hintStyle = new GUIStyle(noteStyle) { fontSize = 13 };
        hintStyle.normal.textColor = new Color(0.85f, 0.74f, 0.56f);
        heroStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        heroStyle.normal.textColor = cream;
        nameStyle = new GUIStyle(titleStyle) { fontSize = 42 };
        tagStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        tagStyle.normal.textColor = ink;
        actionStyle = new GUIStyle(GUI.skin.button) { fontSize = 24 };
        Sprite cb = ArtLibrary.Get("Store/CabinetTailor"); cabinet = cb != null ? cb.texture : null;
        Sprite bt = ArtLibrary.Get("Store/FittingBooth"); booth = bt != null ? bt.texture : null;
        Sprite sm = ArtLibrary.Get("Fx/Smoke"); smoke = sm != null ? sm.texture : null;
        Sprite sp = ArtLibrary.Get("Fx/Sparkle"); sparkle = sp != null ? sp.texture : null;
        tagName = new GUIStyle(titleStyle) { fontSize = 24 };
        inkSmall = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        inkSmall.normal.textColor = ink;
        smallAction = new GUIStyle(GUI.skin.button) { fontSize = 20 };
        stripInk = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
        stripInk.normal.textColor = ink;
    }
}
