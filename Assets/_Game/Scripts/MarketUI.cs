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
            public GameObject root;
            public int offer; // index into offers
            public Text body;
            public Button once;
            public Button tenTimes;
        }

        const string Green = "7CE07C";
        const string Red = "FF7B6B";
        const int Many = 10;
        const int Columns = 3;
        const int PerPage = 6;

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
        ResourceSources sources;
        Text emptyText;
        int page;
        Button prevButton;
        Button nextButton;
        Text pageText;

        // The "Are you sure?" window over the panel.
        CanvasGroup panelGroup;
        GameObject confirm;
        Text confirmText;
        Button yesButton;
        int confirmIndex;
        int confirmTimes;

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(GameBalanceData balance, WoodWallet woodWallet, SaveSystem save, ResourceSources resourceSources)
        {
            sources = resourceSources;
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

            const float cardHeight = 270f;

            RectTransform back = UiKit.MakeImage("MarketPanel", dim, new Color(0.12f, 0.2f, 0.26f), new Vector2(1560f, 960f), center, Vector2.zero, true);
            panelGroup = back.gameObject.AddComponent<CanvasGroup>(); // switched off while the confirmation is open
            UiKit.MakeText("MarketTitle", back, "Riverside Market", 64, new Color(1f, 0.93f, 0.7f), new Vector2(900f, 90f), center, new Vector2(0f, 420f), TextAnchor.MiddleCenter);

            // The cards of one page; Refresh puts the offers of the current page into them.
            for (int i = 0; i < PerPage; i++)
            {
                float x = (i % Columns - (Columns - 1) * 0.5f) * 500f;
                float y = 350f - cardHeight * 0.5f - (i / Columns) * (cardHeight + 20f);
                RectTransform card = UiKit.MakeImage("Offer" + (i + 1), back, new Color(0.2f, 0.32f, 0.4f), new Vector2(470f, cardHeight), center, new Vector2(x, y), false);

                var c = new Card { root = card.gameObject };
                float buttonY = -cardHeight * 0.5f + Mathf.Min(60f, cardHeight * 0.3f);
                var buttonSize = new Vector2(200f, Mathf.Min(90f, cardHeight * 0.4f));
                c.body = UiKit.MakeText("OfferText", card, "", 34, Color.white, new Vector2(450f, 60f), center, new Vector2(0f, cardHeight * 0.22f), TextAnchor.MiddleCenter);
                c.once = UiKit.MakeButton("TradeOne", card, "Trade x1", new Color(0.3f, 0.65f, 0.3f), buttonSize, center, new Vector2(-110f, buttonY), 34, out _);
                c.tenTimes = UiKit.MakeButton("TradeTen", card, "Trade x" + Many, new Color(0.3f, 0.55f, 0.3f), buttonSize, center, new Vector2(110f, buttonY), 34, out _);
                c.once.onClick.AddListener(() => Ask(c.offer, 1));
                c.tenTimes.onClick.AddListener(() => Ask(c.offer, Many));
                cards.Add(c);
            }

            emptyText = UiKit.MakeText("NoOffers", back, "No trades yet.\nBuild a dam to get new resources.", 48, Color.white, new Vector2(1400f, 200f), center, new Vector2(0f, 60f), TextAnchor.MiddleCenter);
            ownedText = UiKit.MakeText("Owned", back, "", 34, new Color(1f, 0.85f, 0.3f), new Vector2(1500f, 90f), center, new Vector2(0f, -285f), TextAnchor.MiddleCenter);
            Button close = UiKit.MakeButton("CloseButton", back, "Close", new Color(0.55f, 0.35f, 0.2f), new Vector2(300f, 90f), center, new Vector2(0f, -400f), 40, out _);
            close.onClick.AddListener(Close);

            var pageColor = new Color(0.25f, 0.5f, 0.65f);
            prevButton = UiKit.MakeButton("PrevButton", back, "< Back", pageColor, new Vector2(260f, 90f), center, new Vector2(-480f, -400f), 40, out _);
            nextButton = UiKit.MakeButton("NextButton", back, "More >", pageColor, new Vector2(260f, 90f), center, new Vector2(480f, -400f), 40, out _);
            prevButton.onClick.AddListener(() => { page--; Refresh(); });
            nextButton.onClick.AddListener(() => { page++; Refresh(); });
            pageText = UiKit.MakeText("PageText", back, "", 34, Color.white, new Vector2(240f, 60f), center, new Vector2(620f, 420f), TextAnchor.MiddleRight);
            BuildConfirm(dim);
            panel.SetActive(false);
        }

        // A child of the panel's dark background, drawn last: it covers the whole screen and catches all clicks.
        void BuildConfirm(Transform parent)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = UiKit.MakeImage("ConfirmDim", parent, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(shade);
            confirm = shade.gameObject;

            RectTransform box = UiKit.MakeImage("ConfirmWindow", shade, new Color(0.96f, 0.9f, 0.75f), new Vector2(900f, 420f), center, Vector2.zero, true);
            confirmText = UiKit.MakeText("ConfirmText", box, "", 46, new Color(0.25f, 0.15f, 0.07f), new Vector2(840f, 220f), center, new Vector2(0f, 70f), TextAnchor.MiddleCenter);
            yesButton = UiKit.MakeButton("YesButton", box, "Yes, trade", new Color(0.3f, 0.65f, 0.3f), new Vector2(340f, 110f), center, new Vector2(-190f, -120f), 40, out _);
            Button cancel = UiKit.MakeButton("CancelButton", box, "Cancel", new Color(0.65f, 0.4f, 0.25f), new Vector2(340f, 110f), center, new Vector2(190f, -120f), 40, out _);
            yesButton.onClick.AddListener(Confirm);
            cancel.onClick.AddListener(CloseConfirm);
            confirm.SetActive(false);
        }

        void Ask(int index, int times)
        {
            confirmIndex = index;
            confirmTimes = times;
            confirm.SetActive(true);
            panelGroup.interactable = false;
            RefreshConfirm();
        }

        void Confirm()
        {
            if (!confirm.activeSelf) return;
            CloseConfirm();
            Trade(confirmIndex, confirmTimes);
        }

        void CloseConfirm()
        {
            confirm.SetActive(false);
            panelGroup.interactable = true;
        }

        void RefreshConfirm()
        {
            MarketOffer offer = offers[confirmIndex];
            bool can = MarketLogic.CanTrade(wallet.Store, offer, confirmTimes);
            confirmText.text = MarketLogic.ConfirmText(offer, confirmTimes) +
                               (can ? "" : "\n<color=#C0261A>Not enough resources</color>");
            yesButton.interactable = can;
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
            CloseConfirm();
            panel.SetActive(false);
            IsOpen = false;
        }

        void Trade(int index, int times)
        {
            if (!MarketLogic.TryTrade(wallet.Store, offers, index, times, sources, out string error))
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
            if (!IsOpen) return;
            Refresh(); // the dam toll and returning beavers change the amounts
            if (confirm.activeSelf) RefreshConfirm();
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            List<int> visible = MarketLogic.VisibleOffers(offers, sources, store);
            emptyText.gameObject.SetActive(visible.Count == 0);
            int pages = Mathf.Max(1, (visible.Count + PerPage - 1) / PerPage);
            page = Mathf.Clamp(page, 0, pages - 1);
            prevButton.gameObject.SetActive(pages > 1);
            nextButton.gameObject.SetActive(pages > 1);
            prevButton.interactable = page > 0;
            nextButton.interactable = page < pages - 1;
            pageText.text = pages > 1 ? "Page " + (page + 1) + "/" + pages : "";

            for (int i = 0; i < cards.Count; i++)
            {
                int n = page * PerPage + i;
                cards[i].root.SetActive(n < visible.Count);
                if (n >= visible.Count) continue;
                cards[i].offer = visible[n];
                MarketOffer o = offers[visible[n]];
                bool one = MarketLogic.CanTrade(store, o, 1);
                cards[i].body.text = "<color=#" + (one ? Green : Red) + ">" + NumberFormatter.Format(o.giveAmount) + "</color> " + o.give +
                                     " → " + NumberFormatter.Format(o.receiveAmount) + " " + o.receive;
                cards[i].once.interactable = one;
                cards[i].tenTimes.interactable = MarketLogic.CanTrade(store, o, Many);
            }
            var owned = new System.Text.StringBuilder();
            int shown = 0;
            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                var type = (ResourceType)i;
                if (!sources.IsResourceAvailable(type) && store.Get(type) <= 0.0) continue;
                if (shown > 0) owned.Append(shown % 3 == 0 ? "\n" : "    ");
                owned.Append(type).Append(": ").Append(NumberFormatter.Format(store.Get(type)));
                shown++;
            }
            ownedText.text = owned.ToString();
        }
    }
}
