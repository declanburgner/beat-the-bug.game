# Beat the Bug

A first-person space warfare prototype for **Godot 4.6 (.NET / C#)**. See [requirement.md](requirement.md) for the full design.

## Running

1. Install the **.NET edition** of Godot 4.6 and the .NET 8 SDK.
2. Open `project.godot` in Godot.
3. Click **Build** (hammer icon), then **Play** (F5).

You can also compile from the command line with `dotnet build`.

All art, audio and levels are generated in code with placeholder primitives. There are no imported assets.

## Controls (rebindable in Settings)

| Action | Default |
| --- | --- |
| Move | W A S D |
| Look / aim | Mouse |
| Fire | Left mouse |
| Jump / Sprint / Crouch | Space / Shift / Ctrl |
| Interact | E |
| Reload | R |
| Melee | V |
| Switch weapon | 1-7, mouse wheel |
| Deploy landing legs | G |
| Pause | Esc |

## Game flow

1. **The Ashen World**: you start with a flamethrower. Fight through the ruins past Whimps, Mid bugs and a Large bug, then board your ship. Checkpoints save automatically.
2. **Star map**: a 3D galaxy of 25 worlds generated from the seed. Exactly 12 are occupied by bugs and marked with red rings. Unexplored worlds have no labels. Right-drag rotates the view, WASD pans (Space/Ctrl move up and down), and the mouse wheel zooms. Travel to a world to chart it, then land.
3. **Landing**: the ship dives cockpit-first. Steer with WASD and use the turret on bugs that come after you. Press **G** to deploy the landing legs before you touch down, or the ship crash-lands and takes hull damage.
4. **Worlds**:
   - Destroy bug spawners and their defenders to clear outposts. Each outpost has one large supply crate that fully restores health and ammunition and cures poison; weapon caches remain separate.
   - Talk to faction leaders to make allies. Allies repair your ship and resupply you.
   - You only need to ally with a species once. That world's remaining fighters join your squad. Every other world of that species trusts you as soon as you land, and its fighters join you too.
   - Your squad flies with you in escort fighters: in formation as you dive to land, set down around your ship, then fight beside you on foot. They also appear behind your ship on the star map. Squad members who die are lost.
   - Attacking a faction makes that world hostile.
   - Return to your ship to leave.

The player jumps three times the original height, with unchanged gravity. Allied ship thrusters glow blue regardless of faction colors.

Non-bug factions are Human Survivors, Mantari Traders and **Squirrels**; scavenger clans have been removed. Squirrels are small, fast, bushy-tailed allies that zigzag and strafe opponents, roaring and biting at close range rather than shooting. Their bites deal 36 damage. Their spacecraft have orange hulls with blue thrusters.

The squirrel leader says: "these bug have stolen are nuts. help as get them back!" Find a **pile of stolen nuts** in one of that world's bug outposts, collect it, then return to the leader and choose **Return the nuts**. Clearing outposts alone does not grant their alliance. Quest collection/return progress is saved. Once the nuts are returned, the squirrel species becomes allied and its remaining fighters join you; other squirrel worlds then trust and recruit automatically, like other allied species.

Existing saves retain their player equipment and other alliances; removed scavenger troops/alliances are discarded rather than converted into a free squirrel alliance. The smaller galaxy is regenerated from the seed, and locations outside its new bounds return to the star map.

Mid and Large bugs control only their own molts, with a hard limit of three living molts per bug (including launched molts). When a master dies, its molts die with it.

Collect bazookas, laser cutlasses and flame flamberges from generated world weapon caches alongside the existing weapons:

- **Bazooka (5):** launches visible rockets at 45 m/s, up to 150 metres. Direct hits deal 400 damage; explosions damage nearby targets within 5 metres with distance falloff. Ground impacts use the same crater-producing explosion effect, sound and terrain deformation as the ship turret, retaining persistent craters **5 feet wide** (1.524-metre diameter, 0.762-metre radius). Holds one rocket, with a 2.5-second reload; supply crates and allies replenish rockets.
- **Laser Cutlass (6):** left-click to swing a glowing blade, dealing 50 melee damage within 3 metres. Each swing has a **0.5-second cooldown**, uses no ammunition, and cannot hit through walls. The melee key also swings the blade while equipped.
- **Flame Flamberge (7):** left-click to jab forward with a wavy, glowing scarlet blade and crimson hilt. Hits deal approximately 33.33 melee damage within 3 metres and ignite surviving enemies for **0.5 seconds** at approximately 6.67 damage/second. Uses no ammo, has a 0.5-second cooldown, and cannot hit through walls. The melee key also jabs while equipped; repeated hits refresh the burn.

Player melee damage is one-third of its original value, including the flamberge's burn damage and the basic melee attack (approximately 11.67 damage). Ranged weapons and bug melee damage are unchanged.

## Achievements

- **Oh, you want smore!?!** - "roast your first enemy". Kill an enemy with direct fire damage or a burn from the flamethrower/flame flamberge. Unlocks once per saved game, displays an on-screen notification, and saves immediately. The pause menu shows its locked/unlocked status. Killing a burning enemy with a non-fire attack, or killing a molt's master and causing its molts to collapse, does not count as roasting that enemy.

Reinforcements in the ruins, planetary outposts and boarded ships come from large, stationary, destructible spawner towers, not walking bugs:

| Tower | Health | Spawn interval | Whimp | Mid | Large | Score |
| --- | --- | --- | --- | --- | --- | --- |
| Level 1 (yellow) | 50 | 5 seconds | 75% | 25% | 0% | 30 |
| Level 2 (green) | 100 | 2 seconds | 54% | 45% | 1% | 45 |
| Level 3 (red) | 150 | 1 second | 15% | 75% | 10% | 60 |

The opening level starts with two yellow towers and one green tower; checkpoints skip earlier sections as before. Planetary threats 1-2 use yellow, threat 3 uses green, and threats 4-5 use red. Warships use yellow towers, factory ships green, and habitation ships red.

Towers attempt to spawn while an opponent is nearby. Each tower supports at most five living bugs, including its spawned bugs' molts, and at most **one living Large Bug**. A Large Bug roll is skipped if that tower's previous Large Bug is still alive; other rolls are unchanged. Towers replace losses until destroyed. Preplaced bosses still start on the map and retain their own molts. Destroying a tower does not kill its surviving brood; finish them to clear the encounter. All bugs, including molts, deal 1.5 times their original damage, including projectiles and poison.

## Score and respawning

Score appears on the on-foot HUD and is saved with your progress. Defeating a Whimp awards **5**, a Mid Bug **15**, a Mid Bug's molt **2.5**, and a Large Bug **25**. Destroying yellow, green and red towers awards **30**, **45** and **60** respectively. Allied kills also count; molts collapsing when their master dies and Large Bugs' molts award no score.

Each on-foot respawn costs **50 score**, deducted when you die. At exactly 50 you can respawn with zero remaining; dying with less than 50 ends the run and disables Continue for that save. Start a new game to try again. Older saves start with zero score.

After building, run the focused gameplay checks with the Godot .NET executable: `godot --headless --path . res://Tests/GameplayChecks.tscn`. These checks do not read or write your save.

Allied troops have a 50% chance to miss each shot and fire half as often (1.6-2.8 seconds between shots). Hostile faction fighters retain their original accuracy and firing rate.

## Enemy ships

Enemy ships increase in strength and size, and decrease in frequency, in this order:

| Class | Ships per galaxy | Boardable |
| --- | --- | --- |
| Battleship | 80 | No |
| Gunship | 40 | No |
| Warship | 20 | Yes |
| Factory ship | 10 | Yes |
| Habitation ship | 5 | Yes |

The galaxy has 155 enemy ships (five times the original fleet), including 35 large ships visible on the map. Each warship has 3-6 battleship escorts and 1-2 gunship escorts, drawn from this fleet rather than spawned as extra ships. All enemy ships patrol during space battles; escorts follow their warship and patrol independently if it is destroyed.

Factory and habitation ships now have another tenfold hull increase: 9,600 and 24,000 respectively. Factory ships retain half normal capital-ship speed (12 m/s), twice the crew (16 bugs), and twice the interior floor area. Habitation ships retain quarter speed (6 m/s), five times the crew (50 bugs), and five times the interior floor area. Larger interiors extend the deck length without scaling the player or enemies. Normal capital ships fly at 24 m/s, and battleships/gunships at 36 m/s. Existing ship IDs and saved damage proportions are preserved.

Battleships and gunships weave horizontally and vertically while patrolling or escorting. Their flight direction follows their heading, with turns capped at 72 degrees per second (one-fifth of the standard 360-degree turn rate), rather than instantly snapping to a new direction.

Allied escort fighters automatically shoot nearby enemy ships in space battles and select new targets when enemies are destroyed. They retain the allies' 50% miss chance and 1.6-2.8-second firing interval; their shots cannot damage your ship. Map and atmospheric escorts remain non-combat formations.

The largest three classes have visible, selectable ship models on the star map, even near uncharted worlds. Select one and choose **Teleport to battle** to arrive nearby in your ship, not inside the enemy. Explored worlds also list battles with nearby ships, including the two smaller classes.

In space battles, use the mouse to steer, WASD to fly, Space/Ctrl to rise/dive, Shift to boost, and Fire to use the turret. Approach within 90 metres of a large ship and press **Interact (E)** to board. Small ships cannot be boarded. Press **Reload (R)** to return to the star map.

Enemy ship lasers fire straight forward along the ship's heading, not toward the player. Ships only fire when the player is within 500 metres and within 10 degrees of their nose; the forward laser must actually intersect your ship to deal damage.

During planetary descent, your turret lasers reach 3,000 metres so you can bombard the ground from entry altitude. Terrain hits explode and excavate a crater within a 15-foot (4.572-metre) radius. The visible terrain, ground height and collision update together, and craters persist in that world's save data. Space-battle turret range and non-terrain impacts are unchanged.

Inside a boarded ship, destroy its spawners and remaining bug crew and interact with the reactor at the far end to destabilize the ship. An emergency teleport returns you to your cockpit after two seconds. The terminal near the entrance lets you withdraw without destroying the ship. Ship damage, destroyed ships and defeated crews persist in saves; Continue resumes space battles or boarding.
