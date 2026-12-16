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
//   - the showcase (the Mannequin spot): the skin in focus, sold the way skin shops sell (League's in-motion
//     previews, Dota's preview on your hero): a live copy of YOUR hero wearing it on a display podium (Art/Store/Podium) in a warm spotlight,
//     performing the skin's moves on a loop (a few steps, its skill moment, a hat hop) and turning to show both
//     sides, with the skin's name and price over it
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

    struct Skin { public string id, look, name; public int price; public bool owned, worn; }
    Vector3 stageAt; float stageScale = 1.9f;
    GameObject showcase; Vector3 showcaseBase; TMPro.TextMeshPro showcaseSign;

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
    float backY, wallLeft, wallRight;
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
        if (room != null && room == dressed) { Restock(room); Perform(); }
    }

    // this hero's skins: the room's catalogue rows (and the capture's pretend ones)
    static List<Skin> SkinsOf(CostumeRoom room)
    {
        var list = new List<Skin>();
        foreach (CostumeShop.Offer o in CostumeShop.Offers())
            if (o.hero == room.Hero)
                list.Add(new Skin { id = o.id, look = o.id, name = o.costumeName, price = o.price, owned = CostumeShop.Owns(o.hero, o.id), worn = CostumeShop.IsWorn(o.hero, o.id) });
        if (list.Count > 0)
            for (int i = 0; i < PreviewSkins; i++)
                list.Add(new Skin { id = list[0].id + "~" + i, look = list[0].look, name = list[0].name, price = list[0].price + 500 * (i + 1), owned = i < PreviewOwned });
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
            // a tier above when you own more than four
            Bounds rb = rail.bounds;
            int rails = Mathf.Max(1, (mine.Count + RailHooks.Length - 1) / RailHooks.Length);
            for (int r = 0; r < rails; r++)
            {
                Vector3 shift = new Vector3(0f, r * rb.size.y * 0.9f, 0f);   // a second tier above the first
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
                    float tall = rb.size.y * 0.72f;
                    SpriteRenderer hero = Child(wardrobe, "Skin you own", new Vector3(x, hang - tall * 0.74f, 0f) + shift, -3);   // under its hanger
                    waiting.Add((hero, champ, mine[n].look, tall));
                }
            }
        }

        // the showcase performs the skin in focus
        if (showcase != null) Destroy(showcase);
        showcase = null;
        if (stageAt != Vector3.zero)
        {
            Skin? f = null;
            foreach (Skin k in skins) if (k.id == focus) f = k;
            if (f.HasValue)
            {
                showcase = Showcase(room.Hero, f.Value.look);
                if (showcaseSign != null)
                    showcaseSign.text = f.Value.name + "  " + (f.Value.owned ? Loc.T("music.owned") : "$" + f.Value.price.ToString("N0"));
            }
        }
    }

    // a copy of your hero (its drawing only: no scripts, no colliders), wearing the skin and performing it
    GameObject Showcase(string hero, string look)
    {
        PlayerCharacter pc = FindFirstObjectByType<PlayerCharacter>();
        if (pc == null) return null;
        var holder = new GameObject("Showcase");
        holder.SetActive(false);
        holder.transform.position = stageAt;
        GameObject copy = Instantiate(pc.gameObject, holder.transform);
        foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(m is SquirrelTailHeading) && !(m is TMPro.TMP_Text)) DestroyImmediate(m);
        foreach (Joint2D j in copy.GetComponentsInChildren<Joint2D>(true)) DestroyImmediate(j);
        foreach (Collider2D c in copy.GetComponentsInChildren<Collider2D>(true)) DestroyImmediate(c);
        foreach (Rigidbody2D r in copy.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (r.GetComponent<SquirrelTailHeading>() != null) { r.simulated = false; continue; }
            DestroyImmediate(r);
        }
        // the skin you wear now comes off the copy (it shows the one for sale), and so do the hero's life pips
        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == "Costume") DestroyImmediate(t.gameObject);
        foreach (SpriteRenderer r in copy.GetComponentsInChildren<SpriteRenderer>(true))
            if (r.sprite != null && r.sprite.name.Contains("LifePip")) r.enabled = false;
        foreach (TMPro.TMP_Text t in copy.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.gameObject.SetActive(false);
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = pc.transform.lossyScale * stageScale;
        holder.SetActive(true);
        PaperCostume.DressAs(copy.transform, hero, look, true);
        // stand it on the podium: its lowest drawn edge on the felt top
        Bounds b = default; bool any = false;
        foreach (SpriteRenderer r in copy.GetComponentsInChildren<SpriteRenderer>())
            if (r.enabled && r.sprite != null) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
        if (any) copy.transform.position += new Vector3(0f, stageAt.y - b.min.y, 0f);
        showcaseBase = copy.transform.localPosition;
        return holder;
    }

    // the showcase's own stop-motion: a little bounce on the beat, and a turn every 2.5 s to show both sides
    void Perform()
    {
        if (showcase == null || showcase.transform.childCount == 0) return;
        Transform copy = showcase.transform.GetChild(0);
        int frame = StopMotion.Frame;
        float bounce = frame % 2 == 0 ? 0.05f : 0f;
        copy.localPosition = showcaseBase + new Vector3(0f, bounce, 0f);
        float sx = Mathf.Abs(copy.localScale.x) * ((Time.time % 5f) < 2.5f ? 1f : -1f);
        copy.localScale = new Vector3(sx, copy.localScale.y, copy.localScale.z);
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
        if (walls != null) Bunting(backY + 0.3f, wallLeft, wallRight);
        // ONE shop front along the back wall: the cabinet, the showcase podium, the rail and the fitting booth stand
        // side by side on one baseline (each above its own spot, so you stand right in front of it), with bunting
        // strung across the whole wall over them
        GameObject counter = GameObject.Find("Costume Counter");
        GameObject mannequin = GameObject.Find("Mannequin");
        GameObject boothSpot = GameObject.Find("Fitting Booth");
        float baseline = counter != null ? counter.transform.position.y - 0.35f : 0f;

        // the counter: the tailor's cabinet (its shelf is stocked by Restock)
        cabinet = Prop(counter, "Store/CabinetTailor", 2.3f, true, -4);
        if (cabinet != null) { OnBaseline(cabinet, baseline); Label(counter, cabinet.bounds.min.y - 0.3f); }

        // the showcase: a display podium in a warm spotlight, the skin in focus performing on it
        SpriteRenderer podium = Prop(mannequin, "Store/Podium", 2.1f, false, -4);
        stageAt = Vector3.zero;
        if (podium != null)
        {
            OnBaseline(podium, baseline);
            Sprite pool = ArtLibrary.Get("Fx/LampPool");
            if (pool != null)
            {
                SpriteRenderer glow = Child(mannequin.transform, "Spotlight", podium.bounds.center + new Vector3(0f, 0.9f, 0f), -50);
                glow.sprite = pool;
                float k = 3.6f / Mathf.Max(0.0001f, pool.bounds.size.x);
                glow.transform.localScale = new Vector3(k, k * 1.2f, 1f);
                glow.color = new Color(1f, 0.86f, 0.55f, 0.55f);
            }
            stageAt = new Vector3(podium.bounds.center.x, podium.bounds.max.y - podium.bounds.size.y * PodiumTop, 0f);
            Label(mannequin, podium.bounds.min.y - 0.3f);
            // the skin's name and price over the showcase, in the shops' gold
            showcaseSign = new GameObject("Showcase sign").AddComponent<TMPro.TextMeshPro>();
            showcaseSign.transform.SetParent(mannequin.transform, false);
            showcaseSign.fontSize = 3f;
            showcaseSign.fontStyle = TMPro.FontStyles.Bold;
            showcaseSign.color = new Color(1f, 0.82f, 0.36f);
            showcaseSign.outlineWidth = 0.2f; showcaseSign.outlineColor = new Color(0.2f, 0.12f, 0.06f);
            showcaseSign.alignment = TMPro.TextAlignmentOptions.Center;
            showcaseSign.rectTransform.sizeDelta = new Vector2(2.2f, 0.8f);
            showcaseSign.fontSize = 2.2f;
            showcaseSign.lineSpacing = -20f;
            // on the podium's front, like a price plaque
            showcaseSign.transform.position = new Vector3(podium.bounds.center.x, podium.bounds.min.y + podium.bounds.size.y * 0.33f, 0f);
            showcaseSign.sortingOrder = 41;
        }

        // the fitting booth, and the rail of skins you own right beside it (you take one from the rail in)
        SpriteRenderer b = Prop(boothSpot, "Store/FittingBooth", 2.5f, true, -4);
        if (b != null)
        {
            OnBaseline(b, baseline);
            booth = b.transform;
            Label(boothSpot, b.bounds.min.y - 0.3f);
            rail = null;
            Sprite rs = ArtLibrary.Get("Store/ClothesRail");
            if (rs != null)
            {
                float leftEdge = podium != null ? podium.bounds.max.x + 0.15f : b.bounds.min.x - 2.6f;
                float gap = b.bounds.min.x - 0.1f - leftEdge;
                float h = Mathf.Min(1.55f, gap / (rs.bounds.size.x / rs.bounds.size.y));
                rail = Child(boothSpot.transform, "Rail", boothSpot.transform.position, -4);
                rail.sprite = rs;
                float k = h / Mathf.Max(0.0001f, rs.bounds.size.y);
                rail.transform.localScale = new Vector3(k, k, 1f);
                rail.transform.position = new Vector3((leftEdge + b.bounds.min.x - 0.1f) * 0.5f, baseline - rs.bounds.min.y * k, 0f);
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

    // bunting strung across the back wall over the whole shop front: red and gold paper flags, sagging a little
    void Bunting(float y, float x0, float x1)
    {
        Sprite flag = ArtLibrary.Get("Fx/Pennant");
        if (flag == null || walls == null) return;
        int spans = 3;
        float step = 0.42f;
        Color[] colours = { new Color(0.78f, 0.16f, 0.14f), new Color(0.98f, 0.78f, 0.3f), new Color(0.2f, 0.42f, 0.3f) };
        int n = 0;
        for (int sp = 0; sp < spans; sp++)
        {
            float a = Mathf.Lerp(x0, x1, sp / (float)spans), c = Mathf.Lerp(x0, x1, (sp + 1) / (float)spans);
            for (float x = a + step * 0.5f; x < c; x += step)
            {
                float t = (x - a) / (c - a);
                float sag = Mathf.Sin(t * Mathf.PI) * 0.28f;
                SpriteRenderer f = Child(walls, "Flag", new Vector3(x, y - sag, 0f), -5);
                f.sprite = flag;
                float k = 0.36f / Mathf.Max(0.0001f, flag.bounds.size.x);
                f.transform.localScale = new Vector3(k, k * 0.8f, 1f);
                f.transform.rotation = Quaternion.Euler(0f, 0f, -90f + (t - 0.5f) * 22f);
                f.color = colours[n++ % colours.Length];
            }
        }
    }

    static void OnBaseline(SpriteRenderer r, float baseline)
    {
        r.transform.position += new Vector3(0f, baseline - r.bounds.min.y, 0f);
    }

    const float PodiumTop = 0.33f;   // the podium's felt top, from its picture's top edge (the hero stands there)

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
        backY = maxY; wallLeft = minX + 0.5f; wallRight = maxX - 0.5f;
        walls = new GameObject("Shop walls").transform;
        walls.SetParent(GameObject.Find("Costume Counter")?.transform.parent, false);
        Camera cam = Camera.main;
        float top = cam != null ? cam.transform.position.y + cam.orthographicSize + 0.5f : maxY + 2f;
        float left = cam != null ? cam.transform.position.x - cam.orthographicSize * cam.aspect - 0.5f : minX - 2f;
        float right = cam != null ? cam.transform.position.x + cam.orthographicSize * cam.aspect + 0.5f : maxX + 2f;
        Sprite wall = ArtLibrary.Get("Store/ShopWall"), trim = ArtLibrary.Get("Store/ShopWainscot");
        // a shop floor, not the mine's dirt: wooden floorboards over the whole room, the doorway too
        Sprite boards = ArtLibrary.Get("Store/ShopFloor");
        if (boards != null)
        {
            SpriteRenderer fl = Child(walls, "Shop floor", new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f), -60);
            fl.sprite = boards;
            fl.drawMode = SpriteDrawMode.Tiled;
            const float tileSize = 2.2f;   // one picture of boards covers this many cells
            float k = tileSize / Mathf.Max(0.0001f, boards.bounds.size.x);
            fl.transform.localScale = new Vector3(k, k, 1f);
            fl.size = new Vector2((maxX - minX + 1f) / k, (maxY - minY + 1f) / k);
            fl.color = new Color(0.86f, 0.8f, 0.74f);   // a little toned down: the heroes stay the brightest thing
        }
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
