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

Fifth run (looks): Market slider row 72 high, track 858 wide (74 percent of the paper), handle 72x72 (`WindowGaps.Market*`); long sign names are split
between words (`SignText.Wrap`), lines 0.9 apart, writing field 0.80 of the board (the letters stay between the nails); titles keep 3 percent of the
window height from the top bar (`WindowSpec.TitleGap`); only the map texts under a window are hidden (`TextCover`, `WorldText.HideBehind`); the list of
trips avoids doors and names (`ListPlacement.Place` with obstacles). New questions: `market slider`, `window title gap`, `trips list overlaps`,
`map texts hidden`, `grid fog line overlaps`. New scenario S09_looks. The scenarios were not run in Play by the author of the change.

Fourth run: the questions of a scenario are matched by ONE code (`ScenarioParser.Question`: the longest known question, any number of words),
used by the game (`ScenarioHost.Ask`) and by the tests; a question that is not in the table is an error (`MarkUnknownQuestions`, also when the game
loads a scenario), and the tests check that every question of the table has a `case` in the host. New question `grid fog overlaps` (S03: the labels of
the grid do not cover the text over the far bank). Totals: 71654 checks.

Sixth run (after 422 OK / 5 FAIL): S09 starts with the forest (`tap tree`), shows the "Locked" window of the clay pit apart and closes every
window before the next part; S06 no longer measures the title of the market (it is on the ribbon). `close window` now closes every kind
(`WindowClose.Pick`: Close, Cancel, the second button, or the only button when it says OK, e.g. "Storage full"). The grid cuts its lines and
counts their crossings with the same functions (`DevGridMath.Pieces`, `LineBox`, thickness counted). Map texts: the window box is made bigger
by 3 percent of its height (`TextCover.WithEdge`); a name is hidden by any touch, a sign only when more than half of it is covered
(`TextCover.SignShare`). Signs: places that are not open show the name only, grey, with a padlock; source signs do not repeat the word of the
name; `SignFieldWidth` 0.76, `MaxLine` 9. Market: the preview is one line over the slider and never empty; the handle picture is checked.
Orders: "Names" on the first line, "amounts -> reward" on the second, no wrapping. The scenarios were not run in Play by the author.

Seventh run (after 450 OK / 3 FAIL): at the end of "Run" / "Run all" a plaque stays in the middle of the screen until OK is pressed:
"Scenarios finished: X OK, Y FAIL" (green without a FAIL, red with one) and "Report: <folder>" (`ScenarioFinish`); the combined report (or the
report of a single scenario) ends with "FINISHED at HH:mm:ss". While a run is going `Application.runInBackground` is true (restored after), so
the run does not stop when the Unity window loses the focus. Pictures whose name contains "map" are taken without the dev buttons
(`DevView.DevButtonsHidden`). The grid cuts and counts with one rule (`DevGridMath.Crosses`): touching an edge is not crossing. Windows: while a
window is open the buttons of the bottom bar are hidden (`HudButtons`); the window is scanned at once when it opens (no 0.2 s delay); names of
the map hide behind the frame with its edge, signs only behind the frame as it is (more than half). Market: the preview is two lines, one in each
panel, left and right of the wooden bar. Signs: the padlock of a locked sign hangs on the top edge of the board (`SignLock`), every locked source
and plot has one. The window "Locked" keeps the last words together (`SignText.NoWidow`). Quests, Great Lodge and plot windows say "Locked" /
"Reach level N" with a padlock, never "coming soon". New questions: `map texts under window`, `hud under window`, `locked signs without padlock`,
`coming soon texts`, `market preview overlaps bar` (used in S06 and S09). The scenarios were not run in Play by the author of the change.

Eighth run. Why the map texts and the bottom bar were not hidden in the run: the bar did `GetComponent<CanvasGroup>() ?? AddComponent<..>()`; in
the editor GetComponent returns a stand-in object that is not null for `??`, so `alpha` threw in every frame and the hiding of the texts, which
came after it in the same method, never ran. Now: `TryGetComponent`, the texts are hidden first (in `LateUpdate`), the bar after them, and a test
forbids `GetComponent(..) ??` in all scripts. `WindowWatch` (no Unity code) decides when the windows are measured; the test runs a window and a
text frame by frame (1, 3 and 15 frames after it opens). `hud under window` now looks for the buttons itself, so an empty list cannot pass. A
sign whose writing a window touches is hidden whole (never cut: `TextCover.SignShare` is "any"); names still hide behind the frame with its
edge. Bridge signs have two lines ("Bridge 2" / "Lv 0: 50" and a picture of wood, `BridgeSignText`), letters at least 15 percent of the sign.
"Build a bridge to get new resources." (the market). Every picture whose name contains "map" is taken without the interface of the game and
without the dev buttons (both come back). S05, S06, S08 and S09 ask `map texts under window` and `hud under window` after every window; S09
waits for the first trip before it builds the bridge. The scenarios were not run in Play by the author of the change.

Ninth run: the directive `DEVELOPMENT_BUILD` (deprecated in Unity 6.7, warning UAC0009) is replaced by `UNITY_ENABLE_CHECKS` in all scripts, the test builds and the tests; a test fails if the old name comes back in any script. A sign now hides with its board (`forceRenderingOff`) when a window covers any of its board, and keeps its writing otherwise; new scenario question `empty signs visible` (0 = no board without writing and no writing without board), asked after every window in S05, S06, S08 and S09. Window pictures get fully opaque paper (`WindowPaper`). Orders with no bridge uses the small window `WindowGaps.OrdersEmpty`. Padlock 1.5 times bigger; the signs of the places that are not open grow 15 percent (`SignLock.ComingSoonGrow`). Names on the slots of the Market and the Storage are never pale. Scenario pictures: the plain picture is taken with the interface, the `_hi` picture of a "map" name in the next frame with the interface hidden. Missing `icon_clay` and `icon_flint` are drawn quietly as a coloured square with a letter. Scenarios were not run in Play.

Tenth run: `map texts under window` counts only texts that really draw (active object, component and canvas on, alpha > 0, board or bubble not switched off by `forceRenderingOff`) and writes the names and states it counted to the log. The list of trips (paper and lines) hides whole by the rule of the signs; new question `empty bubbles visible` (S09, after every window). The bars of `ui_window_plain` are smoothed where the stretched middle begins (`WindowPaper.SeamGain`). Classes with static fields carry `[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]` (UAL0010/UAL0013); the tests use `Tools/Tests/LifecycleStub.cs`, the builds reference `Unity.Scripting.dll`. Scenarios were not run in Play.

Great Lodge screen (replaces the old window): `LodgeScreen` (Village.cs) lays out the full screen of 1920 x 1080 (title, Back, four buildings in a row, the houses of the beavers, "Beavers: N" and "Houses: M"); `CameraBookmark` keeps the camera for Back. The houses of the population are no longer on the map (only the start house stays there). Scenario S10_lodge replaces S10_base: it uses `set level`, `set beavers`, and the questions `beaver houses`, `plots overlap` (on the screen: buildings, texts, Back, houses), `construction window`. Scenarios were not run in Play.

Scenario commands: `close window` closes ONE window (never the Back of the Great Lodge screen), `close all windows` up to six, `close lodge` presses Back, `focus beaverhome` / `focus lodge` put the camera on the start house or the Great Lodge at the zoom of "zoom in". The Under construction window is built after the Lodge screen, so it is drawn over it. The Lodge screen is scaled down to fit a low phone screen.

Great Lodge pictures: Assets/_Game/Resources/Art/Lodge (great_lodge_bg, academy, workshop, laboratory, factory, burrow_1..3; the originals stay in ArtSource). Resources, not Art/Lodge, because only Resources is loaded without a scene reference. The places of the buildings and the five burrows are `lodgeBuildings` / `lodgeBurrows` in GameBalance (defaults in `LodgeLayout`, Village.cs): x from the left, y from the TOP of the background (y = where it stands), width = part of the background width, aspect = height / width of the visible picture. The code cuts the empty margin of a picture by its alpha and puts the pivot at the bottom centre. Scenario S10_lodge has the screenshots lodge_inside_level_1_one_burrow_all_locked and lodge_all_5_burrows_all_open. Scenarios were not run in Play.

Colour space: the project is in Gamma (ProjectSettings m_ActiveColorSpace: 0). In Linear the pictures came out twice as light (every value as value^(1/2.2), measured); the colour copies of textures (LoadCopy) that tried to work around it are gone. Scenario S11_color_space writes pictures named cs_... also to Captures/ColorSpaceCheck as before_linear_... / after_gamma_... (run it in each colour space). The measurements of S10_lodge (background, building, burrow, closed against open) print "on screen / in the file" in report.txt. Not run in Play.

Great Lodge signs: each building has the wooden sign of the map (UiSkin.Sign) on the ground in front of it, found by LodgeScreen.Signs (never over a door, a building, a burrow, a plate or another sign); a closed building's sign also says what opens it, with a small padlock on the board; no padlock on the building. Every scenario report now ends with "Log errors" (exceptions and errors of the Unity log during the run, FAIL if any) and "Violations". S11 asks "shown window" (the panel really on the screen).
