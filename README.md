# Modomium

Modomium is a client-side mod for Valheim (BepInEx 5 and Harmony) that removes small chores and adds comfort: crafting, building and refuelling straight from nearby chests, tidier chests and inventory, more hotbar and utility slots, a first-person view, faster portals, a shared night skip, menu shortcuts, and more. Every feature has its own section in the config file and can be turned off on its own, most of them from an in-game settings window.

**Unofficial mod.** Modomium is not affiliated with or endorsed by Iron Gate or Coffee Stain.

## Features

All features are on by default, except where noted. Each one names its section of the config file, in brackets; the tooltips of the settings window describe every option.

### Crafting

- **Craft from chests** `[CraftFromChests]`: crafting, upgrading and building with the hammer take ingredients from the chests, carts and ships within 50 m (`Range`, up to 150; chests beyond roughly 64 to 128 m are never used), nearest chest first, then the inventory (`ChestsFirst`; Ctrl + click on Craft or when placing a piece reverses the order once). Pressing E also refuels fires (torches, lamps, braziers, smelters, etc.) and loads single-input stations (charcoal kiln, spinning wheel, Eitr refinery, windmill, etc.) from chests. Each ingredient shows the total available. Private chests of other players, chests under someone else's ward, chests that someone has open, treasure chests of the world and Obliterators are left alone. Smelter and blast furnace ore is not taken from chests.
- **Flying ingredients** `[ItemFlight]`: items taken from chests fly to the station, the piece being built or you, with a short fire trail. Purely visual. Other players who have the mod see your flights too (`ShowOthers`).
- **Recipe sorting** `[FoodRecipeSort]`: the cauldron and the food preparation table list dishes by main stat (health, stamina, Eitr), then by food value; craftable recipes stay on top. A raw dish counts as its cooked version.
- **Food markers** `[FoodMarker]`: a coloured dot before each dish name: red for health, yellow for stamina, blue for Eitr, several dots for a mixed dish.
- **Keyboard recipe navigation** `[RecipeKeyboardNav]`: the up and down arrow keys change the selected recipe at any station.
- **Stat changes on upgrade** `[UpgradeDiff]`: in the Upgrade tab, each value that changes (armour, durability, damage, block, etc.) shows the difference with your current item, in green or red.
- **Dark preparation table** `[DarkPrepTable]`: the food preparation table is drawn in dark wood. Only visible to you.

### Inventory

- **Fill chests from the top** `[ChestFill]`: items put in a chest (Ctrl + click, Place stacks, etc.) fill it from the top left instead of the bottom. `PlayerInventory` does the same in your inventory for the items the game puts at the bottom (materials, food, armour, etc.). `GroupStacks` places a new stack next to the stacks of the same item.
- **Quick stash** `[QuickStash]`: with the inventory open and no chest open, Ctrl + click on an item stores it in the nearest chest that already holds some, within the Craft from chests range; what does not fit goes to the next one. If the game has not handed you that chest yet (another player has just used it, you have just arrived), the item waits in its slot, dimmed, and leaves by itself within 15 seconds; Ctrl + click again cancels.
- **Manual chests** `[ManualChest]`: the chest panel's "Place stacks" button becomes an "Auto chest: yes / no" switch, stored on the chest. A manual chest is skipped by quick stash and by crafting and refuelling from chests. Holding E with a chest open places stacks; a short press closes the chest as usual.
- **Stacks with the mouse** `[StackDrag]`: Alt + click takes one item from a stack. With a stack in hand, Ctrl + click places one item, and dragging with the button held places one item in each empty slot passed over. Double-clicking a stack gathers the other stacks of the same item into it.
- **Hotbar slots 9 and 0** `[HotbarSlots]`: two inventory slots (by default the first two of the second row) are used with the 9 and 0 keys and shown at the end of the hotbar. With the inventory open, hover over a slot and press 9 or 0 to pick another one. The inventory itself is not changed.
- **Several utility items** `[UtilitySlots]`: up to 3 utility items (`MaxItems`) are worn at once, such as Megingjord, the Wishbone and the Wisplight, and their effects add up. Equipping one more removes the one worn the longest. Only the last one equipped shows on the character.
- **Auto-pickup filter** `[PickupFilter]`: pressing the auto-pickup key (V) while hovering over an item in the inventory or a chest, or while aiming at an item on the ground, stops that kind of item from being picked up automatically; press again to allow it. Excluded items are marked with a small red sign. Each character has its own list. Keyboard only.

### World

- **Map discovery radius** `[MapExplore]`: the map is revealed 3 times further on foot (`LandFactor`) and 5 times further aboard a ship (`BoatFactor`).
- **Minimap size** `[MinimapSize]`: Shift + the map zoom keys resize the minimap, from 50 % to 300 %, keeping the same detail. The size is remembered. The minimap also zooms in two steps further than in the game (`MinZoom`).
- **Map zoom to cursor** `[MapZoomToCursor]`: the large map zooms towards the point under the mouse cursor.
- **Fast portals** `[FastPortal]`: a teleport ends as soon as the arrival area is loaded, instead of the game's fixed 8 s wait, with shorter fades (`FadeSeconds`).
- **Portal activation range** `[PortalRange]`: portals light up and hum when a player is within 2 m (`ActivationRange`; 5 m in the game).
- **Sleep when half are in bed** `[SharedSleep]`: the night passes as soon as half of the connected players, rounded up, are asleep in a bed. Awake players who have the mod watch the night go by without being put to sleep; an awake player without the mod holds the night back, as in the game. A message shows who is in bed.
- **Slopes without sliding** `[SlopeWalk]`: no more sliding on slopes up to 60° (`MaxAngle`; the game slides from 38°), replaced by a slowdown when walking uphill (`MaxSlowdownPercent`).
- **Spirit Caller summons** `[SpiritCaller]`: with the Spirit Caller in hand, the sit key (X) dismisses the summon of yours you are aiming at, with the summoning animation but at no cost (`Dismiss`). Outside combat, summons stop 3 m away from the player they follow, measured from the edge of their body (`KeepDistance`, `Distance`), and step aside when any player walks into them (another player's summon does so if the game that controls it, usually hers, has the mod too). If a summon, yours or another player's, still blocks the way, you walk through it (`WalkThrough`).
- **Grappling hook** `[Grappling]`: the field of view no longer widens while pulling (`FixedFov`), and left click pulls you towards the anchor again, even from the ground, for the stamina of a jump (`ClickPull`).
- **Precise butcher knife** `[ButcherKnife]`: the butcher knife only hits the creature you aim at, instead of every creature in front of you.
- **Harmless Eitr radiation** `[EitrRadiation]`: the particles given off by a running Eitr refinery and by refined Eitr no longer damage buildings or hurt anyone. They stay visible.

### Display

- **First-person view** `[FirstPerson]`: zooming in past the game's closest camera distance switches to a first-person view, zooming out goes back. The body is hidden, items in hand stay visible, and vegetation is no longer faded near the camera. Turned off while the VHVR mod runs in VR, which has its own.
- **Smooth shading** `[SmoothShading]`, **off by default**: replaces the game's deferred lighting shader with one that looks the same without the colour bands of its stepped shading. If the graphics card does not support it, the game's lighting is kept.
- **Ambient occlusion** `[AmbientOcclusion]`: scales the game's ambient occlusion (`Intensity`, 0.8 by default; 1 leaves the game unchanged).
- **No stains over bright lights** `[CleanLens]`: removes the stains the game shows on the screen over bright lights, as on a dirty camera lens. The glow around the lights stays.
- **Tooltip style** `[TooltipStyle]`: item, crafting and skill tooltips get an opaque dark background, rounded corners and a thin border.
- **Skill effects in numbers** `[SkillTooltip]`: in the skills window, each skill's tooltip shows its effects at your current level and at level 100.
- **Loading screen artwork** `[LoadingArt]`: loading screens (game start, world loading, death, sleep, teleport) show an image picked at random from `BepInEx/plugins/Modomium/loading/` (jpg or png, `Folder`). If that folder does not exist, the mod downloads a set of Valheim artworks once (see [Network access](#network-access)). These artworks are © Iron Gate, are not covered by this mod's licence, and will be removed on request.

### Menus

- **Fast startup** `[StartupSkip]`: skips the Coffee Stain and Iron Gate logos at launch (`SkipLogos`).
- **Continue button** `[ContinueButton]`: a "Continue" button in the main menu starts the last game again, on a server or in a local world, with the last character, without going through the menus.
- **Double-click in menus** `[MenuDoubleClick]`: double-clicking a world starts it, double-clicking a server joins it.
- **Ignore the focus click** `[FocusClick]`: the click that brings the game window back into focus does not attack, block, interact or place a piece.
- **Server password** `[PasswordReveal]`: the server password dialog gets a show / hide button, an OK button and a "Remember" box. Remembered passwords are stored in `BepInEx/config/oqala.modomium.passwords.txt`, encrypted with a key derived from the computer and user names: this keeps them out of plain sight, it does not protect them from someone who can use your session.
- **Wake up Nodecraft servers** `[ServerWake]`: for servers hosted on Nodecraft that hibernate when nobody plays. Paste the server's share link (`https://app.nodecraft.com/shared/…`) in the game's "Add server" dialog: the mod adds the server to your favourites, shows its status, starts it when you join and connects once it is ready (up to 5 minutes, `MaxWaitMinutes`). Links are stored in `BepInEx/config/oqala.modomium.serverlinks.txt`, encrypted like the passwords. Never share the `oqala.modomium.*.txt` files of `BepInEx/config/` (remembered passwords, server links), for instance when sending your config folder to someone: their encryption only hides them from view.
- **Updates** `[Updater]`: see [Updates](#updates).
- **Auto join** `[AutoJoin]`, **off by default**: a development tool that selects a character and joins a server at launch, without the menus. The `-modomium-autojoin` launch option turns it on for one launch.
- **Graphics preview** (no option): in the game's Graphics settings, each change is applied at once so you can judge it; leaving without saving (or Esc) restores the previous settings. Resolution and fullscreen keep the game's own trial with a countdown.

### VR window (experimental)

**VR window** `[VrWindow]`, settings in the config file only: with SteamVR and a headset, you keep playing with mouse and keyboard while the headset shows the game world in stereo through a fixed frame in front of you, like a window, with head tracking; the HUD and menus are shown flat on top. It starts by itself when SteamVR runs with a headset on and stops when the headset is turned off (`AutoStart`); F8 starts or stops it, F7 recentres the frame. Without SteamVR or a headset, nothing in the game is changed.

Requirements: the Windows version of the game (on Windows, or on Linux through Proton Experimental, with SteamVR and the headset started before the game). The VR window is not available when the VHVR mod is installed, unless the game is launched with `-modomium-vrwindow`, which turns VHVR off for that session.

## Requirements

- Valheim for PC, Windows version. On Linux, it runs through Proton.
- BepInExPack_Valheim 5.4.2350, included in the release archive.

No feature needs the mod on the server: Modomium works on a vanilla dedicated server.

## Installation

Download from the [releases page](https://github.com/oQala/modomium/releases). Close the game before installing.

### Windows, with the installer

Download `Installer-Modomium.bat` from the latest release and run it (Windows shows a security warning for a downloaded `.bat` file: choose to run it anyway). It finds Valheim through Steam, or asks for the game folder, then downloads the latest release and copies it into the game folder. Running it again updates the mod, BepInEx included.

### Windows, by hand

Download `Modomium-<version>-windows.zip` and extract its content into the game folder (in Steam: right-click Valheim, Manage, Browse local files), next to `valheim.exe`. It contains BepInEx (`BepInEx/`, `winhttp.dll`, `doorstop_config.ini`), the mod in `BepInEx/plugins/Modomium/` and the update patcher in `BepInEx/patchers/`.

### Linux, through Proton

1. In Steam, open Valheim's Properties, Compatibility, and force a Proton version: the release archive is for the Windows version of the game.
2. Let Steam download the Windows version, then extract the zip into the game folder as above.
3. In Properties, General, set the launch options to `WINEDLLOVERRIDES="winhttp=n,b" %command%`. Without it, Wine ignores BepInEx's `winhttp.dll` and the mod does not load.

### Checking that it works

The game's main menu shows a "Modomium" button under "Settings". BepInEx writes its log to `BepInEx/LogOutput.log` in the game folder.

### Uninstalling

Delete `BepInEx/plugins/Modomium/` and `BepInEx/patchers/Modomium.Updater.dll`, and the `oqala.modomium.*` files of `BepInEx/config/` if you want to drop your settings and remembered passwords. To remove BepInEx as well (if no other mod uses it), delete `BepInEx/`, `winhttp.dll` and `doorstop_config.ini`, and on Linux the launch option. Characters and worlds stay playable without the mod: what it stores on them (manual chest flags, auto-pickup lists) is ignored by the game.

## Configuration

The "Modomium" button under "Settings", in the main menu and in the Esc menu, opens a settings window with five tabs (Crafting, Inventory, World, Display, Menus). Each feature shows its switches and main options; finer options are under "Advanced settings". Changes apply at once, Apply saves them, Back cancels them. A few options only take effect at the next launch, and are marked so.

All settings, including text options, key bindings and the VR window, are in `BepInEx/config/oqala.modomium.cfg`, created at the first launch, one section per feature, each option with its description. Edit it with the game closed: the mod reads it at launch, and rewrites it whenever a setting changes in game.

## Multiplayer

Modomium is a client mod: each player chooses whether to install it, and the server needs nothing.

- Most features only concern your own game and work whatever the other players have: chest and inventory placement, hotbar and utility slots, the first-person view, menus, etc. The exceptions follow.
- Craft from chests and quick stash work next to players without the mod: the mod asks the chest's current owner for it the way the game does when a chest is opened, and never uses a chest someone has open.
- Flying ingredients: other players see your flights only if they have the mod.
- Manual chests: the flag is stored on the chest and shared, but only players with the mod act on it.
- Sleep when half are in bed: every awake player needs the mod for the night to pass; one awake player without it holds the night back, as in the game.
- Harmless Eitr radiation: a player, creature or building is protected when the player who handles it has the mod, or when the refinery or Eitr giving off the particles is handled by a player who has it.

## Network access

- **Updates**: once per game launch, at the main menu, the mod reads the list of releases of this repository from the GitHub API (`https://api.github.com/repos/oQala/modomium/releases`) and, if a newer version exists, downloads its archive from GitHub.
- **Loading screen artwork**: if `BepInEx/plugins/Modomium/loading/` does not exist, the mod downloads the image archive of this repository's `artworks` release once (`DownloadUrl`). To prevent it, create that folder (with your own images or empty) or clear `DownloadUrl`.
- **Wake up Nodecraft servers**: the mod contacts Nodecraft only for share links you have pasted.

The mod makes no other internet connection. Between players, it only uses the game's own network messages.

## Updates

When a newer release is published, the mod installs it by itself while you are in the main menu or on the character selection screen, without restarting the game: a window shows what changed and the progress. If the main menu was skipped, a message in game announces the update and the Esc menu offers to download it and restart the game. If anything fails, the current version stays active and a message says so.

BepInEx and the update patcher (`BepInEx/patchers/Modomium.Updater.dll`) are not updated this way: run `Installer-Modomium.bat` again, or extract the new archive by hand.

To turn updates off: untick Updates in the Menus tab of the settings window, or set `Enabled = false` in the `[Updater]` section (clearing `ReleasesApiUrl` also stops the check).

The list of changes is in [CHANGELOG.md](CHANGELOG.md).

## Languages

The mod's texts follow the game's language: English, French, German, Spanish, Italian, Portuguese (Brazil), Polish, Russian, Ukrainian, Turkish, Chinese (Simplified and Traditional), Japanese and Korean. The translations are machine-made. Other game languages show the English texts. The config file, the log and the console commands are in English only.

## Building from source

The build runs on Linux, inside a container: no .NET tools are needed on the host.

Requirements: podman, Python 3, and an installed Valheim, whose `valheim_Data/Managed/` assemblies are referenced (default folder `~/.local/share/Steam/steamapps/common/Valheim`; set `VALHEIM_DIR` for another one). The first build downloads NuGet packages, including from `nuget.bepinex.dev`. The other scripts also need: curl and unzip (`install-bepinex.sh`, `package.sh`, and `deploy.sh` for the Windows version of the game: downloads checked against their SHA-256), zip, rsync and git (`package.sh`), rsync and gio (`deploy.sh`), ImageMagick and zip (`package-art.sh`).

```
podman build -t modomium-build -f tools/Containerfile tools   # once: .NET 8 SDK image
tools/build.sh Release      # checks the translation tables, builds the solution and runs the tests
tools/install-bepinex.sh    # once: installs BepInExPack_Valheim (version and SHA-256 in tools/bepinex-pack.sh) into the game folder (prints the launch option)
tools/deploy.sh Release     # copies the mod into the game's BepInEx folder
tools/package.sh            # Windows release archive in build/dist/ (downloads BepInExPack_Valheim and the OpenXR loader)
```

`tools/deploy.sh --dev Release` turns on hot reload: the running game reloads the mod whenever `Modomium.Core.dll` changes (F6 forces it). Each script describes its options in its header. `tools/decompile.sh <folder>` decompiles the game's code for reference, in the same container.

The Smooth shading shader (`tools/unity-shaders/`) is compiled into `Modomium/Features/SmoothShading/smoothshading.bundle`, which is committed. Rebuilding it is only needed when the shader or the game's Unity version changes: `tools/build-shaders.sh` runs the Unity editor in a container and needs a Unity account (Personal licence).

### Layout

- `Modomium.Loader/`: `Modomium.dll`, the only plugin BepInEx sees. It loads the core from its bytes and can replace it while the game runs (updates, hot reload).
- `Modomium/`: the core, `Modomium.Core.dll`. One folder per feature in `Modomium/Features/<Name>/`, with its settings in `<Name>Config.cs`; shared code in `Food/`, `Net/`, `Ui/`, `I18n/`, etc.; translation tables in `Lang/`, managed with `tools/lang.py`. The version is the `<Version>` of `Modomium/Modomium.csproj`.
- `Modomium.Updater/`: the BepInEx patcher that installs a downloaded update at launch.
- `Modomium.Tests/`: tests of the pure logic, run by every build.
- `installer/Installer-Modomium.bat`: the Windows installer.

This repository does not take contributions.

## Licence

Copyright (C) 2026 oQala

Modomium is free software under the GNU General Public License, version 3 or later ([LICENSE](LICENSE)), with this additional permission under section 7:

> If you modify this Program, or any covered work, by linking or combining it with Valheim (including its game assemblies such as assembly_valheim.dll) or with the Unity engine runtime (or modified versions of either), containing parts covered by the terms of their proprietary licenses, the licensors of this Program grant you additional permission to convey the resulting work. The Corresponding Source of such a combination need not include the source code of Valheim or of the Unity engine.

The release archive also contains BepInExPack_Valheim and its components, and the Khronos OpenXR loader, each under its own licence. Details and licence texts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Credits

- [LMD-VR](https://github.com/visual-gh/LMD-VR) (MIT): the VR window's OpenXR bindings, Direct3D 11 interop and render-thread frame submission are adapted from it.
- [Landoria.FirstPerson](https://github.com/landoria-gaming/Landoria.FirstPerson) (MIT): the first-person view's body hiding and vegetation handling are adapted from it.
- The OpenXR headers and Unity's built-in shaders, and BepInEx, HarmonyX, MonoMod, Mono.Cecil, Unity Doorstop and the OpenXR loader in the release archive: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
