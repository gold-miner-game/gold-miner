using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: dresses the costume shop's walkable room (CostumeRoom) in the item store's paper-craft look. The room's
// spots are plain named objects (Costume Counter, Mannequin, Fitting Booth); this adds the pictures and moves
// their labels under them, nothing else. Built for several skins per hero, showing few at a time:
//   - the counter: the tailor's cabinet (Art/Store/CabinetTailor) SELLS. Its shelf holds only the skins of your
//     hero you don't own, three at a time (the hero wearing each, HeroPortraits) with a price under each. The one
//     in focus (the room's Offer) stands bigger and lifted; page dots under the cabinet show there are more
//   - the rail by the fitting box (Art/Store/ClothesRail) holds the skins you own, each on a hanger; the one you
//     wear is on you, so its hanger is empty. More than the rail's four hangers: dots, as on the cabinet
//   - the mannequin: a crate with your hero in the skin in focus standing on it
//   - the fitting box: the paper booth (Art/Store/FittingBooth); when it puts a skin on or takes it off
//     (CostumeRoom.Changed) it rattles on the stop-motion beat with a puff of smoke and sparkles
// The room is dressed as the same shop chain as the item store and the music store: the shops' felt bar on top
// (wallet, name, Leave / Esc, over the battle HUD), a papered shop wall at the back and wooden wainscot round the
// sides and front (Art/Store/ShopWall, ShopWainscot) instead of the cave's boulders, and props at shop size.
// The shelf and rail restock themselves when what you own, wear or have in focus changes.
// The props sit under the player (a top-down room: you walk in front of them). Art only: no colliders.
public class PaperCostumeRoom : MonoBehaviour
{
    static PaperCostumeRoom instance;
    CostumeRoom dressed;
    Transform booth, puff;
    SpriteRenderer smoke;
    readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    float changedAt = -10f;
    Vector3 smokeScale = Vector3.one;
    readonly List<(SpriteRenderer r, int champ, string id, float height)> waiting = new List<(SpriteRenderer, int, string, float)>();
    SpriteRenderer cabinet, rail, mannequinHero;
    Transform stock, wardrobe;
    string shown;

    // capture only: pretend the hero has this many more skins (copies of the real one), the first `PreviewOwned`
    // of them owned, to check the room with many skins before they exist
    public static int PreviewSkins, PreviewOwned;

    struct Skin { public string id, look; public int price; public bool owned, worn; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Costume Room");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperCostumeRoom>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    void OnEnable() { CostumeRoom.Changed += OnChanged; }
    void OnDisable() { CostumeRoom.Changed -= OnChanged; }
    void OnChanged(string hero, string id) { changedAt = Time.time; }

    static int ChampionOf(string hero) => hero == PaperCostume.Pig ? 0 : hero == PaperCostume.Cat ? 1 : hero == PaperCostume.Squirrel ? 2
        : hero == PaperCostume.Frog ? 3 : hero == PaperCostume.Penguin ? 4 : hero == PaperCostume.Rhino ? 5 : -1;

    // the shops' felt bar over the battle HUD, and Esc / Leave out through the door
    void OnGUI()
    {
        CostumeRoom room = CostumeRoom.Active;
        if (room == null || room != dressed || FilmScreen.Playing) return;
        ScreenFrame.BeginGUI();
        GUI.depth = -20;
        GameFlow flow = FindFirstObjectByType<GameFlow>();
        string name = flow != null && flow.CurrentNode != null && !string.IsNullOrEmpty(flow.CurrentNode.displayName)
            ? flow.CurrentNode.displayName : Loc.T("map.node_costume_store");
        CrossLevelStatus wallet = CrossLevelStatus.Active;
        bool leave = PaperShop.Bar(name, wallet != null ? wallet.WalletLabel() : "$0");
        if ((leave || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)) && !left)
        {
            left = true;
            Sfx.Ui("ui_click");
            room.Use(CostumeRoom.Spot.Door);
        }
    }

    bool left;
    Transform walls;
    readonly List<SpriteRenderer> hiddenStones = new List<SpriteRenderer>();
    float nextStoneCheck;

    void Update()
    {
        CostumeRoom room = CostumeRoom.Active;
        if (room == null && hiddenStones.Count > 0) { foreach (var h in hiddenStones) if (h != null) h.enabled = true; hiddenStones.Clear(); }
        if (room != null && room == dressed && Time.unscaledTime >= nextStoneCheck) { nextStoneCheck = Time.unscaledTime + 0.5f; HideStones(); }
        if (room != null && room != dressed && GameObject.Find("Costume Counter") != null) Dress(room);
        // the hero pictures are made by HeroPortraits; they become sprites once rendered
        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            var w = waiting[i];
            if (w.r == null) { waiting.RemoveAt(i); continue; }
            Texture t = string.IsNullOrEmpty(w.id) ? HeroPortraits.GetBig(w.champ) : HeroPortraits.Get(w.champ, w.id);
            if (t is RenderTexture rt) { w.r.sprite = ToSprite(rt); Fit(w.r, w.height); waiting.RemoveAt(i); }
        }
        if (booth != null) Rattle();
        if (room != null && room == dressed) Restock(room);
    }

    // this hero's skins: the room's catalogue rows (and the capture's pretend ones)
    static List<Skin> SkinsOf(CostumeRoom room)
    {
        var list = new List<Skin>();
        foreach (CostumeShop.Offer o in CostumeShop.Offers())
            if (o.hero == room.Hero)
                list.Add(new Skin { id = o.id, look = o.id, price = o.price, owned = CostumeShop.Owns(o.hero, o.id), worn = CostumeShop.IsWorn(o.hero, o.id) });
        if (list.Count > 0)
            for (int i = 0; i < PreviewSkins; i++)
                list.Add(new Skin { id = list[0].id + "~" + i, look = list[0].look, price = list[0].price + 500 * (i + 1), owned = i < PreviewOwned });
        return list;
    }

    // the cabinet's shelf (skins for sale) and the rail (skins you own), rebuilt when either changes
    void Restock(CostumeRoom room)
    {
        List<Skin> skins = SkinsOf(room);
        string focus = room.Offer.HasValue ? room.Offer.Value.id : "";
        var sig = new System.Text.StringBuilder(focus);
        foreach (Skin k in skins) sig.Append('|').Append(k.id).Append(k.owned ? 'o' : '-').Append(k.worn ? 'w' : '-');
        if (sig.ToString() == shown) return;
        shown = sig.ToString();
        int champ = ChampionOf(room.Hero);
        var forSale = skins.FindAll(k => !k.owned);
        var mine = skins.FindAll(k => k.owned);

        // the shelf: three for sale at a time, the one in focus bigger and lifted
        if (stock != null) Destroy(stock.gameObject);
        if (cabinet != null)
        {
            stock = new GameObject("Stock").transform;
            stock.SetParent(cabinet.transform.parent, false);
            Bounds cb = cabinet.bounds;
            float w = cb.size.x, h = cb.size.y;
            int at = Mathf.Max(0, forSale.FindIndex(k => k.id == focus));
            const int PerPage = 3;
            int page = at / PerPage, pages = (forSale.Count + PerPage - 1) / PerPage;
            float shelfY = cb.max.y - h * PaperShop.ShelfTop;
            int onPage = Mathf.Min(PerPage, forSale.Count - page * PerPage);
            for (int i = 0; i < onPage; i++)
            {
                Skin k = forSale[page * PerPage + i];
                bool inFocus = page * PerPage + i == at;
                float x = cb.min.x + w * (PaperShop.InsideLeft + (i + (PerPage - onPage) * 0.5f + 0.5f) * (PaperShop.InsideRight - PaperShop.InsideLeft) / PerPage);
                float y = shelfY + (inFocus ? h * 0.04f : 0f);
                SpriteRenderer hero = Child(stock, "Skin for sale", new Vector3(x, y, 0f), inFocus ? -2 : -3);
                waiting.Add((hero, champ, k.look, h * (inFocus ? 0.5f : 0.36f)));
                Tag(stock, "$" + k.price.ToString("N0"), new Vector3(x, shelfY - h * 0.09f, 0f), inFocus ? 1.6f : 1.25f, inFocus);
            }
            Dots(stock, pages, page, new Vector3(cb.center.x, cb.min.y - 0.12f, 0f));
        }

        // the rail: what you own, one per hanger (the worn one's hanger empty, it's on you)
        if (wardrobe != null) Destroy(wardrobe.gameObject);
        if (rail != null)
        {
            wardrobe = new GameObject("Wardrobe").transform;
            wardrobe.SetParent(rail.transform.parent, false);
            // ALL your skins on show at once (nothing new to read, so no burden): four to a rail, more rails to its
            // its left when you own more than four
            Bounds rb = rail.bounds;
            int rails = Mathf.Max(1, (mine.Count + RailHooks.Length - 1) / RailHooks.Length);
            for (int r = 0; r < rails; r++)
            {
                Vector3 shift = new Vector3(-r * (rb.size.x + 0.2f), 0f, 0f);
                if (r > 0)
                {
                    SpriteRenderer extra = Child(wardrobe, "More rail", rail.transform.position + shift, -4);
                    extra.sprite = rail.sprite; extra.transform.localScale = rail.transform.lossyScale;
                }
                for (int i = 0; i < RailHooks.Length; i++)
                {
                    int n = r * RailHooks.Length + i;
                    if (n >= mine.Count) break;
                    if (mine[n].worn) continue;   // it's on you: an empty hanger
                    float x = rb.min.x + rb.size.x * RailHooks[i];
                    float hang = rb.max.y - rb.size.y * RailHangY;
                    float tall = rb.size.y * 0.62f;
                    SpriteRenderer hero = Child(wardrobe, "Skin you own", new Vector3(x, hang - tall * 0.74f, 0f) + shift, -3);
                    waiting.Add((hero, champ, mine[n].look, tall));
                }
            }
        }

        // the mannequin wears the skin in focus
        if (mannequinHero != null)
        {
            Skin? f = null;
            foreach (Skin k in skins) if (k.id == focus) f = k;
            if (f.HasValue) waiting.Add((mannequinHero, champ, f.Value.look, 1.9f));
        }
    }

    // where the rail picture's hangers are (fractions of its width), and how far down they hang
    static readonly float[] RailHooks = { 0.193f, 0.397f, 0.6f, 0.804f };
    const float RailHangY = 0.21f;

    // a price under a skin on the shelf: gold, bigger for the one in focus
    static void Tag(Transform parent, string text, Vector3 at, float size, bool focus)
    {
        var t = new GameObject("Price").AddComponent<TMPro.TextMeshPro>();
        t.transform.SetParent(parent, false);
        t.transform.position = at;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = focus ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
        t.color = new Color(1f, 0.82f, 0.36f);
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(0.9f, 0.4f);
        t.sortingOrder = 41;
    }

    // page dots: only when there is more than one page
    static void Dots(Transform parent, int pages, int page, Vector3 at)
    {
        if (pages < 2) return;
        Sprite dot = ArtLibrary.Get("Fx/Ring");
        for (int p = 0; p < pages; p++)
        {
            SpriteRenderer d = Child(parent, "Page dot", at + new Vector3((p - (pages - 1) * 0.5f) * 0.28f, 0f, 0f), 41);
            d.sprite = dot; Fit(d, 0.16f, true);
            d.color = p == page ? new Color(1f, 0.82f, 0.36f) : new Color(0.55f, 0.45f, 0.35f);
        }
    }

    void Dress(CostumeRoom room)
    {
        dressed = room;
        booth = null; puff = null; sparkles.Clear(); waiting.Clear();
        shown = null;
        left = false;
        Walls();
        // the counter: the tailor's cabinet (its shelf is stocked by Restock)
        GameObject counter = GameObject.Find("Costume Counter");
        cabinet = Prop(counter, "Store/CabinetTailor", 2.3f, true, -4);   // by height: clear of the wall behind it
        if (cabinet != null) Label(counter, cabinet.bounds.min.y - 0.4f);

        // the mannequin: your hero in the skin in focus, on a crate
        GameObject mannequin = GameObject.Find("Mannequin");
        SpriteRenderer crate = Prop(mannequin, "Props/Crate", 1.1f, false, -4);
        mannequinHero = null;
        if (crate != null && room.HasCostume)
        {
            mannequinHero = Child(mannequin.transform, "Mannequin hero", new Vector3(crate.bounds.center.x, crate.bounds.max.y - 0.08f, 0f), -3);
            Label(mannequin, crate.bounds.min.y - 0.25f);
        }

        // the fitting box: the paper booth, its puff and sparkles hidden until a change
        GameObject boothSpot = GameObject.Find("Fitting Booth");
        SpriteRenderer b = Prop(boothSpot, "Store/FittingBooth", 2.5f, true, -4);
        if (b != null)
        {
            booth = b.transform;
            Label(boothSpot, b.bounds.min.y - 0.25f);
            // the rail of skins you own, in front of the booth (you take a skin from the rail into the booth)
            rail = null;
            Sprite rs = ArtLibrary.Get("Store/ClothesRail");
            if (rs != null)
            {
                rail = Child(boothSpot.transform, "Rail", boothSpot.transform.position, -4);
                rail.sprite = rs;
                float k = 1.6f / Mathf.Max(0.0001f, rs.bounds.size.y);
                rail.transform.localScale = new Vector3(k, k, 1f);
                rail.transform.position = new Vector3(b.bounds.center.x - 0.3f, b.bounds.min.y - 1.15f - rs.bounds.max.y * k, 0f);
            }
            Sprite sm = ArtLibrary.Get("Fx/Smoke"), sp = ArtLibrary.Get("Fx/Sparkle");
            puff = new GameObject("Booth puff").transform;
            puff.SetParent(boothSpot.transform, false);
            puff.position = new Vector3(b.bounds.center.x, b.bounds.max.y - 0.1f, 0f);
            if (sm != null)
            {
                smoke = Child(puff, "Smoke", puff.position, 6);
                smoke.sprite = sm; Fit(smoke, 1.4f, true); smokeScale = smoke.transform.localScale;
                smoke.color = new Color(1f, 0.95f, 0.88f, 0.9f);
                smoke.enabled = false;
            }
            if (sp != null)
            {
                Vector2[] at = { new Vector2(-0.55f, -0.4f), new Vector2(0.55f, -0.8f), new Vector2(-0.4f, -1.4f), new Vector2(0.5f, -1.9f) };
                foreach (Vector2 a in at)
                {
                    SpriteRenderer s = Child(puff, "Sparkle", puff.position + (Vector3)a, 7);
                    s.sprite = sp; Fit(s, 0.45f, true);
                    s.color = new Color(1f, 0.9f, 0.5f);
                    s.enabled = false;
                    sparkles.Add(s);
                }
            }
        }
    }

    // the booth rattles for a few beats after a change, with the puff and the sparkles blinking
    void Rattle()
    {
        float since = Time.time - changedAt;
        int pose = Mathf.FloorToInt(since * StopMotion.Pose);
        bool on = pose >= 0 && pose < 6;
        booth.localRotation = Quaternion.Euler(0f, 0f, on ? (pose % 2 == 0 ? 3f : -3f) : 0f);
        if (smoke != null) { smoke.enabled = on; smoke.transform.localScale = smokeScale * (pose % 2 == 0 ? 1f : 1.15f); }
        for (int i = 0; i < sparkles.Count; i++) sparkles[i].enabled = on && (i + pose) % 2 == 0;
    }

    // a picture standing on its spot: `size` is its width (or height when tall), its bottom at the spot
    static SpriteRenderer Prop(GameObject spot, string art, float size, bool byHeight, int order)
    {
        if (spot == null) return null;
        Sprite s = ArtLibrary.Get(art);
        if (s == null) return null;
        SpriteRenderer r = Child(spot.transform, "Art", spot.transform.position, order);
        r.sprite = s;
        float k = size / Mathf.Max(0.0001f, byHeight ? s.bounds.size.y : s.bounds.size.x);
        r.transform.localScale = new Vector3(k, k, 1f);
        // stand it on the spot: its bottom edge at the spot's middle, a little below
        r.transform.position = spot.transform.position + new Vector3(0f, -s.bounds.min.y * k - 0.35f, 0f);
        return r;
    }

    static SpriteRenderer Child(Transform parent, string name, Vector3 at, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingOrder = order;
        return r;
    }

    // scale a sprite to a height (its feet stay where it stands)
    static void Fit(SpriteRenderer r, float height, bool centred = false)
    {
        if (r.sprite == null) return;
        float k = height / Mathf.Max(0.0001f, r.sprite.bounds.size.y);
        r.transform.localScale = new Vector3(k, k, 1f);
    }

    // the spot's own label, moved under its picture
    static void Label(GameObject spot, float y)
    {
        Transform label = spot.transform.Find("Label");
        if (label != null) label.position = new Vector3(spot.transform.position.x, y, label.position.z);
    }

    // the cave's boulders (PaperRocks' stones for the room's walls) are covered by the shop's own wall: hide them
    void HideStones()
    {
        // the wall cells' own drawings and PaperRocks' paper stones and shadows for them
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled) continue;
            string n = r.gameObject.name;
            bool stone = r.GetComponentInParent<Rock>() != null || n.Contains("stone") || n.Contains("Stone") || n.StartsWith("Rock paper") || r.transform.parent != null && r.transform.parent.name.StartsWith("Packed wall");
            if (stone) { r.enabled = false; hiddenStones.Add(r); }
        }
    }

    // the shop's walls, laid over the room's wall cells: a papered wall at the back (seen front-on, up to the top
    // of the view), wooden wainscot along the sides and the front, with the door's gap left open
    void Walls()
    {
        var cells = new List<Vector2>();
        foreach (Rock r in FindObjectsByType<Rock>(FindObjectsSortMode.None)) cells.Add(r.transform.position);
        if (cells.Count == 0) return;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector2 c in cells) { minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x); minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y); }
        walls = new GameObject("Shop walls").transform;
        walls.SetParent(GameObject.Find("Costume Counter")?.transform.parent, false);
        Camera cam = Camera.main;
        float top = cam != null ? cam.transform.position.y + cam.orthographicSize + 0.5f : maxY + 2f;
        float left = cam != null ? cam.transform.position.x - cam.orthographicSize * cam.aspect - 0.5f : minX - 2f;
        float right = cam != null ? cam.transform.position.x + cam.orthographicSize * cam.aspect + 0.5f : maxX + 2f;
        Sprite wall = ArtLibrary.Get("Store/ShopWall"), trim = ArtLibrary.Get("Store/ShopWainscot");
        // the back wall, from the room's back row up
        if (wall != null) Strip(wall, new Vector2((left + right) * 0.5f, maxY - 0.55f), right - left, top - (maxY - 0.55f), 0f, -7);
        if (trim == null) return;
        // the sides, as wainscot standing on its edge, and the front either side of the door
        Strip(trim, new Vector2(minX + 0.5f, (minY + maxY) * 0.5f - 0.25f), maxY - minY - 0.4f, 1.05f, 90f, -6);
        Strip(trim, new Vector2(maxX - 0.5f, (minY + maxY) * 0.5f - 0.25f), maxY - minY - 0.4f, 1.05f, -90f, -6);
        var front = cells.FindAll(c => Mathf.Abs(c.y - minY) < 0.1f);
        front.Sort((a, b) => a.x.CompareTo(b.x));
        int start = 0;
        for (int i = 1; i <= front.Count; i++)
        {
            if (i < front.Count && front[i].x - front[i - 1].x < 1.1f) continue;
            float x0 = front[start].x - 0.5f, x1 = front[i - 1].x + 0.5f;
            if (start == 0) x0 = Mathf.Min(x0, left);
            if (i == front.Count) x1 = Mathf.Max(x1, right);
            Strip(trim, new Vector2((x0 + x1) * 0.5f, minY - 0.55f), x1 - x0, 1.1f, 0f, -6);
            start = i;
        }
        // and the side margins outside the room, as the back wall's paper
        if (wall != null)
        {
            Strip(wall, new Vector2((left + minX - 0.5f) * 0.5f, minY - 0.55f), (minX - 0.5f) - left, maxY - minY, 0f, -8);
            Strip(wall, new Vector2((right + maxX + 0.5f) * 0.5f, minY - 0.55f), right - (maxX + 0.5f), maxY - minY, 0f, -8);
        }
    }

    // a tiled strip `length` long and `height` high, its bottom edge's middle at `at`, turned by `angle`
    void Strip(Sprite art, Vector2 at, float length, float height, float angle, int order)
    {
        if (length <= 0.01f || height <= 0.01f) return;
        SpriteRenderer r = Child(walls, art.name, at, order);
        r.sprite = art;
        r.drawMode = SpriteDrawMode.Tiled;
        float k = height / Mathf.Max(0.0001f, art.bounds.size.y);
        r.transform.localScale = new Vector3(k, k, 1f);
        r.size = new Vector2(length / k, art.bounds.size.y);
        r.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        // pivot in the middle: lift so the bottom edge sits at `at`
        Vector3 up = r.transform.up * height * 0.5f;
        r.transform.position = (Vector3)at + up;
    }

    // a rendered portrait as a sprite, its feet near the bottom (HeroPortraits frames the hero with room around)
    static Sprite ToSprite(RenderTexture rt)
    {
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        RenderTexture was = RenderTexture.active;
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        t.Apply();
        RenderTexture.active = was;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.17f), t.width);
    }
}
