# Costumes (skins)

Each playable hero has one costume, sold and worn as a whole look (not single items). The art draws it;
the costume shop sells it.

## The shop (gameplay)

- **Where:** a world-map node, `costume_store` in `Resources/LevelRegister.json` (type `costume_store`,
  map cell [23, 8], a green rock until it opens). It opens after the music store (`"after": ["music_store"]`),
  as a side branch. Go in like any room: stand on the portal and press Enter.
- **The room:** `CostumeRoom`, a small walkable room loaded like the camp (`Resources/Hub/costume_room.json`,
  `"costume_room": 1`). You walk in as your current hero and only that hero's costume is offered. Stand at a
  spot and press Enter: the **counter** buys it, the **fitting box** puts it on or takes it off, the **door**
  goes back to the map (the node counts as visited). The **mannequin** only shows it. A hint at the bottom
  says what Enter does where you stand. The spots are plain named objects with a text label
  (`Costume Counter`, `Fitting Booth`, `Mannequin`, `Costume Door`) for the art to dress; their places are
  cells in the room file. `CostumeRoom.Changed(hero, id)` fires when the box puts a costume on (`id`) or takes it off (`""`).
- **Rules:** `CostumeShop`. Prices are in `Resources/Costumes/costume_shop.json` ($1,500 each for now); a
  costume the art adds later with no row is still sold at `CostumeShop.DefaultPrice`. It is paid from the run
  wallet. Bought costumes are kept for good (`gm.costumes.owned`), and only an owned costume can be worn.
- **Saves:** owned costumes and what each hero wears belong to the save slot (`SaveProfiles` copies
  `CostumeShop.SaveKeys()`); a New Game starts with none (`ProgressStore.ResetAll`).
- **Text:** `Localization/eng/costume.json` (hero and costume names, buttons, messages) and `map.node_costume_store`.

| Hero | Champion index | Hero key | Costume id | Look |
|---|---|---|---|---|
| Mr. Hyde | 0 | `MrHyde` | `miner` | yellow miner's helmet, red bandana, cheeks, smaller snout, smile |
| JK. Rolling | 1 | `Cat` | `racer` | brown cap with goggles, ":3" mouth, orange scarf |
| Elsa | 4 | `Penguin` | `snowday` | striped bobble hat, earmuff, blush, happy closed eye |
| Hulk | 5 | `Rhino` | `viking` | viking helmet with horn, blush, braid |

Scrat (2) and Rero Rero (3) have no costume yet; they are not released.

## What the shop calls (`Assets/Scripts/Art/PaperCostume.cs`)

- `PaperCostume.For(heroKey)`: the costumes a hero has (today one each). `PaperCostume.All` lists every one.
- `PaperCostume.Wear(heroKey, id)`: put a costume on (`""` takes it off). It is saved in PlayerPrefs
  (`Costume.<heroKey>`) and shows from the next scene on, not on a hero already standing in this one.
- `PaperCostume.Worn(heroKey)`: the costume a hero wears now (`""` for none).
- `PaperCostume.HeroOf(playerCharacter)`: the hero key of a `PlayerCharacter`.
- Card pictures: `HeroPortraits.Get(championIndex, costumeId)` renders the hero wearing that costume on a
  transparent background (call it from `Update`, not from `OnGUI`; `HeroPortraits.Peek(championIndex, costumeId)`
  is safe in `OnGUI`). `HeroPortraits.Get(championIndex)` is the plain hero, for "take it off".

The art side does not store purchases: whether a costume is bought, and its price, belong to the shop.
`Wear` should only be called for a costume the player owns.

## What the art does by itself

- Only the hero being played wears a costume, and only that hero's costume picture is loaded.
- The costume is cut from the approved sketch and laid on the hero's own drawing, so the hero still
  blinks, flips, turns and shows its skills; nothing in gameplay sees it (no colliders).
- Art capture: `tools/art_capture/capture.ps1 -Costume -Hero N` dresses every hero in its costume;
  the scene step `NAME:costumecards` saves the card pictures.
