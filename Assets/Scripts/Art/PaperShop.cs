using UnityEngine;

// Art: the shop frame every shop on the map shares, drawn like the item store (StoreView): the dark mine floor
// behind, a felt bar across the top with the wallet at the left, the shop's name in the middle and a gold
// paper Leave button at the right, and a paper shadow-box cabinet in the middle whose shelf and ledge hold the
// goods. The cabinets are versions of Store/Cabinet (CabinetTailor, CabinetRecords) with the shelf and the
// ledge in the same places, so the goods stand on them at the same heights. IMGUI, in ScreenFrame's space.
public static class PaperShop
{
    // Where the goods stand, as shares of the cabinet picture: the shelf's top and the ledge's top, and the
    // inside's left and right walls
    public const float ShelfTop = 0.628f, LedgeTop = 0.845f, InsideLeft = 0.08f, InsideRight = 0.92f;

    static Texture floor, felt;
    static GUIStyle bar, leave, wallet, title, price, priceShadow;
    static int styleRevision = -1;
    static readonly Color Cream = new Color(0.97f, 0.9f, 0.74f), Gold = new Color(1f, 0.84f, 0.42f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { floor = felt = null; bar = null; }

    static void Styles()
    {
        styleRevision = Loc.Revision;
        Sprite f = ArtLibrary.Get("MineFloor"); floor = f != null ? f.texture : null;
        bar = new GUIStyle(GUI.skin.box); ArtLibrary.FeltBox(bar);
        leave = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        wallet = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
        wallet.normal.textColor = Cream;
        title = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
        if (PaperType.Display != null) title.font = PaperType.Display;
        title.normal.textColor = Gold;
        price = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        price.normal.textColor = Gold;
        if (PaperType.Body != null) leave.font = wallet.font = price.font = PaperType.Body;
        priceShadow = new GUIStyle(price);
        priceShadow.normal.textColor = new Color(0.12f, 0.06f, 0.02f, 0.9f);
    }

    // The frame and the cabinet; returns the cabinet's rect. leave: the Leave button was clicked.
    public static Rect Frame(string shopName, string walletLabel, Texture cabinet, out bool leaveClicked,
                             float centreX = 0.5f, float height = 0.62f)
    {
        if (bar == null || styleRevision != Loc.Revision) Styles();
        float W = ScreenFrame.GuiWidth, H = ScreenFrame.GuiHeight;
        // the dark mine floor, tiled like the store's background
        if (floor != null)
        {
            Color was = GUI.color;
            GUI.color = new Color(0.5f, 0.46f, 0.42f);
            float tile = 360f;
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, W, H), floor, new Rect(0f, 0f, W / tile, H / tile));
            GUI.color = was;
        }
        else
        {
            Color was = GUI.color; GUI.color = new Color(0.17f, 0.12f, 0.09f);
            GUI.DrawTexture(new Rect(0f, 0f, W, H), Texture2D.whiteTexture); GUI.color = was;
        }
        leaveClicked = Bar(shopName, walletLabel);
        // the cabinet, as big as the store's, in the middle
        float ch = H * height, cw = ch * 1090f / 744f;
        var cab = new Rect(W * centreX - cw * 0.5f, H * 0.14f, cw, ch);
        if (cabinet != null) GUI.DrawTexture(cab, cabinet, ScaleMode.StretchToFill);
        return cab;
    }

    // The shops' felt bar on its own (wallet, name, Leave): every shop wears it, the walk-in costume room too
    public static bool Bar(string shopName, string walletLabel)
    {
        if (bar == null || styleRevision != Loc.Revision) Styles();
        float W = ScreenFrame.GuiWidth;
        var top = new Rect(-6f, -6f, W + 12f, 70f);
        GUI.Box(top, GUIContent.none, bar);
        GUI.Label(new Rect(24f, 6f, W * 0.3f, 52f), walletLabel, wallet);
        GUI.Label(new Rect(W * 0.3f, 6f, W * 0.4f, 52f), shopName, title);
        Color bg = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.98f, 0.8f, 0.33f);
        bool clicked = KeyCaps.Button(new Rect(W - 190f, 12f, 170f, 44f), Loc.T("costume.leave_esc"), leave);
        GUI.backgroundColor = bg;
        return clicked;
    }

    // The spot for good `i` of `perRow` on a shelf (0: the shelf, 1: the ledge), its feet on the board
    public static Rect Spot(Rect cab, int row, int i, int perRow, float size)
    {
        float left = cab.x + cab.width * InsideLeft, right = cab.x + cab.width * InsideRight;
        float cx = left + (i + 0.5f) * (right - left) / Mathf.Max(1, perRow);
        float feet = cab.y + cab.height * (row == 0 ? ShelfTop : LedgeTop);
        return new Rect(cx - size * 0.5f, feet - size, size, size);
    }

    // A good's price under it on the shelf's front, gold with a dark shadow like the store's
    public static void Price(Rect good, string text, float below, int fontSize = 24)
    {
        if (bar == null || styleRevision != Loc.Revision) Styles();
        price.fontSize = priceShadow.fontSize = fontSize;
        var r = new Rect(good.center.x - 90f, good.yMax + below, 180f, 34f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, priceShadow);
        GUI.Label(r, text, price);
    }

    // The chosen good: a gold paper ring under it, so it reads as picked up
    public static void Mark(Rect good)
    {
        Color was = GUI.color;
        GUI.color = new Color(1f, 0.84f, 0.42f, 0.9f);
        GUI.DrawTexture(new Rect(good.x + good.width * 0.1f, good.yMax - 6f, good.width * 0.8f, 6f), Texture2D.whiteTexture);
        GUI.color = was;
    }
}
