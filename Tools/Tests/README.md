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
TOTAL: 71410 checks, 0 failed
compile: 6 builds OK, 0 warnings
```

| group  | checks | what |
|--------|-------:|------|
| core   | 50915  | the daily order as one of three slots, old saves with four, the place of the order window, the folding dev panel, ad buttons and their text inside the frame, the dev new day, less repeated animals, random orders of any animal, the daily order, the red number against the window, ad notes, the game only with a connection (start, loss and return of the network, stopped time, ads), trusted game time, timers without internet, the sealed save and its backups, the time limits, orders of the animals, no tolls, animals waiting before an upgraded bridge, storage limits and what waits when full, walking speed, signs that only scale with the map, the scenario engine, its files and saves, places of the trips and their windows, signs of the sources, +1 level up, Hide UI and the whole-map zoom of the dev view, bridge levels the store can hold, saves and their old versions, trips, bridges, XP and orders, market, world layout (signs at every zoom, house, trees, the way of the animals), what a bridge shows and what a tap opens, buildings while built or upgraded, their dust, an upgrade waiting for the animals |
| beaver | 20110  | which beaver picture is shown |
| newer  |   354  | readability, market slider, the "Locked" word, development checks, zoom, navigation |

31 more checks come from run.ps1 itself (the released game).

Update this table when the number of checks changes. Some checks loop over the settings, so a changed setting can
change the count.

## Folders

- `core/`, `beaver/`, `newer/`: the tests. `core/Old*.cs` are copies of old game code, used to write old save files.
- `MakeData.cs`: turns the game pictures into the bytes the tests read.

## Scenarios (manual tests done by the game)

`Tools/Scenarios/*.txt` are run from the Dev panel in Play mode ("Run all" or "Run <name>"). The engine (parser, runner,
report) is tested here; the scenarios themselves need the editor. Reports and pictures go to `Tools/ScenarioReports/`
(not in git). A run uses its own save folder and gives the player's save back at the end. Saves that scenarios load are
in `Tools/Scenarios/saves` (made again with `BT_WRITE_FIXTURES=1` when the old formats change).

Every scenario starts on a new game (no save, the scene loaded again). `S00_reset_check` checks that a reset gives
exactly a new game, also after things were built. A restart in the middle of a scenario (`restart session`,
`install save`) never writes a save by itself. The "Scenarios" button in the Dev panel opens the list, which folds
itself when a run starts.

Scenario commands added in the second run: `grid on` / `grid off` (every scenario starts with the grid off), `show scenarios` / `hide scenarios`
(the list in the Dev panel, S00 takes one picture of it), `mark resources` with the question `gained <resource>` (what came after the mark, so
rewards of quests are not counted). The dev time shift (`advance time`) is saved in the clock of the save and the run reads its save and clock from
the folder of the run, so it survives `restart session`. Totals: see the last run of run.ps1 (71464 checks).

Third run: one rule for the windows (`WindowGaps` in AdLayout.cs): the buttons at the bottom stand wholly inside the frame, at least 3 percent
of the window height over the bottom bar and under the content above (the layouts use 3.5 percent). Every window has a `WindowSpec`; the unit
tests check all of them, and the question `window buttons inside frame` (answer `yes`) checks the open window in the game. New scenario S08_quests
(the quests window). New commands: `camera to plot:NAME` / `camera to source:NAME`, `camera at X Y`, `camera back` (the view goes to a sign for
a picture and returns). The line "Scenario: ..." is at the bottom left. Totals: 71546 checks.

Fourth run: the questions of a scenario are matched by ONE code (`ScenarioParser.Question`: the longest known question, any number of words),
used by the game (`ScenarioHost.Ask`) and by the tests; a question that is not in the table is an error (`MarkUnknownQuestions`, also when the game
loads a scenario), and the tests check that every question of the table has a `case` in the host. New question `grid fog overlaps` (S03: the labels of
the grid do not cover the text over the far bank). Totals: 71654 checks.
