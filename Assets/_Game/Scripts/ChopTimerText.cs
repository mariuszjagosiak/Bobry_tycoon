using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>Shows the remaining chop time above the tree crown. Hidden when nothing is being chopped.</summary>
    public class ChopTimerText : MonoBehaviour
    {
        // How far above the crown the text sits (world units).
        const float HeightAboveTree = 0.1f;

        TreeChopper chopper;
        Camera gameCamera;
        Text label;
        RectTransform rect;

        public void Init(TreeChopper treeChopper, Camera camera)
        {
            chopper = treeChopper;
            gameCamera = camera;
            BuildCanvas();
            label.gameObject.SetActive(false);
        }

        // LateUpdate: runs after the camera has moved, so the text does not lag behind.
        void LateUpdate()
        {
            bool show = chopper != null && chopper.IsChopping;
            if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
            if (!show) return;

            label.text = TimeFormatter.Format(chopper.RemainingSeconds);

            Vector3 top = chopper.TopCenter;
            top.y += HeightAboveTree;
            Vector3 screen = gameCamera.WorldToScreenPoint(top);
            screen.z = 0f;
            rect.position = screen; // on an overlay canvas, position = screen pixels
        }

        void BuildCanvas()
        {
            var canvasObject = new GameObject("TimerCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            // Reference size 480x270 = the pixel art grid, so the text size is chosen in "art pixels".
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 270f);
            scaler.matchWidthOrHeight = 0.5f;

            var textObject = new GameObject("TimerText", typeof(RectTransform), typeof(Text), typeof(Outline));
            textObject.transform.SetParent(canvasObject.transform, false);

            rect = textObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(80f, 16f);
            rect.pivot = new Vector2(0.5f, 0f); // bottom center sits on the point above the tree

            label = textObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 12;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.LowerCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = Color.white;
            label.raycastTarget = false;

            var outline = textObject.GetComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.05f, 0.05f, 1f);
            outline.effectDistance = new Vector2(0.75f, -0.75f);
        }
    }
}
