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

## 4. The shops' art

- **Music store** (`MusicStorePanel.cs`): a record shop. The record cabinet sells: it holds only records you
  don't own, three at a time (sleeve, name, price); [A] / [D] browse and turn the page (page dots show how many
  more). The chosen record carries its price with [Enter]: Enter or a click buys it, with no separate button. A bought
  record leaves the shelf. Your records (the house record, then everything bought) live in your crate beside the
  gramophone; [W] / [S] move between shelf and crate, [A] / [D] flip the crate, Enter plays the front record.
  Playing works like a real gramophone: the tonearm (`Art/Store/Tonearm`) lifts off, the record comes out of its
  sleeve and is laid on the turntable, it spins, the arm swings back and the needle drops; only then does
  `Pick` switch the song, and notes drift from the horn. [Q] / [R] skip the house record's tracks. The buy, pick
  and save rules are untouched.
- **Costume room** (`CostumeRoom`): the art dresses the room's spots in the same paper-craft pieces:
  `Art/Store/CabinetTailor` (the display: the costume on offer on its shelf, one at a time even when a hero
  has several),
  `FittingBooth` (the fitting box, rattling with a puff on `CostumeRoom.Changed`) and a paper counter.

**An idea for audio:** let the gramophone play a short preview of the record you're looking at before you buy
it. As a player, that's what I'd want most from a music shop.

## Gameplay's answers (done, on main)

1. **Entrances:** every walking enemy (cart, brawler, Launcher, Builder, Gold Round) does nothing while
   `PaperArrival.Arriving(transform)` is true: no walking, aiming or attacking (`RedEnemy.Ready`). Its first
   attack comes after the entrance, so the skip-to-reveal should no longer fire for them.
2. **Hyde's parry:** a Launcher rocket that lands on Mr. Hyde while he braces doesn't go off. It turns round
   from the landing spot and flies back to its Launcher in the same flight time. The returning rocket hurts no
   player. It costs every enemy in its square 1 HP (`Missile.ReflectDamage`; a Launcher has 2, so two parries
   finish one), and it still blows away rocks. Works everywhere Launchers appear, Survival included. For the art:
   `Missile.Reflected` (event, the returning missile) and `Missile.IsReflected`; the brace also gets its usual
   block feedback (`OnHookBlocked`).
3. **Hulk's charge:** an enemy the charge hits is knocked 4 units (was 2) over 0.3 s, then stunned for 1.2 s:
   it stands still and does nothing. It can't be stunned again until 3 s after its stun ends
   (`RedEnemy.StunImmunity`). For the art: `RedEnemy.Stunned` (true while stunned) for the dizzy stars.
4. **The costume room:** built as asked, see `docs/costumes.md` ("The shop"). The plain card (`CostumeShopPanel`)
   is gone. The room's spots are empty named objects with a text label, waiting for the art.

**Settings:** the old `Page.Settings` list (`DrawSettings`, `Controls`) is removed from `MainMenu.cs`; Settings is
the Sound card's Controls tab.
