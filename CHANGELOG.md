# Changelog

Release notes for players: a bold title, a colon, one sentence, then the name of the config section in parentheses. Within a release, most important first. The same notes in French go to CHANGELOG.fr.md, under the same version headings: the release notes hold both, and the in-game update window shows the French ones when the game is in French.

## 1.2.1

- **Quick stash waits for the chest**: instead of a false "Someone else is using it", for example just after a portal, the item waits in its slot, dimmed, and leaves by itself as soon as the game hands you the chest, within 15 seconds; Ctrl + click again cancels (QuickStash).
- **"Someone else is using it" only when it is true**: crafting, building or refuelling from a chest the game has not handed you yet now says that the chest is synchronising (CraftFromChests).

## 1.2.0

- **Safer chests with several players**: when someone else has just changed a chest, its up-to-date content is now read before taking from it, storing into it or opening it, where items could be lost or duplicated before (CraftFromChests, QuickStash).
- **Nothing made for free**: if an ingredient has left the chests by the time the item or the piece would be made, it is cancelled and nothing is used up (CraftFromChests).
- **Lighter in large bases**: looking for nearby chests and counting what they hold no longer goes through every built piece twice a second, which could cause small stutters (CraftFromChests).
- **No more stains over bright lights**: the stains that showed on the screen in front of the sun or a fire, as on a dirty camera lens, are gone, and the glow around the lights stays (CleanLens).
- **Treasure chests and the Obliterator left alone**: ingredients are no longer taken from the chests found in the world or from an Obliterator, and quick stash no longer stores anything there (CraftFromChests, QuickStash).
- **Other players' Spirit Caller summons make way too**: they step aside when you walk into them, and you walk through one that still blocks your way, as with your own (SpiritCaller).
- **No more false "in use" on faraway chests**: chests too far away for the game to let you take from them are no longer counted, even with another player next to them, instead of blocking planting, building or crafting (CraftFromChests).
- **Recipes that take any one of several ingredients**: the Craft button no longer lights up when only the chests hold one, as these recipes only use what you carry (CraftFromChests).

## 1.1.0

- **Better-behaved Spirit Caller summons**: with the staff in hand, X dismisses the summon of yours you are aiming at, and summons now stop 3 m away from you, step aside when you walk into them and no longer block your way (SpiritCaller).
- **Green vines repaired**: vines that a game bug made invisible, and that slowed the game down at every frame, come back on the walls, and new ones are no longer lost (MissingPrefabs).
- **Quieter crafting stations**: selecting a recipe that takes any one of several ingredients, with none of them on you, no longer causes an error at every frame (CraftFromChests).
- **Tidier update notes**: each note in the update window starts with a capital letter (Updater).

## 1.0.1

- **First release**: every feature described in the README, each one with its own section in the config file.
- **Safer updates**: a new version that fails to start gives way to the previous one until a fixed version comes out, and a download that stops receiving data gives up after a minute instead of leaving its window open forever (Updater).
