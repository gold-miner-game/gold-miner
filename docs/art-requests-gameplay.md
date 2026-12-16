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

The rule both shops follow: **new things are shown a few at a time; things you own are all shown at once.**
New things carry information to read (name, price), so a few at a time keeps that light. Things you own are
already known, so seeing all of them is no burden.

- **Music store** (`MusicStorePanel.cs`): a record shop. The record cabinet sells: it holds only records you
  don't own, three at a time (sleeve, name, price); [A] / [D] browse and turn the page (page dots when there are
  more). The chosen record carries its price with [Enter]: Enter or a click buys it, with no separate button. A
  bought record leaves the shelf. **Your records are all on a plank along the bottom** (the house record, then
  everything bought); [S] / [W] move between the cabinet and your plank, [A] / [D] choose, Enter plays.
  Playing works like a real gramophone: the tonearm (`Art/Store/Tonearm`) lifts off, the record comes out of its
  sleeve and is laid on the turntable, it spins, the arm swings back and the needle drops; only then does
  `Pick` switch the song, and notes drift from the horn. The record playing leaves an empty sleeve with
  "Playing" over it. [Q] / [R] skip the house record's tracks. The buy, pick and save rules are untouched.
- **Costume room** (`CostumeRoom`, dressed by `Art/PaperCostumeRoom.cs`), ready for several skins per hero:
  - the tailor's cabinet (`Art/Store/CabinetTailor`) sells: only the hero's skins you don't own, three at a
    time, a price under each; the one in focus (`room.Offer`) stands bigger and lifted; page dots when more
  - a clothes rail (`Art/Store/ClothesRail`) beside the fitting box holds **every skin you own**, four to a
    rail, more rails below; the skin you wear leaves its hanger empty
  - the mannequin wears the skin in focus; the fitting box rattles with a puff on `CostumeRoom.Changed`
  - the art restocks by itself when the offer, what you own, or what you wear changes
  - one shop front along the back wall: the cabinet, the showcase, the rail and the fitting booth side by side
    on one baseline (each right behind its own spot) under one string of bunting, on wooden floorboards
    (`Art/Store/ShopFloor`)
  - the showcase (the Mannequin spot) sells the way skin shops do (League's in-motion previews, Dota's preview
    on your own hero): a live copy of your hero wears the skin in focus on a display podium (`Art/Store/Podium`)
    in a warm spotlight, performing its moves on a loop (steps, its skill moment, a hat hop, turning), with its
    name and price on a plaque on the podium. `PaperCostume.DressAs(root, hero, id, showcase: true)` makes a
    copy perform with no player behind it
  - the room is dressed as the same shop chain: the shops' felt bar on top (wallet, name, Leave / Esc, which
    walks you out through the door via `room.Use(Spot.Door)`) over the battle HUD, a papered tailor's wall at
    the back and wood wainscot round the sides (`Art/Store/ShopWall`, `ShopWainscot`) instead of the cave's
    boulders, props at shop size. The walls' colliders and the room's layout are untouched

### For gameplay (Butian): choosing between several skins
Today `CostumeRoom` takes the first catalogue row for the hero as its single `Offer`. The art is ready for more
skins, so when a hero gets a second one, please:
1. At the counter, let [A] / [D] (and the arrow keys) move `Offer` through the hero's skins **you don't own**
   (the cabinet shows them three to a page and follows `Offer`).
2. At the fitting box, let [A] / [D] choose among the skins **you own** (the rail) and Enter wear or take off the
   chosen one; keep firing `Changed(hero, id)`.
3. Keep the hint text saying the chosen skin's name and price.
4. Let Enter at the showcase (the Mannequin spot) buy the skin in focus too, as at the counter: it is where the
   player sees the skin in motion, and skin shops sell from the preview.
The art needs no new API for this: it reads `CostumeShop.Offers()`, `Owns`, `IsWorn` and `room.Offer`. (A focus
for the rail could later be an `int Hanger` property; the art would lift that hanger's skin.)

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
