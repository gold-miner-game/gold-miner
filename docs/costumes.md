# Costumes (skins): art is done, the shop is open for gameplay

Each playable hero has one costume, sold and worn as a whole look (not single items). The art and the
code that draws it are in place. What is left is the costume shop: where it is, when it unlocks (the idea
is right after the sound shop), the prices, and remembering what the player bought.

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
