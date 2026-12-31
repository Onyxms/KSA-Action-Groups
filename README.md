# Action Groups

Number keys that work the parts you choose, and an abort key, for Kitten Space Agency.

| Key | What it does |
| --- | --- |
| 1 to 9 and 0 | Work the parts in that group, in flight |
| Backspace | Abort, in flight |
| Ctrl+G | Open or close the Action Groups page |

- In the vehicle editor, click ACTION GROUPS in the staging list on the right. Ctrl+G or Mods > QoLity opens it too, also in flight, if you want to change something after launch. Tick what each key should do. Point at a row to see the part light up on your vehicle.
- Groups can switch engines, thrusters and lights on and off, deploy and retract solar panels and landing legs, decouple, open parachutes and cut them.
- An engine that a group switches on starts burning once the ignition is on (Z), the same as with staging. Abort turns the ignition on by itself.
- Ctrl also lowers the throttle in this game, so Ctrl+G in flight takes it down a little. Opening it from the Mods menu does not.
- Parts placed in symmetry share one row.
- Groups are saved with your vehicles and your games, and stay through undo, launching and quickloading.
- A key with nothing in its group does nothing.
- The vehicle must be under control, so it needs a crew or a working probe core.

## Setting up an abort

Abort flips each engine by itself: engines that run are stopped, and engines that are off are started. So for a capsule with an escape tower, tick under Abort:

1. the main engines that would be running,
2. the decoupler under the capsule,
3. the engine of the escape tower, but not its decoupler.

Do not forget the main engines, or your own rocket will chase the capsule.

## The QoLity menu

This is one of the seven QoLity mods (QoL is for quality of life). They share one menu, **Mods > QoLity**, with a page for each one you have. Every mod works on its own too: the menu then shows only that one.

## Install

1. You need the StarMap mod loader.
2. Put the `ActionGroups` folder in `Documents\My Games\Kitten Space Agency\mods`.
3. Start the game through StarMap. When it says it found a new mod called ActionGroups, click Enable.

Made for KSA 2026.12.16.6121 and StarMap 0.5.4.

## Building

Set `KSA_DIR` to your Kitten Space Agency folder (the one with KSA.dll), then in `Code`:

```
dotnet build -c Release
```
