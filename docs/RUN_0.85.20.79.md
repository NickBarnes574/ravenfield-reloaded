# 0.85.20.79: Service Record

It builds and its automated tests pass. The screens were rendered from the mod's own code outside the game. **Not tried in the game yet.** Contains everything from 0.85.20.78.

1. Main menu: Service Record is where Campaign was. It says "No matches yet" until you finish a match.
2. Finish a match, any mode. The card shows the result, kills, time, map and favorite weapon.
3. Open the card: totals, favorites, all matches, and the details of the highlighted one. LB/RB filters by mode once you have played two modes.
4. View on a match: remove it (a test run, for example) or start over.

Matches you leave early don't count. Fire support, mines and some vehicle guns may count as kills without a weapon.
The matches are in `BepInEx/Reloaded/service-record.txt`, one line each.
