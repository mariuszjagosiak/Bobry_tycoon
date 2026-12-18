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

Great Lodge signs, fixed places: GameBalance.lodgeSigns (default LodgeLayout.Signs) gives the foot of each sign, the same at every level, right under the base of its building; the test checks all 16 combinations of open buildings (board and post inside the screen, 4 clear of drawn buildings and of the five burrow places, 20 from each other). No padlocks on these signs (the map keeps its own).

Great Lodge signs, update: only a closed building has a sign (an open one is drawn and touched itself); lodgeSigns are the middles of the bases of the buildings; the writing of a sign is centred on the board as a block (LayoutSignText), checked by "lodge sign text margins" and "lodge sign least margin".

Step "places, map size, change effect": the Great Lodge sign places are GameBalance.lodgeSigns2 (the editor keeps the values of an old field of a loaded asset across a recompile; a changed default gets a new name; S10 measures "lodge sign at building base" on the screen). The map has no padlocks on its signs ("map padlocks == 0" in S09). The world is back at 2 map heights x 3 map widths (WorldConfig worldRows 2 / worldColumns 3; was 3 / 4.5 = 1.5 times, since commit 54807a1; dev grid letters moved 6 columns left). The change map <-> Great Lodge takes GameBalance.lodgeFadeSeconds x2 + lodgeDarkSeconds (0.22 + 0.15 + 0.22 = 0.59 s, nearly black in the middle), no time in a scenario run (VillageUI.InstantTransitions).

Step "instant switch, far limit, black moment, builder beaver": VillageUI.InstantTransitions is set and cleared only by the scenario driver (a "reset save" loads the scene again, and the switch stays; S05, S09, S10, S11 check "instant transitions"). The far limit of the camera is WorldConfig.minZoom 0.4 for the player and the dev view alike (the old dev "zoom out to fit" is gone); "farthest view" replaces "whole map" in S03, S10, S11. The change map <-> Lodge: lodgeFadeSeconds 0.22 + lodgeDarkSeconds 0.15 + 0.22, nearly black (0.03 / 0.02 / 0.01). Builder beaver: SaveData version 14 (lodgeBuilds: id + start in UTC ms; an older save marks its open chambers built), GameBalance lodgeBuildSeconds 10 and lodgeBuilderWalkSeconds 3, scenario runs build at once ("build time N" sets seconds; S10 checks the builder, the usable building and the work slots).

Step "dust on open, bigger buildings, builder path, shadows": the dust of a new burrow only comes with a real change (VillageUI.quietRefresh: the first look at the screen is quiet; S10 "lodge puffs == 0"). The four buildings are 8 percent wider (GameBalance.lodgeBuildings2: 0.166 / 0.156 / 0.167 / 0.178; a new default gets a new name). The builder follows GameBalance.lodgeRoutes (points along the sandy path of the background, fractions like lodgeSigns2) at lodgeBuilderSpeed 300 units/s (the walk is at most 6 s; lodgeBuilderWalkSeconds is gone); S10 "lodge builder path worst <= 40". The shadow of a building is hidden and shown with it (S10 "lodge shadows drawn", "lodge shadow mismatch").

Step "bigger burrows": the five burrows are 15 percent wider (GameBalance.lodgeBurrowScale 1.15 over lodgeBurrows2, the first widths 0.143 / 0.122 / 0.071 / 0.143 / 0.122; LodgeLayout.Burrows() is the scaled list). Burrow 5 moved down from y 0.946 to 0.966 (it overlapped burrow 1); the Academy route got two points (0.200 / 0.541, 0.141 / 0.541) to stay clear of burrow 3.

Step "building dust": the dust over a Lodge chamber while it is built is the dust of the bridges (WorldConfig.dust, dust.png, DustMath curves) in LodgeDust.cs: a pool of puffs born inside the building box made lodgeDustAreaScale (1.12) bigger and kept in the screen, density by BuildDustMath.Density (thin, thickest in the middle, thinner at the end), a burst of lodgeDustBurst (20) puffs when the building appears, all gone in lodgeDustSettleSeconds (1 s); at most lodgeDustMaxPuffs (60); lodgeDustUnit (120 canvas units per world unit). S10: "lodge build dust active", "lodge build dust outside == 0".

Step "one dust for every building": the bridges (BridgeDust), the plots on the map (a BridgeDust per plot while it is built, thick cloud when it stands), the chambers and the new burrows of the Great Lodge (LodgeDust, GameBalance.lodgeBurrowBuildSeconds 4, slots 4-8 of the pool) share BuildDustMath: density thin - thickest in the middle - thinner, the building box 12 percent bigger (DustSettings.dustAreaScale 1.12 in WorldConfig; GameBalance.lodgeDustAreaScale for the Lodge), puffs never leave the area. S05 "map build dust ...", S10 burrow dust lines. A bridge's dust also follows the new density and area now.

Step "Great Lodge stages, burrows built by the beaver": the Great Lodge on the map has four pictures (Resources/Art/Smooth/great_lodge_stage_1..4, from ArtSource/Great_Lodge_1..4, readable for the tight cut like house_closed); one pixel size (the biggest = old house height x WorldConfig.greatLodgeStageScale 1), the stage = GreatLodgeStage.For(built chambers) (0 = 1, 1 = 2, 2-3 = 3, 4 = 4), worked out from lodgeBuilds, never saved; a change shows dust (the common model, area of the new picture) and a 0.5 s fade, and waits while the Lodge screen is open. Scenario S12 ("lodge built N" makes the first N chambers built). New burrows are built by the builder beaver along GameBalance.lodgeBurrowRoutes (5 routes), lodgeBurrowBuildSeconds2 = 10 s, one builder at a time (a chamber first), saved as "burrow1".."burrow5" in lodgeBuilds (no new save version: unknown ids are plain records; a burrow that was there before stands). S10: builder visible, burrow alpha, dust, path, no work slots.

Step "Great Lodge nearer the river" (second pass: it may stand on the sand): the foot of the Great Lodge is WorldConfig.greatLodgeFoot (map pixels 106, 1012 = world (-6.62, -5.00), square I6; J6 has no room for stage 4, which is 4.9 units wide: its name would touch the sign of bridge 2). greatLodgeWaterMargin 0.15 is in the same asset (the sand no longer counts; the old greatLodgeSandWidth and greatLodgeMargin are gone). GreatLodgeFit (Village.cs) is the one rule for the game's checks and for the test (WillowTests.GreatLodgePlace reads the real map and the four stage pictures): the outline of every stage keeps the water margin from the water, no stage or name comes nearer than GreatLodgeFit.ObjectGap (0.2) to a sign, plot, source, the Beaver Home, and all stay inside the world; the test also checks that 0.02 nearer to the river the name touches the sign of bridge 2. Scenario S12: "great lodge cell == I6", "great lodge clear of water", "great lodge overlaps == 0" (stages 1-4), screenshots. Captures/base_layout_start.txt lines of the lodge were updated by hand (the game rewrites them at the next layout dump).

Step "Great Lodge in J6, Dev panel in columns": greatLodgeFoot is now map pixels (186, 1092) = world (-5.82, -5.80), square J6 (searched right and down in steps of 0.05; the water margin 0.15 is the limit, stage 4 keeps 0.16; WillowTests.GreatLodgePlace also checks that stage 1 has an object within 3 units). The Dev panel (DevInspector.cs) is laid out by DevPanelLayout (DevGridMath.cs): equal columns read down from the left (at least 2, more when the height does not allow), the Violations counter under them; AnimalOrderTests.DevPanelTests checks that it fits on seven screen sizes for 1 to 60 buttons. Scenario question "dev panel inside screen" (S12).

Step "Builder paths": the builder beavers of the Great Lodge screen walk a graph (BeaverPaths.cs, no Unity code; data GameBalance.lodgePaths: nodes and edges of the sandy path as fractions of the background, doors and work points with hand corrections, workPointGap 0.03 of the screen height, doorSpots (threshold of a burrow door as a part of its box), doorCloseDistance 0.06, doorCloseDelay 0.6, obstacleSlack, bottomMargin; the old lodgeRoutes and lodgeBurrowRoutes are gone). Ends of an edge may be "door:ID" and "work:ID" (worked out from the box of the place). PathGraph.Route is Dijkstra over the pieces that cross no obstacle (every building and burrow box, also burrows not there yet, signs of closed chambers, title, Back, numbers). The work point is centred under the building, gap below its foot, never on it (WorkPoints; burrow 5 and the Academy have a correction in the data). The beaver comes out of the first free door of a drawn burrow (else the nearest, none: the gate), fades in and out 0.2 s, faces the building at the work. Walk seconds (VillageManager.LodgeTimes) = the way from the gate to the work point / lodgeBuilderSpeed, so the stored times do not depend on the door. WillowTests.BuilderRoutes checks all 9 places x (gate + 5 doors), crossings, work points, the nearest door, a new obstacle and a new building. Scenario S13_beaver_paths: questions "beaver path crosses obstacle", "beaver work point centred", "beaver work point outside building", "beaver start at door", "beaver visible at screen bottom" (yes/no) and screenshots; the dev grid (F8) draws the paths on the Great Lodge screen (magenta lines, yellow nodes, green doors, cyan work points). The map keeps its NavMap (Navigation.cs: obstacles, out of the door of the Beaver Home); WorkPoints.Under is the shared rule for a building box. S10: the baseline of "lodge builder work changes" is taken again for every building.

Step "Doors": a door is a sprite swap, no transparency (no fade anywhere). DoorGate (BeaverPaths.cs, no Unity code): a users counter; Acquire opens, Release(now, delay) closes after the delay when the last user is gone, Tick closes it, Reset closes it at once (a loaded game and a new screen always start closed). DoorRules.ExitDone/ReturnOpens give the distance rules (doorCloseDistance, doorCloseDelay in LodgePaths and MapPaths). Pictures: great_lodge_stage_N_open.png (map, cut with the SAME rectangle, pivot and ppu as the closed one in VillageVisuals.LoadLodgeStages, so the building does not move or change size) and burrow_1_open.png (Lodge screen; the original 1254 px picture was scaled to the 1024 px of burrow_1.png). The Lodge builder always comes out of door:burrow1 (VillageUI.PlanBuilder; the player always has burrow 1), threshold in LodgePaths.doorSpots. On the map every walk of BeaverWalk starts at / returns to the threshold of the Great Lodge door of its stage (GameBalance.mapPaths.lodgeDoors, fractions of the cut picture of the stage), the beaver is drawn in front of the building, plot builders stand at WorkPoints.Under of the sign (mapPaths.workPointGap); the NavMap still keeps the beavers round obstacles (MapPaths nodes/edges and PathGraph.MapWay are the data graph for a way). Scenario S14_doors: questions "door state", "map door state", "lodge burrow door state", "door open when beaver at threshold", "door closed when no beaver near", "beaver alpha", "beaver starts at lodge door", "lodge burrow door used", "map beaver path crosses obstacle", "map beaver work point centred". WillowTests: DoorLogic (gate and rules, no fade field, MapWay round a box) and DoorPictures (real PNGs of the 4 stage pairs and the burrow pair: same size, same foot, same centre).

Step "Lodge size and one walking speed": every building and burrow of the Great Lodge screen is 8 percent bigger around its foot: LodgeLayout.SizeScale = 1.08, data GameBalance.lodgePaths.buildingScale, applied in one place (LodgeLayout.SizedBuildings / SizedBurrows, used by VillageUI.Places and VillageManager.LodgePlaces, so a new building gets it too). Rectangles, obstacles and door spots (parts of the box) follow; PathGraph.Build multiplies the work point gap and the hand corrections of the work points (measured from the foot) by it. To keep everything clear, burrow 2 stands 0.015, burrow 3 0.013 and burrow 5 0.019 lower (data in LodgeLayout.BaseBurrows) and the correction of the work point of burrow 5 is 0.985. One speed: GameBalance.beaverWalkSpeed = 0.9 world units a second = the animals of the land (AnimalSettings.walkSpeed 1.5 x walkSpeedMultiplier 0.6); BeaverWalk uses it on the map (trips, bridges, plots), the Great Lodge screen uses WalkSpeeds.LodgeCanvasSpeed (what the map shows at startZoom 0.57: 17.5 units across 1920 canvas units = 98.5 canvas units a second); lodgeBuilderSpeed, WalkSeconds, FastestWalk, BuilderWalkSeconds and BeaverFrames.WalkSpeed are gone. Trip and build seconds in the data are not touched (the walk part of a Great Lodge build follows from the speed, the way is never longer than 6 s). Scenario S15_lodge_scale_speed: questions "lodge building scale", "lodge buildings covering", "lodge buildings off screen", "beaver walk speed", "animal walk speed", "lodge builder speed", "lodge expected builder speed"; command "lodge scale N" (dev: replaces the factor, 0 = the data) for the picture before the growth. Code tests: ScenarioTests (sizes, feet, whole on the screen, under no button, no new covering, signs 20 apart, one speed), WillowTests (routes with the bigger buildings). The checker of the map beavers lets a beaver stand in the box of the Great Lodge on the short way from the threshold to the point in front of the door (VillageVisuals.DevOnLodgeDoorWay). S14_doors: bridge first, the clay pit window for "send beavers".
