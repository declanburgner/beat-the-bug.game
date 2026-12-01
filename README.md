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
   - Talk to faction leaders to make allies. Allies repair your ship, resupply you and send fighters with you.
   - Attacking a faction makes it hostile.
   - Return to your ship to leave.

Mid and Large bugs control only their own molts. When a master dies, its molts die with it.
