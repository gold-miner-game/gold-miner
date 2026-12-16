using System.Collections.Generic;
using UnityEngine;

// The costume shop as a screen, like the music store (MusicStorePanel): opened over the world map, which pauses
// behind it. Only your current hero's skins are sold here. The rules (prices, owning, wearing, saves) are
// CostumeShop's; this screen only shows them and calls Buy / Wear / TakeOff.
// Art: one thing in focus, the skin. A stage in the middle (Art/Store/Podium) with a live copy of YOUR hero
// wearing it (CostumeStage: it performs the skin's moves and turns to show both sides, the way skin shops sell
// with in-motion previews on your own hero); a skin you don't own yet stands dimmed with a red sale tag (its
// price) hanging by it, one you own stands in full colour, so it reads at a glance; its name over it, and under it the one thing Enter does:
// buy it (price), put it on, or take it off. [A] / [D] switch to the hero's other skins, one on the stage at a time
// (dots say how many). No fitting room, no shelves: the stage is the shop. Behind it a little paper puppet
// theatre (Art/Store/Theatre: felt curtains drawn open, soft paper sunburst rays, vignetted so the skin stays the
// brightest thing), with a few paper sparkles drifting on the stop-motion beat.
public class CostumeStorePanel : MonoBehaviour
{
    public static CostumeStorePanel Open { get; private set; }
    public static bool IsOpen => Open != null;

    MapNode node;
    float timeScaleBefore = 1f, openedAt;
    string hero;
    GameObject prefab;
    int at;                       // the skin on the stage
    CostumeStage stage;
    string staged;                // which skin the stage is wearing now
    float switchedAt = -10f, changedAt = -10f;
    int switchDir = 1;
    string message = "";
    float messageUntil;
    Texture podiumArt, chevronArt, smokeArt, sparkleArt, theatreArt, ringArt;
    GUIStyle nameStyle, noteStyle, keyStyle;
    int styleRevision = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Open = null; }

    public static CostumeStorePanel Show(MapNode node, Transform parent)
    {
        if (Open != null) return Open;
        var go = new GameObject("Costume Store");
        if (parent != null) go.transform.SetParent(parent, false);
        var panel = go.AddComponent<CostumeStorePanel>();
        panel.node = node;
        panel.timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        panel.openedAt = Time.unscaledTime;
        Time.timeScale = 0f;
        Open = panel;
        PlayAnalytics.NodeEnter(node != null ? node.id : "costume_store");
        return panel;
    }

    // the hero you play now, and its drawing to dress on the stage
    void Awake()
    {
        int champion = ChampionSpawner.Chosen >= 0 ? ChampionSpawner.Chosen : ChampionSpawner.MrHyde;
        ChampionSpawner spawner = FindFirstObjectByType<ChampionSpawner>();
        if (spawner != null && spawner.champions != null && champion < spawner.champions.Length) prefab = spawner.champions[champion];
        hero = prefab != null ? PaperCostume.HeroOf(prefab.GetComponent<PlayerCharacter>()) : null;
        // open on a skin for sale if there is one
        List<Skin> skins = Skins();
        int forSale = skins.FindIndex(k => !k.owned);
        at = forSale >= 0 ? forSale : 0;
    }

    // Leaving counts as a visit, like the other shops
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

    void OnDestroy()
    {
        stage?.Dispose();
        if (Open != this) return;
        Open = null;
        Time.timeScale = timeScaleBefore > 0f ? timeScaleBefore : 1f;
    }

    struct Skin { public string id, look, name; public int price; public bool owned, worn; }

    // this hero's skins (and, for captures, pretend extra ones: PaperCostumeRoom.PreviewSkins)
    List<Skin> Skins()
    {
        var list = new List<Skin>();
        if (hero == null) return list;
        foreach (CostumeShop.Offer o in CostumeShop.Offers())
            if (o.hero == hero)
                list.Add(new Skin { id = o.id, look = o.id, name = o.costumeName, price = o.price, owned = CostumeShop.Owns(o.hero, o.id), worn = CostumeShop.IsWorn(o.hero, o.id) });
        if (list.Count > 0)
            for (int i = 0; i < PaperCostumeRoom.PreviewSkins; i++)
                list.Add(new Skin { id = list[0].id + "~" + i, look = list[0].look, name = list[0].name, price = list[0].price + 500 * (i + 1), owned = i < PaperCostumeRoom.PreviewOwned });
        return list;
    }

    void Update()
    {
        if (Open == this) Time.timeScale = 0f;   // keep the map paused even if a popup opens and closes on top
        List<Skin> skins = Skins();
        if (skins.Count == 0) return;
        at = Mathf.Clamp(at, 0, skins.Count - 1);
        // dress the stage in the skin on it (a new copy when it changes)
        if (staged != skins[at].look + "#" + at)
        {
            stage?.Dispose();
            stage = CostumeStage.Make(prefab, hero, skins[at].look);
            staged = skins[at].look + "#" + at;
        }
        stage?.Draw();
    }

    void Styles()
    {
        styleRevision = Loc.Revision;
        nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        nameStyle.normal.textColor = new Color(1f, 0.84f, 0.42f);
        noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        noteStyle.normal.textColor = new Color(0.96f, 0.9f, 0.8f);
        keyStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        keyStyle.normal.textColor = new Color(1f, 0.84f, 0.42f);
        Sprite p = ArtLibrary.Get("Store/Podium"); podiumArt = p != null ? p.texture : null;
        Sprite c = ArtLibrary.Get("Fx/Chevron"); chevronArt = c != null ? c.texture : null;
        Sprite sm = ArtLibrary.Get("Fx/Smoke"); smokeArt = sm != null ? sm.texture : null;
        Sprite sp = ArtLibrary.Get("Fx/Sparkle"); sparkleArt = sp != null ? sp.texture : null;
        Sprite rg = ArtLibrary.Get("Fx/Ring"); ringArt = rg != null ? rg.texture : null;
        Sprite th = ArtLibrary.Get("Store/Theatre"); theatreArt = th != null ? th.texture : null;
    }

    void OnGUI()
    {
        ScreenFrame.BeginGUI();
        GUI.depth = -10;
        if (nameStyle == null || styleRevision != Loc.Revision) Styles();
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        PaperShop.Frame(node != null ? node.displayName : Loc.T("map.node_costume_store"),
            wallet != null ? wallet.WalletLabel() : "$0", null, out bool leave);
        if (leave) { Sfx.Ui("ui_click"); Leave(); return; }
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        // the paper theatre behind the stage, under the shops' felt bar
        if (theatreArt != null) GUI.DrawTexture(new Rect(0f, 62f, W, H - 62f), theatreArt, ScaleMode.ScaleAndCrop);
        Drift(W, H);
        List<Skin> skins = Skins();
        if (skins.Count == 0)
        {
            GUI.Label(new Rect(W * 0.2f, H * 0.45f, W * 0.6f, 40f), Loc.T("costume.none_yet"), noteStyle);
            if (Time.unscaledTime - openedAt > 0.2f && KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); }
            return;
        }
        at = Mathf.Clamp(at, 0, skins.Count - 1);
        Skin skin = skins[at];

        bool enter = false;
        if (Time.unscaledTime - openedAt < 0.2f) { }
        else if (KeyHotkeys.Pressed(KeyCode.Escape)) { Sfx.Ui("ui_click"); Leave(); return; }
        else if (KeyHotkeys.Pressed(KeyCode.LeftArrow, KeyCode.A)) Switch(-1, skins.Count);
        else if (KeyHotkeys.Pressed(KeyCode.RightArrow, KeyCode.D)) Switch(1, skins.Count);
        else if (KeyHotkeys.Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E)) enter = true;

        // the stage: the podium, a warm glow over it, the hero performing the skin on its felt top
        float pw = W * 0.34f, ph = podiumArt != null ? pw * podiumArt.height / podiumArt.width : pw * 0.43f;
        var podium = new Rect(W * 0.5f - pw * 0.5f, H * 0.86f - ph, pw, ph);
        float top = podium.y + ph * 0.33f;                 // the felt top's middle, where the hero stands
        float hs = H * 0.6f;
        int pose = Mathf.FloorToInt((Time.unscaledTime - switchedAt) * StopMotion.Pose);
        float slide = pose == 0 ? 60f : pose == 1 ? 20f : 0f;   // a new skin steps onto the stage from its side
        var heroRect = new Rect(W * 0.5f - hs * 0.5f + slide * switchDir, top - hs * 0.94f, hs, hs);
        if (podiumArt != null) GUI.DrawTexture(podium, podiumArt, ScaleMode.StretchToFill, true);
        Puff(heroRect);   // behind the hero: it steps out of the smoke in its new skin
        if (stage != null && stage.Picture != null)
        {
            // a skin you don't own yet stands dimmed, not yet lit; one you own stands in full colour
            Color was = GUI.color;
            if (!skin.owned) GUI.color = new Color(0.62f, 0.58f, 0.56f, 1f);
            GUI.DrawTexture(heroRect, stage.Picture, ScaleMode.ScaleToFit, true);
            GUI.color = was;
        }
        if (!skin.owned) SaleTag(new Vector2(heroRect.center.x + hs * 0.17f, heroRect.y + hs * 0.66f), skin.price);

        // its name over it
        GUI.Label(new Rect(W * 0.2f, H * 0.16f, W * 0.6f, 56f), skin.name, nameStyle);

        // [A] / [D]: the hero's other skins
        if (skins.Count > 1)
        {
            if (at > 0) Arrow(new Rect(podium.x - 110f, H * 0.5f - 40f, 80f, 80f), false, "[A]", -1, skins.Count);
            if (at < skins.Count - 1) Arrow(new Rect(podium.xMax + 30f, H * 0.5f - 40f, 80f, 80f), true, "[D]", 1, skins.Count);
            for (int i = 0; i < skins.Count; i++)
            {
                // filled for a skin you own, a hollow ring for one still for sale; the one on the stage in gold
                Color was = GUI.color; GUI.color = i == at ? new Color(1f, 0.84f, 0.42f) : new Color(0.72f, 0.6f, 0.45f);
                var dot = new Rect(W * 0.5f - skins.Count * 11f + i * 22f, H * 0.885f, 12f, 12f);
                if (skins[i].owned || ringArt == null) GUI.DrawTexture(dot, Texture2D.whiteTexture);
                else GUI.DrawTexture(new Rect(dot.x - 2f, dot.y - 2f, 16f, 16f), ringArt, ScaleMode.ScaleToFit, true);
                GUI.color = was;
            }
        }

        // the one thing Enter does, under the stage: buy it, put it on, or take it off
        string action = !skin.owned ? Loc.F("costume.hint_buy", skin.name, skin.price.ToString("N0"))
            : skin.worn ? Loc.T("costume.hint_take_off") : Loc.F("costume.hint_put_on", skin.name);
        var actRect = new Rect(W * 0.5f - 230f, H * 0.905f, 460f, 50f);
        if (KeyCaps.Button(actRect, action, keyStyle) || enter) Act(skin);

        if (message != "" && Time.unscaledTime < messageUntil)
            GUI.Label(new Rect(W * 0.2f, H * 0.235f, W * 0.6f, 34f), message, noteStyle);
    }

    void Act(Skin skin)
    {
        if (skin.id.Contains("~")) return;   // a capture's pretend skin
        if (!skin.owned)
        {
            CostumeShop.BuyResult result = CostumeShop.Buy(hero, skin.id);
            Say(result == CostumeShop.BuyResult.Bought ? Loc.F("costume.wearing_now_name", skin.name)
                : result == CostumeShop.BuyResult.NotEnoughGold ? Loc.F("costume.not_enough_money", skin.price.ToString("N0"))
                : Loc.T("costume.cannot_buy"));
            Sfx.Ui(result == CostumeShop.BuyResult.Bought ? "buy" : "denied");
            if (result == CostumeShop.BuyResult.Bought) { CostumeShop.Wear(hero, skin.id); changedAt = Time.unscaledTime; }
            return;
        }
        if (skin.worn) { CostumeShop.TakeOff(hero); Say(Loc.T("costume.taken_off_short")); }
        else { CostumeShop.Wear(hero, skin.id); Say(Loc.F("costume.wearing_now_name", skin.name)); }
        changedAt = Time.unscaledTime;
        Sfx.Ui("ui_click");
    }

    // bought or put on: a puff of paper smoke and sparkles on the stage, a few held pictures
    void Puff(Rect r)
    {
        int pose = Mathf.FloorToInt((Time.unscaledTime - changedAt) * StopMotion.Pose);
        if (pose < 0 || pose >= 6) return;
        Color was = GUI.color;
        if (smokeArt != null)
        {
            GUI.color = new Color(1f, 0.95f, 0.88f, 0.85f);
            float k = pose % 2 == 0 ? 1f : 1.12f;
            var s = new Rect(r.center.x - r.width * 0.42f * k, r.y + r.height * 0.18f, r.width * 0.84f * k, r.height * 0.6f * k);
            GUI.DrawTexture(s, smokeArt, ScaleMode.ScaleToFit, true);
        }
        if (sparkleArt != null)
        {
            GUI.color = new Color(1f, 0.9f, 0.5f);
            Vector2[] spots = { new Vector2(0.2f, 0.3f), new Vector2(0.8f, 0.35f), new Vector2(0.25f, 0.7f), new Vector2(0.75f, 0.65f) };
            for (int i = 0; i < spots.Length; i++)
                if ((i + pose) % 2 == 0)
                    GUI.DrawTexture(new Rect(r.x + r.width * spots[i].x - 24f, r.y + r.height * spots[i].y - 24f, 48f, 48f), sparkleArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    // the sale tag, where a shop puts it: on the goods. A red paper price tag (Art/Store/PriceTag: clipped point,
    // gold eyelet, its string) tied at the hero's side by the costume, hanging down beside the body so the face and
    // the skin stay clear, swaying a little on the beat; the price written on its face (a skin you don't own yet)
    void SaleTag(Vector2 tie, int price)
    {
        if (tagText == null)
        {
            tagText = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            tagText.normal.textColor = new Color(1f, 0.88f, 0.5f);
            Sprite t = ArtLibrary.Get("Store/PriceTag"); tagArt = t != null ? t.texture : null;
        }
        if (tagArt == null) return;
        int beat = StopMotion.Frame;
        float sway = beat % 4 < 2 ? 3f : -3f;
        float w = 200f, h = w * tagArt.height / tagArt.width;
        // the picture's string leaves its top edge 5% in from the left: that point is tied to the hero
        var tag = new Rect(tie.x - w * 0.048f + sway, tie.y, w, h);
        GUI.DrawTexture(tag, tagArt, ScaleMode.StretchToFill, true);
        // the card's face (right of the eyelet), the price on it
        GUI.Label(new Rect(tag.x + w * 0.2f, tag.y + h * 0.22f, w * 0.74f, h * 0.66f), "$" + price.ToString("N0"), tagText);
    }
    Texture tagArt;
    GUIStyle tagText;

    // a few paper sparkles drifting slowly up through the rays, each blinking on the beat
    void Drift(float W, float H)
    {
        if (sparkleArt == null) return;
        int beat = StopMotion.Frame;
        Color was = GUI.color;
        Vector2[] seeds = { new Vector2(0.18f, 0.2f), new Vector2(0.3f, 0.62f), new Vector2(0.72f, 0.3f), new Vector2(0.82f, 0.7f), new Vector2(0.24f, 0.42f), new Vector2(0.66f, 0.52f) };
        for (int i = 0; i < seeds.Length; i++)
        {
            float rise = ((Time.unscaledTime * 0.02f + i * 0.17f) % 1f);
            float y = H * (0.15f + ((seeds[i].y - rise) % 0.7f + 0.7f) % 0.7f);
            bool on = (beat + i) % 3 != 0;
            GUI.color = new Color(1f, 0.9f, 0.6f, on ? 0.55f : 0.2f);
            float sz = (i % 2 == 0 ? 22f : 16f) * (on ? 1f : 0.8f);
            GUI.DrawTexture(new Rect(W * seeds[i].x - sz * 0.5f, y - sz * 0.5f, sz, sz), sparkleArt, ScaleMode.ScaleToFit, true);
        }
        GUI.color = was;
    }

    void Switch(int dir, int count)
    {
        int n = Mathf.Clamp(at + dir, 0, count - 1);
        if (n == at) return;
        at = n; switchDir = dir; switchedAt = Time.unscaledTime;
        Sfx.Ui("ui_click");
    }

    void Arrow(Rect r, bool mirrored, string key, int dir, int count)
    {
        if (chevronArt != null)
        {
            Color was = GUI.color; GUI.color = new Color(1f, 0.84f, 0.42f);
            GUI.DrawTextureWithTexCoords(r, chevronArt, mirrored ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f), true);
            GUI.color = was;
        }
        KeyCaps.Draw(new Rect(r.x - 20f, r.yMax + 6f, r.width + 40f, 40f), key, keyStyle);
        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Switch(dir, count);
    }

    void Say(string text) { message = text ?? ""; messageUntil = Time.unscaledTime + 3f; }
}
