# Project Shiftshape

A 2D Metroidvania for PC in which every new ability is **stolen from a specific enemy**:
beat it down until it staggers, hold Absorb to take its power, and open paths that were closed before.

The full design is in the [Game Design Document](docs/Project_Shiftshape_GDD.docx) (Hebrew).

## Tech

- Unity **6000.2.8f1** (Unity 6), 2D URP
- Input System package (devices read directly in `PlayerInputReader`)
- Open `Assets/Scenes/Shiftshape-Level1.unity` and press Play. Always start from this scene: it holds the Player, camera, GameSession and UI, which carry over into every other room
- The **title screen** comes up first: **Continue** (only when there is a save: back to your last bench), **New Game** (starts in the **Dewfall Glade**, the real start of the game; asks before erasing an existing save), **Training Area** (Level1 itself: all three donor enemies, from scratch, and nothing is saved there; hidden for now, tick **Show Training Area** on the title screen's `TitleScreen` component to bring it back) and **Quit**

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | A / D or arrows | Left stick |
| Jump (hold for higher) | Space | South (A) |
| Attack (hold Up to hit up, Down in the air to hit down and bounce) | J (+ W / S or arrows) | West (X) (+ stick / D-pad) |
| Heal (hold 1 s, 3 Essence = 1 heart, on the ground) | K | Left shoulder |
| Absorb (hold 1.2 s, staggered enemy only) | E | East (B) |
| Dash (once stolen) | Left Shift / L | Right shoulder |
| Shift Form: tap to use the selected form (3 Essence), hold to open the form wheel | Q | Left trigger |
| Rest at a bench / enter a doorway | F | North (Y) |
| Map (pauses the game) | Tab | Select (View) |
| Pause menu (Resume, Controls, Main Menu, Quit Game) | Esc or P | Start (Menu) |

## Core loop: stealing an ability

1. **Weaken**: hit a donor enemy until it drops below its stagger threshold. It glows and freezes: the *Shift Window* (4 s).
2. **Absorb**: hold Absorb next to it for 1.2 s. If you are hit while absorbing, the absorb fails and the enemy recovers.
3. **Receive**: the enemy dissolves, the ability unlocks, a popup explains it and the game saves.

A donor you already stole from just dies normally.

## Abilities implemented

| Donor enemy (script) | Ability | Save id | What it does |
|---|---|---|---|
| Grasshopper (`GrasshopperEnemy`, `GrasshopperEnemyController`) | Wall Jump | `wall_jump` | Slide down walls, jump off them. The push-off is a kick that damages enemies in front of you |
| Bat (`BatEnemy`, `BatEnemyController`) | Flight | `flight` | 3 mid-air flaps + glide |
| Charger / GDD's Beetle (`BullEnemy`, `ChargerEnemyController`) | Armored Dash | `dash` | Burst forward, breaks cracked walls |

## Shards and map sellers

**Shards** are the money. Every enemy drops some when it dies (or when you absorb it): they burst out, bounce,
and fly to you when you get close. The HUD shows your total under the Essence orbs (it appears once you have some), with "+N" as you pick them up.
You keep them when you die. They are saved with the game (benches, new abilities, boss wins and purchases save).

- Shards are small gold crystals (`HudArt.Shard`); a big orange one is worth 5.
- Drop: half the enemy's health, rounded up (a 4-health Dew Slug drops 2), twice its health for a boss (the Dew Mantis drops 96).
  Set **Shard Drop** on an enemy's `AbsorbTarget` to choose a number (-1 = automatic).
- Enemies come back when you re-enter a room, so you can always earn more.

Each zone has a **map seller** (a hooded cartographer, next to a bench where there is one). Stand next to it and press **F** / North to buy the zone's map:

| Zone | Seller | Price |
|---|---|---|
| Dew Fields | Dewdrop Rest (`Shiftshape-Room02`), under the middle platform | 25 |
| Twilight Caves | Glowworm Rest, right of the bench | 50 |
| Porcelain Quarry | Kiln Rest, right of the bench | 75 |

Code: `PlayerWallet` (the Shards, added to the player by `PlayerController`), `ShardPickup` (the drops), `MapSeller` (zone id + price).

## Shift Forms

Every stolen ability has a **Shift Form**: a short boosted version of it that costs Essence (GDD).

- **Tap Q / LT** to use the selected form: it costs **3 Essence** and lasts **6 s** (9 s once upgraded). The player takes the
  form's colour, blinks during the last 1.5 s, and a ring around the form's icon (bottom left) shows the time left.
  The selected form has a small **Q** badge on its icon.
- **Hold Q / LT** to open the **form wheel**: the game slows down, point at a form with the move keys / stick, let go to select it
  (selecting doesn't use it). With one form the wheel just shows what it does.
- Dying ends the form. The form keeps going through doorways.
- **Zone bosses upgrade their zone's form** (and still drop a heart). The upgrade is read from the boss's saved flag
  (`formUpgradeFlag` on the ability asset), so it works for saves where the boss was beaten before forms existed.

| Form (ability) | What it does | Upgraded by | Upgraded |
|---|---|---|---|
| Grasshopper Form (Wall Jump) | Ground jumps 15% faster take-off, 1 extra jump in mid-air (refilled on the ground or a wall; with Flight it is the first of your 3 flaps, not an extra one: they share one count), wall kicks deal 4 | Dew Mantis | 25% jump, 2 air jumps, wall kicks deal 6, 9 s |
| Bat Form (Flight) | Unlimited flaps. **Down + Jump** in the air dives (3 damage to what it lands on, bounces you up) | Gloamwing | Stronger flaps, dive deals 5 and can't be hurt, 9 s |
| Beetle Form (Armored Dash) | Dashes recharge at once, 3 in the air, and smash through enemies (2 damage each, a short safety after a hit) | Porcelain Golem | 5 air dashes, 4 damage, can't be hurt while dashing, 9 s |

All the numbers are on the ability assets (`Abilities Databases/`, "Form" headers) and on `ShiftFormController`
(cost, durations, hold time, wheel speed), which `PlayerController` adds to the player by itself.

## Character art

First-pass pixel art, made in code so it can be remade or replaced. 32 px = 1 unit, point filtering, no compression.

- **The Shifter (player):** a pale flame-shaped wisp with hollow eyes and a cyan Essence core. 33 frames in
  `Assets/Resources/Characters/Shifter`, named `shifter_<clip>_<n>.png`: idle (6), run (6), jump (1), fall (2), wall (1), dash (1), hurt (1),
  attack (3), attackup (2), attackdown (2), heal (4: eyes shut, a cyan glow climbing the edge), absorb (4: leaning in, violet motes pulled in).
  On a wall it presses its back to the wall and looks out; a wall jump turns it toward where it flies.
- **The attack slash:** a crescent (`Assets/Resources/Characters/Effects/slash_0..2.png`, 48x48) played over 0.15 s where the hit lands
  (its outer edge and tips sit on the edge of the hit circle, radius 0.65, 0.7 in front of the player, so what it touches gets hit),
  turned for up and down attacks and mirrored when facing left. Without these files the old white rectangle comes back.
  `PlayerSpriteAnimator` (added to the player by `PlayerController`) picks the clip from what the player is doing and hides the old
  "Capsule" placeholder. The hurt blink and the Shift Form colours now show on it (before, they went to the player's empty sprite slot).
- **Replacing art:** drop a PNG with the same name over the old one (keep 32x32, feet on the bottom row, facing right). A clip can have
  any number of frames. Import settings: Sprite, Pixels Per Unit 32, Filter Point, Compression None.
- **Remaking it:** `Tools/Art/shifter.py` (Python + Pillow) draws the frames from a few pose numbers per frame:
  `python3 Tools/Art/shifter.py Assets/Resources/Characters/Shifter Assets/Resources/Characters/Effects` (then delete the `preview.png` it writes).
- **Enemies and bosses:** frames in `Assets/Resources/Characters/Enemies/<set>/<set>_<clip>_<n>.png`, drawn facing right and centred
  on the enemy (its collider is centred there). Donors and bosses carry the accent colour of their ability: green for Wall Jump,
  violet for Flight, amber for Dash.
  - `slug` (Dew Slug): crawl, idle, stagger. `mistbat` (ordinary bats) and `duskbat` (the Flight donor, any bat with a reward): fly, stagger.
  - `grasshopper`: idle, crouch, jump, fall, cling, stagger. `bull` (the Dash donor, a charger with a reward) and `beetle`
    (Shard Beetle): idle, walk, windup, charge, dazed, stagger.
  - `mantis` (Dew Mantis): idle, walk, windup, dash, leap, cling, dive, tired, roar. `gloamwing`: fly, windup, swoop, cast, shriek, tired.
    `golem` (Porcelain Golem): idle, walk, raise, slam, windup, charge, stunned, leap, tired, roar, and `armor_<clip>` for each
    (the shell it wears in phase 2).
  - Each enemy script says which set and clip it shows (`IEnemyArt`); `AbsorbTarget` adds `EnemySpriteAnimator`, which draws the
    frames on a child "Art" renderer and stops drawing the old shape and the bosses' square parts. The old shape still works
    underneath: its colour changes (telegraphs, the cyan Shift Window, tired, hit flashes) are copied onto the art.
  - Ordinary enemies can't leave their room: `EnemyRoomLeash` (also added by `AbsorbTarget`) keeps them 1 unit inside the room's
    bounds, out of the doorways in the outer walls; they turn around at that edge as at a wall. Bosses stay in their arenas by themselves.
  - Remaking them: `python3 Tools/Art/enemies.py <out_dir> [set ...]` writes the sets plus previews in `<out_dir>/_preview`;
    copy the set folders into `Assets/Resources/Characters/Enemies`.

## Sound effects

Every sound is synthesized from code (no recordings), so it can be tweaked and rebuilt: `Tools/Audio/sfx.py` (Python + numpy)
writes `Assets/Resources/Audio/SFX/<name>.wav`. Nothing to set up in a scene: `Sfx` makes its own player the first time a sound plays.

- **Playing one:** `Sfx.Play("jump")` for the player's own and menu sounds, `Sfx.PlayAt("enemy_die", position)` for sounds
  from a place in the room (full volume near the middle of the screen, silent about 22 units away). Menu sounds pass `ui: true`
  so they still play while the pause menu has paused the game's audio. A missing clip is just silent.
- **What makes a sound:** jumping, landing (louder after a long fall), swings, hits and pogos, getting hurt and dying, healing,
  Dash, Wall Jump, flaps, Shift Forms on and off, the Absorb charge-up and steal, a new ability, the Shift Window opening,
  enemies dying, Shards, benches, doors, cracked walls, levers and gates, heart and Essence upgrades, buying maps,
  the map screen and every menu.
- **Enemies and bosses:** `EnemySpriteAnimator` plays `<art set>_<clip>` when an animation starts (e.g. `bull_charge`,
  `mantis_roar`, `golem_slam`), and the shared `roar` / `charge` when a set has none. Shockwaves, orbs and falling shards
  have their own. So a new move only needs a sound named after its animation.
- **Volume:** `Sfx.Volume` (0..1, saved in PlayerPrefs). Each sound's own level is set in `LEVEL` in `sfx.py`
  (sounds heard all the time, like the jump, are quieter).
- **Remaking them:** `python3 Tools/Audio/sfx.py Assets/Resources/Audio/SFX` (all), or add names to rebuild only those.
  The same sounds come out every time.

## Music

Composed and synthesized from code too: `Tools/Audio/music.py` writes one seamless loop per track to
`Assets/Resources/Audio/Music/<track>.ogg` (needs numpy and ffmpeg; `--wav` writes WAV instead).

| Track | Where | Feel |
|---|---|---|
| `title` | Title screen | Slow and mysterious, D minor, bells over a soft pad |
| `dew_fields` | Dew Fields (and the Level1 training area) | Morning fields: D major, harp arpeggios, a bell melody, a shaker later on |
| `twilight_caves` | Twilight Caves | Dark and sparse: A minor drones, glowworm bells and water drips with long echoes |
| `porcelain_quarry` | Porcelain Quarry | A working rhythm: E minor/Phrygian marimbas, distant hammer toms, porcelain clinks |
| `boss` | Every boss fight | 140 BPM, C minor: drums, driving bass, a reedy lead |

- `Music` picks the track on every room arrival: the room's **Music** field if set (a track name, or `none` for silence),
  else its zone's track. Walking between rooms of one zone never restarts the music; a track that comes back later
  carries on where it stopped. Changes cross-fade.
- Boss arenas are silent until the fight starts, play `boss` during it, and go quiet when the boss falls (the zone's
  music returns in the next room).
- The pause menu turns the music down rather than stopping it. `Music.Volume` (0..1, default 0.7) is saved in PlayerPrefs.
- **Changing a track:** edit its function in `music.py` (chords, melody, instruments, tempo) and run
  `python3 Tools/Audio/music.py Assets/Resources/Audio/Music <track>`. Or drop in your own `<track>.ogg` with the same name.
  A new zone's track: add it to `TRACKS` in `music.py` and to `ZoneTracks` in `Music.cs`.

## Zone art

Rooms are dressed in their zone's art when they load (`Assets/Scripts/Art`), so there is nothing to set up and
nothing stored in the scenes. Build rooms with plain blocks as before; the art follows any change to the layout.

- **What gets painted:** every enabled, non-trigger collider on the **Ground** layer that has a visible SpriteRenderer
  and no script on it or its parents. Their flat sprites are hidden and one picture of the room's ground is drawn
  from their shapes (tops get grass, undersides get moss and vines, edges get an outline). Collision never changes.
- **Not painted into the ground:** anything with a script (moving parts, pickups) keeps its own look. Breakable walls
  get a cracked block of their own, which goes away with the wall.
- **Gates and barriers:** a Ground block that a script holds in a GameObject field (a BossArena's Gates, a
  ShortcutGate's Barrier) or that has a ShortcutGate on it gets its own art (in the Dew Fields: logs lashed with
  vines), as a child of the block, so it shows exactly when the block is there, even if it starts switched off.
- **Doors and levers:** a RoomDoor with a visible sprite is drawn as a door (a plank door in a mossy stone arch), and
  a ShortcutGate lever as a lever on a stone base that tips over when pulled.
- **Decorations:** a sprite with no script and no solid collider (named like "Crystals (1)", "Geode", "Stalactite",
  "Glowworm", "Crystal Glow") is drawn by the zone if it knows the name, glow included, filling the same box. A crystal
  hangs from the ceiling when a block sits right above it, otherwise it grows up. Unknown names keep their flat look.
- **Pools:** a visible KillZone (trigger with a SpriteRenderer) is drawn as the zone's hazard. In the Dew Fields that
  is water sunk half a unit into the ground, with a rippling surface, and reeds and a cattail on each bank. Keep a
  pool's KillZone thin and straddling the floor line (the Dew pools are 0.25 tall, centred on the floor's top) so the
  water sits flush with the grass.
- **Past the room's edges:** when the camera shows more than the room (a room smaller than the screen, or a boss room
  zoomed out with Camera Size), the room's edges are carried straight out: walls, floors and ceilings go on and
  openings stay open, so the view never shows empty background around the room.
- **Background:** each zone adds layers that move slower than the room (parallax) behind everything, sized for the
  room's Camera Size.
- **Dew Fields** (`DewFieldsStyle`): dark soil with pebbles under moss, grass with dew drops and flowers, hanging
  vines; behind it a morning sky with a soft sun, two rows of hills, giant grass stalks and light shafts.
- **Twilight Caves** (`TwilightCavesStyle`): layered purple rock with cracks, glowing teal lichen on its edges, violet
  crystals growing from floors and hanging under ledges; behind it dark cave walls, rock columns, a fringe of
  stalactites and stalagmites near the room's ceiling and floor (in a tall shaft they slide out of sight in the
  middle), glowworm lights, and the screen's edges in
  shadow. The Crystal Spikes are a bed of crystal points on the floor (not sunk), the Sealed Gate a stone slab with
  a crystal seam and a rune, the Cracked Wall loose pale stones, the lever a crystal-tipped rod that turns teal when
  pulled. The caves have no doors, so there is no door art.
- **Porcelain Quarry** (`PorcelainQuarryStyle`): pale porcelain stone cut into big blocks, with a few cobalt-blue
  veins and hairline cracks, a dusty top with broken shards and blue-glazed chips, dust trickling from undersides;
  behind it the stepped walls of the quarry rising from the room's floor (in a tall shaft only the scaffolding
  carries on above them), wooden mine scaffolding hung with warm lanterns, heaps of broken shards
  near the floor, drifting dust and the screen's edges in shadow. The Shard Spikes are a bed of broken porcelain on
  the floor, hatches and the arena gate mine timbers with iron bands, the Cracked Walls porcelain plates broken into a
  web, the lever an iron rod with a red knob on a timber block. "Mine Prop" decorations are timber pit props and
  "Embers" glowing coals. The quarry has no doors, so there is no door art.
- **Objects** (`ObjectArt`, the same in every zone): hearts are glowing red hearts, Essence Vessels glass flasks of
  rippling teal essence, benches carved wooden benches with a glowing rune, map sellers hooded cartographers with a
  pack of rolled maps (they breathe, blink and turn to face you), map pieces tied scrolls that bob. The art takes the
  flat sprite's box: keep a bench's and a seller's box standing on the floor.
- **Boss attacks** (`AttackArt`): shockwaves are crests of energy with a dark front edge, rolling the way they run;
  orbs glow with a dark rim; falling shards are faceted crystals. Drawn in light greys and tinted with each boss's
  colour (Shockwave / Orb / Crystal / Shard Color on the boss), so they show on light and dark backgrounds alike.
- **Art Style (per room):** a Room's **Art Style** field draws it in another style than its zone's. Dew Hollow, the
  Dew Fields room next to the caves, uses `dew_hollow`: the cave rock under Dew moss, grass and vines, Dew water in
  its pool, a few crystals, and a green dusk behind the cave walls, so the fields fade into the caves.
- Zones with no style yet (Firefly Marsh, Broken Sky, the training room) keep the flat blocks.
- A room is always drawn the same way (the pattern is seeded by its id). Painting takes well under 0.1 s, while the
  screen is closed between rooms.

## Font

All text uses **Jersey 10**, a pixel font (`Assets/Resources/Fonts`, free under the SIL Open Font Licence: keep
`Jersey10-OFL.txt` next to it). `UIKit.Font` loads it, and `UIKit.AddText` scales every size by `UIKit.FontScale` (1.3)
so text stays as tall as it was laid out with Unity's built-in font. The font's import setting is **Hinted Raster**
for sharp pixel edges; set **Rendering Mode** to Smooth on the font file if you prefer softer edges.

## Visual effects

All from code, nothing to set up: `Fx` (`Assets/Scripts/Effects`) draws square-pixel particles (32 per unit, like the art),
afterimages and screen flashes. They run on game time, so they freeze in hit stops and in menus.

- **Combat:** sparks where a swing meets an enemy (bigger on bosses), a burst in the enemy's colour with a puff of smoke
  when it dies, a white flash when a boss falls, a red edge on the screen when you are hit.
- **Stealing:** while you hold Absorb, motes stream from the enemy into the Shifter; the steal ends in a burst of light
  pulled into you and a white flash.
- **Movement:** dust on jumps and landings (more after a long fall), on Wall Jump kicks, air jumps and flaps; Dash leaves
  amber afterimages and kicks up dust on the ground; a Shift Form starts with a ring in the form's colour.
- **World:** cracked walls break into falling chunks with a camera shake, the Golem's falling shards shatter, Shards and
  upgrades sparkle, healing gives off rising motes.
- **Rooms:** doors, benches and deaths close the screen in a circle around the Shifter and open it again around them in
  the new room (`RoomTransition`).
- Screen Shake in Settings turns off every camera shake; flashes and particles stay.

## Code layout (`Assets/Scripts`, namespace `Shiftshape`)

| Folder | Contents |
|---|---|
| `Player/` | `PlayerController` (run, jump, coyote time, jump buffer), `PlayerHealth`, `PlayerInputReader`, `PlayerMeleeAttack` (4-direction attack, down-strike pogo, recoil, temporary slash flash), `PlayerEssence` (gained by hits), `PlayerHeal` (hold to heal), `PlayerContext` (shared state abilities read and modify) |
| `Combat/` | `HitStop` (freezes the game for a moment when a hit lands) |
| `Abilities/` | `AbilityData` (ScriptableObject) + `PlayerAbility` (runtime logic) per ability, `AbilityController`, `AbilityDatabase` (id lookup for saves). Ability assets live in `Abilities Databases/` |
| `Absorb/` | `AbsorbTarget` (on every enemy: health, knockback, and for donors stagger, Shift Window, reward) and `AbsorbInteractor` (on the player: hold to absorb) |
| `Enemies/` | Patrol/chase enemy (for ordinary enemies), Grasshopper (leaps at walls, clings, zig-zags up shafts, kicks off at the player; hops between walls when idle), Charger (telegraph, charge, recover), Bat (figure-eight patrol, dive, retreat) |
| `World/` | `Bench` (heal, respawn point, save, fast travel), `BreakableWall` (Dash gate), `KillZone` (pits, spikes, dew pools: back to where you entered the room), `ShortcutGate` (one-way shortcut, lever on one side), `HeartUpgrade` (Heart or Essence Vessel pickup) |
| `Rooms/` | `RoomTransition` (fade, load a room, place the player, camera limits, visited rooms), `RoomDoor` (Touch, Interact, or Arrival: only a place to arrive at, like the start point), `Room` (room id + camera bounds, brings back a player who leaves the room), `PersistentObject` (keeps Player, camera, GameSession and UI alive across rooms) |
| `Map/` | `WorldMap` (asset with every room's shape), `MapScreen` (the map: zones you have a map of, visited rooms brighter, benches, your position, stolen abilities), `MapSeller` (sells a zone's map for Shards), `MapPiece` (pickup that reveals a zone, for maps found lying around; only the Level1 training area uses one now), `MapCapture` |
| `Editor/` | `WorldMapBuilder` (menu **Shiftshape > Rebuild World Map**) |
| `Save/` | `SaveSystem` (JSON in `Application.persistentDataPath`: abilities, last bench and its room, broken walls, visited rooms, found maps, benches rested at) and `GameSession` (load on start, continue in the bench's room, autosave on steal) |
| `Audio/` | `Sfx` (plays the sound effects by name, a small pool of AudioSources, volume), `Music` (one looping track per zone, boss and title, cross-fades) |
| `Art/` | `ZoneArt` (dresses rooms when they load), `ArtLayers` (parallax building blocks), `DewFieldsStyle`, `TwilightCavesStyle`, `PorcelainQuarryStyle`, `ObjectArt` (hearts, vessels, benches, map sellers, map pieces), `AttackArt` (boss shockwaves, orbs, falling shards), `HudArt` (HUD hearts, Essence orbs, heal ring, Shards) |
| `Effects/` | `Fx` (particles, afterimages, screen flashes) |
| `Camera/` | `CameraFollow2D` (smooth follow, look-ahead, level bounds) |
| `UI/` | `GameHUD` (hearts, Essence orbs, stolen abilities, Absorb bar, prompts, messages, new-ability banner), `PauseMenu`, `TravelMenu` (fast travel), `UIKit` (builds UI from code, the game's font, generated shapes). `AbilityPopup` sends to the HUD banner. `DebugHUD` is the old text HUD, no longer in the scene |

### Adding a new ability

1. Create `MyAbilityData : AbilityData` (tuning values + `CreateAbility()`) and `MyAbility : PlayerAbility` (override `Tick` and/or `TryHandleJump`).
2. Create the asset (Assets > Create > Shiftshape > Abilities), give it a short stable `id`, a display name and a description.
3. Add it to `Ability Database.asset` and set it as the `Reward` of a donor enemy's `AbsorbTarget`.

No changes to the player code are needed. When several abilities want the same jump press, the one with the higher `priority` wins.

### Adding a new room

Each room is its own scene (`Assets/Scenes/`). `Shiftshape-Room02` is a small example.

1. Create the scene and add a **Global Light 2D** (otherwise the sprites render black). Do not add a Player, camera or GameSession: they come from Level1.
2. Add an empty object named `Room` on the **Ignore Raycast** layer with a **BoxCollider2D** (Is Trigger) covering the whole room, and the `Room` script. Drag the collider into **Camera Bounds**.
3. Add doors: an object with a **BoxCollider2D** (Is Trigger) and `RoomDoor`. Give each door an id (`A`, `B`...), the **Target Scene** name and the **Target Door Id** on the other side, and make that door point back. *Touch* = walk into it (room edges), *Interact* = press F (doorways). The orange gizmo shows where the player appears when arriving; for Touch doors keep it outside the trigger.
   A door ignores the player for 0.3 s after they arrive (no bouncing between two Touch doors), then takes them
   if they are still standing in it. If the player ever ends up more than 2 units outside the room's bounds, the
   `Room` puts them back where they entered it (a warning in the Console says where they got out).
4. Add the scene to **File > Build Profiles > Scene List**, otherwise it can't be loaded.
5. On the `Room`, set its **Zone Id** (e.g. `dew_fields`) and a **Map Offset** that places it next to its neighbours on the map (each scene has its own coordinates; Room02 uses `-54.5, -5.5`).
6. Run **Shiftshape > Rebuild World Map**. Do this again whenever you change walls, add a room or change a Map Offset.

### The map

The map is not revealed automatically (GDD): a zone shows on the map only after its map is **bought** from the zone's **map seller** (see Shards and map sellers below). Level1 still has a free map piece (`MapPiece`). Level1 belongs to its own `training` zone, so it is not drawn on the Dew Fields map.
The map opens on **the zone you are in** (if you have its map); rooms of the other zones you have maps of show faded around it. **Q / gamepad Y** switches to the **whole map** (with each zone's name) and back. **Zoom**: mouse wheel, `+` / `-`, gamepad LB / RB. **Move** the map: WASD / arrows, left stick / d-pad, or drag with the mouse. **C / right stick click** centres it on you. How far you can zoom, the zoom step and the move speed are on `MapScreen`.
Rooms you have been in are brighter than those you haven't. Broken cracked walls disappear from the map. The side panel shows your maps, stolen abilities and a legend; colors are on the `MapScreen` component. Zone names are set in the `World Map` asset (`Assets/Scripts/Map`).
Buying maps from a seller is not in yet (the GDD has no currency so far).

Dying reloads the room of your last bench (its enemies reset). Spikes and pits send you back to where you entered the current room.

### Fast travel

Resting at a bench (F / gamepad Y) adds it to your list of benches. Once you know two or more, resting opens the **Travel** menu:
every bench you have rested at, with its zone, and **You are here** on the one you sit at. Pick another bench to go there
(it becomes your respawn point, you are healed and the game is saved); Esc / B, or picking your own bench, just stays.
The list is saved. A bench's name in the list is its room's name (`Shiftshape-MossyWell` shows as **Mossy Well**);
set **Bench Name** on the `Bench` to change it. The training area's benches (Level1) never join the list.
Saves from before fast travel start with an empty list: rest at each bench once to add it.

### The title screen

`TitleScreen` sits on `UIForNow` in Level1 next to `PauseMenu` and builds its own Canvas. The game is stopped while it is open, and `GameSession` waits for the choice (`GameSession.Begin`). Keyboard, gamepad and mouse all work (shared with the pause menu through `MenuInput`). The title text, tagline and colors are on the component.
- **Training Area** (hidden for now: **Show Training Area** on `TitleScreen`) reloads Level1 from scratch and turns saving off for the whole run (`GameSession.Training`), so testing never touches your real save. Level1's door still leads into the Dewfall Glade.
- Without a `TitleScreen` in the scene, the game continues the save straight away.
- **Settings** (on the title screen and in the pause menu, `SettingsMenu`): Music and Sound Effects volume (bars of 10 steps),
  Fullscreen, and Screen Shake. Changes apply at once and are remembered between runs (PlayerPrefs, not the save file).
  A/D or arrows (D-pad, stick) change a value, Enter / A flips a toggle, the mouse can click a bar. Fullscreen does nothing
  in the Editor's Game view; it works in a build.
- **Main Menu** in the pause menu goes back here: it removes the kept objects (`PersistentObject.DestroyAll`) and reloads Level1 fresh. Like Quit Game, it loses what happened since the last bench.

### The HUD

`GameHUD` and `PauseMenu` sit on the `UIForNow` object in Level1 and build their own Canvas when the game starts, so there is nothing to lay out in the scene.
- Hearts at the top left. Under them, Essence orbs: each orb holds 3 Essence, one heal. While you heal, a ring fills around the orb being spent.
- Stolen abilities at the bottom left (the ability asset's `Icon`, or its first letter).
- Hearts, empty heart slots, Essence orbs and the heal ring are pixel art (`HudArt`, 4 screen pixels per art pixel), the hearts red like the heart pickups (Heart Color stays white), the rest drawn in greys and tinted by the colours on `GameHUD`. To use your own art, fill the Sprite fields on `GameHUD` (heart, empty heart slot, orb, orb ring). Colors and sizes are there too.
- Prompts ("Press F to rest") go through `GameHUD.Prompt(text)`, called every frame while it applies; short messages through `GameHUD.Instance.Message(text)`.

### The boss: Dew Mantis

At the far end of the Canopy Walk, go through the dark doorway (the bench at the bottom of the Mossy Well is the closest; once the Canopy lever is pulled, the shortcut makes the way back quicker).
In `Shiftshape-BossArena`, walking onto the open floor closes the gate behind you and the Mantis drops in.
- Phase 1: **Leap Slam** (jumps to you, shockwaves run along the floor: jump them or use a ledge) and **Scythe Dash** (flashes red, then charges: jump over it).
- Phase 2 (half health, after a roar): faster, the slam comes twice, the dash comes back, and the **Wall Dive** (clings to a wall, then dives at you).
- After each attack it stops for a moment, dull green: hit it then. Hitting it gives Essence, so you can heal mid-fight.
- Beaten: the gate opens and the **Heart of Dew** appears (+1 max heart). Both are saved; the boss does not come back.
- Dying sends you to your last bench and the fight starts over.

Tuning is on the `DewMantis` object: health on `AbsorbTarget` (48 = 24 hits), timings and speeds on `DewMantisBoss` (each pair is phase 1 / phase 2).
Beating it also upgrades the **Grasshopper Form** (see Shift Forms).
A room's `Room` component now has `Camera Size` (the arena uses 8 to show the whole fight).

### Zone 1: Dew Fields

The way through the zone, east to west (map coordinates in brackets are the Room's Map Offset):

**Dewfall Glade → Dewdrop Rest → Dew Meadow → Grasshopper Grove → Mossy Well → Canopy Walk → Dew Mantis**

| Room (scene) | What's there |
|---|---|
| Dewfall Glade (`Shiftshape-DewfallGlade`, -21, -5.5) | **Where a new game starts** (the `Start` Arrival door). A Dew Slug to learn the attack on. Level1's door arrives here too (`Training Arrival`) |
| Dewdrop Rest (`Shiftshape-Room02`, -54.5, -5.5) | **Bench** (named with the bench's **Bench Name**) and the Dew Fields **map seller**. Links the Glade (east) and the Meadow (west) |
| Grasshopper Grove (`Shiftshape-GrasshopperGrove`, -128.5, -5.5) | The **Grasshopper**, hopping between two hanging walls (walk under them). Steal **Wall Jump** from it |
| Dew Meadow (`Shiftshape-DewMeadow`, -102.5, -5.5) | Rolling floor with two **dew pools** (hazards: jump them), a hill, Dew Slugs and a Mist Bat. A mossy ledge high up under a log in the ceiling: the Canopy shortcut |
| Mossy Well (`Shiftshape-MossyWell`, -148.5, -5.5) | **Bench** at the bottom. A smooth shaft that only **Wall Jump** can climb. At the top: right to the Canopy, left into the **Twilight Caves**. Bottom left: a **cracked wall** (Dash) in front of the Dew Hollow |
| Canopy Walk (`Shiftshape-CanopyWalk`, -128.5, 14.5) | Treetop branches over a drop (falling sends you back to the entrance). A high branch holds an **Essence Vessel**. At the far end, a **lever** opens the log over a hole: a shortcut down into the Meadow. Next to it, the **doorway to the Dew Mantis** |
| Dew Mantis arena (`Shiftshape-BossArena`, -80, 14.5) | Entered on its left side from the Canopy; the gate closes behind you |
| Dew Hollow (`Shiftshape-DewHollow`, -168.5, -5.5) | Secret room behind the cracked wall: the **Hidden Heart** (+1 max heart) |

Future locks (GDD: at least three per zone, seen before they can be reached):
1. **Flight**: the mossy ledge and the hole in the Meadow's ceiling (going up to the Canopy from below, once the shortcut is open).
2. **Flight**: the Essence Vessel on the high branch in the Canopy.
3. **Dash**: the cracked wall in the Mossy Well, hiding the Dew Hollow (Dash is stolen from the Bull in the Porcelain Quarry).

The Mossy Well itself needs Wall Jump, stolen next door in the Grasshopper Grove, so the zone's own ability opens the way up to the boss.

New pieces:
- `ShortcutGate` (World): a shortcut that opens from one side only. The lever (trigger + this script, press F) removes its Barrier for good (saved as `gate:<id>`). In the other room, a ShortcutGate with the same Gate Id and *Has Lever* off shows the same shortcut closed until the lever was pulled.
- `HeartUpgrade` now has a **Kind**: *Heart* (+1 max heart) or *Essence Vessel* (+3 Essence capacity = one more heal orb). Both are saved.
- Ordinary enemies: **Dew Slug** (`EnemyController`, patrols its platform, chases when close) and **Mist Bat** (`BatEnemyController` with no reward). Neither gives an ability. Bats slide along platforms and walls in their way (chasing, patrolling or backing off) instead of pushing into them; a chase that is still blocked backs off for a moment, a patrol that is still blocked turns around or starts its loop again from where it is.

#### The boss: Gloamwing

From the Glowworm Rest bench: the Bat's Roost, fly up into the Echo Chasm, onto the perch at its left end and into the high doorway. Stepping off the entry ledge closes the gate behind you.
It fights in the air and mostly hovers high above you, so **Flight** is how you reach it (flaps + glide, and the ledges).
- Phase 1: **Swoop** (flashes, then dives in an arc through where you stand and pulls up low on the far side: jump it; afterwards it hangs low and tired, dull green: easy to hit from the ground), **Echo Orbs** (a fan of slow glowing orbs aimed at you; they fly through ledges, so hiding behind one does not help: jump or fly between them) and **Crystal Shriek** (flies up under the ceiling and shrieks; crystals shake loose and fall, a mark shows where).
- Phase 2 (half health, after a roar): faster, the swoop comes twice, more orbs, more crystals, and each crystal sends a short shockwave both ways along the floor where it shatters (jump them, or wait on a ledge).
- Touching it hurts.
- Beaten: the gate opens and the **Dusk Heart** appears on the high ledge (+1 max heart), and the **Bat Form** is upgraded. Saved; the boss does not come back.

Tuning is on the `Gloamwing` object: health on `AbsorbTarget` (56 = 28 hits), hover height, speeds, timings and counts on `GloamwingBoss` (each pair is phase 1 / phase 2). New pieces: `GloamwingBoss`, `BossOrb` (the orbs); the crystals reuse the Golem's `FallingShard`.

### Zone 3: Porcelain Quarry

East of the Dewfall Glade (where a new game starts), so it is seen early, but its cliff needs **Wall Jump**: it comes after the Grasshopper Grove.

**Dewfall Glade → Quarry Rim → Shard Slope → Bull's Pit → Kiln Rest → Shattered Gallery → Kiln Shaft (drop) → Cinder Rest → Porcelain Golem**, and back: **Kiln Shaft → Old Mine Tunnel → Lift Chimney → (lever) hatch up into the Kiln Rest**

| Room (scene) | What's there |
|---|---|
| Quarry Rim (`Shiftshape-QuarryRim`, 9, -5.5) | A porcelain cliff: wall-jump up between the hanging wall and the cliff face. On top, the Porcelain Quarry **map seller** (75 Shards) and a Dew Slug |
| Shard Slope (`Shiftshape-ShardSlope`, 39, -10) | Ledges stepping down over **porcelain spikes** (back to the entrance if you fall), a Mist Bat |
| Bull's Pit (`Shiftshape-BullsPit`, 71, -10) | The **Bull** (it flashes red, then charges: jump over it or onto a ledge). Steal **Armored Dash** from it, then dash through the **cracked wall** on the right |
| Kiln Rest (`Shiftshape-KilnRest`, 105, -10) | A **bench** behind the cracked wall. A sealed **hatch** in the floor (opened from below: the lift shortcut) |
| Shattered Gallery (`Shiftshape-ShatteredGallery`, 125, -10) | Two **cracked walls** under stone pillars (Dash through). A Shard Beetle, a Dew Slug, a Mist Bat. Over the crate stack, a gap in the ceiling too high to jump into |
| Gallery Loft (`Shiftshape-GalleryLoft`, 137.5, 2) | Above the Gallery's ceiling gap: a **Hidden Heart** |
| Kiln Shaft (`Shiftshape-KilnShaft`, 161, -40) | A deep drop with sparse ledges (no way back up here). A Mist Bat, a Shard Beetle at the bottom. High on the right wall, an **alcove** too far to jump or dash to from the top ledge |
| Shaft Alcove (`Shiftshape-ShaftAlcove`, 181, -13) | An **Essence Vessel** |
| Cinder Rest (`Shiftshape-CinderRest`, 181, -40) | **Bench**, right before the Golem |
| Golem Arena (`Shiftshape-GolemArena`, 197, -40) | The **Porcelain Golem** (see below) |
| Old Mine Tunnel (`Shiftshape-OldMineTunnel`, 114, -40) | From the bottom of the shaft back west, under the Gallery. A Dew Slug, a Shard Beetle. A **pitch-dark passage** in the ceiling |
| Lift Chimney (`Shiftshape-LiftChimney`, 104, -40) | A narrow shaft to wall-jump up. At the top a **lever** opens the hatch into the Kiln Rest: the shortcut. Once open, the hatch is also a quick drop from the Kiln Rest down to the tunnel and the boss |

The zone has its own map (`porcelain_quarry`), so it shows on the map separately from the Dew Fields.

Future locks:
1. **Flight**: the gap in the Shattered Gallery's ceiling, up to the Gallery Loft (Hidden Heart).
2. **Flight**: the alcove high in the Kiln Shaft (Essence Vessel).
3. **Light**: the pitch-dark passage in the Old Mine Tunnel's ceiling (a solid black block until Light exists).

The zone's own ability opens the way on: Dash breaks the Bull's Pit wall and the Gallery's two cracked walls.
**Shard Beetle**: an ordinary charger (a small copy of the Bull, no reward).

#### The boss: Porcelain Golem

Walking onto the arena floor closes the gate behind you and the Golem drops in.
- Phase 1: **Shard Rain** (fists up, then a slam: shards shake loose from the ceiling and fall, one over you; a mark on the floor shows where each lands), **Shoulder Charge** (flashes, then charges at the wall: jump over it or get on a ledge; crashing into the wall knocks a few shards loose and **stuns** it, dull green: hit it) and **Stomp** (a short hop, a shockwave both ways on landing).
- Phase 2 (half health, after a roar): a **porcelain shell** that blocks every hit (grey flash). It breaks when the Golem crashes into a wall, or when you hit its **back** with **Armored Dash** (from the front the shell holds and you get hurt); then the Golem is stunned and open. When the shell grows back it sends a shockwave both ways. Faster, heavier rain, two stomps.
- Touching it hurts, except when you dash into its back or into it while its shell is broken.
- Beaten: the gate opens and the **Porcelain Heart** appears (+1 max heart), and the **Beetle Form** is upgraded. Saved; the boss does not come back.

Tuning is on the `PorcelainGolem` object: health on `AbsorbTarget` (60 = 30 hits), timings, speeds and shard counts on `PorcelainGolemBoss` (each pair is phase 1 / phase 2).
Both bosses derive from `BossBase`, which is what `BossArena` drives, so a new boss only needs `BeginFight`, `HideForGood` and to call `RaiseDefeated`.

### Zone 2: Twilight Caves, the Bat's area

West of the top of the Mossy Well, so like the Canopy it needs **Wall Jump**. You steal **Flight** from the Dusk Bat, then fly out through the Roost's ceiling and take the shortcut back.

**Mossy Well (top) → Dusk Passage → Crystal Drop → Glowworm Rest → Bat's Roost → (Flight) Echo Chasm → shortcut into the Crystal Drop**

| Room (scene) | What's there |
|---|---|
| Dusk Passage (`Shiftshape-DuskPassage`, -178.5, 14.5) | The Twilight Caves **map seller** on a low ledge (50 Shards), a Dew Slug and a Mist Bat. A high shelf over a rock holds a **Hidden Heart** (too high to jump to, even from the rock) |
| Crystal Drop (`Shiftshape-CrystalDrop`, -198.5, -13.5) | A deep shaft: ledges zigzag down, and each step can be jumped back up. Two Mist Bats. Top left: a **sealed gate** (opened from the Echo Chasm). Bottom right: a **cracked wall** (Dash) in front of the Geode Nook |
| Glowworm Rest (`Shiftshape-GlowwormRest`, -218.5, -13.5) | **Bench**, right before the Roost |
| Bat's Roost (`Shiftshape-BatsRoost`, -254.5, -13.5) | The **Dusk Bat** (bigger, amber: the donor), circling low over the open floor. Hit it until it drops, then steal **Flight**. Ledges climb to a perch under a gap in the ceiling: fly up through it |
| Echo Chasm (`Shiftshape-EchoChasm`, -244.5, 8.5) | You come up through the floor hole. A wide chasm over **crystal spikes** with one thin rock in the middle: flap and glide across. On the far side, a **lever** opens the gate into the Crystal Drop (the shortcut back). Bottom left: a **pitch-dark tunnel**. High on the left wall, above a perch: the doorway to the **Gloamwing** |
| Gloam Vault (`Shiftshape-GloamVault`, -284.5, 8.5) | The zone boss's arena (see below) |
| Geode Nook (`Shiftshape-GeodeNook`, -178.5, -13.5) | Secret room behind the cracked wall: an **Essence Vessel** |

Future locks:
1. **Flight**: the Hidden Heart on the high shelf in the Dusk Passage (seen on the way in).
2. **Dash**: the cracked wall at the bottom of the Crystal Drop, hiding the Geode Nook.
3. **Light**: the pitch-dark tunnel in the Echo Chasm, the way on to the Firefly Marsh. For now it is a solid black block. It will open once Light exists.

The zone's own ability opens its way out (Roost ceiling → Echo Chasm), like Wall Jump does for the Dew Fields. Flight also opens the two Flight locks in the Dew Fields (the Meadow's mossy ledge and the Canopy's Essence Vessel).

### Scene setup notes

- Layers: `Ground` for level geometry and breakable walls, `Enemy` for enemies. Set the Ground/Enemy masks on the player and enemy components.
- Testing: right-click the `GameSession` component > **Delete Save** to start fresh.

## Status vs. the GDD

Done (prototype milestone): base movement, the steal loop, three abilities, three donor enemies, benches, save/load, a dash gate.

Done (Vertical Slice, combat): attacks in 4 directions, down-strike pogo, hit stop (0.05 s), enemy knockback, Essence and healing (3 Essence = 1 heart), the Grasshopper demonstrating Wall Jump, the wall kick.

Done (Vertical Slice, rooms): room-to-room transitions with fades, rooms that carry the player, camera and UI over, per-room camera limits, bench and death respawn across rooms, visited rooms saved.

Done (Vertical Slice, map): world map asset + rebuild tool, maps per zone, map screen with visited rooms, benches, position and stolen abilities.

Done (Vertical Slice, boss): the Dew Mantis with its own arena, two phases, gate, boss bar, heart reward, saved defeat.

Done (Alpha, start of zone 3): the Bull's area in the Porcelain Quarry (Dash donor, cracked walls in the Quarry and the Dew Fields).

Done (Vertical Slice, zone): Dew Fields rooms (Meadow, Mossy Well, Canopy Walk, Dew Hollow), three future locks, a one-way shortcut, a second bench, the Hidden Heart and an Essence Vessel.

Done (Vertical Slice, UI): HUD with hearts, Essence orbs and stolen abilities, prompts and messages, new-ability banner, pause menu with the controls list, title screen (Continue / New Game / Training Area / Settings / Quit), a Settings page (volumes, fullscreen, screen shake).

Done (Alpha, Shift Forms): Grasshopper, Bat and Beetle Forms paid with Essence, a form wheel, and boss upgrades.

Done (Alpha, economy): Shards dropped by enemies, a HUD counter, a map seller in each zone.

Done (Alpha, fast travel): rest at a bench to travel to any other bench you have rested at.

Done (Alpha, sound effects): every action, enemy move, boss attack and menu has a synthesized sound.

Done (Alpha, music): a looping track per zone, the boss fights and the title screen.

Done (Alpha, polish): hit sparks, death bursts, the Absorb stream, dust, Dash afterimages, debris, screen flashes, an iris room transition.

Done (Alpha, zone art): Dew Fields ground and background art. Twilight Caves art (ground, crystals, spikes, gate,
lever, breakable wall, stalactites, glowworms, background), and Dew Hollow blended into the caves. Porcelain Quarry
art (ground, shard spikes, hatches and gate, lever, cracked walls, pit props, embers, background). Object art for
hearts, Essence Vessels, benches, map sellers and map pieces, and for the bosses' shockwaves, orbs and falling shards.
Map sellers moved next to the benches.

Done (Alpha, font): the Jersey 10 pixel font for all text. Pixel art for the HUD's hearts and Essence orbs, and for the Shards (pickups and the HUD icon).

Not yet: art for the Firefly Marsh and Broken Sky, other things to buy, more bosses.

Jump: `jumpVelocity` 17 with `gravityScale` 4 reaches the GDD's 3.5 units at full hold (a tap is about 1.1).
The platform steps up to the Grasshopper's room are about 3 units high, so they are built around this value: lowering it locks the player out.
