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
| Place / pick up turret | Q (aim at nearby level ground / your turret) |
| Switch weapon | 1-7, mouse wheel |
| Select health melons | 8 (or mouse wheel when carrying melons) |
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
5. **Home ship**: a permanently labeled, selectable blue ship on the star map, separate from the 25 worlds. Choose **Dock at home ship** from its panel (or use the **Home ship (safe haven)** button from any destination panel). Its interior has no live bugs or spawners. Talk to merchants and open room doors with **E**. Continue resumes aboard the home ship in the hangar.

### Home-ship rooms

- **Hangar:** your arrival room, parked ship, travelling troops, mechanic and star-map exit terminal.
- **Hall:** connects the hangar to the other rooms. Going forward from the hangar, the **weapons testing room** is the first door on the right, the **cafeteria** is the second door on the right, and the **cockpit / planning room** is straight ahead.
- **Merch store:** through the door on the hall's **left**. A merchant sells the **squirrel balloon for 100 score** and **White Bunny, Foxy and Chameleon pets for 250 score each**. You have **separate saved slots: one held cosmetic and one pet**. Buying a new pet replaces only your previous pet, not your balloon; buying a balloon does not replace your pet. Your balloon is held low on screen in your **left hand only while aboard the home ship**. It hides during missions and battles and automatically reappears when you return home. Weapons and food switch independently in your **right hand** using their normal keys or the mouse wheel. No cosmetic selection key is needed. The balloon is a glossy brown squirrel with ears, buck teeth and a large curled tail, held by a short string, with no collision, damage, healing, buffs or other gameplay effects. Existing ship-balloon purchases become squirrel balloons at no extra cost.
- **Weapons testing room:** ammo merchant, marked firing lane and a straw Whimp dummy. Weapons work only in this room. The dummy takes direct and damage-over-time hits, reports damage, and resets two seconds after defeat. It never attacks or awards score; firing still consumes normal ammunition.
- **Cafeteria:** tables and **Chef Skippy**, a squirrel in a white chef's hat with his name tag just above him, selling the former melon merchant's healing items at unchanged prices. A squirrel balloon is hidden under a table as a decoration, not a collectible.
- **Cockpit / planning room:** planning table, star-map console and troop recruiter.

Only the current room is loaded. Using a door frees the previous room's geometry, lights, NPCs, dummy, projectiles and effects before creating the destination room. The player, inventory, HUD and purchases persist between rooms; troops wait in the hangar.

Pets are passive, immortal cosmetic companions with effectively infinite health: they cannot take damage, attack, attract enemies, block shots or push units. They follow you on foot at home and during missions and battles, travel between home rooms, and catch up after teleports or respawns. Pets keep at least **5 feet** of horizontal clearance from their owner: they avoid moving into that area and back away if you approach them. At home they stay ahead and slightly to your left, rather than hiding behind the camera; look toward the floor to see them. During missions they follow behind as before. Unlike the balloon, pets do not hide during combat. Only one pet follows at a time; replaced pets are not kept in a collection. Older saves start without a pet.

## Home-ship merchants and health melons

| Purchase | Score |
| --- | --- |
| 100 fuel | 100 |
| 30 cells | 100 |
| 12 scattergun shells | 100 |
| 10 spikes | 100 |
| 2 rockets | 100 |
| Repair 50% of maximum ship hull (capped at full hull) | 500 |
| 10 health melons | 250 |
| Hire one human survivor troop | 1000 |
| Deployable pulse turret | 500 |
| White Bunny pet | 250 |
| Foxy pet | 250 |
| Chameleon pet | 250 |

Purchases save immediately. Insufficient score, insufficient space for a full ammo pack, or an already fully repaired ship costs nothing and displays an explanation.

The ammo merchant sells deployable turrets for **500 score each**; unused turrets are saved, and you may buy and place multiple. On a mission, aim at nearby unobstructed level ground and press **Q** to place one. Aim at your own nearby active, unoccupied turret and press **Q** to pick it up again, even if your inventory is empty. It returns to your saved inventory with its remaining health; recovered turrets are deployed before unused purchases, most recently recovered first. Enemy and destroyed turrets cannot be picked up. Deployed turrets left behind last only for the current mission and are not refunded on leaving or reloading. Each turret starts with **100 health**, automatically fires a **14-damage pulse every 2 seconds** at nearby bugs, spawners or enemy turrets, and does not consume your ammunition. Press **E** on a deployed turret to control it: aim with the mouse, fire with left click (one-second cooldown), and press **E** again to return to the player. A destroyed controlled turret returns control automatically.

Each planetary outpost has a **50% chance of one enemy turret**. It has **100 health** and fires a poison spike every **4 seconds** at nearby targets; it must be destroyed to clear its outpost. Destroyed outpost turrets stay destroyed on revisits.

Select **health melons with 8**; they look like red apples with stems and leaves. **Left-click** consumes one to heal yourself by 10; aim at a nearby injured unit and press **E** to consume one and heal it by 10. Healing is capped at maximum health; dead or fully healthy units consume nothing. Melons are saved and carried between missions. Switching back to 1-7 returns to a weapon.

Units have no overhead health bars. Aim at a nearby living unit without the healing item equipped and press **E** to hear its current and maximum health. Normal conversations and merchant trading still work on that same press. Merchants are located in their respective home-ship rooms.

Hired troops join your squad immediately, appear when you next enter the hangar, and travel with you to later missions. Hiring is saved, does not grant a species alliance, and costs nothing if you lack 1000 score or your squad has reached the existing 12-troop deployment limit.

Pulse rifle and spike launcher shots have clearly visible, glowing tracers: 0.08 metres wide, lasting 0.15 seconds and 0.22 seconds respectively. Shot damage, accuracy, poison, ammunition use and instant hit detection are unchanged.

Each scattergun blast shows a **semi-transparent, emissive yellow cone for 0.5 seconds**, starting at the barrel. It replaces the random pellets and hits every hostile enemy inside the cone once, instantly; walls block damage, and allies and neutral units are unharmed. The range dummy also takes cone damage. The cone is **four times wider** than the original 6-degree half-angle cone at the same forward distance, for both visuals and damage, and now reaches **60 feet** with 10-foot damage bands:

| Distance | Damage per enemy |
| --- | --- |
| Up to 10 feet | 100 |
| Over 10, up to 20 feet | 50 |
| Over 20, up to 30 feet | 25 |
| Over 30, up to 40 feet | 12 |
| Over 40, up to 50 feet | 6 |
| Over 50, up to 60 feet | 3 |
| Beyond 60 feet | 0 |

These are continuous bands with no gaps between whole-foot values. The scattergun still uses one shell per click, holds six shells, reloads in 2.2 seconds and fires at most 1.3 times per second.

The player jumps three times the original height, with unchanged gravity. Allied ship thrusters glow blue regardless of faction colors.

Non-bug factions are Human Survivors, Mantari Traders and **Squirrels**; scavenger clans have been removed. Squirrels are small, fast, bushy-tailed allies that zigzag and strafe opponents, roaring and biting at close range rather than shooting. Their bites deal 36 damage. Their spacecraft have orange hulls with blue thrusters.

The squirrel leader says: "these bug have stolen are nuts. help as get them back!" Find a **pile of stolen nuts** in one of that world's bug outposts, collect it, then return to the leader and choose **Return the nuts**. Clearing outposts alone does not grant their alliance. Quest collection/return progress is saved. Once the nuts are returned, the squirrel species becomes allied and its remaining fighters join you; other squirrel worlds then trust and recruit automatically, like other allied species.

Existing saves retain their player equipment and other alliances; removed scavenger troops/alliances are discarded rather than converted into a free squirrel alliance. The smaller galaxy is regenerated from the seed, and locations outside its new bounds return to the star map.

Mid and Large bugs control only their own molts, with a hard limit of three living molts per bug (including launched molts). When a master dies, its molts die with it.

Collect bazookas, laser cutlasses and flame flamberges from generated world weapon caches alongside the existing weapons:

- **Bazooka (5):** launches visible rockets at 45 m/s, up to 150 metres. Direct hits deal 400 damage; explosions damage nearby targets within 5 metres with distance falloff. Ground impacts create persistent craters **5 feet wide** (1.524-metre diameter, 0.762-metre radius). Holds one rocket, with a 2.5-second reload; supply crates and allies replenish rockets.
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

Whenever a tower rolls a Whimp, it independently has a **50% chance to spawn a ranged Whimp** instead. These look like normal flying Whimps holding spike launchers, with the same 22 health and 5-score reward, and count toward the same tower cap. They stop within 18 metres with line of sight and shoot one spike from the launcher every **3 seconds** instead of biting. Spikes travel at 20 metres/second, can be shot down, deal **3.75 impact damage**, and apply slow poison: **1 damage/second for 4 seconds**. Normal Whimps and Large Bug poison are unchanged.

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

During planetary descent, your ship cannon reaches 3,000 metres and damages enemy bugs and towers on direct hits. It no longer creates craters or damages the terrain. Existing craters and bazooka terrain deformation remain; space-battle cannon range and damage are unchanged.

Inside a boarded ship, destroy its spawners and remaining bug crew and interact with the reactor at the far end to destabilize the ship. An emergency teleport returns you to your cockpit after two seconds. The terminal near the entrance lets you withdraw without destroying the ship. Ship damage, destroyed ships and defeated crews persist in saves; Continue resumes space battles or boarding.
