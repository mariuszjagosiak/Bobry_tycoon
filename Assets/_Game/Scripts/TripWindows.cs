using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The windows of the game (uGUI, built from code when first needed):
    /// "Send beavers to the forest", "All beavers are busy.", "Boost trip" and "Already boosted.".
    /// The boost ad is a FAKE for now: a "Placeholder ad" panel for 2 seconds, then the boost.
    /// </summary>
    public class TripWindows : MonoBehaviour
    {
        const float FakeAdSeconds = 2f;

        enum Mode { None, Send, Message, Boost, BuildBridge, BridgeBoost }

        /// <summary>True while a window is open (taps on the forest are ignored then).</summary>
        public static bool IsOpen { get; private set; }
        public static TripWindows Instance { get; private set; }

        TripManager trips;
        BridgeManager bridge;
        Font font;
        GameObject root;
        GameObject adPanel;
        GameObject stepper;
        Text titleText;
        Text bodyText;
        Text countText;
        Button minusButton;
        Button plusButton;
        Button primaryButton;
        Button secondaryButton;
        Text primaryLabel;
        Text secondaryLabel;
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

        /// <summary>The window for sending beavers (or "All beavers are busy." if none is free).</summary>
        public void ShowSend()
        {
            if (IsOpen || trips == null) return;
            EnsureBuilt();

            if (trips.FreeCount < 1)
            {
                ShowMessage("All beavers are busy.");
                return;
            }

            mode = Mode.Send;
            count = trips.FreeCount; // the most natural start: send everybody
            titleText.text = "Send beavers to the forest";
            SetButtons("Send", "Cancel");
            stepper.SetActive(true);
            OpenRoot();
            RefreshSend();
        }

        /// <summary>The boost window of a running trip (or "Already boosted.").</summary>
        public void ShowBoost(Trip trip)
        {
            if (IsOpen || trips == null || trip == null) return;
            EnsureBuilt();

            if (trip.boosted)
            {
                ShowMessage("Already boosted.");
                return;
            }

            mode = Mode.Boost;
            boostTrip = trip;
            titleText.text = "Boost trip";
            SetButtons("Boost (watch ad)", "No thanks");
            stepper.SetActive(false);
            OpenRoot();
            RefreshBoost();
        }

        /// <summary>The window of a bridge: build or upgrade, boost, or (at the highest level) its information.</summary>
        public void ShowBridge(BridgeManager target)
        {
            if (IsOpen || target == null) return;
            bridge = target; // the bridge this window is about
            EnsureBuilt();

            if (bridge.Phase == BridgePhase.Building)
            {
                if (bridge.Boosted)
                {
                    ShowMessage("Already boosted.", bridge.Name);
                    return;
                }
                mode = Mode.BridgeBoost;
                titleText.text = "Boost construction";
                SetButtons("Boost (watch ad)", "No thanks");
                stepper.SetActive(false);
                OpenRoot();
                RefreshBridgeBoost();
            }
            else if (bridge.Next == null)
            {
                ShowMessage(TollText(bridge) + "One animal every " + TimeFormatter.Format(bridge.CrossingInterval) + ".",
                            bridge.Name + " - Level " + bridge.Level);
            }
            else
            {
                if (bridge.FreeBeavers < 1)
                {
                    ShowMessage("All beavers are busy.");
                    return;
                }
                mode = Mode.BuildBridge;
                count = 1; // one beaver to start with, the player adds more with +
                titleText.text = (bridge.Level == 0 ? "Build " : "Upgrade ") + bridge.Name;
                SetButtons(bridge.Level == 0 ? "Build" : "Upgrade", "Cancel");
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
                sb.Append("A ").Append(animal.Name).Append(" pays ");
                for (int i = 0; i < animal.Pays.Length; i++)
                {
                    if (i > 0) sb.Append(" and ");
                    TollPart part = animal.Pays[i];
                    sb.Append(NumberFormatter.Format(part.Amount)).Append(' ')
                      .Append(ResourceNames.Word(part.Resource, part.Amount).ToLowerInvariant());
                }
                sb.Append(".\n");
            }
            return sb.ToString();
        }

        void ShowMessage(string text, string title = "")
        {
            mode = Mode.Message;
            titleText.text = title;
            bodyText.text = text;
            SetButtons("OK", null);
            stepper.SetActive(false);
            OpenRoot();
        }

        void OpenRoot()
        {
            adPanel.SetActive(false);
            adRunning = false;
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
                if (!trips.IsRunning(boostTrip)) Close(); // the trip came back while the window was open
                else RefreshBoost();
            }
        }

        // No free task slot: only the message and "Close". Returns true if the message is shown.
        bool ApplySlotsFull(bool full)
        {
            full = TaskSlotLogic.SlotsFullMessage(full ? 0 : 1);
            stepper.SetActive(!full);
            primaryButton.gameObject.SetActive(!full);
            secondaryLabel.text = full ? "Close" : "Cancel";
            secondaryRect.anchoredPosition = new Vector2(full ? 0f : 250f, -215f);
            if (full) bodyText.text = "All task slots are busy";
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
            bodyText.text = "Free beavers: " + free + (trips.MaxBeavers > 0 ? "  (max " + trips.MaxBeavers + ")" : "") + "\n" +
                            "Load: " + NumberFormatter.Format(trips.PreviewLoad(count)) + " wood\n" +
                            "Time: " + TimeFormatter.Format(trips.TripSeconds);
            minusButton.interactable = count > 1;
            plusButton.interactable = count < max;
            primaryButton.interactable = !adRunning;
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
            bool levelOk = bridge.PlayerLevel >= next.requiredPlayerLevel;
            string required = "Player level " + next.requiredPlayerLevel + " needed";
            bodyText.text = "Level " + bridge.Level + " → " + (bridge.Level + 1) + "   " +
                            (levelOk ? required : "<color=#C0261A>" + required + "</color>") + "\n" +
                            "Free beavers: " + free + "  (max " + next.maxBuilders + ")\n" +
                            "Cost: " + NumberFormatter.Format(next.woodCost) + " wood\n" +
                            "Time: " + TimeFormatter.Format(bridge.BuildSecondsFor(count));
            minusButton.interactable = count > 1;
            plusButton.interactable = count < max;
            primaryButton.interactable = levelOk && !adRunning;
        }

        void RefreshBridgeBoost()
        {
            double remaining = bridge.RemainingBuildSeconds();
            double after = remaining * Mathf.Clamp01(bridge.BoostFactor);
            bodyText.text = "Builders: " + bridge.BuilderCount + "   Level " + bridge.Level + " → " + bridge.TargetLevel + "\n" +
                            "Progress " + Mathf.FloorToInt((float)(bridge.Progress * 100.0)) + "%\n" +
                            "Remaining " + TimeFormatter.Format(remaining) + ", after boost " + TimeFormatter.Format(after);
        }

        void RefreshBoost()
        {
            double remaining = trips.RemainingSeconds(boostTrip);
            double after = remaining * Mathf.Clamp01(trips.BoostFactor);
            bodyText.text = "Remaining " + TimeFormatter.Format(remaining) + ", after boost " + TimeFormatter.Format(after);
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
                    trips.Send(toSend);
                    break;
                case Mode.Boost:
                    Trip tripToBoost = boostTrip;
                    StartCoroutine(FakeAdRoutine(() =>
                    {
                        // The trip may have ended during the ad: then there is nothing to boost.
                        if (tripToBoost != null && trips.IsRunning(tripToBoost)) trips.Boost(tripToBoost);
                    }));
                    break;
                case Mode.BridgeBoost:
                    StartCoroutine(FakeAdRoutine(() =>
                    {
                        if (bridge.Phase == BridgePhase.Building) bridge.Boost();
                    }));
                    break;
                case Mode.BuildBridge:
                    int builders = count;
                    Close();
                    if (!bridge.TryBuild(builders, out string error))
                    {
                        if (error == "not enough wood") ShowMessage("Not enough wood");
                        else if (error == "all beavers are busy") ShowMessage("All beavers are busy.");
                        else if (error == "No free task slot") ShowMessage("No free task slot");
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

        IEnumerator FakeAdRoutine(Action afterAd)
        {
            adRunning = true;
            primaryButton.interactable = false;
            secondaryButton.interactable = false;
            adPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(FakeAdSeconds);
            adPanel.SetActive(false);

            afterAd();
            adRunning = false;
            Close();
        }

        // ---- building the windows from code ----

        void SetButtons(string primary, string secondary)
        {
            primaryLabel.text = primary;
            primaryButton.gameObject.SetActive(true);
            primaryButton.interactable = true;
            primaryRect.anchoredPosition = new Vector2(secondary == null ? 0f : -250f, -215f);

            secondaryButton.gameObject.SetActive(secondary != null);
            if (secondary != null)
            {
                secondaryLabel.text = secondary;
                secondaryButton.interactable = true;
                secondaryRect.anchoredPosition = new Vector2(250f, -215f);
            }
        }

        void EnsureBuilt()
        {
            if (root != null) return;

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            // Canvas on top of everything, reference size 1920x1080.
            root = new GameObject("WindowsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Dark background over the whole screen (also blocks clicks behind the window).
            Transform dim = MakeImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, Vector2.zero, true);
            Stretch(dim);

            Transform panel = MakeImage("Panel", dim, new Color(0.96f, 0.9f, 0.75f), new Vector2(1100f, 640f), Vector2.zero, true);
            var darkBrown = new Color(0.25f, 0.15f, 0.07f);
            titleText = MakeText("Title", panel, "", 64, darkBrown, new Vector2(1000f, 110f), new Vector2(0f, 235f));
            bodyText = MakeText("Body", panel, "", 42, darkBrown, new Vector2(960f, 190f), new Vector2(0f, 95f));

            // Row with "-", the number and "+" (only in the send window).
            stepper = new GameObject("Stepper", typeof(RectTransform));
            stepper.transform.SetParent(panel, false);
            ((RectTransform)stepper.transform).anchoredPosition = new Vector2(0f, -45f);
            minusButton = MakeButton("MinusButton", stepper.transform, "-", new Color(0.75f, 0.35f, 0.25f),
                new Vector2(110f, 100f), new Vector2(-170f, 0f), 64, out _);
            plusButton = MakeButton("PlusButton", stepper.transform, "+", new Color(0.3f, 0.65f, 0.3f),
                new Vector2(110f, 100f), new Vector2(170f, 0f), 64, out _);
            countText = MakeText("Count", stepper.transform, "1", 72, darkBrown, new Vector2(160f, 100f), Vector2.zero);
            minusButton.onClick.AddListener(OnMinus);
            plusButton.onClick.AddListener(OnPlus);

            primaryButton = MakeButton("PrimaryButton", panel, "", new Color(0.3f, 0.65f, 0.3f),
                new Vector2(460f, 120f), new Vector2(-250f, -215f), 38, out primaryLabel);
            secondaryButton = MakeButton("SecondaryButton", panel, "", new Color(0.65f, 0.4f, 0.25f),
                new Vector2(460f, 120f), new Vector2(250f, -215f), 38, out secondaryLabel);
            primaryRect = (RectTransform)primaryButton.transform;
            secondaryRect = (RectTransform)secondaryButton.transform;
            primaryButton.onClick.AddListener(OnPrimary);
            secondaryButton.onClick.AddListener(OnSecondary);

            // The fake ad: clearly marked as a placeholder.
            Transform ad = MakeImage("PlaceholderAd", root.transform, new Color(0.1f, 0.05f, 0.2f, 0.95f), Vector2.zero, Vector2.zero, true);
            Stretch(ad);
            MakeText("AdTitle", ad, "Placeholder ad", 96, Color.white, new Vector2(1400f, 140f), new Vector2(0f, 60f));
            MakeText("AdNote", ad, "(This is a fake ad. There is no real ad yet.)", 44, new Color(1f, 0.85f, 0.3f),
                new Vector2(1400f, 80f), new Vector2(0f, -60f));
            adPanel = ad.gameObject;

            adPanel.SetActive(false);
            root.SetActive(false);
        }

        // Buttons need an EventSystem. The project uses the new Input System, so use its UI module.
        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        static Transform MakeImage(string name, Transform parent, Color color, Vector2 size, Vector2 position, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return go.transform;
        }

        static void Stretch(Transform t)
        {
            var rect = (RectTransform)t;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        Text MakeText(string name, Transform parent, string content, int size, Color color, Vector2 rectSize, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = rectSize;
            rect.anchoredPosition = position;

            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        Button MakeButton(string name, Transform parent, string label, Color color, Vector2 size, Vector2 position,
                          int fontSize, out Text labelText)
        {
            Transform t = MakeImage(name, parent, color, size, position, true);
            var button = t.gameObject.AddComponent<Button>();
            button.targetGraphic = t.GetComponent<Image>();

            labelText = MakeText("Label", t, label, fontSize, Color.white, size, Vector2.zero);
            var outline = labelText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(2f, -2f);
            return button;
        }
    }
}
