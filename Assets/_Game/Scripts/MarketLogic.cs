using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>One barter offer of the Riverside Market: give some of one resource, get some of another.</summary>
    [Serializable]
    public class MarketOffer
    {
        public ResourceType give;
        public double giveAmount;
        public ResourceType receive;
        public double receiveAmount;

        public MarketOffer() { }

        public MarketOffer(ResourceType give, double giveAmount, ResourceType receive, double receiveAmount)
        {
            this.give = give;
            this.giveAmount = giveAmount;
            this.receive = receive;
            this.receiveAmount = receiveAmount;
        }
    }

    /// <summary>Why the Trade button cannot be pressed (None = it can).</summary>
    public enum TradeBlock { None, ChooseGive, ChooseGet, NoOffer, NotEnough, SetAmount }

    /// <summary>
    /// Rules of the market (no Unity code, testable outside Unity). There are no coins: resources are swapped.
    /// The rates are balanced around these values: 1 Wood = 1 unit, 1 Acorn = 1 Nut = 10/3 units, 1 Apple = 1 Mushroom = 1 Carrot = 4 units.
    /// No offer gives more value than it takes, so trading in a circle never makes a profit.
    /// </summary>
    public static class MarketLogic
    {
        public static List<MarketOffer> DefaultOffers()
        {
            return new List<MarketOffer>
            {
                new MarketOffer(ResourceType.Wood, 12, ResourceType.Acorns, 2),
                new MarketOffer(ResourceType.Wood, 12, ResourceType.Nuts, 2),
                new MarketOffer(ResourceType.Acorns, 3, ResourceType.Wood, 10),
                new MarketOffer(ResourceType.Nuts, 3, ResourceType.Wood, 10),
                new MarketOffer(ResourceType.Acorns, 3, ResourceType.Nuts, 2),
                new MarketOffer(ResourceType.Nuts, 3, ResourceType.Acorns, 2),
                new MarketOffer(ResourceType.Wood, 15, ResourceType.Apples, 2),
                new MarketOffer(ResourceType.Wood, 15, ResourceType.Mushrooms, 2),
                new MarketOffer(ResourceType.Wood, 15, ResourceType.Carrots, 2),
                new MarketOffer(ResourceType.Apples, 3, ResourceType.Wood, 10),
                new MarketOffer(ResourceType.Mushrooms, 3, ResourceType.Wood, 10),
                new MarketOffer(ResourceType.Carrots, 3, ResourceType.Wood, 10),
                new MarketOffer(ResourceType.Apples, 3, ResourceType.Carrots, 2),
                new MarketOffer(ResourceType.Carrots, 3, ResourceType.Apples, 2)
            };
        }

        /// <summary>
        /// The resource received needs a source. The resource given needs a source too, unless the player
        /// already has some of it in store (so it can always be traded away).
        /// </summary>
        public static bool IsOfferAvailable(MarketOffer offer, ResourceSources sources, ResourceWallet wallet)
        {
            if (!IsValid(offer) || sources == null || wallet == null) return false;
            return sources.IsResourceAvailable(offer.receive)
                   && (sources.IsResourceAvailable(offer.give) || wallet.Get(offer.give) > 0.0);
        }

        /// <summary>The indexes of the offers the player can see.</summary>
        public static List<int> VisibleOffers(IList<MarketOffer> offers, ResourceSources sources, ResourceWallet wallet)
        {
            var visible = new List<int>();
            for (int i = 0; i < offers.Count; i++)
            {
                if (IsOfferAvailable(offers[i], sources, wallet)) visible.Add(i);
            }
            return visible;
        }

        /// <summary>A resource can be picked as the one to give: it has a source, or some of it is in store.</summary>
        public static bool CanGive(ResourceType type, ResourceSources sources, ResourceWallet wallet)
        {
            return sources != null && wallet != null && IsType(type)
                   && (sources.IsResourceAvailable(type) || wallet.Get(type) > 0.0);
        }

        /// <summary>The indexes of the available offers that take this resource.</summary>
        public static List<int> GetOffersFor(IList<MarketOffer> offers, ResourceType giveType, ResourceSources sources, ResourceWallet wallet)
        {
            var found = VisibleOffers(offers, sources, wallet);
            found.RemoveAll(i => offers[i].give != giveType);
            return found;
        }

        /// <summary>The index of the first available offer for this pair, or -1.</summary>
        public static int FindOffer(IList<MarketOffer> offers, ResourceType giveType, ResourceType getType, ResourceSources sources, ResourceWallet wallet)
        {
            foreach (int i in GetOffersFor(offers, giveType, sources, wallet))
            {
                if (offers[i].receive == getType) return i;
            }
            return -1;
        }

        /// <summary>The number of trades kept between 1 and max (1 also when nothing can be paid).</summary>
        public static double ClampTimes(double times, double max)
        {
            if (!(times >= 1.0) || !(max >= 1.0)) return 1.0;
            return Math.Floor(Math.Min(times, max));
        }

        /// <summary>The number of trades at this slider position (0..1 stands for 1..max).</summary>
        public static double TimesFromSlider(double position, double max)
        {
            if (!(max > 1.0) || !(position > 0.0)) return 1.0;
            return ClampTimes(Math.Round(1.0 + Math.Min(position, 1.0) * (max - 1.0)), max);
        }

        public static double SliderFromTimes(double times, double max)
        {
            if (!(max >= 1.0)) return 0.0;
            if (max == 1.0) return 1.0;
            return (ClampTimes(times, max) - 1.0) / (max - 1.0);
        }

        /// <summary>The "Trade" button: both sides picked (index), at least 1 trade and enough to pay for it.</summary>
        public static bool CanPressTrade(ResourceWallet wallet, IList<MarketOffer> offers, int index, double times)
        {
            return offers != null && index >= 0 && index < offers.Count && times >= 1.0 && CanTrade(wallet, offers[index], times);
        }

        /// <summary>
        /// The one number under the icon of a square: what you own (You give) or what you would get (You get;
        /// receive = per trade, 0 = no trade for this pair). A locked resource shows no number at all.
        /// </summary>
        public static string CellNumber(bool isGive, bool available, double owned, double receive, bool selected, double times)
        {
            if (!available) return "";
            if (isGive) return NumberFormatter.Format(owned);
            if (!(receive > 0.0)) return "";
            return NumberFormatter.Format(receive * (selected && times > 1.0 ? times : 1.0));
        }

        /// <summary>The first thing that keeps the Trade button gray, in the order the player does things.</summary>
        public static TradeBlock WhyNotTrade(ResourceWallet wallet, IList<MarketOffer> offers, ResourceType? give, ResourceType? get,
                                             ResourceSources sources, double times)
        {
            if (give == null) return TradeBlock.ChooseGive;
            if (get == null) return TradeBlock.ChooseGet;
            int index = offers == null ? -1 : FindOffer(offers, give.Value, get.Value, sources, wallet);
            if (index < 0) return TradeBlock.NoOffer;
            if (MaxTrades(wallet, offers[index]) < 1.0) return TradeBlock.NotEnough;
            if (!IsWholePositive(times)) return TradeBlock.SetAmount;
            return CanTrade(wallet, offers[index], times) ? TradeBlock.None : TradeBlock.NotEnough;
        }

        /// <summary>The words for it ("" for None).</summary>
        public static string BlockText(TradeBlock block, ResourceType? give)
        {
            switch (block)
            {
                case TradeBlock.ChooseGive: return Texts.Get("market.chooseGive");
                case TradeBlock.ChooseGet: return Texts.Get("market.chooseGet");
                case TradeBlock.NoOffer: return Texts.Get("market.noPair");
                case TradeBlock.NotEnough: return Texts.Get("market.notEnoughOf", give);
                case TradeBlock.SetAmount: return Texts.Get("market.setAmount");
                default: return "";
            }
        }

        /// <summary>What a tap on a "You get" square says when it cannot be picked, or null when it can.</summary>
        public static string TapText(IList<MarketOffer> offers, ResourceType? give, ResourceType get, ResourceSources sources, ResourceWallet wallet)
        {
            if (sources == null || !sources.IsResourceAvailable(get)) return Texts.Get("market.locked");
            if (give == null) return Texts.Get("market.chooseGive");
            return FindOffer(offers, give.Value, get, sources, wallet) < 0 ? Texts.Get("market.noPair") : null;
        }

        /// <summary>"36 Wood → 6 Acorns"</summary>
        public static string PreviewText(MarketOffer offer, double times)
        {
            if (!IsValid(offer) || !IsWholePositive(times)) return "";
            double paid = offer.giveAmount * times, got = offer.receiveAmount * times;
            return NumberFormatter.Format(paid) + " " + ResourceNames.Word(offer.give, paid) + " → " +
                   NumberFormatter.Format(got) + " " + ResourceNames.Word(offer.receive, got);
        }

        public static bool IsValid(MarketOffer offer)
        {
            return offer != null && offer.give != offer.receive
                   && IsType(offer.give) && IsType(offer.receive)
                   && IsPositive(offer.giveAmount) && IsPositive(offer.receiveAmount);
        }

        /// <summary>
        /// The offers the game uses: the valid ones from the list, or the built-in ones if there are none.
        /// Wood can always be traded for everything else (so the player cannot get stuck):
        /// a missing Wood offer is added from the built-in list.
        /// </summary>
        public static List<MarketOffer> ResolveOffers(IList<MarketOffer> custom)
        {
            var offers = new List<MarketOffer>();
            if (custom != null)
            {
                foreach (MarketOffer offer in custom)
                {
                    if (IsValid(offer)) offers.Add(offer);
                }
            }
            if (offers.Count == 0) return DefaultOffers();

            foreach (MarketOffer fallback in DefaultOffers())
            {
                if (fallback.give != ResourceType.Wood) continue;
                if (!offers.Exists(o => o.give == ResourceType.Wood && o.receive == fallback.receive)) offers.Add(fallback);
            }
            return offers;
        }

        /// <summary>How many times the offer can be paid for now (a whole number, 0 = not even once).</summary>
        public static double MaxTrades(ResourceWallet wallet, MarketOffer offer)
        {
            if (wallet == null || !IsValid(offer)) return 0.0;
            double have = wallet.Get(offer.give);
            double times = Math.Floor(have / offer.giveAmount);
            if (double.IsInfinity(times)) times = double.MaxValue;
            if (times > 0.0 && times * offer.giveAmount > have) times -= 1.0; // rounding
            return times > 0.0 ? times : 0.0;
        }

        public static bool CanTrade(ResourceWallet wallet, MarketOffer offer, double times)
        {
            return wallet != null && IsValid(offer) && IsWholePositive(times)
                   && wallet.CanAfford(offer.give, offer.giveAmount * times);
        }

        /// <summary>The question of the confirmation window, with the amounts of all the trades together.</summary>
        public static string ConfirmText(MarketOffer offer, double times)
        {
            if (!IsValid(offer) || !IsWholePositive(times)) return "";
            return "Are you sure?\nTrade " + NumberFormatter.Format(offer.giveAmount * times) + " " + offer.give +
                   " for " + NumberFormatter.Format(offer.receiveAmount * times) + " " + offer.receive + "?";
        }

        /// <summary>
        /// Trades offers[index] several times at once. All or nothing: on an error the wallet is not changed.
        /// </summary>
        public static bool TryTrade(ResourceWallet wallet, IList<MarketOffer> offers, int index, double times, ResourceSources sources, out string error)
        {
            error = null;
            if (wallet == null || offers == null || index < 0 || index >= offers.Count || !IsValid(offers[index]))
            {
                error = "unknown offer";
                return false;
            }
            if (!IsWholePositive(times)) { error = "the number of trades must be a whole number above 0"; return false; }

            MarketOffer offer = offers[index];
            if (sources == null || !sources.IsResourceAvailable(offer.receive)) { error = "resource not available yet"; return false; }
            if (!wallet.TrySpend(offer.give, offer.giveAmount * times)) { error = "not enough resources"; return false; }
            double gain = offer.receiveAmount * times;
            if (double.IsInfinity(gain)) gain = double.MaxValue;
            wallet.Add(offer.receive, gain);
            return true;
        }

        static bool IsType(ResourceType type)
        {
            return (int)type >= 0 && (int)type < ResourceWallet.TypeCount;
        }

        static bool IsPositive(double value)
        {
            return value > 0.0 && !double.IsInfinity(value); // false for NaN
        }

        static bool IsWholePositive(double times)
        {
            return IsPositive(times) && Math.Floor(times) == times;
        }
    }
}
