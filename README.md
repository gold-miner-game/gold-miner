# Gold Miner

[Play in your browser](https://gold-miner-game.github.io/gold-miner/)

Current release: **gold-process**. Move with **WASD or arrow keys**, use **K** for
your character's skill, **J** to cut ropes, and **Escape** to pause.

Progression: **Tutorial → Level 1 → Level 2 → Store → Level 3 → Level 4 → Level 5 → Level 6 → Level 7**.
`LevelRegister.json` supplies this order; leaving the store reveals Level 3. Level unlocks depend on completion, with no margin requirements.
Collected level earnings go into the wallet once per round. Store goods include
short gameplay previews on hover.

See [browser build instructions](docs/web-release.md) and
[current progression](docs/level-progression.md).

## Earlier progress report (10/15, historical)

These planning notes predate the current rules below.

## Game Mechanics
- With WASD as moving
- Gain more and more gold or dimond for money
- Win by gaining more gold than miner
- Using "Skiils" to survive


## Game Genre Design
- We are currently move from level based to Rogue Like with store
- Notice, one has to going through several tutorial level to understand the basic skills
- Notice that one might change the skills, for example: rush(cat), hook(frog).
- Notice that, one might create a kind of survival mode for stay alive while keeping gold for as long as possible
- Addition to that, one can spend money on tools that is easily consumed. Such as life, shield, bomb, and so on... 

## To-Do List
- Cross Level Status Recorder (Top Priority, the memory for player, Zhan Li, merge to main, 10/17/2026, this means a base data class, everyone can inherent)
- UI redesign (Doeun Kim 10/17/2026)
- First design a linear like tutorial (Penny 10/17/2026)
- The menu for choosing different level (Penny 10/17/2026)
- The store for buying (Zhan Li, 10/18/2026) 
- Different skill set attach to new characters (Yukun Li 10/17/2026)
- Survival Mode (Butian Xiong 10/17/2026)

<img width="1696" height="1498" alt="image" src="https://github.com/user-attachments/assets/4d8e2c8d-f9e0-4f3a-9d52-e244e2fe6d73" />
Map Design Concepts

<img width="2182" height="1514" alt="image" src="https://github.com/user-attachments/assets/07d28617-8d5d-457f-8f44-8f76a9d9b8cb" />
UI Redesign

## Historical beta design (goldMiner-beta)

This is the old design, not the current gameplay contract. Its three tutorials,
Space skill, pig attack, margin win rule and mode areas are obsolete. See
[Current gameplay](#current-gameplay) and [current progression](docs/level-progression.md).

Play it: https://gold-miner-game.github.io/gold-miner/goldMiner-beta/

### Logline
A competitive action game where players control an underground animal against AI miners: clear sectors of enemies, survive waves of hooks, and race the miners for treasure, using character abilities to block, attack, roll or steal.

### Player Goals / Win Conditions
Each battle level belongs to one of three modes, and each mode has its own goal:
- Attack: defeat every enemy in the sector. The player loses if they lose their last Life.
- Survival: stay alive until the timer runs out. Money does not decide the result.
- Compete: finish with more money than the miners combined when the timer runs out or all treasure is gone. A tie counts as a loss.

In every mode, losing the last Life ends the round immediately. In tutorial levels, the player wins by completing the assigned objectives.

### Game Description
Oinky Oinky reverses the roles of the classic Gold Miner. Instead of controlling the miner, the player controls an underground animal fighting AI miners for the same gold and diamonds. Players collect treasure by moving into it, with a digestion cooldown between pickups. Miners fire hooks to retrieve treasure or attack the player, and each shot is preceded by a dotted line that shows its locked trajectory: yellow for treasure and red for the player.

The game starts with three tutorials played back to back: eating treasure, dodging hooks, and blocking and attacking. The player then goes to the store and enters the world map, a maze the player walks through. Portals in the maze lead to the store, the character pick, and the battle levels. The map has three areas: Attack on the left (red), Survival in the middle (yellow), and Compete on the right (green). Most levels are hidden behind rocks and are revealed as earlier levels are cleared. In the beta, Levels 1, 2 and 3 are open, one per mode.

### Controls
| Input | Action |
|---|---|
| W/A/S/D | Move the character |
| Space | Mr. Hyde: block hooks and Red Squares (no damage). JK. Rolling: roll through hooks at a faster speed. Scrat: hold hooks in place with a firm tail. Rero Rero: use the tongue to collect or steal treasure. |
| Left mouse click | Mr. Hyde: attack. A fast slash sweeps a sixth of a circle around the pig. It points right, or at the closest enemy in reach, damages every enemy it touches and pushes them back. Also used to select menu items, buy store items, turn story pages, and use the Pause/Quit menu. |
| R | Restart the current level |

Note: Treasure is collected automatically on contact when the character is not digesting. Walk into a portal on the world map to enter it.

### Mechanics

- **Miner AI & Hook** (Core): AI miners compete with the player for treasure and target the player. In attack and survival levels, the miners walk: they follow the player around walls (A* pathfinding) and fire hooks from wherever they stand. Hooks travel along fixed paths and collect the first treasure they touch. Heavier treasure slows the hook's return, and miners earn points only when the hook reaches them.

- **Character Abilities** (Core): Mr. Hyde (the pig) blocks with Space and attacks with a left click; he is described as "defend and attack". JK. Rolling (the cat) rolls through hooks at a faster speed and damages enemies by rolling into them. Scrat and Rero Rero are still locked in the beta: they show as black silhouettes marked "???" on the character pick screen. Hovering over a character on the pick screen plays a preview of its skill.

- **Attack & Enemy HP** (Core): Attack levels place the player in a sector four times the size of the screen, with walls, and the camera follows the player. Two enemy types chase the player: the Red Round, a slow walking hook hole that shoots red hooks and has 4 HP, and the Red Square, which has no hook, moves faster, rams the player for a Life unless Mr. Hyde blocks it, and has 2 HP. Each enemy shows an HP bar over its head. Attack levels are always played as Mr. Hyde. Clearing every enemy wins the level.

- **Survival** (Core): Survival levels last one minute in a large walled arena. Six Red Squares that cannot be killed chase the player from the start, and more and more walking hook holes crawl out of the ground (one every 6 seconds, up to 10). Their hooks get faster and their warnings get shorter as the round goes on. Surviving until the timer runs out wins.

- **Compete & Time Control** (Core): Compete levels are a money race against green miners. Time moves only when the player moves: when the player stands still, the miners, their hooks and the timer slow to 6% of normal speed, so the player can stop and plan the next move.

- **Score Competition** (Core): In compete levels the player competes against the miners' combined score. Both totals remain visible throughout the round, and a top-bar money bar shows each side's share of the level's gold. The player wins only by finishing with more money. A tie counts as a loss.

- **Life & Damage** (Supporting): Each hit from a hook or a Red Square removes one Life unless the character is protected, followed by temporary invincibility. A Life bar over the player's head has one red segment per Life (three Lives = three segments); each hit empties one, and picking up a red heart fills one again. Losing the final Life ends the round immediately.

- **Level Progression** (Game System): After the tutorials, the player walks through the world-map maze. Portals lead to the store, the character pick, and the levels of the three mode areas (Attack, Survival, Compete). Clearing a level reveals the next portal hidden behind the rocks. Levels 1-3 are open in the beta; the rest are marked as coming soon.

- **Story** (Game System): Short story dialogues play in the tutorials, on the world map, in the store, and in each level. They explain the mode and introduce the characters. Pressing Start from the menu replays all of them.

### Twist & Mechanics Matrix (new mechanics)
| Mechanic | Description | Interaction with Twist | Affected Genre Elements | Supports |
|---|---|---|---|---|
| Attack & Enemy HP (Core) | The pig slashes enemies with a left click; walking enemies have HP bars. | The player hunts the miners instead of only avoiding them. | Combat, enemy AI, positioning | Character Abilities, Movement, Lives & Damage |
| Survival (Core) | Survive one minute against unkillable chasers and more and more hooks. | Turns the miners' hooks into a pure hazard to outlast. | Survival, evasion, escalation | Hook Telegraph, Movement, Lives & Damage |
| Compete & Time Control (Core) | Time slows to 6% while the player stands still. | Lets the player stop and plan each move in the money race. | Timing, planning, collection | Score Competition, Treasure Collection, Hook Telegraph |

### Mechanic Interaction Matrix (new mechanics)
- **Attack (Mr. Hyde)**: Treasure: none. Miner Hook: damages walking hook holes and miners and pushes them back. Player: points at the closest enemy in reach. Miner Score: a destroyed miner stops scoring.
- **Time Control (Compete)**: Treasure: none. Miner Hook: hooks and telegraphs slow to 6% while the player stands still. Player: time runs at full speed while the player moves. Miner Score: the miners collect more slowly while the player waits.

## Current gameplay

The world map is a walkable hub. `WorldMap.nodes` reads
`Assets/Resources/LevelRegister.json`; the asset's node list is only the fallback.
Missing registered portals replace green rocks. See [the full sequence](docs/level-progression.md)
for level files, stable IDs and side-branch unlocks.

- **Win:** collect at least half the starting treasure value, rounded up, and survive
  until the timer ends or all treasure is collected. Reaching the target does not
  end the round; losing the last Life still loses. Survival uses endless waves
  with no money target and ends on death.
- **Wallet:** a won round pays all collected player gold once, including tutorials
  and replays. Losses pay nothing and do not deduct savings. Map gold pays on pickup.
- **Controls:** WASD or arrows move, K uses the character skill, J cuts active ropes
  within reach, R restarts and Escape pauses a battle. The pig has no attack.
- **Skills:** winning Level 1 unlocks pig block and cat roll. Tutorial can enable
  block locally. K block at a loaded returning claw drops its gold; J cuts the rope
  on either leg of the shot. Cat rolls damage enemies with health; pig blocks do not.
- **Damage:** only outgoing claws hurt, when their `hitsPig` flag is set. Returning
  hooks never hurt. Red and yellow show the target, not whether the claw is dangerous.
- **Aiming:** hunters aim only at the player. Other miners can aim at treasure or
  the player according to their settings. With positive `pig_shot_chance`, player
  shots roll that chance unless the preceding shot targeted the player; with zero,
  counted treasure shots decide. Miners allowed to shoot the player also do so when no treasure remains.
  The shot locks its line before the telegraph.
- **Stone:** typed miner cats pass it (8/8); typed Burrow Bandits stop at blocking
  stone (9.5/9.5). Speeds are before the Game scene's 0.8 multiplier. Gold Round walks
  toward the nearest free, unfrozen gold; its hook passes stone by default and
  `level_carts` sets 14/9. See [progression notes](docs/level-progression.md) for overrides.
- **Layout and timing:** level scenes override JSON start, hooks and items. Level 1
  has two scene miners and neither aims at the player. `still_time_scale` has no
  effect without `slow_when_still`; a Time Machine item can supply slowdown.
- **Health and HUD:** the HUD shows the current level, money goal, remaining Lives,
  skill/digest state and held goods. Starting health comes from the level and
  character; it is not always three. The Store offers Swift, Ration, Shield,
  Life and Time Machine.

The screenshots below show earlier layouts and HUDs, not the current level numbers.

![Earlier maze world map](figures/world_map_maze.png)
![Earlier level layout](figures/example_level.png)
![Earlier aiming example](figures/aiming_player.png)

--- Penny Level Map ---
