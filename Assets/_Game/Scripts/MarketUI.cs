using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The Riverside Market (uGUI, built from code): the "Market" button next to "Orders" and the panel
    /// with the barter offers. A trade is instant and needs no task slot and no beaver.
    /// </summary>
    public class MarketUI : MonoBehaviour
    {
        class Card
        {
            public Text body;
            public Button once;
            public Button tenTimes;
        }

        const string Green = "7CE07C";
        const string Red = "FF7B6B";
        const int Many = 10;

        /// <summary>True while the market panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>A trade was made (the text for the banner).</summary>
        public event Action<string> Traded;

        WoodWallet wallet;
        SaveSystem saveSystem;
        List<MarketOffer> offers;
        Transform panelCanvas;
        GameObject panel;
        Text ownedText;
        readonly List<Card> cards = new List<Card>();

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(GameBalanceData balance, WoodWallet woodWallet, SaveSystem save)
        {
            wallet = woodWallet;
            saveSystem = save;
            offers = MarketLogic.ResolveOffers(balance.marketOffers);
            UiKit.EnsureEventSystem();

            // The button is UNDER the order panel (900), so that panel covers it. The market panel is above it.
            Transform buttonCanvas = UiKit.MakeCanvas("MarketButtonCanvas", transform, 890);
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("MarketButton", buttonCanvas, "Market", new Color(0.25f, 0.5f, 0.65f),
                new Vector2(280f, 100f), bottomLeft, new Vector2(370f, 50f), 44, out _);
            button.onClick.AddListener(Open);

            panelCanvas = UiKit.MakeCanvas("MarketPanelCanvas", transform, 950);
            BuildPanel();
        }

        void BuildPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("MarketDim", panelCanvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            int columns = 3;
            int rows = Mathf.Max(1, (offers.Count + columns - 1) / columns);
            float cardHeight = Mathf.Min(270f, 600f / rows - 20f);

            RectTransform back = UiKit.MakeImage("MarketPanel", dim, new Color(0.12f, 0.2f, 0.26f), new Vector2(1560f, 960f), center, Vector2.zero, true);
            UiKit.MakeText("MarketTitle", back, "Riverside Market", 64, new Color(1f, 0.93f, 0.7f), new Vector2(900f, 90f), center, new Vector2(0f, 420f), TextAnchor.MiddleCenter);

            for (int i = 0; i < offers.Count; i++)
            {
                int inRow = Mathf.Min(columns, offers.Count - i / columns * columns);
                float x = (i % columns - (inRow - 1) * 0.5f) * 500f;
                float y = 350f - cardHeight * 0.5f - (i / columns) * (cardHeight + 20f);
                RectTransform card = UiKit.MakeImage("Offer" + (i + 1), back, new Color(0.2f, 0.32f, 0.4f), new Vector2(470f, cardHeight), center, new Vector2(x, y), false);

                var c = new Card();
                float buttonY = -cardHeight * 0.5f + Mathf.Min(60f, cardHeight * 0.3f);
                var buttonSize = new Vector2(200f, Mathf.Min(90f, cardHeight * 0.4f));
                c.body = UiKit.MakeText("OfferText", card, "", 38, Color.white, new Vector2(450f, 60f), center, new Vector2(0f, cardHeight * 0.22f), TextAnchor.MiddleCenter);
                int index = i;
                c.once = UiKit.MakeButton("TradeOne", card, "Trade x1", new Color(0.3f, 0.65f, 0.3f), buttonSize, center, new Vector2(-110f, buttonY), 34, out _);
                c.tenTimes = UiKit.MakeButton("TradeTen", card, "Trade x" + Many, new Color(0.3f, 0.55f, 0.3f), buttonSize, center, new Vector2(110f, buttonY), 34, out _);
                c.once.onClick.AddListener(() => Trade(index, 1));
                c.tenTimes.onClick.AddListener(() => Trade(index, Many));
                cards.Add(c);
            }

            ownedText = UiKit.MakeText("Owned", back, "", 40, new Color(1f, 0.85f, 0.3f), new Vector2(1400f, 60f), center, new Vector2(0f, -300f), TextAnchor.MiddleCenter);
            Button close = UiKit.MakeButton("CloseButton", back, "Close", new Color(0.55f, 0.35f, 0.2f), new Vector2(300f, 90f), center, new Vector2(0f, -400f), 40, out _);
            close.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || ProgressUI.IsOpen) return;
            panel.SetActive(true);
            IsOpen = true;
            Refresh();
        }

        void Close()
        {
            panel.SetActive(false);
            IsOpen = false;
        }

        void Trade(int index, int times)
        {
            if (!MarketLogic.TryTrade(wallet.Store, offers, index, times, out string error))
            {
                Debug.LogWarning("Market: could not trade: " + error);
                return;
            }
            saveSystem.SaveNow();
            MarketOffer o = offers[index];
            Traded?.Invoke("Traded: " + NumberFormatter.Format(o.giveAmount * times) + " " + o.give +
                           " → " + NumberFormatter.Format(o.receiveAmount * times) + " " + o.receive);
            Refresh();
        }

        void Update()
        {
            if (IsOpen) Refresh(); // the dam toll and returning beavers change the amounts
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            for (int i = 0; i < cards.Count; i++)
            {
                MarketOffer o = offers[i];
                bool one = MarketLogic.CanTrade(store, o, 1);
                cards[i].body.text = "<color=#" + (one ? Green : Red) + ">" + NumberFormatter.Format(o.giveAmount) + "</color> " + o.give +
                                     " → " + NumberFormatter.Format(o.receiveAmount) + " " + o.receive;
                cards[i].once.interactable = one;
                cards[i].tenTimes.interactable = MarketLogic.CanTrade(store, o, Many);
            }
            ownedText.text = "Wood: " + NumberFormatter.Format(store.Get(ResourceType.Wood)) +
                             "    Acorns: " + NumberFormatter.Format(store.Get(ResourceType.Acorns)) +
                             "    Nuts: " + NumberFormatter.Format(store.Get(ResourceType.Nuts));
        }
    }
}
