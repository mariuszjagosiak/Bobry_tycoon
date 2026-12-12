using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The top of the screen: the resource counter and, in a row of its own under it, the messages (one at a
    /// time, in turn). Screen interface: it does not move or zoom with the world. It blocks nothing.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        const float CounterTop = 20f;
        const float LineHeight = 48f;

        Text counter;
        Text message;
        MessageQueue queue;
        float gap;

        public void Init(WoodWallet wallet)
        {
            WorldConfig config = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config : null;
            gap = config != null ? config.messageGap : 60f;
            queue = new MessageQueue(config != null ? config.messageSeconds : 3f, config != null ? config.messageFadeSeconds : 0.25f);

            // The counter of the scene is a world text; it would zoom with the world.
            WoodCounterUI old = FindAnyObjectByType<WoodCounterUI>();
            if (old != null) old.gameObject.SetActive(false);

            UiKit.EnsureEventSystem();
            Transform canvas = UiKit.MakeCanvas("HudCanvas", transform, 800);
            var top = new Vector2(0.5f, 1f);
            counter = UiKit.MakeText("ResourceCounter", canvas, "", 40, Color.white, new Vector2(900f, LineHeight), top,
                                     new Vector2(0f, -CounterTop), TextAnchor.UpperCenter);
            message = UiKit.MakeText("Message", canvas, "", 36, new Color(1f, 0.93f, 0.55f), new Vector2(1100f, LineHeight), top,
                                     new Vector2(0f, -CounterTop - gap), TextAnchor.UpperCenter);
            WorldText.Strengthen(counter);
            WorldText.Strengthen(message);
            message.enabled = false;
            gameObject.AddComponent<WoodCounterUI>().Init(wallet, counter);
        }

        /// <summary>Shows a message after the ones that are already waiting.</summary>
        public void Show(string text)
        {
            queue.Add(text);
        }

        void Update()
        {
            if (message == null) return;
            float alpha = queue.Tick(Time.unscaledDeltaTime);
            message.enabled = alpha > 0f;
            if (!message.enabled) return;
            message.text = queue.Current;
            Color color = message.color;
            color.a = alpha;
            message.color = color;
            // Under the counter, also when that has more lines.
            message.rectTransform.anchoredPosition = new Vector2(0f, -CounterTop - gap - (WoodCounterUI.Lines - 1) * LineHeight);
        }
    }
}
