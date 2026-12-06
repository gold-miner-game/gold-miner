# Current level sequence

Order and prerequisites come from `Assets/Resources/LevelRegister.json`, read by
`WorldMap.nodes`. `WorldMap.asset` keeps the fallback list and map layout; editing
its node list does not change the registered order.

| Current name | Level asset | Stable save ID | Opens after |
| --- | --- | --- | --- |
| Tutorial | level_03 | battle_03 | first start |
| Level 1 | level_01 | battle_06 | Tutorial |
| Level 2 | level_hold | battle_hold | Level 1 |
| Store | — | store_1 | Level 2 |
| Level 3 | level_02 | battle_02 | leaving Store |
| Level 4 | level_04 | battle_04 | Level 3 |
| Level 5 | level_carts | battle_carts | Level 4 |
| Level 6 | level_roam | battle_05 | Level 5 |
| Level 7 | level_ring | battle_07 | Level 6 |

Side branches name their prerequisite explicitly with `after`: Pick Character
after Tutorial, Music Store after Level 1, Survival after Level 4. A branch never
becomes the next main-line row's prerequisite. Other rows inherit the preceding
main-line row unless they specify `after`.

Finishing Tutorial opens the hub, Level 1 and Pick Character. Battles unlock on
wins, without margin or earnings requirements. Leaving Store completes its node;
buying an item is optional. Tutorial remains replayable. Winning Level 1 grants
both pig block and cat roll; the tutorial can enable pig block locally.

MapHub reuses baked portals and makes missing registered portals from green rocks
at their `cell`. A matching green rock must exist within half a tile. Locked
portals are solid green stones and get a one-time reveal spotlight when opened.

Keep save IDs stable. Legacy tutorial completion and completion of `battle_03`
both satisfy the tutorial prerequisite. `LevelProgressionSmokeTest.Run` checks the
opening sequence and restores the preference keys it uses.

For layout, enter through `GameFlow` / `LevelLayout.SceneFor`: a shipped level scene
replaces JSON `pig_start`, `hooks` and `items` where the corresponding scene
groups exist. Replacing hooks also clears their JSON type tags. Scene enemy
markers and JSON `enemies` are additive.

Level 1's scene has two hooks. Its `pig_hunter` indices 2 and 3 match neither,
but still turn off player aiming for both. `cross_pig` chooses opening treasure
lines through the starting position; it does not track the player. Their outgoing
claws can still hurt.

Typed fixed miners apply their rules last: `cat` passes stone at 8/8 and `bandit`
stops at blocking stone at 9.5/9.5, before the Game scene's 0.8 speed multiplier.
Untyped scene miners retain level settings. Art follows `Hook.StopsAtRocks`.
Gold Round seeks the nearest free, unfrozen gold and passes stone by default;
`level_carts` sets its hook speeds to 14/9. EnemyFactory still accepts overrides.

`still_time_scale` alone does nothing: level slowdown requires `slow_when_still`.
The Time Machine item can supply its own slowdown.
