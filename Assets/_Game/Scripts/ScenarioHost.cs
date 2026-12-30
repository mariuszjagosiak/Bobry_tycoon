#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BeaverTown
{
    /// <summary>
    /// The game side of the scenarios: does the commands (taps, sending, time, saves) and answers the questions
    /// (level, windows, signs, resources). Development tools only.
    /// </summary>
    public class ScenarioHost : IScenarioHost
    {
        readonly ScenarioDriver driver;
        double traded;
        double[] marked; // the resources at "mark resources"

        public ScenarioHost(ScenarioDriver scenarioDriver) { driver = scenarioDriver; }

        static T Need<T>() where T : Object
        {
            T found = Object.FindAnyObjectByType<T>();
            if (found == null) throw new ScenarioError("the game has no " + typeof(T).Name + " (not started yet?)");
            return found;
        }

        // Names are compared without case, spaces, underscores and apostrophes: "Clay Pit", "clay_pit" and "claypit" are one.
        public static string Norm(string text) => new string((text ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        static ResourceType Resource(string name)
        {
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
                if (Norm(type.ToString()) == Norm(name)) return type;
            throw new ScenarioError("no resource called " + name);
        }

        static double Number(string text)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) throw new ScenarioError("'" + text + "' is not a number");
            return value;
        }

        // ---- commands ----

        public string Do(string key, string[] a)
        {
            switch (key)
            {
                case "reset save": driver.ResetSave(); LodgeLayout.DevSize = 0f; BeaverWalk.DevReset(); VillageVisuals.LodgeGate.Reset(); return null;
                case "restart session": driver.RestartSession(true); return null;
                case "install save": return driver.InstallSave(a[0]);
                case "level up": Need<ProgressManager>().LevelUpDebug(); return null;
                case "set level":
                    {
                        var progress = Need<ProgressManager>();
                        int level = (int)Number(a[0]);
                        if (progress.Level > level) return "the level is already " + progress.Level;
                        for (int i = 0; i < 1000 && progress.Level < level; i++) progress.LevelUpDebug();
                        return progress.Level == level ? null : "the level is " + progress.Level;
                    }
                case "add resource": Need<WoodWallet>().Store.AddUpToLimit(Resource(a[0]), Number(a[1])); return null; // as far as the store holds
                case "tap": return Tap(a[0]);
                case "lodge scale": LodgeLayout.DevSize = (float)Number(a[0]); return null;
                case "add beavers": Need<TripManager>().DevAddBeavers((int)Number(a[0])); return null;
                case "set beavers": Need<TripManager>().DevSetBeavers((int)Number(a[0])); return null;
                case "dump layout": return DumpLayout(a[0]);
                case "send beavers": return Need<TripWindows>().DevSend((int)Number(a[0]));
                case "close window": return CloseWindow(1);
                case "close all": return CloseWindow(6);
                case "close lodge": return CloseLodge();
                case "lodge built": Need<VillageManager>().DevSetLodgeBuilt((int)Number(a[0])); return null;
                case "build time": VillageUI.BuildSecondsOverride = (float)Number(a[0]); return null;
                case "measure lodge": driver.MeasureWanted = a[0].ToLowerInvariant(); return null;
                case "allow violations": driver.ViolationsAllowed = true; return null;
                case "focus": return Focus(a[0]);
                case "advance time":
                    if (!ScenarioParser.TryParseSeconds(a[0], out double seconds)) return "'" + a[0] + "' is not a time";
                    GameClock.Clock.DevShift(seconds);
                    Need<SaveSystem>().RaiseResumed(); // the same as coming back to the game: what is due is done now
                    return null;
                case "hide ui": DevView.UiHidden = true; return null;
                case "show ui": DevView.UiHidden = false; return null;
                case "grid on": Need<DevGrid>().Set(true); return null;
                case "grid off": Need<DevGrid>().Set(false); return null;
                case "show scenarios": Need<DevInspector>().ShowScenarioList(true); return null;
                case "hide scenarios": Need<DevInspector>().ShowScenarioList(false); return null;
                case "mark resources":
                    marked = new double[ResourceWallet.TypeCount];
                    for (int i = 0; i < marked.Length; i++) marked[i] = Need<WoodWallet>().Store.Get((ResourceType)i);
                    return null;
                case "camera to": return CameraTo(a[0]);
                case "camera at": Need<CameraPanner>().DevMoveTo(new Vector2((float)Number(a[0]), (float)Number(a[1]))); return null;
                case "camera back": Need<CameraPanner>().DevMoveBack(); return null;
                case "paths on": DevView.PathsShown = true; return null;
                case "paths off": DevView.PathsShown = false; return null;
                case "pathnames on": DevView.PathNamesShown = true; return null;
                case "pathnames off": DevView.PathNamesShown = false; return null;
                case "toggle grid": Need<DevGrid>().Toggle(); return null;
                case "zoom out": Need<CameraPanner>().DevZoom(0f); return null;
                case "zoom to": Need<CameraPanner>().DevZoom((float)Number(a[0])); return null;
                case "zoom in": Need<CameraPanner>().DevZoom(1.5f); return null;
                case "screenshot": return "ok: " + driver.Capture(a[0]);
                case "build bridge":
                    {
                        BridgeManager bridge = Bridge(a[0]);
                        return bridge.TryBuild((int)Number(a[1]), out string error) ? null : error;
                    }
                case "build plot": return Need<VillageManager>().TryBuild(Plot(a[0]).id) ? null : "the plot cannot be built now";
                case "build forester": return Need<ForesterManager>().TryBuild() ? null : "the nursery cannot be built now: " + Need<ForesterManager>().WhyNot;
                case "set forester": Need<ForesterManager>().DevSetForester((int)Number(a[0])); return null;
                case "deliver order": return DeliverOrder(a[0]);
                case "trade":
                    {
                        string result = Need<MarketUI>().DevTrade(Resource(a[0]), Resource(a[1]), Number(a[2]), out traded);
                        return result;
                    }
                case "discard":
                    {
                        // The way of the player: the storage, the bin of the resource, the amount, Confirm.
                        return Need<StorageUI>().DevDiscard(Resource(a[0]), a[1].ToLowerInvariant() == "all" ? double.MaxValue : Number(a[1]));
                    }
                case "clear banners": DevView.Messages.Clear(); return null;
                default: return "the host does not know '" + key + "'";
            }
        }

        // "any": the first order that can be delivered now.
        static string DeliverOrder(string which)
        {
            var progress = Need<ProgressManager>();
            if (which.ToLowerInvariant() == "any")
            {
                for (int i = 0; i < progress.Slots.Count; i++)
                    if (progress.CanDeliver(i)) return progress.Deliver(i) ? null : "the order cannot be delivered";
                return "no order can be delivered now";
            }
            return progress.Deliver((int)Number(which) - 1) ? null : "the order cannot be delivered";
        }

        static BridgeManager Bridge(string number)
        {
            int index = (int)Number(number) - 1;
            BridgeManager[] all = Object.FindObjectsByType<BridgeManager>().OrderBy(b => b.Index).ToArray();
            if (index < 0 || index >= all.Length) throw new ScenarioError("no bridge " + number);
            return all[index];
        }

        static PlotDef Plot(string name)
        {
            string n = Norm(name);
            foreach (PlotDef p in Need<VillageManager>().State.Plots)
                if (Norm(p.id) == n || Norm(Texts.Get("building." + p.id)) == n) return p;
            throw new ScenarioError("no plot called " + name);
        }

        static SourceDef Source(string name)
        {
            string n = Norm(name);
            foreach (SourceDef s in VillageDefaults.Sources())
                if (Norm(s.id) == n || Norm(Texts.Get("source." + s.id)) == n) return s;
            throw new ScenarioError("no source called " + name);
        }

        // A tap goes where a tap on the map goes, so the same rules apply (a window open, "Hide UI").
        static string Tap(string target)
        {
            string kind = target, name = "";
            int colon = target.IndexOf(':');
            if (colon > 0) { kind = target.Substring(0, colon); name = target.Substring(colon + 1); }
            switch (Norm(kind))
            {
                case "tree": WorldTapInput.Open(Need<ForestTapArea>()); return null;
                case "map": WorldTapInput.Open(null); return null;
                case "claypit": return TapSource("clay_pit");
                case "flintfield": return TapSource("flint_field");
                case "foresterlodge": case "foresterslodge": case "forestersnursery": return TapSource("foresters_lodge");
                case "source": return TapSource(Source(name).id);
                case "plot":
                    {
                        VillageVisuals.PlotSpot spot = VillageVisuals.FindPlot(Plot(name).id);
                        if (spot == null) return "there is no sign of the plot " + name;
                        if (!spot.root.gameObject.activeInHierarchy || !spot.sign.gameObject.activeInHierarchy) return "the sign of " + name + " is not shown";
                        WorldTapInput.Open(spot);
                        return null;
                    }
                case "bridge": WorldTapInput.Open(Bridge(name)); return null;
                case "lodge":
                    if (VillageVisuals.Lodge == null) return "there is no Great Lodge";
                    WorldTapInput.Open(VillageVisuals.Lodge);
                    return null;
                case "button": return Press(name);
                default: return "cannot tap '" + target + "'";
            }
        }

        // The middle of the view to a sign: "plot:NAME" or "source:NAME" (development only, "camera back" returns).
        static string CameraTo(string target)
        {
            int colon = target.IndexOf(':');
            string kind = colon > 0 ? target.Substring(0, colon) : target, name = colon > 0 ? target.Substring(colon + 1) : "";
            Transform at;
            switch (Norm(kind))
            {
                case "plot":
                    {
                        VillageVisuals.PlotSpot spot = VillageVisuals.FindPlot(Plot(name).id);
                        at = spot == null ? null : spot.root;
                        break;
                    }
                case "source":
                    {
                        VillageVisuals.SourceSpot spot = VillageVisuals.FindSource(Source(name).id);
                        at = spot == null ? null : spot.root;
                        break;
                    }
                default: return "cannot move the view to '" + target + "'";
            }
            if (at == null) return "there is no sign of " + target;
            Need<CameraPanner>().DevMoveTo(new Vector2(at.position.x, at.position.y));
            return null;
        }

        static string TapSource(string id)
        {
            VillageVisuals.SourceSpot spot = VillageVisuals.FindSource(id);
            if (spot == null) return "there is no sign of " + id;
            WorldTapInput.Open(spot);
            return null;
        }

        // The buttons that can be seen now: on a canvas that is on, not under a hidden object.
        static IEnumerable<Button> Visible()
        {
            foreach (Button b in Object.FindObjectsByType<Button>())
            {
                if (!b.gameObject.activeInHierarchy) continue;
                Canvas canvas = b.GetComponentInParent<Canvas>();
                if (canvas != null && !canvas.enabled) continue;
                yield return b;
            }
        }

        static string LabelOf(Button b)
        {
            TMP_Text text = b.GetComponentInChildren<TMP_Text>();
            return text != null ? text.text : "";
        }

        static bool Matches(Button b, string name)
        {
            string n = Norm(name);
            return Norm(b.name) == n || Norm(b.name) == n + "button" || Norm(LabelOf(b)) == n;
        }

        static string Press(string name)
        {
            Button found = Visible().FirstOrDefault(b => Matches(b, name));
            if (found == null) return "no button '" + name + "' can be seen";
            if (!found.interactable) return "the button '" + name + "' is grey";
            found.onClick.Invoke();
            return null;
        }

        // Closes every window that is open (a window over a window too).
        // One window on top (count 1), or all that can be closed (no Great Lodge screen: "close lodge" is its Back).
        static string CloseWindow(int most)
        {
            int closed = 0;
            for (; closed < most; closed++)
            {
                List<Button> shown = Visible().Where(b => b.interactable).ToList();
                int at = WindowClose.Pick(shown.Select(b => b.name).ToList(), shown.Select(LabelOf).ToList(), Texts.Get("common.ok"));
                if (at < 0) break;
                shown[at].onClick.Invoke();
            }
            return closed > 0 ? null : "ok: no window was open";
        }

        // Back on the Great Lodge screen.
        static string CloseLodge()
        {
            List<Button> shown = Visible().Where(b => b.interactable).ToList();
            int at = WindowClose.PickBack(shown.Select(b => b.name).ToList());
            if (at < 0) return "ok: the Great Lodge screen was not open";
            shown[at].onClick.Invoke();
            return null;
        }

        // The camera on the first house or the Great Lodge, near enough to see the object and its sign ("focus beaverhome", "focus lodge").
        static string Focus(string what)
        {
            SmoothWorld art = SmoothWorld.Instance;
            if (art == null) return "no map";
            Vector3 at;
            float up, zoom = 1.5f;
            switch (what.ToLowerInvariant())
            {
                case "beaverhome": at = art.HousePosition; up = 1.2f; break;
                case "lodge": at = art.WorldPoint(art.Config.greatLodgeFoot.x, art.Config.greatLodgeFoot.y); up = 2f; zoom = 1.2f; break; // stage 4 is about 4.9 units wide and 3.9 high with its name
                default: throw new ScenarioError("focus: beaverhome or lodge, not " + what);
            }
            CameraPanner panner = Need<CameraPanner>();
            panner.DevZoom(zoom); // 1.5 = the same zoom as "zoom in"
            panner.DevMoveTo(new Vector2(at.x, at.y + up)); // the middle of the picture, the sign over it is in view
            return null;
        }

        // ---- questions ----

        public string Ask(string[] q)
        {
            // The same matching as the tests use: the longest known question, whatever the number of words.
            string key = ScenarioParser.Question(q, out _);
            if (key == null) throw new ScenarioError("unknown question: " + string.Join(" ", q));
            string rest(int n) => string.Join(" ", q.Skip(n));
            switch (key)
            {
                case "level": return Need<ProgressManager>().Level.ToString(CultureInfo.InvariantCulture);
                case "xp": return Number(Need<ProgressManager>().Xp);
                case "resource": return Number(Need<WoodWallet>().Store.Get(Resource(rest(1))));
                case "capacity": return Number(Need<WoodWallet>().Store.Capacity(Resource(rest(1))));
                case "gained":
                    if (marked == null) throw new ScenarioError("'mark resources' first");
                    return Number(Need<WoodWallet>().Store.Get(Resource(rest(1))) - marked[(int)Resource(rest(1))]);
                case "traded": return Number(traded);
                case "banners": return string.Join("|", DevView.Messages);
            }
            switch (key)
            {
                case "window open": return Bool(AnyWindow());
                case "window title": return Need<TripWindows>().DevTitle;
                case "window body": return Need<TripWindows>().DevBody;
                case "window icon": return Need<TripWindows>().DevIcon;
                case "window buttons inside frame": return ButtonsInside();
                case "window load": return Number(Need<TripWindows>().DevLoad);
                case "window seconds": return Number(Need<TripWindows>().DevSeconds);
                case "forester level": return Need<ForesterManager>().Level.ToString(CultureInfo.InvariantCulture);
                case "forester state": return Need<ForesterManager>().State.ToString();
                case "forester picture": return VillageVisuals.DevForesterPicture.ToString(CultureInfo.InvariantCulture);
                case "forester window": return Bool(Need<VillageUI>().DevForesterWindow);
                case "forester rows": return Need<VillageUI>().DevForesterRows;
                case "plot panel": return Need<VillageUI>().DevPlotPanel;
                case "source panel": return Need<VillageUI>().DevSourcePanel;
                case "lodge screen": return Bool(Need<VillageUI>().DevLodgeOpen);
                case "lodge background difference": return driver.Measured("background");
                case "lodge building difference": return driver.Measured("building");
                case "lodge burrow difference": return driver.Measured("burrow");
                case "lodge texts outside": return Need<VillageUI>().DevTextsOutside().ToString(CultureInfo.InvariantCulture);
                case "shown window": return ShownWindow();
                case "lodge signs": return Need<VillageUI>().DevSigns.ToString(CultureInfo.InvariantCulture);
                case "lodge padlocks": return Need<VillageUI>().DevPadlocksOnBuildings.ToString(CultureInfo.InvariantCulture);
                case "lodge needs": return Need<VillageUI>().DevNeeds;
                case "lodge wrong needs": return Need<VillageUI>().DevWrongNeeds.ToString(CultureInfo.InvariantCulture);
                case "lodge locked buildings drawn": return Need<VillageUI>().DevLockedDrawn.ToString(CultureInfo.InvariantCulture);
                case "lodge padlocks on buildings": return Need<VillageUI>().DevPadlocksOnBuildings.ToString(CultureInfo.InvariantCulture);
                case "lodge sign padlocks": return Need<VillageUI>().DevSignPadlocks.ToString(CultureInfo.InvariantCulture);
                case "lodge closed buildings": return (4 - Need<VillageUI>().DevOpenBuildings).ToString(CultureInfo.InvariantCulture);
                case "lodge sign lines": return Need<VillageUI>().DevSignLines.ToString(CultureInfo.InvariantCulture);
                case "lodge name lines": return Need<VillageUI>().DevNameLines.ToString(CultureInfo.InvariantCulture);
                case "lodge open signs drawn": return Need<VillageUI>().DevSignsDrawn(true).ToString(CultureInfo.InvariantCulture);
                case "lodge closed signs drawn": return Need<VillageUI>().DevSignsDrawn(false).ToString(CultureInfo.InvariantCulture);
                case "lodge sign text margins": { Need<VillageUI>().DevSignMargins(out float d, out _); return d.ToString("0.0", CultureInfo.InvariantCulture); }
                case "lodge sign least margin": { Need<VillageUI>().DevSignMargins(out _, out float m); return m.ToString("0.0", CultureInfo.InvariantCulture); }
                case "lodge sign at building base": return Need<VillageUI>().DevSignBaseDistance.ToString("0.0", CultureInfo.InvariantCulture);
                case "lodge numbers": return Need<VillageUI>().DevNumbers;
                case "lodge sign covers building": return Need<VillageUI>().DevSignsCoverBuildings.ToString(CultureInfo.InvariantCulture);
                case "lodge dev buttons over numbers": return Need<VillageUI>().DevToolsOverNumbers.ToString(CultureInfo.InvariantCulture);
                case "lodge sign overlaps": return Need<VillageUI>().DevSignProblems.ToString(CultureInfo.InvariantCulture);
                case "lodge sign problems": return Need<VillageUI>().DevSignProblems.ToString(CultureInfo.InvariantCulture);
                case "lodge chambers": return Need<VillageUI>().DevChambers.ToString(CultureInfo.InvariantCulture);
                case "plot built": return Bool(Need<VillageManager>().State.Plot(Plot(rest(2)).id).level > 0);
                case "plots built": return Need<VillageManager>().State.Plots.Count(p => Need<VillageManager>().State.Plot(p.id).level > 0).ToString(CultureInfo.InvariantCulture);
                case "quest active": return Need<VillageManager>().State.ActiveQuest?.id ?? "none";
                case "plot building": return Bool(Need<VillageManager>().State.Plot(Plot(rest(2)).id).Building);
                case "quest done": return Bool(Need<VillageManager>().State.IsDone(rest(2).Replace(' ', '_').ToLowerInvariant()));
                case "sign visible": return Bool(SignVisible(rest(2)));
                case "sign gray": return Bool(SignGray(rest(2)));
                case "signs left": return Signs(true, q.Length > 2 && q[2].ToLowerInvariant() == "count");
                case "signs right": return Signs(false, q.Length > 2 && q[2].ToLowerInvariant() == "count");
                case "button visible": return Bool(Visible().Any(b => Matches(b, rest(2))));
                case "trips running": return Need<TripManager>().Logic.Trips.Count.ToString(CultureInfo.InvariantCulture);
                case "trips duplicates": return Duplicates().ToString(CultureInfo.InvariantCulture);
                case "trips resource": return Need<TripManager>().Logic.Trips.Select(t => t.resource.ToString()).FirstOrDefault() ?? "none";
                case "trips remaining": return Number(Need<TripManager>().Logic.Trips.Select(t => Need<TripManager>().RemainingSeconds(t)).DefaultIfEmpty(0).Max());
                case "dev panel inside screen": return Bool(Need<DevInspector>().DevPanelInsideScreen);
                case "beavers total": return Need<TripManager>().Logic.Beavers.Count.ToString(CultureInfo.InvariantCulture);
                case "beavers free": return Need<TripManager>().FreeCount.ToString(CultureInfo.InvariantCulture);
                case "beavers walking": return Object.FindObjectsByType<BeaverSpriteAnimator>().Count(b => b.DevVisible && (b.DevState == BeaverState.Walk || b.DevState == BeaverState.Carry)).ToString(CultureInfo.InvariantCulture);
                case "orders count": return Need<ProgressManager>().Slots.Count(s => s != null && s.state == OrderState.Active).ToString(CultureInfo.InvariantCulture);
                case "orders ready": return Need<ProgressManager>().ReadyCount.ToString(CultureInfo.InvariantCulture);
                case "market fee": return Number(Need<MarketUI>().DevFee);
                case "trade preview": return Number(Need<MarketUI>().DevPreview(Resource(q[2]), Resource(q[3]), Number(q[4])));
                case "ui hidden": return Bool(DevView.UiHidden);
                case "grid fog line overlaps": return Need<DevGrid>().DevFogLineOverlaps.ToString(CultureInfo.InvariantCulture);
                case "window title gap": return TitleGap();
                case "market slider": return MarketSlider();
                case "trips list overlaps": return Need<TripListText>().DevOverlaps.ToString(CultureInfo.InvariantCulture);
                case "map texts hidden": return WorldText.DevHidden.ToString(CultureInfo.InvariantCulture);
                case "map texts under window": return Need<HudUI>().DevMapTextsUnderWindow().ToString(CultureInfo.InvariantCulture);
                case "level panel problems": return Need<ProgressUI>().DevLevelPanelProblems();
                case "hud column problems": return Need<HudUI>().DevHudColumnProblems();
                case "hud under window": return Need<HudUI>().DevHudUnderWindow().ToString(CultureInfo.InvariantCulture);
                case "beaver houses": return Need<VillageUI>().DevHouses.ToString(CultureInfo.InvariantCulture);
                case "construction window": return Bool(Need<VillageUI>().DevConstruction);
                case "plots overlap": return PlotsOverlap().ToString(CultureInfo.InvariantCulture);
                case "empty signs visible": return WorldText.DevEmptySigns().ToString(CultureInfo.InvariantCulture);
                case "empty bubbles visible": return WorldText.DevEmptyBubbles().ToString(CultureInfo.InvariantCulture);
                case "map padlocks": return MapPadlocks().ToString(CultureInfo.InvariantCulture);
                case "coming soon texts": return Object.FindObjectsByType<TMP_Text>().Count(t => t.gameObject.activeInHierarchy && t.text != null && t.text.IndexOf("coming soon", StringComparison.OrdinalIgnoreCase) >= 0).ToString(CultureInfo.InvariantCulture);
                case "market preview overlaps bar": return MarketPreviewOverlaps();
                case "grid fog overlaps": return Need<DevGrid>().DevFogOverlaps.ToString(CultureInfo.InvariantCulture);
                case "grid shown": return Bool(Need<DevGrid>().Shown);
                case "great lodge cell": return VillageVisuals.DevLodgeCell;
                case "great lodge clear of water": return Bool(VillageVisuals.DevLodgeClearOfWater);
                case "great lodge overlaps": return VillageVisuals.DevLodgeOverlaps().ToString(CultureInfo.InvariantCulture);
                case "great lodge stage": return VillageVisuals.DevLodgeStage.ToString(CultureInfo.InvariantCulture);
                case "great lodge stage sprite loaded": return Bool(VillageVisuals.DevLodgeSpriteLoaded);
                case "great lodge stage in frame": return Bool(VillageVisuals.DevLodgeInFrame);
                case "lodge new burrow alpha": return Need<VillageUI>().DevNewBurrowAlpha.ToString("0.00", CultureInfo.InvariantCulture);
                case "lodge build dust active": return Need<VillageUI>().DevBuildDustActive.ToString(CultureInfo.InvariantCulture);
                case "lodge build dust outside": return Need<VillageUI>().DevBuildDustOutside.ToString(CultureInfo.InvariantCulture);
                case "map dust before work": return VillageVisuals.DevDustBeforeWork.ToString(CultureInfo.InvariantCulture);
                case "clay pit": return VillageVisuals.DevClayPit;
                case "clay pit beaver": return Bool(Need<TripVisuals>().DevPitBeaver);
                case "trips waiting": return Need<TripManager>().Logic.Trips.Count(t => Need<TripManager>().IsWaiting(t)).ToString(CultureInfo.InvariantCulture);
                case "storage full shown": return Bool(Need<TripVisuals>().DevFullShown);
                case "map build dust active": return Object.FindObjectsByType<BridgeDust>().Sum(d => d.Active).ToString(CultureInfo.InvariantCulture);
                case "map build dust outside": return Object.FindObjectsByType<BridgeDust>().Sum(d => d.DevOutside).ToString(CultureInfo.InvariantCulture);
                case "lodge puffs": return Need<VillageUI>().DevPuffs.ToString(CultureInfo.InvariantCulture);
                case "lodge builder path worst": return Need<VillageUI>().DevBuilderPathWorst.ToString("0.0", CultureInfo.InvariantCulture);
                case "lodge shadows drawn": return Need<VillageUI>().DevShadowsDrawn.ToString(CultureInfo.InvariantCulture);
                case "lodge shadow mismatch": return Math.Abs(Need<VillageUI>().DevShadowsDrawn - Need<VillageUI>().DevBuildingsDrawn).ToString(CultureInfo.InvariantCulture);
                case "lodge builder visible": return Bool(Need<VillageUI>().DevBuilderVisible);
                case "lodge building usable": return Bool(Need<VillageUI>().DevAcademyUsable);
                case "lodge tap building": return Need<VillageUI>().DevTapAcademy().ToString(CultureInfo.InvariantCulture);
                case "lodge building scale": return Need<VillageUI>().DevBuildingScale.ToString("0.00", CultureInfo.InvariantCulture);
                case "lodge buildings covering": return Need<VillageUI>().DevCoveringPairs.ToString(CultureInfo.InvariantCulture);
                case "lodge buildings off screen": return Need<VillageUI>().DevOffScreenOrCovered.ToString(CultureInfo.InvariantCulture);
                case "beaver walk speed": return Need<TripManager>().Balance.beaverWalkSpeed.ToString("0.00", CultureInfo.InvariantCulture);
                case "animal walk speed": return (SmoothWorld.Instance.Config.animals.walkSpeed * SmoothWorld.Instance.Config.walkSpeedMultiplier).ToString("0.00", CultureInfo.InvariantCulture);
                case "lodge builder speed": return Need<VillageUI>().DevBuilderSpeed.ToString("0", CultureInfo.InvariantCulture);
                case "lodge expected builder speed": return WalkSpeeds.LodgeCanvasSpeed(Need<TripManager>().Balance.beaverWalkSpeed, SmoothWorld.Instance.Config.startZoom).ToString("0", CultureInfo.InvariantCulture);
                case "map routes have graph": return YesNo(VillageVisuals.DevMapWaysOnGraph);
                case "map routes at lodge door": return YesNo(VillageVisuals.DevMapWaysAtDoor);
                case "map bridge work point on bank": return YesNo(VillageVisuals.DevBridgeWorkPointsOnBank);
                case "lodge beaver facing": return Need<VillageUI>().DevFacing;
                case "map beaver facing": return BeaverWalk.DevFacing;
                case "lodge blocked edges": return Need<VillageUI>().DevBlockedEdges ?? "none";
                case "lodge zigzag ways": return Need<VillageUI>().DevZigzagWays ?? "none";
                case "paths shown":
                    // Whether the lines are really drawn: on the Great Lodge screen the lines of the builders, on the map the lines of the map beavers.
                    return YesNo(DevView.PathsShown && (Need<VillageUI>().DevLodgeOpen ? Need<VillageUI>().DevPathsDrawn : Need<DevGrid>().PathsDrawn));
                case "path names shown": return YesNo(DevView.PathNamesShown);
                case "forest trees": return SmoothWorld.Instance.Forest.Count.ToString(CultureInfo.InvariantCulture);
                case "forest old trees": return SmoothWorld.Instance.OldTrees.ToString(CultureInfo.InvariantCulture);
                case "forest trees in area": return SmoothWorld.Instance.DevTreesInArea().ToString(CultureInfo.InvariantCulture);
                case "forest problems": return SmoothWorld.Instance.DevForestProblems() ?? "none";
                case "mountains": return SmoothWorld.Instance.Mountains.Count.ToString(CultureInfo.InvariantCulture);
                case "mountain obstacles": return SmoothWorld.Instance.DevMountainObstacles().ToString(CultureInfo.InvariantCulture);
                case "mountain rectangles": return MountainMath.MergeGrounds(SmoothWorld.Instance.Mountains, SmoothWorld.Instance.Config.mountainWidth, SmoothWorld.Instance.WorldBounds.xMin, SmoothWorld.Instance.WorldBounds.yMin).Count.ToString(CultureInfo.InvariantCulture);
                case "mountain overlap": return SmoothWorld.Instance.DevMountainOverlap();
                case "mountain empty cells": return SmoothWorld.Instance.DevMountainEmptyCells();
                case "mountain problems": return SmoothWorld.Instance.DevMountainProblems() ?? "none";
                case "mountains on paths": return SmoothWorld.Instance.DevMountainsOnPaths() ?? "none";
                case "paths blocked by landscape": return SmoothWorld.Instance.DevPathsBlockedByLandscape() ?? "none";
                case "flint work point problems": return SmoothWorld.Instance.DevFlintWorkProblems() ?? "none";
                case "flint cells": return SmoothWorld.Instance.DevFlintCells();
                case "far small texts": return Need<DevInspector>().DevSmallTexts().ToString(CultureInfo.InvariantCulture);
                case "frame rate": return (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0", CultureInfo.InvariantCulture);
                case "memory mb": return (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576L).ToString(CultureInfo.InvariantCulture);
                case "zoom now": return Need<CameraPanner>().Zoom.ToString("0.000", CultureInfo.InvariantCulture);
                case "far zoom": return YesNo(Need<CameraPanner>().DevFarthest && Need<CameraPanner>().Zoom < SmoothWorld.Instance.Config.minZoom);
                case "map off graph worst": return VillageVisuals.DevMapOffGraphWorst(out _).ToString("0", CultureInfo.InvariantCulture);
                case "map off graph report": { VillageVisuals.DevMapOffGraphWorst(out string report); return report; }
                case "map route problems": return VillageVisuals.DevMapProblems();
                case "map graph fallbacks": return BeaverWalk.DevFallbackWays.ToString(CultureInfo.InvariantCulture);
                case "map graph ways": return BeaverWalk.DevGraphWays.ToString(CultureInfo.InvariantCulture);
                case "door state": return VillageVisuals.DevMapDoorState + "/" + Need<VillageUI>().DevDoorState;
                case "lodge burrow door state": return Need<VillageUI>().DevDoorState;
                case "map door state": return VillageVisuals.DevMapDoorState;
                case "door open when beaver at threshold": return YesNo(Need<VillageUI>().DevDoorOpenAtBeaver && BeaverWalk.DevDoorShut == 0f);
                case "door closed when no beaver near": return YesNo(Need<VillageUI>().DevDoorClosedWhenAlone && (VillageVisuals.LodgeGate.Open || VillageVisuals.LodgeGate.Users == 0));
                case "beaver alpha": return Need<VillageUI>().DevBuilderMinAlpha.ToString("0.00", CultureInfo.InvariantCulture);
                case "beaver starts at lodge door": return YesNo(BeaverWalk.DevStarts > 0f && BeaverWalk.DevStartWorst < 0.02f * Camera.main.orthographicSize * 2f * Camera.main.aspect);
                case "lodge burrow door used": return Need<VillageUI>().DevDoorUsed;
                case "map beaver path crosses obstacle": return YesNo(!VillageVisuals.DevMapWaysClear);
                case "map beaver work point centred": return YesNo(VillageVisuals.DevPlotWorkPointsCentred);
                case "beaver path crosses obstacle": return YesNo(Need<VillageUI>().DevPathsCross);
                case "beaver work point centred": return YesNo(Need<VillageUI>().DevWorkPointsCentred);
                case "beaver work point outside building": return YesNo(Need<VillageUI>().DevWorkPointsOutside);
                case "beaver start at door": return YesNo(Need<VillageUI>().DevStartsAtDoor);
                case "beaver visible at screen bottom": return YesNo(Need<VillageUI>().DevBuilderAtBottom);
                case "lodge builder work changes": return Need<VillageUI>().DevWorkChanges.ToString(CultureInfo.InvariantCulture);
                case "instant transitions": return Bool(VillageUI.InstantTransitions);
                case "farthest view": return Bool(Need<CameraPanner>().DevFarthest);
                case "whole map": return Bool(Need<CameraPanner>().DevWholeWorldVisible);
            }
            if (key == "bridge" && q.Length >= 3)
            {
                BridgeManager bridge = Bridge(q[1]);
                switch (q[2].ToLowerInvariant())
                {
                    case "level": return bridge.Level.ToString(CultureInfo.InvariantCulture);
                    case "phase": return bridge.Phase.ToString();
                    case "builders": return bridge.BuilderCount.ToString(CultureInfo.InvariantCulture);
                }
            }
            throw new ScenarioError("unknown question: " + string.Join(" ", q));
        }

        static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        static string Bool(bool value) => value ? "true" : "false";
        static string YesNo(bool value) => value ? "yes" : "no";

        // Every button of the open window stands wholly inside the frame, at least 3 percent of the height of the window over
        // the bottom bar (the rule of WindowGaps). The frame is the picture named as the windows name it.
        static string ButtonsInside()
        {
            int windows = 0;
            foreach (Image frame in Object.FindObjectsByType<Image>())
            {
                if (!frame.gameObject.activeInHierarchy) continue;
                RectTransform panel = frame.rectTransform;
                WindowSpec spec = WindowGaps.Find(frame.name, panel.rect.height);
                if (spec == null) continue;
                windows++;
                float bar = spec.BottomInset + WindowGaps.Share * spec.Height, side = spec.SideInset;
                foreach (Button button in panel.GetComponentsInChildren<Button>(false))
                {
                    var corners = new Vector3[4];
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    float low = float.MaxValue, left = float.MaxValue, right = float.MinValue;
                    foreach (Vector3 c in corners)
                    {
                        Vector3 p = panel.InverseTransformPoint(c);
                        low = Mathf.Min(low, p.y);
                        left = Mathf.Min(left, p.x);
                        right = Mathf.Max(right, p.x);
                    }
                    float fromBottom = low - panel.rect.yMin;
                    if (fromBottom < bar - 0.5f)
                        return "no: " + spec.Name + " " + button.name + " is " + (fromBottom / spec.Height * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "% from the bottom edge, needs " + (bar / spec.Height * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
                    if (left < panel.rect.xMin + side - 0.5f || right > panel.rect.xMax - side + 0.5f)
                        return "no: " + spec.Name + " " + button.name + " leaves the frame at the side";
                }
            }
            return windows == 0 ? "no: no window with a frame is open" : "yes";
        }

        // The title of every open window keeps 3 percent of the height of the window from the top bar (windows with a ribbon have no title to measure).
        static string TitleGap()
        {
            int titles = 0;
            foreach (Image frame in Object.FindObjectsByType<Image>())
            {
                if (!frame.gameObject.activeInHierarchy) continue;
                RectTransform panel = frame.rectTransform;
                WindowSpec spec = WindowGaps.Find(frame.name, panel.rect.height);
                if (spec == null || spec.TitleHeight <= 0f) continue;
                foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (!text.name.EndsWith("Title") || text.name.Contains("Card") || text.name.Contains("Quest")) continue;
                    var corners = new Vector3[4];
                    text.rectTransform.GetWorldCorners(corners);
                    float top = float.MinValue;
                    foreach (Vector3 c in corners) top = Mathf.Max(top, panel.InverseTransformPoint(c).y);
                    float gap = (panel.rect.yMax - spec.TopInset - top) / spec.Height;
                    titles++;
                    if (gap < WindowGaps.Share - 0.0005f)
                        return "no: " + spec.Name + " " + text.name + " is " + (gap * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "% from the top bar, needs 3%";
                }
            }
            return titles == 0 ? "no: no window with a title is open" : "yes";
        }

        // The market: the track is 70 percent of the paper wide at least, the row and the handle 72 high, the handle 72 wide.
        static string MarketSlider()
        {
            foreach (Slider slider in Object.FindObjectsByType<Slider>())
            {
                if (!slider.gameObject.activeInHierarchy || slider.handleRect == null) continue;
                RectTransform panel = null;
                for (Transform t = slider.transform; t != null; t = t.parent)
                    if (t.name == WindowGaps.Market.Name) { panel = (RectTransform)t; break; }
                if (panel == null) continue;
                var track = new Vector3[4];
                var handle = new Vector3[4];
                ((RectTransform)slider.transform).GetWorldCorners(track);
                Transform face = slider.handleRect.Find("Face"); // the picture that is seen, not only the area that is touched
                ((RectTransform)(face != null ? face : slider.handleRect)).GetWorldCorners(handle);
                float trackW = panel.InverseTransformPoint(track[2]).x - panel.InverseTransformPoint(track[0]).x;
                float trackH = panel.InverseTransformPoint(track[2]).y - panel.InverseTransformPoint(track[0]).y;
                float handleW = panel.InverseTransformPoint(handle[2]).x - panel.InverseTransformPoint(handle[0]).x;
                float handleH = panel.InverseTransformPoint(handle[2]).y - panel.InverseTransformPoint(handle[0]).y;
                float paper = panel.rect.width - 2f * WindowGaps.Market.SideInset;
                string numbers = " (track " + trackW.ToString("0", CultureInfo.InvariantCulture) + "x" + trackH.ToString("0", CultureInfo.InvariantCulture)
                               + ", handle " + handleW.ToString("0", CultureInfo.InvariantCulture) + "x" + handleH.ToString("0", CultureInfo.InvariantCulture) + ", paper " + paper.ToString("0", CultureInfo.InvariantCulture) + ")";
                if (trackW < paper * 0.7f - 0.5f) return "no: the track is narrower than 70% of the paper" + numbers;
                if (trackH < 72f - 0.5f || handleW < 72f - 0.5f || handleH < 72f - 0.5f) return "no: the track or the handle is smaller than 72" + numbers;
                return "yes";
            }
            return "no: the market slider is not open";
        }

        static bool Covers(Bounds a, Bounds b) => a.min.x < b.max.x - 0.01f && b.min.x < a.max.x - 0.01f && a.min.y < b.max.y - 0.01f && b.min.y < a.max.y - 0.01f;

        // Pairs of things that cover each other: on the Great Lodge screen its buildings, texts, Back and houses; on the map the signs and buildings of the plots, the sources and the Great Lodge.
        static int PlotsOverlap()
        {
            var screen = Need<VillageUI>();
            if (screen.DevLodgeOpen) return LodgeScreen.Overlaps(screen.DevScreenBoxes) + screen.DevSignProblems;
            var all = VillageVisuals.DevBoxes(out _).Select(p => p.Value).ToList();
            int count = 0;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (Covers(all[i], all[j])) count++;
            return count;
        }

        // The positions of everything on the map, with the squares of the dev grid, in Captures (before and after a change of the layout).
        static string DumpLayout(string name)
        {
            SmoothWorld art = SmoothWorld.Instance;
            if (art == null) return "no map";
            WorldConfig config = art.Config;
            float cell = Mathf.Max(0.5f, config.devGridCell);
            Rect area = art.WorldBounds;
            int left = DevGridMath.First(area.xMin, cell), top = DevGridMath.Last(area.yMax, cell);
            Func<Vector3, string> square = w => DevGridMath.Cell(DevGridMath.First(w.x, cell) - left, top - DevGridMath.Last(w.y, cell));
            var sb = new System.Text.StringBuilder();
            Func<string, Vector3, string> line = (what, w) => string.Format(CultureInfo.InvariantCulture, "{0,-28} world ({1:0.00}, {2:0.00}) square {3}\n", what, w.x, w.y, square(w));
            sb.AppendFormat(CultureInfo.InvariantCulture, "map rows {0}, pixels per unit {1}, grid cell {2}\nworld bounds x {3:0.0}..{4:0.0} y {5:0.0}..{6:0.0}\ncamera start map ({7:0}, {8:0})\n",
                art.MapRows, config.mapPixelsPerUnit, cell, area.xMin, area.xMax, area.yMin, area.yMax, config.cameraStart.x, config.cameraStart.y);
            sb.Append(line("start house (feet)", art.HousePosition));
            sb.Append(line("great lodge (feet)", art.WorldPoint(config.greatLodgeFoot.x, config.greatLodgeFoot.y)));
            foreach (PlotDef p in VillageDefaults.Plots()) sb.Append(line("plot " + p.id, art.WorldPoint(p.x, p.row)));
            foreach (SourceDef s in VillageDefaults.Sources()) sb.Append(line("source " + s.id, art.WorldPoint(s.x, s.row)));
            for (int i = 0; i < (config.bridgeRows != null ? config.bridgeRows.Length : 0); i++)
            {
                BridgeSpot b = art.Bridge(i, BridgeDeck.LayoutAspect);
                sb.Append(line("bridge " + (i + 1), new Vector3(b.CenterX, b.CenterY, 0f)));
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0,-28} banks at its row: left {1:0} right {2:0} (map pixels)\n", "", art.BankColumn(false, config.bridgeRows[i]), art.BankColumn(true, config.bridgeRows[i]));
            }
            foreach (KeyValuePair<string, Bounds> p in VillageVisuals.DevBoxes(out _)) sb.Append(line("box " + p.Key, p.Value.center));
            Directory.CreateDirectory(DevCapture.Folder);
            string file = Path.Combine(DevCapture.Folder, "base_layout_" + new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray()) + ".txt");
            File.WriteAllText(file, sb.ToString());
            return "ok: " + file;
        }

        // The padlocks that are shown on the signs of the map (there are none: it must be 0).
        static int MapPadlocks()
        {
            int count = 0;
            foreach (VillageVisuals.SourceSpot s in VillageVisuals.Sources) if (s.padlock != null && s.padlock.enabled) count++;
            foreach (VillageVisuals.PlotSpot p in VillageVisuals.Plots) if (p.padlock != null && p.padlock.enabled) count++;
            return count;
        }

        // The two lines of the preview of the market stay clear of the wooden bar between the panels (the picture of the window).
        static string MarketPreviewOverlaps()
        {
            foreach (Image frame in Object.FindObjectsByType<Image>())
            {
                if (!frame.gameObject.activeInHierarchy || frame.name != WindowGaps.Market.Name) continue;
                RectTransform panel = frame.rectTransform;
                var bar = new ScreenBox(-WindowGaps.MarketDividerHalf, WindowGaps.MarketDividerBottom, 2f * WindowGaps.MarketDividerHalf, WindowGaps.MarketDividerTop - WindowGaps.MarketDividerBottom);
                int touching = 0;
                foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (!text.name.StartsWith("Preview")) continue;
                    var corners = new Vector3[4];
                    text.rectTransform.GetWorldCorners(corners);
                    Vector3 a = panel.InverseTransformPoint(corners[0]), b = panel.InverseTransformPoint(corners[2]);
                    // The letters themselves, not the empty part of the box.
                    float half = Mathf.Min(text.preferredWidth, b.x - a.x) * 0.5f, middle = (a.x + b.x) * 0.5f;
                    if (new ScreenBox(middle - half, a.y, half * 2f, b.y - a.y).Overlaps(bar)) touching++;
                }
                return touching.ToString(CultureInfo.InvariantCulture);
            }
            return "no: the market is not open";
        }

        // The panel of the window that is really on the screen (not only a flag that says it is open): its name, or "none".
        static string ShownWindow()
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            var corners = new Vector3[4];
            foreach (RectTransform rect in Object.FindObjectsByType<RectTransform>())
            {
                if (rect.name != "MarketPanel" && rect.name != "OrdersPanel" && rect.name != "QuestPanel" && rect.name != "StoragePanel" && rect.name != "ConstructionPanel") continue;
                if (!rect.gameObject.activeInHierarchy) continue;
                rect.GetWorldCorners(corners);
                var seen = new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                if (seen.width > 100f && seen.height > 100f && screen.Overlaps(seen)) return rect.name;
            }
            return "none";
        }

        static bool AnyWindow() => TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen;

        static bool SignVisible(string name)
        {
            string n = Norm(name);
            foreach (VillageVisuals.SourceSpot s in VillageVisuals.Sources)
                if (Norm(s.def.id) == n || Norm(Texts.Get("source." + s.def.id)) == n) return s.sign != null && s.root.gameObject.activeInHierarchy && s.sign.gameObject.activeInHierarchy;
            VillageVisuals.PlotSpot plot = VillageVisuals.FindPlot(Plot(name).id);
            return plot != null && plot.root.gameObject.activeInHierarchy && plot.sign.gameObject.activeInHierarchy;
        }

        static bool SignGray(string name)
        {
            string n = Norm(name);
            foreach (VillageVisuals.SourceSpot s in VillageVisuals.Sources)
                if (Norm(s.def.id) == n || Norm(Texts.Get("source." + s.def.id)) == n) return s.board != null && s.board.color.r < 0.9f;
            VillageVisuals.PlotSpot plot = VillageVisuals.FindPlot(Plot(name).id);
            return plot != null && plot.board != null && plot.board.color.r < 0.9f;
        }

        // The names of the signs on one bank (the Great Lodge counts: it stands on the left one), or how many.
        static string Signs(bool left, bool count)
        {
            var names = new List<string>();
            if (left)
            {
                if (VillageVisuals.Lodge != null) names.Add(Texts.Get("building.lodge"));
                foreach (VillageVisuals.SourceSpot s in VillageVisuals.Sources)
                    if (s.sign != null && s.root.gameObject.activeInHierarchy) names.Add(Texts.Get("source." + s.def.id));
            }
            else
            {
                foreach (VillageVisuals.PlotSpot p in VillageVisuals.Plots)
                    if (p.root.gameObject.activeInHierarchy && p.sign.gameObject.activeInHierarchy) names.Add(Texts.Get("building." + p.def.id));
            }
            return count ? names.Count.ToString(CultureInfo.InvariantCulture) : string.Join("|", names);
        }

        // Two trips with a beaver in both, or the same trip twice.
        static int Duplicates()
        {
            var trips = Need<TripManager>().Logic.Trips;
            int duplicates = trips.Count - trips.Select(t => t.id).Distinct().Count();
            var seen = new HashSet<int>();
            foreach (Trip t in trips)
                foreach (int beaver in t.beaverIds)
                    if (!seen.Add(beaver)) duplicates++;
            return duplicates;
        }
    }
}
#endif
