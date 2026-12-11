using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The "Welcome back!" window (uGUI, built from code when first needed).
    /// "Double it" is a FAKE ad for now: a "Placeholder ad" panel for 2 seconds, then the bonus.
    /// </summary>
    public class OfflineWelcomePopup : MonoBehaviour
    {
        const float FakeAdSeconds = 2f;

        /// <summary>True while the window is open (taps on the tree are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        GameObject root;
        GameObject adPanel;
        Text bodyText;
        Button collectButton;
        Button doubleButton;
        Action onDoubled;
        Font font;

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        /// <summary>Opens the window. onDoubled is called once if the player takes the bonus.</summary>
        public void Show(double wood, double awaySeconds, Action onDoubled)
        {
            if (IsOpen) return;
            EnsureBuilt();

            this.onDoubled = onDoubled;
            bodyText.text = "Your beaver chopped " + NumberFormatter.Format(wood) +
                            " wood while you were away (" + TimeFormatter.FormatAway(awaySeconds) + ").";
            collectButton.interactable = true;
            doubleButton.interactable = true;
            adPanel.SetActive(false);
            root.SetActive(true);
            IsOpen = true;
        }

        void Close()
        {
            root.SetActive(false);
            IsOpen = false;
        }

        void OnCollect()
        {
            Close();
        }

        void OnDouble()
        {
            // One time only: both buttons are off from now on.
            collectButton.interactable = false;
            doubleButton.interactable = false;
            StartCoroutine(FakeAdRoutine());
        }

        IEnumerator FakeAdRoutine()
        {
            adPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(FakeAdSeconds);
            adPanel.SetActive(false);

            Action bonus = onDoubled;
            onDoubled = null;
            if (bonus != null) bonus();
            Close();
        }

        // ---- building the window from code ----

        void EnsureBuilt()
        {
            if (root != null) return;

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            // Canvas on top of everything, reference size 1920x1080.
            root = new GameObject("WelcomeBackCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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

            Transform panel = MakeImage("Panel", dim, new Color(0.96f, 0.9f, 0.75f), new Vector2(1100f, 560f), Vector2.zero, true);

            var darkBrown = new Color(0.25f, 0.15f, 0.07f);
            MakeText("Title", panel, "Welcome back!", 76, darkBrown, new Vector2(1000f, 110f), new Vector2(0f, 200f));
            bodyText = MakeText("Body", panel, "", 44, darkBrown, new Vector2(960f, 210f), new Vector2(0f, 45f));

            collectButton = MakeButton("CollectButton", panel, "Collect", new Color(0.3f, 0.65f, 0.3f),
                new Vector2(460f, 120f), new Vector2(-250f, -190f));
            doubleButton = MakeButton("DoubleButton", panel, "Double it (watch ad)", new Color(0.9f, 0.6f, 0.15f),
                new Vector2(460f, 120f), new Vector2(250f, -190f));
            collectButton.onClick.AddListener(OnCollect);
            doubleButton.onClick.AddListener(OnDouble);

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

        Button MakeButton(string name, Transform parent, string label, Color color, Vector2 size, Vector2 position)
        {
            Transform t = MakeImage(name, parent, color, size, position, true);
            var button = t.gameObject.AddComponent<Button>();
            button.targetGraphic = t.GetComponent<Image>();

            Text text = MakeText("Label", t, label, 38, Color.white, size, Vector2.zero);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(2f, -2f);
            return button;
        }
    }
}
