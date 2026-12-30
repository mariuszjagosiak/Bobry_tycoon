using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The windows of the game (uGUI, built from code when first needed):
    /// "Send beavers to the forest", "All beavers are busy.", "Boost trip" and "Already boosted.".
    /// The boost ad is a FAKE for now: a "Placeholder ad" panel for 2 seconds, then the boost.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TripWindows : MonoBehaviour
    {
        const float ButtonSide = 225f;
        static float ButtonRow => WindowGaps.Trip.ButtonY;

        enum Mode { None, Send, Message, Boost, BuildBridge, BridgeBoost }

        /// <summary>True while a window is open (taps on the forest are ignored then).</summary>
        public static bool IsOpen { get; private set; }
        public static TripWindows Instance { get; private set; }

        TripManager trips;
        BridgeManager bridge;
        GameObject root;
        GameObject stepper;
        TMP_Text titleText;
        TMP_Text bodyText;
        TMP_Text adNote; // under a grey ad button: why there is no ad
        TMP_Text countText;
        Button minusButton;
        Button plusButton;
        Button primaryButton;
        Button secondaryButton;
        TMP_Text primaryLabel;
        TMP_Text secondaryLabel;
        Image goodsIcon;
        ResourceType goods; // of the place the send window is open for // what the next trip fetches
        RectTransform primaryRect;
        RectTransform secondaryRect;

        Mode mode = Mode.None;
        int count = 1;
        Trip boostTrip;
        bool adRunning;

        public void Init(TripManager tripManager)
        {
            trips = tripManager;
        }

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
            Instance = this;
        }

        void OnDestroy()
        {
            IsOpen = false;
            if (Instance == this) Instance = null;
        }

        // ---- opening the windows ----

        /// <summary>The window of one place (forest, clay pit, flint field), or why nobody can go there.</summary>
        public void ShowSend(ResourceType type)
        {
            if (IsOpen || trips == null || !trips.CanFetch(type)) return;
            EnsureBuilt();

            string title = Texts.Get(ExpeditionPlaces.TitleKey(type));
            if (trips.IsFull(type))
            {
                ShowMessage(Texts.Get("storage.full"), title);
                return;
            }

            if (trips.FreeCount < 1)
            {
                ShowMessage(Texts.Get("trip.busy"), title);
                return;
            }

            goods = type;
            mode = Mode.Send;
            count = trips.FreeCount; // the most natural start: send everybody
            titleText.text = title;
            SetButtons(Texts.Get("trip.send"), Texts.Get("common.cancel"));
            stepper.SetActive(true);
            OpenRoot();
            goodsIcon.sprite = ResourceIcons.Get(type);
            goodsIcon.gameObject.SetActive(true);
            RefreshSend();
        }

        /// <summary>The boost window of a running trip (or "Already boosted.").</summary>
        public void ShowBoost(Trip trip)
        {
            if (IsOpen || trips == null || trip == null) return;
            EnsureBuilt();

            if (trips.IsWaiting(trip))
            {
                ShowMessage(Texts.Get(trips.NeedsConnection(trip) ? "time.connect" : "trip.waiting"));
                return;
            }

            if (trip.boosted)
            {
                ShowMessage(Texts.Get("boost.already"));
                return;
            }

            mode = Mode.Boost;
            boostTrip = trip;
            titleText.text = Texts.Get("trip.boostTitle");
            SetButtons(Texts.Get("boost.watch"), Texts.Get("boost.no"));
            RaiseButtons();
            stepper.SetActive(false);
            adRunning = false;
            RefreshBoost();
            OpenRoot();
        }

        /// <summary>The window of a bridge: build or upgrade, boost, or (at the highest level) its information.</summary>
        public void ShowBridge(BridgeManager target)
        {
            if (IsOpen || target == null) return;
            bridge = target; // the bridge this window is about
            EnsureBuilt();

            BridgeWindow kind = BridgeUi.Window(bridge.Phase, bridge.Level, bridge.Next != null);
            if (kind == BridgeWindow.Boost)
            {
                if (bridge.NeedsConnection)
                {
                    ShowMessage(Texts.Get("time.connect"), bridge.Name);
                    return;
                }
                if (bridge.Boosted && !bridge.WaitingForAnimals) // waiting: the window with the time and why
                {
                    ShowMessage(Texts.Get("boost.already"), bridge.Name);
                    return;
                }
                mode = Mode.BridgeBoost;
                titleText.text = Texts.Get("bridge.boostTitle");
                SetButtons(Texts.Get("boost.watch"), Texts.Get("boost.no"));
                RaiseButtons();
                stepper.SetActive(false);
                adRunning = false;
                RefreshBridgeBoost();
                OpenRoot();
            }
            else if (kind == BridgeWindow.Max)
            {
                ShowMessage(Texts.Get("sign.max") + "\n" +
                            (bridge.TollEnabled ? TollText(bridge) + Texts.Get("bridge.interval", TimeFormatter.Format(bridge.CrossingInterval))
                                                : Texts.Get("bridge.visitors")),
                            Texts.Get("bridge.maxTitle", bridge.Name, bridge.Level));
            }
            else
            {
                if (bridge.FreeBeavers < 1)
                {
                    // No sign shows the level and the cost any more, so they are told here too.
                    BridgeLevel next = bridge.Next;
                    ShowMessage(Texts.Get("bridge.levels", bridge.Level, bridge.Level + 1) + "\n" +
                                Texts.Get("bridge.cost", CostText.HaveNeed(bridge.OwnedWood, next.woodCost)) + "\n" +
                                Texts.Get("trip.busy"), bridge.Name);
                    return;
                }
                mode = Mode.BuildBridge;
                count = 1; // one beaver to start with, the player adds more with +
                titleText.text = Texts.Get(kind == BridgeWindow.Build ? "bridge.buildTitle" : "bridge.upgradeTitle", bridge.Name);
                SetButtons(Texts.Get(kind == BridgeWindow.Build ? "bridge.build" : "bridge.upgrade"), Texts.Get("common.cancel"));
                stepper.SetActive(true);
                OpenRoot();
                RefreshBuild();
            }
        }

        // One line for each animal, for example "A hare pays 1 carrot."
        static string TollText(BridgeManager bridge)
        {
            var sb = new System.Text.StringBuilder();
            foreach (TollAnimal animal in bridge.Animals)
            {
                var pays = new System.Text.StringBuilder();
                for (int i = 0; i < animal.Pays.Length; i++)
                {
                    if (i > 0) pays.Append(Texts.Get("bridge.and"));
                    TollPart part = animal.Pays[i];
                    pays.Append(NumberFormatter.Amount(part.Amount)).Append(' ')
                        .Append(ResourceNames.Word(part.Resource, part.Amount).ToLowerInvariant());
                }
                sb.Append(Texts.Get("bridge.pays", animal.Name, pays.ToString())).Append('\n');
            }
            return sb.ToString();
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public string DevTitle => IsOpen && titleText != null ? titleText.text : "";
        public string DevBody => IsOpen && bodyText != null ? bodyText.text : "";
        public string DevIcon => IsOpen && goodsIcon != null && goodsIcon.gameObject.activeInHierarchy ? goods.ToString() : "none";
        public double DevSeconds => trips == null ? 0.0 : trips.SecondsFor(goods);
        public double DevLoad => trips == null ? 0.0 : trips.PreviewLoad(count, goods);

        /// <summary>Scenarios: sets the number of beavers in the send window and presses "Send".</summary>
        public string DevSend(int beavers)
        {
            if (!IsOpen || mode != Mode.Send) return "no send window is open";
            count = beavers;
            RefreshSend();
            if (!IsOpen || count != beavers) return "cannot send " + beavers + " beavers";
            OnPrimary();
            return null;
        }
#endif

        void ShowMessage(string text, string title = "")
        {
            mode = Mode.Message;
            titleText.text = title;
            bodyText.text = text;
            SetButtons(Texts.Get("common.ok"), null);
            stepper.SetActive(false);
            OpenRoot();
        }

        void OpenRoot()
        {
            adRunning = false;
            goodsIcon.gameObject.SetActive(false); // only the window of a place shows it
            root.SetActive(true);
            IsOpen = true;
        }

        void Close()
        {
            if (root != null) root.SetActive(false);
            IsOpen = false;
            mode = Mode.None;
            boostTrip = null;
        }

        // ---- refreshing the texts ----

        void Update()
        {
            if (!IsOpen || trips == null) return;

            if (mode == Mode.Send) RefreshSend();
            else if (mode == Mode.BuildBridge)
            {
                if (bridge.Phase == BridgePhase.Building || bridge.Next == null) Close();
                else RefreshBuild();
            }
            else if (mode == Mode.BridgeBoost && !adRunning)
            {
                if (bridge.Phase != BridgePhase.Building) Close(); // the construction ended while the window was open
                else RefreshBridgeBoost();
            }
            else if (mode == Mode.Boost && !adRunning)
            {
                if (!trips.IsRunning(boostTrip) || trips.IsWaiting(boostTrip)) Close(); // the trip came back while the window was open
                else RefreshBoost();
            }
        }

        // No free task slot: only the message and "Close". Returns true if the message is shown.
        bool ApplySlotsFull(bool full)
        {
            full = TaskSlotLogic.SlotsFullMessage(full ? 0 : 1);
            stepper.SetActive(!full);
            primaryButton.gameObject.SetActive(!full);
            secondaryLabel.text = Texts.Get(full ? "common.close" : "common.cancel");
            secondaryRect.anchoredPosition = new Vector2(full ? 0f : ButtonSide, ButtonRow);
            if (full) bodyText.text = Texts.Get("slots.full");
            return full;
        }

        void RefreshSend()
        {
            int free = trips.FreeCount;
            if (free < 1) { Close(); return; }
            int max = TaskSlotLogic.MaxBeavers(free, trips.MaxBeavers);
            count = Mathf.Clamp(count, 1, max);
            bool slot = trips.FreeSlots > 0;
            if (ApplySlotsFull(!slot)) return;
            countText.text = count.ToString();
            bodyText.text = (trips.MaxBeavers > 0 ? Texts.Get("trip.freeMax", free, trips.MaxBeavers) : Texts.Get("trip.free", free)) + "\n" +
                            Texts.Get("trip.load", NumberFormatter.Format(trips.PreviewLoad(count, goods)),
                                      ResourceNames.Word(goods, trips.PreviewLoad(count, goods)).ToLowerInvariant()) + "\n" +
                            Texts.Get("trip.time", TimeFormatter.Format(trips.SecondsFor(goods)));
            bool noRoom = trips.IsFull(goods);
            if (noRoom) bodyText.text += "\n" + Red(Texts.Get("storage.full"));
            minusButton.interactable = count > 1;
            plusButton.interactable = count < max;
            primaryButton.interactable = !noRoom && !adRunning;
        }

        void RefreshBuild()
        {
            int free = bridge.FreeBeavers;
            BridgeLevel next = bridge.Next;
            if (free < 1 || next == null) { Close(); return; }
            int max = TaskSlotLogic.MaxBeavers(free, next.maxBuilders);
            count = Mathf.Clamp(count, 1, max);
            bool slot = bridge.FreeSlots > 0;
            if (ApplySlotsFull(!slot)) return;

            countText.text = count.ToString();
            bool tooSmall = BridgeLogic.StorageTooSmall(next.woodCost, bridge.WoodLimit, bridge.OwnedWood);
            bodyText.text = Texts.Get("bridge.levels", bridge.Level, bridge.Level + 1) + "\n" +
                            Texts.Get("bridge.freeBuilders", free, next.maxBuilders) + "\n" +
                            Texts.Get("bridge.cost", CostText.HaveNeed(bridge.OwnedWood, next.woodCost)) + "\n" +
                            (tooSmall ? Red(Texts.Get("storage.tooSmall", NumberFormatter.Format(next.woodCost)))
                                      : Texts.Get("trip.time", TimeFormatter.Format(bridge.BuildSecondsFor(count))));
            minusButton.interactable = count > 1;
            plusButton.interactable = count < max;
            primaryButton.interactable = !tooSmall && !adRunning;
        }

        static string Red(string text) => "<color=#C0261A>" + text + "</color>";

        void RefreshBridgeBoost()
        {
            double remaining = bridge.RemainingBuildSeconds();
            double after = remaining * Mathf.Clamp01(bridge.BoostFactor);
            bodyText.text = Texts.Get("bridge.builders", bridge.BuilderCount) + "   " +
                            Texts.Get("bridge.levels", bridge.Level, bridge.TargetLevel) + "\n" +
                            Texts.Get("bridge.progress", Mathf.FloorToInt((float)(bridge.Progress * 100.0))) + "\n" +
                            Texts.Get("trip.boostLeft", TimeFormatter.Format(remaining), TimeFormatter.Format(after)) +
                            (bridge.WaitingForAnimals ? "\n" + Texts.Get("bridge.waitAnimals") : "") +
                            (bridge.NeedsConnection ? "\n" + Texts.Get("time.connect") : "");
            RefreshAdButton(!bridge.Boosted && remaining > 0.0);
        }

        void RefreshBoost()
        {
            double remaining = trips.RemainingSeconds(boostTrip);
            double after = remaining * Mathf.Clamp01(trips.BoostFactor);
            bodyText.text = Texts.Get("trip.boostLeft", TimeFormatter.Format(remaining), TimeFormatter.Format(after));
            RefreshAdButton(true);
        }

        // ---- button actions ----

        void OnPlus() { count++; RefreshCounter(); }
        void OnMinus() { count--; RefreshCounter(); }

        void RefreshCounter()
        {
            if (mode == Mode.BuildBridge) RefreshBuild();
            else RefreshSend();
        }

        void OnPrimary()
        {
            if (adRunning) return;
            switch (mode)
            {
                case Mode.Send:
                    int toSend = count;
                    Close();
                    trips.Send(toSend, goods);
                    break;
                case Mode.Boost:
                    Trip tripToBoost = boostTrip;
                    WatchAd(() =>
                    {
                        // The trip may have ended during the ad: then there is nothing to boost.
                        if (tripToBoost != null && trips.IsRunning(tripToBoost)) trips.Boost(tripToBoost);
                    });
                    break;
                case Mode.BridgeBoost:
                    WatchAd(() =>
                    {
                        if (bridge.Phase == BridgePhase.Building) bridge.Boost();
                    });
                    break;
                case Mode.BuildBridge:
                    int builders = count;
                    Close();
                    if (!bridge.TryBuild(builders, out string error))
                    {
                        if (error == "not enough wood") ShowMessage(Texts.Get("bridge.noWood"));
                        else if (error == "all beavers are busy") ShowMessage(Texts.Get("trip.busy"));
                        else if (error == "No free task slot") ShowMessage(Texts.Get("slots.none"));
                        else Debug.LogWarning("Bridge: could not start building: " + error);
                    }
                    break;
                default:
                    Close();
                    break;
            }
        }

        void OnSecondary()
        {
            if (adRunning) return;
            Close();
        }

        // The ad is a choice: without one nothing happens and the window stays as it was.
        void WatchAd(Action afterAd)
        {
            if (!RewardedAds.Current.Available) return;
            adRunning = true;
            primaryButton.interactable = false;
            secondaryButton.interactable = false;
            RewardedAds.Current.Show(watched =>
            {
                if (watched) afterAd();
                adRunning = false;
                Close();
            });
        }

        void RefreshAdButton(bool wanted)
        {
            AdButtonState state = RewardedAds.Button(wanted && !adRunning);
            adNote.text = state.NoteKey == null ? "" : Texts.Get(state.NoteKey);
            primaryButton.interactable = state.Enabled;
        }

        // ---- building the windows from code ----

        void SetButtons(string primary, string secondary)
        {
            primaryLabel.text = primary;
            adNote.text = "";
            primaryButton.gameObject.SetActive(true);
            primaryButton.interactable = true;
            primaryRect.anchoredPosition = new Vector2(secondary == null ? 0f : -ButtonSide, ButtonRow);

            secondaryButton.gameObject.SetActive(secondary != null);
            if (secondary != null)
            {
                secondaryLabel.text = secondary;
                secondaryButton.interactable = true;
                secondaryRect.anchoredPosition = new Vector2(ButtonSide, ButtonRow);
            }
        }

        void RaiseButtons()
        {
            primaryRect.anchoredPosition = new Vector2(AdLayout.WindowButtonX, AdLayout.WindowButtonY);
            secondaryRect.anchoredPosition = new Vector2(-AdLayout.WindowButtonX, AdLayout.WindowButtonY);
        }

        void EnsureBuilt()
        {
            if (root != null) return;
            UiKit.EnsureEventSystem();

            // Canvas on top of everything, reference size 1920x1080.
            root = UiKit.MakeCanvas("WindowsCanvas", transform, 1000).gameObject;
            var center = new Vector2(0.5f, 0.5f);

            // Dark background over the whole screen (also blocks clicks behind the window).
            RectTransform dim = UiKit.MakeImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);

            Transform panel = UiKit.MakePicture("Panel", dim, UiSkin.PlainWindow, new Vector2(AdLayout.WindowWidth, AdLayout.WindowHeight), Vector2.zero, 85f, true).transform;
            titleText = UiKit.MakeText("Title", panel, "", 60, UiKit.Ink, new Vector2(960f, 90f), center, new Vector2(0f, 220f), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(titleText, 34f);
            bodyText = UiKit.MakeText("Body", panel, "", 40, UiKit.Ink, new Vector2(950f, 210f), center, new Vector2(0f, 70f), TextAnchor.MiddleCenter);
            UiKit.Shrink(bodyText, 24f);

            // Row with "-", the number and "+" (only in the send window).
            stepper = new GameObject("Stepper", typeof(RectTransform));
            stepper.transform.SetParent(panel, false);
            ((RectTransform)stepper.transform).anchoredPosition = new Vector2(0f, -85f);
            minusButton = UiKit.MakeButton("MinusButton", stepper.transform, "-", ButtonSkin.Brown,
                new Vector2(110f, 90f), center, new Vector2(-170f, 0f), 60, out _);
            plusButton = UiKit.MakeButton("PlusButton", stepper.transform, "+", ButtonSkin.Green,
                new Vector2(110f, 90f), center, new Vector2(170f, 0f), 60, out _);
            countText = UiKit.MakeText("Count", stepper.transform, "1", 70, UiKit.Ink, new Vector2(160f, 90f), center, Vector2.zero, TextAnchor.MiddleCenter, true);
            goodsIcon = UiKit.MakePicture("GoodsIcon", stepper.transform, ResourceIcons.Get(ResourceType.Wood),
                new Vector2(110f, 110f), new Vector2(340f, 0f));
            minusButton.onClick.AddListener(OnMinus);
            plusButton.onClick.AddListener(OnPlus);

            primaryButton = UiKit.MakeButton("PrimaryButton", panel, "", ButtonSkin.Green,
                new Vector2(420f, WindowGaps.Trip.ButtonHeight), center, new Vector2(-ButtonSide, ButtonRow), 40, out primaryLabel);
            secondaryButton = UiKit.MakeButton("SecondaryButton", panel, "", ButtonSkin.Brown,
                new Vector2(420f, WindowGaps.Trip.ButtonHeight), center, new Vector2(ButtonSide, ButtonRow), 40, out secondaryLabel);
            primaryRect = (RectTransform)primaryButton.transform;
            secondaryRect = (RectTransform)secondaryButton.transform;
            adNote = UiKit.MakeText("AdNote", panel, "", AdLayout.WindowNoteSize, UiKit.Ink, new Vector2(AdLayout.WindowNote.Width, AdLayout.WindowNote.Height), center,
                new Vector2(AdLayout.WindowNote.X + AdLayout.WindowNote.Width * 0.5f, AdLayout.WindowNote.Y + AdLayout.WindowNote.Height * 0.5f), TextAnchor.MiddleCenter);
            UiKit.Shrink(adNote, 18f);
            primaryButton.onClick.AddListener(OnPrimary);
            secondaryButton.onClick.AddListener(OnSecondary);

            root.SetActive(false);
        }
    }
}
