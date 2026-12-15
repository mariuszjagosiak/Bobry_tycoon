using System;
using System.Collections;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>The placeholder ad: two seconds of a clearly marked screen. Like a real ad it needs a connection.</summary>
    public class FakeRewardedAds : MonoBehaviour, IRewardedAds
    {
        const float Seconds = 2f;
        GameObject root;
        bool showing;

        public bool Available
        {
            get
            {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (PlayerPrefs.GetInt(SimulateNoAdKey, 0) == 1) return false;
#endif
                return !showing && RewardedAds.Online;
            }
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public const string SimulateNoAdKey = "dev.noAd";
#endif

        public void Show(Action<bool> finished)
        {
            if (!Available)
            {
                finished?.Invoke(false);
                return;
            }
            StartCoroutine(Run(finished));
        }

        IEnumerator Run(Action<bool> finished)
        {
            showing = true;
            if (root == null) Build();
            root.SetActive(true);
            float watched = 0f;
            while (watched < Seconds)
            {
                if (!Connection.Stopped) watched += Time.unscaledDeltaTime;
                yield return null;
            }
            root.SetActive(false);
            showing = false;
            finished?.Invoke(true);
        }

        void Build()
        {
            UiKit.EnsureEventSystem();
            root = UiKit.MakeCanvas("AdCanvas", transform, 2500).gameObject;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform back = UiKit.MakeImage("PlaceholderAd", root.transform, new Color(0.1f, 0.05f, 0.2f, 0.95f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(back);
            UiKit.MakeText("AdTitle", back, Texts.Get("ad.title"), 96, Color.white, new Vector2(1400f, 140f), center, new Vector2(0f, 60f), TextAnchor.MiddleCenter, true);
            UiKit.MakeText("AdNote", back, Texts.Get("ad.note"), 44, new Color(1f, 0.85f, 0.3f), new Vector2(1400f, 80f), center, new Vector2(0f, -60f), TextAnchor.MiddleCenter);
        }
    }
}
