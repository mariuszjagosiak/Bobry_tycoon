using TMPro;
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevView.Messages.Add(text);
#endif
            queue.Add(text);
        }

        void Update()
        {
            WorldText.HideAll(TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen);
            if (message == null) return;
            float alpha = queue.Tick(Time.unscaledDeltaTime);
            message.enabled = alpha > 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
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
