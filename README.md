# OCB Electricity Push Button Circuits - 7 Days to Die (V3.4) Addon

This mod is not EAC compatible, so you need to turn EAC off!  
Otherwise it should work on linux and also via vortex mod manager.  
Should also work for multiplayer, but hasn't been tested that well yet.

This Mod adds a new block supporting multi-way switching Buttons,
those you often find in hallways, staircases or in living rooms.
Each button in line basically actuates the root button when
pushed. These work similar like regular trigger groups, but
only the root item is actually actuated. These also contribute
to regular trigger groups. You can mix these with other triggers.
Use power relays to break into multiple independent groups.

There is a special mode if you set the power duration to `always`,
or `triggered`, as that option will be auto converted to `always`.
In this mode every push on any button will toggle the root trigger.
This way you can turn lights on and off at any button. You also don't
need to put them in sequence, all belong to the same root trigger.

![Simple Setup](Screens/in-game-simple-setup.jpg)

[![GitHub CI Compile Status][3]][2]

### Download and Install

End-Users are encouraged to download my mods from [NexusMods][4].  
Every download there helps me to buy stuff for mod development.

Otherwise please use one of the [official releases][1] here.  
Only clone or download the repo if you know what you do!

## Save compatibility

New saves use a corrected button record format; back up your world before updating
and do not downgrade after saving. Some older saves with mixed button settings
may already contain ambiguous records that cannot be reliably recovered. Timers
pause while the world is offline and resume with their saved remaining time.

## Changelog

### Version 1.0.0

- Enforce wire-tool connection limits on multiplayer servers
- Resume saved button timers when their circuits start updating
- Keep push button wiring compatible with Electricity Overhaul
- Preserve remaining button timers when saving and reloading
- Validate multiplayer wiring involving push buttons on the server
- Allow circuit options through a downstream button when the root is unloaded
- Keep downstream indicators updated when their root is unloaded
- Enforce button options locks for multiplayer clients
- Preserve rapid presses of timed push buttons
- Keep delayed, always-on buttons active after their delay
- Cancel pending timed button activation when power is lost
- Keep button indicators synchronized across the circuit
- Prevent unpowered triggers from activating when switched on
- Validate multiplayer push button presses on the server
- Reset latched push button circuits correctly
- Fix alignment of saved push button records
- Avoid refreshing trigger durations when triggers are cleared
- Update compatibility for 7 Days to Die V3.4

### Version 0.9.1

- Update for 7D2D V2.3 (b9)

### Version 0.9.0

- Update compatibility for 7D2D V2.1 stable

### Version 0.8.1

- Refactor code for better Multi-Player compatibility
- Added first Darkness Falls A21 compatibility

### Version 0.8.0

- Update compatibility for 7D2D A21.0(b324)
- Adds Improved 3D model for push button

### Version 0.6.0

- Introducing compatibility for Undead Legacy (experimental)  
  Rename this mod to e.g `ZElectricityPushButton` to load after UL
- Adds (lootable) Push Button Blueprint item
- Push Button is craftable at workstation T2
- ULM Recipes are not set in stone yet ;-)

### Version 0.5.1

- Added localization fix
- Completed German translation

### Version 0.5.0

- A few minor code refactorings and cleanups
- Copied bugfix from ElectricityWorkarounds

### Version 0.4.0

- Refactor for A20 compatibility

## Compatibility

Developed initially for version a20(b218), updated through V3.4.

[1]: https://github.com/OCB7D2D/ElectricityButtonsPush/releases
[2]: https://github.com/OCB7D2D/ElectricityButtonsPush/actions/workflows/ci.yml
[3]: https://github.com/OCB7D2D/ElectricityButtonsPush/actions/workflows/ci.yml/badge.svg
[4]: https://www.nexusmods.com/7daystodie/mods/1741