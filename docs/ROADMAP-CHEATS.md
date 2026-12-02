# Cheats roadmap

What players asked for (edupode, 2 Dec 2026), in the order it is being done. Each item is tried in a game, with
pictures, before it is called working.

## Done or in testing

| Cheat | State |
|---|---|
| Invisible | Works (the player is gone, the shadow stays; seen in a game, 2 Dec) |
| Super jump | Works (seen; force lowered after the first try threw the player too high) |
| Bodyguards (3 people near) | Runs; people walked up to the player in the pictures; to be checked longer |
| Never fall over, breathe under water | Run without error; not yet seen |
| Bulletproof tyres, car repairs itself, faster car | Run without error; not yet seen |
| Built-in places: home mailbox, home safe, product stash | Done (top of GO TO PLACE) |
| Money (PLAYER: any amount typed, - takes; +$1,000,000) | Works and is kept in saves: the cash is in the character's pocket at once (seen 2 Dec: 10,000 made, then the mailbox's 140, HUD $10,140); the trainer lifts the game's cash limits at start, so a save keeps any amount (seen 2 Dec: $320,000 in the pocket and $982,480 at home loaded back). Load such a save with the trainer on: without it the game cuts the pocket to $20,000. The HUD's figure follows at the game's next change of money (a pickup, a buy) or at the next load |
| Explosion ahead, blow up the cars around, pop the heads | The game takes the calls but makes no explosion: the next thing looked into (a real explosion watched to see what the game passes) |

## Next

1. Explosions working; then explosive punches (the player not hurt) and explosive bullets.
2. Any item of the game (cocaine and the rest): the money cheat's record (image+0xCEE0B0) with another
   definition hash makes any item (`trainer createitem <hash> <amount> <container>`); still to find: each item's
   hash and the container it belongs in, and a way to have the HUD refresh at once.
3. Endless amounts in bags (money and product), several bags.
4. Endless focus; slow motion on a key.
5. A save editor in the launcher with a screen for everything (money, items, characters, progress, cars,
   position), with a backup before each change: save-garage's engine (NotHGM, GPL-3.0) underneath, Leila's
   save capture to check what is written.
6. Lucia unlocked; locks opened in one press; trackers off cars as if they were the player's; unlock all.
7. Easter eggs as built-in places (coordinates checked in a game each).
8. Start any mission (START_NEW_SCRIPT_WITH_NAME_HASH exists; a mission out of order may break progress: on a
   save copy only, the game's own replay if there is one).
9. Every NPC as one chosen character (needs a way to change a person's model; none found by name yet).
10. Developer things left in the game (asked 2 Dec 2026): the master build has no developer menu in its code (its
    27,686 readable strings have no menu, widget or console names; the menus are compiled out), but the game keeps
    its own cheat table (16 entries, `trainer gamecheat <n>`; what 0, 1 and 5 do is still unknown) and its scripts
    may hold leftover debug scripts: to look for in the game's script archives.

## Asked, and why not now

- Multiplayer: the game runs one world; a local server is easy, keeping two worlds in step inside the game is not.
  A first study could be "a friend's character seen walking in your world".
- The world in the cloud and only the picture at home: that is cloud gaming (the whole game on a cloud PC,
  streamed with Sunshine and Moonlight); possible per player, at a cost, and only for one's own copy.
