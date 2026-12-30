using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The top of the screen: the messages (one at a time, in turn), in a row under the upper edge. The amounts
    /// of the resources are in the Storage window. Screen interface: it does not move or zoom with the world.
    /// It blocks nothing.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        const float Top = 20f;
        const float Width = 900f; // not wider, so it does not run under the level panel at the top left
        TMP_Text message;
        MessageQueue queue;

        public void Init()
        {
            WorldConfig config = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config : null;
            queue = new MessageQueue(config != null ? config.messageSeconds : 3f, config != null ? config.messageFadeSeconds : 0.25f);

            // The counter of the scene is an old world text; it is not shown.
            WoodCounterUI old = FindAnyObjectByType<WoodCounterUI>();
            if (old != null) old.gameObject.SetActive(false);

            UiKit.EnsureEventSystem();
            Transform canvas = UiKit.MakeCanvas("HudCanvas", transform, 800);
            var top = new Vector2(0.5f, 1f);
            message = UiKit.MakeText("Message", canvas, "", 36, new Color(1f, 0.93f, 0.55f), new Vector2(Width, 48f), top,
                                     new Vector2(0f, -Top), TextAnchor.UpperCenter);
            message.enabled = false;
        }

        /// <summary>Shows a message after the ones that are already waiting.</summary>
        public void Show(string text)
        {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            DevView.Messages.Add(text);
#endif
            queue.Add(text);
        }

        // The texts of the map that lie under an open window are hidden, the others stay (the window pictures are see-through at the edges).
        // The buttons at the left edge are hidden while a window is open: on a narrow screen they would show through its corners.
        readonly List<ScreenBox> windowBoxes = new List<ScreenBox>(); // the frames with the soft edges: names hide behind these
        readonly List<ScreenBox> frameBoxes = new List<ScreenBox>();  // the frames as they are: signs hide behind these
        readonly List<CanvasGroup> hudButtons = new List<CanvasGroup>();
        readonly WindowWatch watch = new WindowWatch();
        float nextButtonSearch;

        static bool AnyWindowOpen() => TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen;

        // The boxes of the frames of the windows that are open, each made bigger by the soft edges and the bars (screen pixels).
        void ScanWindows()
        {
            windowBoxes.Clear();
            frameBoxes.Clear();
            var corners = new Vector3[4];
            foreach (Image frame in FindObjectsByType<Image>())
            {
                if (!frame.gameObject.activeInHierarchy) continue;
                RectTransform rect = frame.rectTransform;
                if (WindowGaps.Find(frame.name, rect.rect.height) == null) continue;
                rect.GetWorldCorners(corners); // an overlay canvas: these are screen pixels
                var box = new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                frameBoxes.Add(box);
                windowBoxes.Add(TextCover.WithEdge(box, box.Height * WindowGaps.Share)); // the soft edges and the bars count too
            }
        }

        void ShowHudButtons(bool open)
        {
            hudButtons.RemoveAll(g => g == null);
            if (hudButtons.Count < HudButtons.Names.Length && Time.unscaledTime >= nextButtonSearch)
            {
                nextButtonSearch = Time.unscaledTime + 0.5f;
                hudButtons.Clear();
                foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include))
                {
                    if (!HudButtons.Is(b.name)) continue;
                    // TryGetComponent, never a coalescing operator after GetComponent: in the editor GetComponent returns a stand-in object that is not null for it.
                    if (!b.TryGetComponent(out CanvasGroup group)) group = b.gameObject.AddComponent<CanvasGroup>();
                    hudButtons.Add(group);
                }
            }
            foreach (CanvasGroup g in hudButtons)
            {
                g.alpha = HudButtons.Visible(open) ? 1f : 0f;
                g.blocksRaycasts = HudButtons.Visible(open);
            }
        }

        // The texts first, the bar after it: whatever goes wrong with the bar never stops the texts from hiding.
        void HideMapTexts()
        {
            bool open = AnyWindowOpen();
            if (!open)
            {
                watch.Scan(false, Time.unscaledTime); // forgets the window, so the next one is scanned at once
                if (windowBoxes.Count > 0) { windowBoxes.Clear(); frameBoxes.Clear(); WorldText.HideBehind(null, null, Camera.main); }
            }
            else
            {
                if (watch.Scan(true, Time.unscaledTime)) ScanWindows();
                WorldText.HideBehind(windowBoxes, frameBoxes, Camera.main);
            }
            ShowHudButtons(open);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Scenarios: how many texts of the map show now although a window lies over them (it must be 0).</summary>
        public int DevMapTextsUnderWindow()
        {
            if (!AnyWindowOpen()) return 0;
            ScanWindows();
            // The proof: which texts the count takes for being under the window, with their state.
            var found = WorldText.DevShownUnderList(windowBoxes, frameBoxes, Camera.main);
            if (found.Count > 0) Debug.Log("map texts under window: " + string.Join("; ", found));
            return found.Count;
        }

        /// <summary>Scenarios: what is wrong with the column of the buttons, in words ("none" = nothing): under each other in order, inside the safe area, not on the level panel, in the left part of the screen.</summary>
        public string DevHudColumnProblems()
        {
            var boxes = new ScreenBox[HudButtons.Names.Length];
            int found = 0;
            var corners = new Vector3[4];
            foreach (Button b in FindObjectsByType<Button>())
            {
                int i = System.Array.IndexOf(HudButtons.Names, b.name);
                if (i < 0) continue;
                ((RectTransform)b.transform).GetWorldCorners(corners);
                boxes[i] = new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                found++;
            }
            if (found != boxes.Length) return found + " buttons";
            Rect area = Screen.safeArea;
            var safe = new ScreenBox(area.x - 1f, area.y - 1f, area.width + 2f, area.height + 2f);
            ScreenBox panel = ProgressUI.CornerBox(Readability.UiScale(Screen.width, Screen.height), false);
            for (int i = 0; i < boxes.Length; i++)
            {
                if (!boxes[i].Inside(safe)) return HudButtons.Names[i] + " outside the safe area";
                if (boxes[i].Overlaps(panel)) return HudButtons.Names[i] + " on the level panel";
                if (boxes[i].XMax > Screen.width * 0.25f) return HudButtons.Names[i] + " too far to the right";
                if (i > 0 && (boxes[i].YMax > boxes[i - 1].Y || Mathf.Abs(boxes[i].X - boxes[i - 1].X) > 1f)) return HudButtons.Names[i] + " not under " + HudButtons.Names[i - 1];
            }
            return "none";
        }

        /// <summary>Scenarios: how many buttons of the HUD are seen inside the outline of an open window (it must be 0).</summary>
        public int DevHudUnderWindow()
        {
            if (!AnyWindowOpen()) return 0;
            ScanWindows();
            int count = 0;
            var corners = new Vector3[4];
            // Looks for the buttons itself (not in the list that hides them): a list that is empty must not pass.
            foreach (Button b in FindObjectsByType<Button>())
            {
                if (!HudButtons.Is(b.name) || !b.gameObject.activeInHierarchy) continue;
                float alpha = b.TryGetComponent(out CanvasGroup g) ? g.alpha : 1f;
                if (alpha <= 0f) continue;
                ((RectTransform)b.transform).GetWorldCorners(corners);
                var box = new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                foreach (ScreenBox w in windowBoxes) if (box.Overlaps(w)) { count++; break; }
            }
            return count;
        }
#endif

        // After every other script has moved the camera and the signs, so the boxes are the ones that are drawn.
        void LateUpdate() => HideMapTexts();

        void Update()
        {
            if (message == null) return;
            float alpha = queue.Tick(Time.unscaledDeltaTime);
            message.enabled = alpha > 0f;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (DevView.HideBanner) message.enabled = false;
#endif
            if (!message.enabled) return;
            message.text = queue.Current;
            Color color = message.color;
            color.a = alpha;
            message.color = color;
        }
    }
}
