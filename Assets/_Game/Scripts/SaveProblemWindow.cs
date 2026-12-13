using System;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Shown instead of the game when the save cannot be used. While it is up nothing writes the save files.
    /// startNew = null: the save is from a newer version, the only button is "Close".
    /// </summary>
    public class SaveProblemWindow : MonoBehaviour
    {
        public static void Show(Transform parent, string text, Action startNew)
        {
            UiKit.EnsureEventSystem();
            GameObject root = UiKit.MakeCanvas("SaveProblemCanvas", parent, 2000).gameObject;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.75f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            Transform panel = UiKit.MakePicture("Panel", dim, UiSkin.PlainWindow, new Vector2(1180f, 620f), Vector2.zero, 85f, true).transform;
            var body = UiKit.MakeText("Body", panel, text, 48, UiKit.Ink, new Vector2(950f, 260f), center, new Vector2(0f, 80f), TextAnchor.MiddleCenter);
            UiKit.Shrink(body, 28f);

            float side = startNew == null ? 0f : 235f;
            if (startNew != null)
            {
                Button start = UiKit.MakeButton("StartButton", panel, Texts.Get("save.newStart"), ButtonSkin.Green,
                    new Vector2(440f, 110f), center, new Vector2(-side, -150f), 40, out _);
                start.onClick.AddListener(() =>
                {
                    Destroy(root);
                    startNew();
                });
            }
            Button close = UiKit.MakeButton("CloseButton", panel, Texts.Get("common.close"), ButtonSkin.Brown,
                new Vector2(440f, 110f), center, new Vector2(side, -150f), 40, out _);
            close.onClick.AddListener(() =>
            {
                // Where an app may not close itself, the window goes away and the game stays not started.
                Destroy(root);
                Application.Quit();
            });
        }
    }
}
