# Pure logic tests

One command, from the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\Tests\run.ps1
```

It needs only the installed Unity editor (another path: `-UnityData "...\Editor\Data"`). Nothing is written into
the project: the build goes to `%TEMP%\BeaverTownTests`. It also compiles the game four ways (player, development
player, editor, editor scripts). Unity must have opened the project once (`Library\ScriptAssemblies`).

## Expected result

```
TOTAL: 44899 checks, 0 failed
compile: 4 builds OK, 0 warnings
```

| group  | checks | what |
|--------|-------:|------|
| core   | 24452  | saves and their old versions, trips, bridges, XP and orders, market, world layout, buildings while built or upgraded |
| beaver | 20099  | which beaver picture is shown |
| newer  |   348  | readability, market slider, development checks, zoom, navigation |

Update this table when the number of checks changes. Some checks loop over the settings, so a changed setting can
change the count.

## Folders

- `core/`, `beaver/`, `newer/`: the tests. `core/Old*.cs` are copies of old game code, used to write old save files.
- `MakeData.cs`: turns the game pictures into the bytes the tests read.
