# Pure logic tests

One command, from the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\Tests\run.ps1
```

It needs only the installed Unity editor (another path: `-UnityData "...\Editor\Data"`). Nothing is written into
the project: the build goes to `%TEMP%\BeaverTownTests`. It also compiles the game six ways (player, Android and iOS
player, development player, editor, editor scripts) and checks that the released game has no development tools. Unity must have opened the project once (`Library\ScriptAssemblies`).

## Expected result

```
TOTAL: 60281 checks, 0 failed
compile: 6 builds OK, 0 warnings
```

| group  | checks | what |
|--------|-------:|------|
| core   | 39813  | trusted game time, timers without internet, the sealed save and its backups, the time limits, orders of the animals, no tolls, animals waiting before an upgraded bridge, storage limits and what waits when full, walking speed, signs that only scale with the map, bridge levels the store can hold, saves and their old versions, trips, bridges, XP and orders, market, world layout (signs at every zoom, house, trees, the way of the animals), what a bridge shows and what a tap opens, buildings while built or upgraded, their dust, an upgrade waiting for the animals |
| beaver | 20110  | which beaver picture is shown |
| newer  |   354  | readability, market slider, the "Locked" word, development checks, zoom, navigation |

4 more checks come from run.ps1 itself (the released game).

Update this table when the number of checks changes. Some checks loop over the settings, so a changed setting can
change the count.

## Folders

- `core/`, `beaver/`, `newer/`: the tests. `core/Old*.cs` are copies of old game code, used to write old save files.
- `MakeData.cs`: turns the game pictures into the bytes the tests read.
