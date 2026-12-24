# Changelog

Release notes for players: a bold title, a colon, one sentence, then the name of the config section in parentheses. Within a release, most important first. The same notes in French go to CHANGELOG.fr.md, under the same version headings: the release notes hold both, and the in-game update window shows the French ones when the game is in French.

## 1.1.0

- **Better-behaved Spirit Caller summons**: with the staff in hand, X dismisses the summon of yours you are aiming at, and summons now stop 3 m away from you, step aside when you walk into them and no longer block your way (SpiritCaller).
- **Green vines repaired**: vines that a game bug made invisible, and that slowed the game down at every frame, come back on the walls, and new ones are no longer lost (MissingPrefabs).
- **Quieter crafting stations**: selecting a recipe that takes any one of several ingredients, with none of them on you, no longer causes an error at every frame (CraftFromChests).
- **Tidier update notes**: each note in the update window starts with a capital letter (Updater).

## 1.0.1

- **First release**: every feature described in the README, each one with its own section in the config file.
- **Safer updates**: a new version that fails to start gives way to the previous one until a fixed version comes out, and a download that stops receiving data gives up after a minute instead of leaving its window open forever (Updater).
