using System;
using System.Collections.Generic;
using UnityEngine;

// Owner: Butian (costume shop)
// The costume shop's rules: what is on sale, its price, what the player owns and what each hero wears.
// The costumes themselves are the art's (PaperCostume.All, one whole look per hero); this file only sells
// them. Prices come from Resources/Costumes/costume_shop.json; a costume the art adds later that has no row
// there is still on sale, at DefaultPrice, so a new costume needs no code here.
// Owned costumes are kept in PlayerPrefs (OwnedKey) and travel with the save slot (SaveProfiles), as does
// what each hero wears (PaperCostume's "Costume.<hero>"). A New Game starts with none (ResetSave).
// CostumeRoom is the shop itself: a small walkable room with a counter (buy) and a fitting booth (wear).
public static class CostumeShop
{
    public const string CatalogueResource = "Costumes/costume_shop";
    public const string OwnedKey = "gm.costumes.owned";
    public const int DefaultPrice = 1500;

    public enum BuyResult { Bought, AlreadyOwned, NotEnoughGold, NoWallet, UnknownCostume }

    // One costume for sale
    public struct Offer
    {
        public string hero, id;   // PaperCostume hero key ("MrHyde") and costume id ("miner")
        public string heroName, costumeName;
        public int price;
    }

    [Serializable] class Row { public string hero; public string id; public int price = -1; public string name; }
    [Serializable] class Catalogue { public List<Row> costumes = new List<Row>(); }
    [Serializable] class OwnedSave { public List<string> ids = new List<string>(); }

    static List<Row> rows;
    static HashSet<string> owned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { rows = null; owned = null; }   // Play without a domain reload keeps statics

    // Everything for sale, in the art's order
    public static List<Offer> Offers()
    {
        var list = new List<Offer>();
        foreach (PaperCostume.Costume c in PaperCostume.All)
        {
            Row row = RowOf(c.hero, c.id);
            list.Add(new Offer
            {
                hero = c.hero,
                id = c.id,
                heroName = Loc.Resolve("costume.hero_" + c.hero),
                costumeName = Loc.Resolve(row != null && !string.IsNullOrEmpty(row.name) ? row.name : "costume.name_" + c.id),
                price = row != null && row.price >= 0 ? row.price : DefaultPrice,
            });
        }
        return list;
    }

    public static int Price(string hero, string id)
    {
        Row row = RowOf(hero, id);
        return row != null && row.price >= 0 ? row.price : DefaultPrice;
    }

    public static bool Owns(string hero, string id) => Owned.Contains(Key(hero, id));

    public static bool IsWorn(string hero, string id) => PaperCostume.Worn(hero) == id;

    // Pays from the run wallet (the one the Store and the music store use). Bought once, kept for good
    public static BuyResult Buy(string hero, string id)
    {
        if (!Exists(hero, id)) return BuyResult.UnknownCostume;
        if (Owns(hero, id)) return BuyResult.AlreadyOwned;
        CrossLevelStatus wallet = CrossLevelStatus.Active != null ? CrossLevelStatus.Active : CrossLevelStatus.Ensure();
        if (wallet == null) return BuyResult.NoWallet;
        int price = Price(hero, id);
        if (wallet.getWallet() < price) return BuyResult.NotEnoughGold;
        wallet.addWallet(-price);
        Owned.Add(Key(hero, id));
        SaveOwned();
        return BuyResult.Bought;
    }

    // Put an owned costume on its hero (shows from the next scene the hero appears in). False if not owned
    public static bool Wear(string hero, string id)
    {
        if (!Owns(hero, id)) return false;
        PaperCostume.Wear(hero, id);
        return true;
    }

    public static void TakeOff(string hero) => PaperCostume.Wear(hero, "");

    // The PlayerPrefs keys that belong to one save slot: what is owned, and what each hero wears
    public static IEnumerable<string> SaveKeys()
    {
        yield return OwnedKey;
        foreach (string hero in Heroes()) yield return PaperCostume.WornKey(hero);
    }

    // A wiped save (ProgressStore.ResetAll): no costumes owned, none worn
    public static void ResetSave()
    {
        foreach (string key in SaveKeys()) PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
        owned = null;
    }

    static IEnumerable<string> Heroes()
    {
        var seen = new HashSet<string>();
        foreach (PaperCostume.Costume c in PaperCostume.All)
            if (seen.Add(c.hero)) yield return c.hero;
    }

    static bool Exists(string hero, string id)
    {
        foreach (PaperCostume.Costume c in PaperCostume.All) if (c.hero == hero && c.id == id) return true;
        return false;
    }

    static string Key(string hero, string id) => hero + "/" + id;

    static Row RowOf(string hero, string id)
    {
        if (rows == null)
        {
            TextAsset file = Resources.Load<TextAsset>(CatalogueResource);
            Catalogue catalogue = null;
            try { catalogue = file != null ? JsonUtility.FromJson<Catalogue>(file.text) : null; }
            catch (ArgumentException) { }
            rows = catalogue != null && catalogue.costumes != null ? catalogue.costumes : new List<Row>();
        }
        return rows.Find(r => r != null && r.hero == hero && r.id == id);
    }

    static HashSet<string> Owned
    {
        get
        {
            if (owned != null) return owned;
            owned = new HashSet<string>();
            OwnedSave save = null;
            try { save = JsonUtility.FromJson<OwnedSave>(PlayerPrefs.GetString(OwnedKey, "")); }
            catch (ArgumentException) { }
            if (save != null && save.ids != null) foreach (string k in save.ids) if (!string.IsNullOrEmpty(k)) owned.Add(k);
            return owned;
        }
    }

    static void SaveOwned()
    {
        PlayerPrefs.SetString(OwnedKey, JsonUtility.ToJson(new OwnedSave { ids = new List<string>(Owned) }));
        PlayerPrefs.Save();
    }
}
