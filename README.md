# Wright Flyer

> **Abandoned:** this mod is no longer maintained and will not get updates or fixes. The code stays here as is.

Build a 1903-style biplane from the blueprint book, fill its battery box and fly over the island, with a friend in the second seat. Fit a bigger battery box, a second motor and wheels as you find the parts, and jump out mid-air with a wingsuit.

![The flyer high over the coast, a mountain ridge on one side and the sea on the other](screenshots/1-over-the-coast.png)

Single player and multiplayer. Every player needs the mod. Works on dedicated servers: install it on the server and on every player. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Building it

Open the blueprint book: the flyer has its own page at the end. Place it like any other structure on flat, open ground with room to run, then fill it in:

| Material | Amount | Goes into |
|---|---|---|
| Cloth | 18 | the two wings, the elevator and the rudders |
| Sticks | 30 | the spars, the struts and the skids |
| Rope | 8 | the bracing wires |
| Planks | 4 | the seats and the propellers |
| Wire | 2 | the motor windings |
| Circuit board | 1 | the motor controller |
| Tech mesh | 1 | the motor body |

![The flyer's page in the blueprint book](screenshots/8-blueprint-page.png)

When the last piece goes in, the blueprint turns into a real flyer, ready to fly once it has a battery.

## Batteries

The flyer is electric. Walk up to the battery box and **add batteries** from your inventory. The first box holds 2; each battery lasts about two minutes per motor at full throttle, less with two motors running. The propellers slow and stop when the last one runs flat: the flyer becomes a glider, so keep some height for the way home.

## Flying

Walk up to a seat: the left one is the **pilot's**, the right one is for a **passenger**. A passenger can **take the controls** at any time the pilot's seat is free, even in the air.

| Key | What it does |
|---|---|
| Sprint / Crouch (hold) | Open / close the throttle. Crouch with the motor stopped works the brake on the ground |
| W / S | Nose down / up |
| A / D | Bank and turn |
| V | Switch between the view from behind and your own eyes |
| Jump | Jump out (or step off on the ground) |
| Interact | Take the controls (passenger, when the pilot's seat is free) |

The keys shown in the corner while you ride are the ones you have bound in the game's settings. The view key can be changed in the mod settings.

![The view from behind the flyer as it banks over the beach](screenshots/2-chase-view.png)

Open the throttle and let it run: on skids it takes about a hundred metres of beach to lift off, much less with wheels. Like the real thing it is slow, light and needs speed to stay up: pull the nose up too far and it stalls, bank too hard and it slips. The air thins out near **700 m**.

The view from behind leans into the turns with the wings; move the mouse to look around and it swings back behind on its own. From your own eyes you see the wings, the wires and the propeller turning.

![From the pilot's seat: the wing above, the bracing wires and the spinning propeller](screenshots/3-from-the-seat.png)

## Landing, crashes and repairs

Touch down slowly and level. A hard landing or flying into rocks and trees damages the frame; a damaged motor coughs and trails smoke, and a flyer at zero is wrecked and will not fly. **Repair** it with duct tape, each roll mends a quarter of its strength.

![The flyer on a beach after landing](screenshots/7-landed.png)

## Upgrades

Each upgrade is fitted on the flyer itself, from what you carry:

| Upgrade | Parts | What it does |
|---|---|---|
| Bigger battery box (1) | Wire 2, Duct tape 1 | Holds 4 batteries |
| Bigger battery box (2) | Circuit board 1, Wire 2 | Holds 6 batteries |
| Second motor | Circuit board 1, Wire 2, Tech mesh 1 | Twice the pull: shorter take-off, faster climb, batteries go twice as fast |
| Wheels | Sticks 6, Rope 2, Duct tape 2 | Rolls instead of sliding: short take-offs and long landings |

![The flyer with wheels and two motors on the beach](screenshots/5-upgraded.png)

## On the water

The flyer floats. It can taxi across the water at a walking pace, but it is too heavy to take off from it: get it back to a beach to fly again.

![Taxiing on the sea close to the shore](screenshots/6-on-the-water.png)

## Jumping out

With the [Wingsuit](https://sotf-mods.com/) mod and a wingsuit in your backpack, jumping out in the air opens the suit as soon as you are clear of the wings. Glide down, or catch up with the flyer and take a seat again: the suit folds as you sit.

![The flyer passing a snowy mountain](screenshots/4-mountain.png)

## Multiplayer

The pilot flies the flyer on their own machine, so it answers the keys at once; every other player sees it move smoothly. Batteries, damage, upgrades and who sits where are shared by everyone. If the pilot jumps out, the flyer glides on by itself and the passenger can take over. Flyers, their charge, damage and upgrades are saved with the world.

## Settings

In the mod settings:

- **Controls legend**: show the keys while you are in a seat (on by default). It also hides with the rest of the HUD.
- **View from behind**: sit down with the view from behind the flyer (on by default).
- **Invert pitch**: forward lifts the nose instead of lowering it.
- **View key**: the key that switches views (V by default).

## Commands

For testing, in the console (F1):

| Command | What it does |
|---|---|
| `flyer_spawn` | A charged flyer in front of you |
| `flyer_charge [batteries]` | Fill the nearest flyer's battery box |
| `flyer_upgrade [part]` | Fit upgrades to the nearest flyer for free: `rack`, `motor`, `wheels` or `all` (the default) |
| `flyer_hurt [hp]` | Damage the nearest flyer (25 by default) |
| `flyer_repair` | Repair the nearest flyer |
| `flyer_remove` | Remove the nearest flyer |
| `flyer_board [seat]` | Sit in the nearest flyer |
| `flyer_view` | Switch the view |
| `flyer_status` | Print every flyer's state to the log |
| `flyer_tune [name value]` | List the flight numbers, or change one live |

## Install

Copy the contents of the zip into the game folder, so that `Mods/WrightFlyer.dll` and `Mods/WrightFlyer/manifest.json` end up in the game's `Mods` folder.

## Building

`dotnet build -c Release`. The project expects the game in the default Steam folder; pass `-p:GameDir=...` if yours is elsewhere. The release zip is written to `ReleaseBuild/`.

## License

MIT
