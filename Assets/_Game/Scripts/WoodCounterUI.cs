using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>Shows "Wood: N" at the top of the screen (uGUI, built from code).</summary>
    public class WoodCounterUI : MonoBehaviour
    {
        Text label;
        WoodWallet wallet;

        public void Init(WoodWallet woodWallet)
        {
            wallet = woodWallet;
            BuildCanvas();
            wallet.Changed += Refresh;
            Refresh(wallet.Wood);
        }

        void OnDestroy()
        {
            if (wallet != null) wallet.Changed -= Refresh;
        }

        void Refresh(double wood)
        {
            label.text = "Wood: " + NumberFormatter.Format(wood);
        }

        void BuildCanvas()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            // Same layout on every screen size (landscape reference 1920x1080).
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var textObject = new GameObject("WoodText", typeof(RectTransform), typeof(Text), typeof(Outline));
            textObject.transform.SetParent(canvasObject.transform, false);

            // Stretch across the top edge of the screen.
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -40f);
            rect.sizeDelta = new Vector2(0f, 110f);

            label = textObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 72;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.UpperCenter;
            label.color = Color.white;
            label.raycastTarget = false;

            var outline = textObject.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(3f, -3f);
        }
    }
}
