# Ideas for gameplay, from the art side (December 2026)

These came up while play-testing the costumes and the enemy arrivals. They change how enemies or skills
behave, so they belong to gameplay. Each one says what the art already gives you and what the art will add.

## 1. Enemies finish their entrance before they attack

**Now:** every enemy's AI runs from its first frame. Its arrival (carts drop in, the brawler leaps onto his
gloves, Launchers burst from crates, Builders rise from smoke) is only drawn on top. If an enemy aims or
attacks during it, the art skips straight to the reveal so nothing attacks from behind a cover. That reads
as an enemy that suddenly pops in and acts.

**Idea:** each enemy holds its first aim or attack until its entrance has finished. It then shows its intent
and attacks after that. This costs about 0.9 s after the scene curtain lifts (a little more for enemies
whose arrival is staggered), and it makes every first attack readable and avoidable.

**What the art gives:** `PaperArrival.Arriving(enemyTransform)` (in `Assets/Scripts/Art/PaperArrival.cs`).
It is true while that enemy's entrance is still playing, including the wait for the curtain. It is never
true for more than `PaperArrival.MaxArrival` (2 s), so nothing can stall on it, and it is false on the world
map and in the camp. Gate the first aim or wind-up on `!PaperArrival.Arriving(transform)`. Covered today:
walking mine carts, the Red Square brawler, Launchers and Builders.

**What the art will do:** once enemies wait, the skip-to-reveal never fires, so the full entrance always plays.

## 2. Mr. Hyde's brace sends rockets back

**Idea:** a Launcher rocket that meets Mr. Hyde while he braces flies back at the Launcher. This turns the
brace into a parry and gives the player a skilful answer to Launchers. The rules are yours to decide:
whether the reflected rocket hurts, stuns or removes the Launcher, how wide the timing window is, and
whether it works in Survival.

**What the art will add:** a "ping" flash on the brace, the rocket turning round with a different trail, and
the Launcher's hit reaction. The costume's helmet lamp already flares while he braces.

## 3. Hulk's charge knocks enemies further and stuns them

**Idea:** an enemy hit by Hulk's charge is knocked back twice the normal distance and stunned for a moment.
This makes the charge feel heavy. Something like a cap (no stun again on the same enemy within a few
seconds) would keep it fair. The stun length and the knockback are gameplay numbers.

**What the art will add:** dizzy paper stars over a stunned enemy (the brawler's Bonk pose already uses
stars) and a heavier impact puff. The costume's horn already glints during the charge.

## Also: the Settings card (for the main menu's owner)

The main menu's **Settings** button now opens one Settings card with **Sound | Controls** tabs
(`SoundPanel.Show(null, null, SoundPanel.Tab.Controls)`). The pause menu's Sound button opens the same card on
its Sound tab. This changes two lines in `MainMenu.cs`: the Settings button, and the footer line, which now
sits higher, above the gold rocks. The old `Page.Settings` list (`DrawSettings`, `Controls`) is no longer
reached. Remove it when convenient. The new Controls tab takes its text from the same `menu.*` keys, plus a
few new ones in `Localization/eng/menu.json`.

## 4. The costume shop and music store: the art is done (in the shops' own panels)

Both shops are now drawn in the item store's paper-craft look, sharing the same frame (`Art/PaperShop.cs`):
the mine floor, the felt bar with the wallet, the shop's name and Leave, and a paper shadow-box cabinet.

- **Costume shop** (`CostumeShopPanel.cs`): a fitting room. The hero you play stands on the tailor cabinet's
  shelf; the price hangs from its brass rail on a paper tag; a paper fitting booth stands beside it.
  **[T] Try on** is free: the hero hops into the booth, it rattles with a puff, and they hop out in the
  costume. **[Enter]** buys, wears or takes it off as before. Only the current hero's costumes are listed.
- **Music store** (`MusicStorePanel.cs`): the radio and the songs stand as records on the record cabinet's shelf
  and ledge, each with its price. Arrows or WASD pick one; a paper strip under the cabinet shows its name and
  Buy / Pick. A paper gramophone stands beside the cabinet, and felt notes drift out of its horn while the
  record you're looking at is the one playing.

**For the shops' owner:** the buy, own, pick and save rules are untouched. What changed in your files is the
drawing, plus three small things: the costume list is narrowed to the current hero, `TryOn` is a free preview
that never saves, and the music store also moves with Left / Right. The pictures are `Art/Store/CabinetTailor`,
`CabinetRecords`, `FittingBooth` and `Gramophone`.

**An idea for audio:** let the gramophone play a short preview of the record you're looking at before you buy
it. As a player, that's what I'd want most from a music shop.
