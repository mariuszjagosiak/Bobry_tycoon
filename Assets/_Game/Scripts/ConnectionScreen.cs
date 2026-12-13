using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>The full screen over the game while it waits for a connection.</summary>
    public class ConnectionScreen : MonoBehaviour
    {
        GameObject root;
        TMP_Text title, body;
        Button retry;

        public event Action Retry;

        public void Show(ConnectionState state, bool visible, bool asking)
        {
            if (root == null)
            {
                if (!visible) return;
                Build();
            }
            if (visible && !root.activeSelf && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null); // no key press may reach a button behind
            root.SetActive(visible);
            if (!visible) return;

            bool blocked = state == ConnectionState.Blocked;
            title.text = blocked ? Texts.Get("connection.title") : "";
            body.text = Texts.Get(blocked ? "connection.note" : "connection.checking");
            retry.gameObject.SetActive(blocked);
            retry.interactable = !asking;
        }

        void Build()
        {
            UiKit.EnsureEventSystem();
            root = UiKit.MakeCanvas("ConnectionCanvas", transform, 3000).gameObject;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform back = UiKit.MakeImage("Back", root.transform, new Color(0.07f, 0.11f, 0.16f, 0.97f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(back);
            title = UiKit.MakeText("Title", back, "", 80, Color.white, new Vector2(1400f, 120f), center, new Vector2(0f, 150f), TextAnchor.MiddleCenter, true);
            body = UiKit.MakeText("Body", back, "", 48, Color.white, new Vector2(1400f, 160f), center, new Vector2(0f, 10f), TextAnchor.MiddleCenter);
            UiKit.Shrink(body, 28f);
            retry = UiKit.MakeButton("RetryButton", back, Texts.Get("connection.retry"), ButtonSkin.Green,
                new Vector2(440f, 110f), center, new Vector2(0f, -170f), 44, out _);
            retry.onClick.AddListener(() => Retry?.Invoke());
        }
    }
}
