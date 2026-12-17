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
| Switch weapon | 1-4, mouse wheel |
| Deploy landing legs | G |
| Pause | Esc |

## Game flow

1. **The Ashen World**: you start with a flamethrower. Fight through the ruins past Whimps, Mid bugs and a Large bug, then board your ship. Checkpoints save automatically.
2. **Star map**: a 3D galaxy of 50 worlds generated from the seed. 25 are occupied by bugs and marked with red rings. Unexplored worlds have no labels. Right-drag rotates the view, WASD pans (Space/Ctrl move up and down), and the mouse wheel zooms. Travel to a world to chart it, then land.
3. **Landing**: the ship dives cockpit-first. Steer with WASD and use the turret on bugs that come after you. Press **G** to deploy the landing legs before you touch down, or the ship crash-lands and takes hull damage.
4. **Worlds**:
   - Clear bug outposts, loot crates and collect new weapons.
   - Talk to faction leaders to make allies. Allies repair your ship and resupply you.
   - You only need to ally with a species once. That world's remaining fighters join your squad. Every other world of that species trusts you as soon as you land, and its fighters join you too.
   - Your squad flies with you in escort fighters: in formation as you dive to land, set down around your ship, then fight beside you on foot. They also appear behind your ship on the star map. Squad members who die are lost.
   - Attacking a faction makes that world hostile.
   - Return to your ship to leave.

Mid and Large bugs control only their own molts. When a master dies, its molts die with it.

Bug outposts spawn twice their original number of each bug type. All bugs, including molts, deal 1.5 times their original damage, including projectiles and poison.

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

Inside a boarded ship, defeat its bug crew and interact with the reactor at the far end to destabilize the ship. An emergency teleport returns you to your cockpit after two seconds. The terminal near the entrance lets you withdraw without destroying the ship. Ship damage, destroyed ships and defeated crews persist in saves; Continue resumes space battles or boarding.
