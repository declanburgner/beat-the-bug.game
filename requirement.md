# Beat the Bug — Game Requirements

## 1. Overview

**Beat the Bug** is a first-person space warfare game. The player starts on a ruined planet overrun by an insectoid alien race, fights to reach a ship, escapes, and then explores a procedurally generated galaxy. On each world, the player can make allies or fight enemies.

| Item | Value |
|------|-------|
| Engine | Godot 4.6 (.NET build) |
| Language | C# (.NET 8+) |
| Perspective | First person (on foot and in the cockpit) |
| Genre | Action / exploration / space combat |
| Target platform | Windows PC (keyboard + mouse; controller support optional) |

## 2. Technical Requirements

- **TR-1** The project must use Godot 4.6 with C# scripting only. No GDScript, unless a plugin requires it.
- **TR-2** Code must be organized into namespaces and folders by feature, for example `Player`, `Enemies`, `Ship`, `StarMap`, `World`, `UI`, and `Core`.
- **TR-3** All procedural generation must be deterministic from a single **galaxy seed** (`ulong`). The same seed must always produce the same galaxy.
- **TR-4** Game state, including the seed, explored stars, ally/enemy status, player stats, and ship state, must be saved to and loaded from disk.
- **TR-5** Target performance is 60 FPS at 1080p on mid-range hardware.
- **TR-6** Input must be defined through the Godot Input Map so the player can rebind controls.

## 3. Player (On Foot)

- **PL-1** First-person camera with mouse look and WASD movement.
- **PL-2** The player can sprint, jump, crouch, and interact (`E`).
- **PL-3** The player has health. When health reaches 0, the player dies and respawns at the last checkpoint.
- **PL-4** The player **starts with a flamethrower**:
  - Short-range cone of fire that applies burn damage over time.
  - Uses fuel instead of bullets. Fuel can be refilled from pickups.
  - Can overheat if fired too long.
- **PL-4a** The player **collects new weapons** while exploring, including from loot, defeated enemies, allies, and points of interest on worlds.
  - Collected weapons are added to the player's inventory, and the player can switch between them.
  - Each weapon has its own ammo or fuel type, which may need reloading.
  - Weapon stats must be defined in data resources (`.tres`).
- **PL-4b** The player also has a melee attack.
- **PL-5** The HUD shows health, ammo, crosshair, and interaction prompts.

## 4. Enemies — The Bugs

The Bugs are an alien race that looks humanoid but is insectoid. They have **brown chitinous skin** and **green eyes** (non-emissive).

### 4.1 Whimps (Small)

- **EN-W1** Small, weak, and pathetic-looking.
- **EN-W2** They have **wings** and can fly or hover short distances.
- **EN-W3** They attack with **pinchers** at close range.
- **EN-W4** They have low health, appear in large numbers, and use swarm behavior.

### 4.2 Mid Bugs

- **EN-M1** Medium-sized humanoid bugs.
- **EN-M2** They have **axe-blade hands** for heavy melee attacks.
- **EN-M3** They **control their own molts**:
  - **Molts** are husks shed by a bug that act as controllable minions or obstacles.
  - A Mid Bug can **only control molts it shed itself**. It cannot control molts that belong to other bugs.
  - A Mid Bug can command its molts to attack or block the player.
  - **When the Mid Bug dies, all of its molts die with it.**
- **EN-M4** They have medium health and use flanking or charging behavior.

### 4.3 Large Bugs

- **EN-L1** Large, heavily armored bugs.
- **EN-L2** They have **axe hands** for melee attacks.
- **EN-L3** They have **poison spikes on the back**:
  - Spikes damage the player on contact or melee.
  - Spikes can be launched as a poison projectile that applies damage over time.
- **EN-L4** They can **shoot their own molts**, launching them as projectiles that become active enemies on impact.
- **EN-L5** They **control their own molts** like Mid Bugs, with a larger command radius:
  - A Large Bug can **only control molts it shed itself**, including molts it has shot.
  - **When the Large Bug dies, all of its molts die with it.**
- **EN-L6** They have high health and act as mini-bosses.

### 4.4 Shared Enemy Requirements

- **EN-1** All bug types use Godot `NavigationAgent3D` for pathfinding.
- **EN-2** AI states include Idle, Patrol, Alert, Chase, Attack, and Dead.
- **EN-3** Enemies must have hit reactions and death effects.
- **EN-4** Enemy stats, including health, damage, speed, and ranges, must be defined in data resources (`.tres`) and not hard-coded.

## 5. Level 1 — The Starting World

- **L1-1** The player starts on a **ruined landscape**: a destroyed settlement or city with rubble, craters, and broken structures. Level 1 has a **blue sky** and **no fog**.
- **L1-2** The level is **covered with bugs** of all three types, with Large Bugs used sparingly near the end.
- **L1-3** The player must navigate the level to reach a **ship**.
- **L1-4** The level must teach the core controls: movement, using the flamethrower, melee, and interaction.
- **L1-4a** The player should find at least one new weapon in Level 1 to introduce weapon collecting.
- **L1-5** The level has checkpoints along the route.
- **L1-6** When the player reaches the ship and interacts with it, the player enters the cockpit, takes off, and **flies away**. This opens the **Star Map**.

## 6. Ship

- **SH-1** The ship is flown from a **first-person cockpit view**.
- **SH-2** The ship has hull health. When the hull reaches 0, the game is over or the player reloads the last save.
- **SH-3** The ship has a **turret** that the player can fire during descent and flight.
- **SH-4** The ship has retractable **landing legs** that are deployed with a button.
- **SH-5** When landed, the player can exit the ship on foot and re-enter it later.

## 7. Star Map

- **SM-1** The Star Map shows a galaxy of stars whose positions are **generated from the galaxy seed**.
- **SM-2** Each star system has one or more worlds. Each world's properties, including name, biome, faction, threat level, and allies/enemies, are also generated from the seed.
- **SM-3** **Unexplored stars are unlabeled** and show no name or information.
- **SM-4** When the player visits a star, it becomes **explored** and shows its name and known information.
- **SM-5** The player selects a star to travel there, which triggers a travel transition.
- **SM-6** The Star Map shows the player's current location and explored or unexplored state.
- **SM-7** The map can be panned, zoomed, and rotated if it is 3D.

## 8. Landing Sequence

- **LD-1** When the player arrives at a world, the ship **enters the atmosphere** with re-entry visual effects such as heat glow and camera shake.
- **LD-2** The ship descends **cockpit-first** toward the ground in a nose-down dive, while the player steers.
- **LD-3** During descent, the player can **fire the turret** at ground and air enemies, such as flying Whimps and molts shot by Large Bugs.
- **LD-4** Near the ground, the player presses a **button to deploy the landing legs**.
  - The ship rotates and levels out for landing.
  - If the legs are not deployed before touchdown, the ship takes heavy damage or crashes.
- **LD-5** After landing, the player can exit and explore on foot.
- **LD-6** The player can return to the ship to take off and go back to the Star Map.

## 9. World Exploration

- **WX-1** Each world is generated from the galaxy seed and its star or world index. This includes terrain, points of interest, and enemy or ally placement.
- **WX-2** Worlds can contain:
  - Hostile bug nests or outposts
  - Friendly or neutral factions, such as survivors or other aliens
  - Resources and loot, such as ammo, fuel, health, **new weapons**, and ship upgrades
- **WX-3** The player can **make allies** by interacting with, completing a task for, or defending a faction.
- **WX-4** The player can **fight enemies**, including clearing bug outposts.
- **WX-5** The result on each world, such as allied, hostile, or cleared, is saved and shown on the Star Map.

## 10. Allies and Factions

- **AF-1** Each faction has a relationship state: Hostile, Neutral, or Allied.
- **AF-2** Allied factions can provide benefits, such as supplies, ship repairs, or reinforcements in combat.
- **AF-3** The Bugs are always hostile.

## 11. UI and Menus

- **UI-1** Main Menu: New Game (with an optional custom seed), Continue, Settings, and Quit.
- **UI-2** Pause Menu: Resume, Settings, Save, and Quit to Menu.
- **UI-3** Settings: graphics, audio volume, mouse sensitivity, and key bindings.
- **UI-4** On-foot HUD and cockpit HUD are separate. The cockpit HUD shows altitude, speed, hull, turret heat or ammo, and landing-leg status.

## 12. Audio and Visuals

- **AV-1** Bugs have distinct sounds for each type, such as Whimp wing buzzing, chittering, and attack cues.
- **AV-2** Bug eyes are bright green but **non-emissive** (they do not glow).
- **AV-3** Re-entry, turret, and landing-leg deployment have strong audio and visual feedback.

## 13. Milestones

1. **M1 — Prototype:** FPS controller, flamethrower, one Whimp enemy, and a gray-box level.
2. **M2 — Bugs:** All three bug types, including the molt system and poison spikes.
3. **M3 — Level 1:** Complete ruined-world level ending with ship takeoff.
4. **M4 — Star Map:** Seeded generation, explored and unexplored states, and travel.
5. **M5 — Landing:** Atmosphere entry, cockpit-first descent, turret, and landing legs.
6. **M6 — Exploration:** Procedural worlds, factions, and allies or enemies.
7. **M7 — Polish:** Save/load, menus, audio, VFX, and balancing.

## 14. Out of Scope (Initial Release)

- Multiplayer
- Third-person camera
- Free-flight space dogfighting outside of landing and descent
