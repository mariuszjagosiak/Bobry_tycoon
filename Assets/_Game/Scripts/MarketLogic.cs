using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>What one piece of a resource is worth at the market.</summary>
    [Serializable]
    public class ResourceTradeValue
    {
        public ResourceType resource;
        public double tradeValue;

        public ResourceTradeValue() { }

        public ResourceTradeValue(ResourceType resource, double tradeValue)
        {
            this.resource = resource;
            this.tradeValue = tradeValue;
        }
    }

    /// <summary>
    /// The rates of the market, made from one value for each resource and the fee of the market (no Unity code).
    /// For one piece of X the player gets value(X) / value(Y) * (1 - fee) pieces of Y.
    /// </summary>
    public class MarketRates
    {
        public const double DefaultFee = 0.30;
        /// <summary>The fee is kept in these limits: above 0, so trading in a circle always loses.</summary>
        public const double MinFee = 0.01, MaxFee = 0.95;

        readonly double[] values = new double[ResourceWallet.TypeCount];

        public double Fee { get; }

        /// <param name="custom">Values from the balance. A resource without one has the built-in value, if there is one.</param>
        public MarketRates(IList<ResourceTradeValue> custom = null, double fee = DefaultFee)
        {
            Fee = double.IsNaN(fee) ? DefaultFee : Math.Max(MinFee, Math.Min(MaxFee, fee));
            Set(DefaultValues());
            Set(custom);
        }

        public static List<ResourceTradeValue> DefaultValues()
        {
            return new List<ResourceTradeValue>
            {
                new ResourceTradeValue(ResourceType.Wood, 1),
                new ResourceTradeValue(ResourceType.Clay, 3),
                new ResourceTradeValue(ResourceType.Flint, 4),
                new ResourceTradeValue(ResourceType.Nuts, 5),
                new ResourceTradeValue(ResourceType.Apples, 7.5),
                new ResourceTradeValue(ResourceType.Mushrooms, 7.5),
                new ResourceTradeValue(ResourceType.Carrots, 7.5)
            };
        }

        void Set(IList<ResourceTradeValue> list)
        {
            if (list == null) return;
            foreach (ResourceTradeValue v in list)
            {
                if (v == null || !IsType(v.resource) || !(v.tradeValue > 0.0) || double.IsInfinity(v.tradeValue)) continue;
                values[(int)v.resource] = v.tradeValue;
            }
        }

        /// <summary>0 = this resource has no value and cannot be traded.</summary>
        public double Value(ResourceType type) => IsType(type) ? values[(int)type] : 0.0;

        /// <summary>Pieces of get for one piece of give (0 = no trade).</summary>
        public double Rate(ResourceType give, ResourceType get)
        {
            if (give == get || Value(give) <= 0.0 || Value(get) <= 0.0) return 0.0;
            return Value(give) / Value(get) * (1.0 - Fee);
        }

        /// <summary>The whole pieces received for this amount (rounded down).</summary>
        public double Received(ResourceType give, ResourceType get, double amount)
        {
            if (!(amount > 0.0)) return 0.0;
            double exact = amount * Rate(give, get);
            if (double.IsInfinity(exact)) return double.MaxValue;
            return Math.Floor(exact * (1.0 + 1e-12) + 1e-9); // 349.99999999999997 is 350
        }

        static bool IsType(ResourceType type) => (int)type >= 0 && (int)type < ResourceWallet.TypeCount;
    }

    /// <summary>Why the Trade button cannot be pressed (None = it can).</summary>
    public enum TradeBlock { None, ChooseGive, ChooseGet, NoOffer, NotEnough, SetAmount, TooSmall, StorageFull, OnlyFit }

    /// <summary>
    /// Rules of the market (no Unity code, testable outside Unity). There are no coins: resources are swapped,
    /// every resource for every other one. Both need an unlocked source.
    /// </summary>
    /// <summary>"have / need" of a resource, red while there is too little (no Unity code).</summary>
    public static class CostText
    {
        /// <summary>The red for letters on light parchment.</summary>
        public const string Red = "#C0261A";

        public static string HaveNeed(double have, double need, string red = Red)
        {
            string text = NumberFormatter.Format(have) + " / " + NumberFormatter.Format(need);
            return have < need ? "<color=" + red + ">" + text + "</color>" : text;
        }

        /// <summary>"Wood: 460 / 120"</summary>
        public static string Line(ResourceType type, double have, double need, string red = Red) =>
            Texts.Get("cost.line", type, HaveNeed(have, need, red));

        /// <summary>The amount in the storage window: "460", and with a limit "460 / 500".</summary>
        public static string Amount(double have, double limit) =>
            limit > 0.0 ? Texts.Get("storage.amountLimit", NumberFormatter.Format(have), NumberFormatter.Format(limit))
                        : NumberFormatter.Format(have);
    }

    /// <summary>Throwing goods away to make room in the store (no Unity code). Whole pieces; "all" takes the part of a piece that is left too. Never below 0.</summary>
    public static class DiscardLogic
    {
        /// <summary>The biggest amount that can be chosen (0 = nothing to discard).</summary>
        public static double Most(double have) => have > 0.0 ? Math.Floor(have + 1e-6) : 0.0;

        public static double Clamp(double amount, double have) => Most(have) >= 1.0 ? MarketLogic.ClampTimes(amount, Most(have)) : 0.0;

        /// <summary>Takes the chosen amount out of the store and returns what was taken. have = what the player sees (without unpaid tolls).</summary>
        public static double Discard(ResourceWallet store, ResourceType type, double chosen, double have)
        {
            have = Math.Min(have, store.Get(type));
            double take = Clamp(chosen, have);
            if (!(chosen >= 1.0) || take < 1.0) return 0.0;
            if (take >= Most(have)) take = have;
            return store.TrySpend(type, take) ? take : 0.0;
        }
    }

    public static class MarketLogic
    {
        public static bool IsOpen(ResourceType type, ResourceSources sources)
        {
            return sources != null && (int)type >= 0 && (int)type < ResourceWallet.TypeCount && sources.IsResourceAvailable(type);
        }

        /// <summary>Two different resources, both unlocked and both with a value.</summary>
        public static bool IsPair(MarketRates rates, ResourceType give, ResourceType get, ResourceSources sources)
        {
            return rates != null && IsOpen(give, sources) && IsOpen(get, sources) && rates.Rate(give, get) > 0.0;
        }

        public static bool HasAnyPair(MarketRates rates, ResourceSources sources)
        {
            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                for (int j = 0; j < ResourceWallet.TypeCount; j++)
                {
                    if (IsPair(rates, (ResourceType)i, (ResourceType)j, sources)) return true;
                }
            }
            return false;
        }

        /// <summary>The most that can be given: the whole pieces in store.</summary>
        public static double MaxAmount(ResourceWallet wallet, ResourceType give)
        {
            return wallet == null ? 0.0 : Math.Floor(wallet.Get(give));
        }

        /// <summary>How many whole pieces of a resource still fit (infinity = no limit).</summary>
        public static double Space(ResourceWallet wallet, ResourceType get) => Math.Floor(wallet.Free(get));

        /// <summary>The most that can be given so that what comes back still fits (0 = nothing).</summary>
        public static double MaxFitting(ResourceWallet wallet, MarketRates rates, ResourceType give, ResourceType get)
        {
            double owned = MaxAmount(wallet, give);
            double rate = rates == null ? 0.0 : rates.Rate(give, get);
            if (wallet == null || !(rate > 0.0)) return owned;
            double space = Space(wallet, get);
            if (space < 1.0) return 0.0;
            if (double.IsPositiveInfinity(space) || rates.Received(give, get, owned) <= space) return owned;
            double n = Math.Min(owned, Math.Floor((space + 1.0) / rate));
            while (n > 0.0 && rates.Received(give, get, n) > space) n -= 1.0;
            while (n < owned && rates.Received(give, get, n + 1.0) <= space) n += 1.0;
            return n;
        }

        /// <summary>The smallest amount that gives at least 1 piece (0 = never).</summary>
        public static double MinAmount(MarketRates rates, ResourceType give, ResourceType get)
        {
            double rate = rates == null ? 0.0 : rates.Rate(give, get);
            if (!(rate > 0.0)) return 0.0;
            double n = Math.Max(1.0, Math.Floor(1.0 / rate));
            while (rates.Received(give, get, n) < 1.0) n += 1.0;
            return n;
        }

        /// <summary>The amount kept between 1 and max (1 also when there is nothing to give).</summary>
        public static double ClampTimes(double times, double max)
        {
            if (!(times >= 1.0) || !(max >= 1.0)) return 1.0;
            return Math.Floor(Math.Min(times, max));
        }

        /// <summary>The amount at this slider position (0..1 stands for 1..max).</summary>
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

        /// <summary>
        /// The one number under the icon of a square: what you own (You give) or what you would get (You get;
        /// receive = for the chosen amount, 0 = none). A locked resource shows no number at all.
        /// </summary>
        public static string CellNumber(bool isGive, bool available, double owned, double receive, bool selected, double times)
        {
            if (!available) return "";
            if (isGive) return NumberFormatter.Format(owned);
            if (!(receive > 0.0)) return "";
            return NumberFormatter.Format(receive * (selected && times > 1.0 ? times : 1.0));
        }

        /// <summary>The first thing that keeps the Trade button gray, in the order the player does things.</summary>
        public static TradeBlock WhyNotTrade(ResourceWallet wallet, MarketRates rates, ResourceType? give, ResourceType? get,
                                             ResourceSources sources, double amount)
        {
            if (give == null) return TradeBlock.ChooseGive;
            if (get == null) return TradeBlock.ChooseGet;
            if (!IsPair(rates, give.Value, get.Value, sources)) return TradeBlock.NoOffer;
            if (MaxAmount(wallet, give.Value) < 1.0) return TradeBlock.NotEnough;
            double space = Space(wallet, get.Value);
            if (space < 1.0) return TradeBlock.StorageFull;
            if (!IsWholePositive(amount)) return TradeBlock.SetAmount;
            if (!wallet.CanAfford(give.Value, amount)) return TradeBlock.NotEnough;
            double gain = rates.Received(give.Value, get.Value, amount);
            if (gain < 1.0) return TradeBlock.TooSmall;
            return gain > space ? TradeBlock.OnlyFit : TradeBlock.None;
        }

        /// <summary>The words for it ("" for None).</summary>
        public static string BlockText(TradeBlock block, ResourceType? give, double space = 0.0)
        {
            switch (block)
            {
                case TradeBlock.ChooseGive: return Texts.Get("market.chooseGive");
                case TradeBlock.ChooseGet: return Texts.Get("market.chooseGet");
                case TradeBlock.NoOffer: return Texts.Get("market.noPair");
                case TradeBlock.NotEnough: return Texts.Get("market.notEnoughOf", give);
                case TradeBlock.SetAmount: return Texts.Get("market.setAmount");
                case TradeBlock.TooSmall: return Texts.Get("market.tooSmall");
                case TradeBlock.StorageFull: return Texts.Get("storage.full");
                case TradeBlock.OnlyFit: return Texts.Get("market.onlyFit", NumberFormatter.Format(space));
                default: return "";
            }
        }

        /// <summary>What a tap on a "You get" square says when it cannot be picked, or null when it can.</summary>
        public static string TapText(MarketRates rates, ResourceType? give, ResourceType get, ResourceSources sources)
        {
            if (!IsOpen(get, sources)) return Texts.Get("market.locked");
            return give != null && !IsPair(rates, give.Value, get, sources) ? Texts.Get("market.noPair") : null;
        }

        /// <summary>"15 Wood → 1 Apple"</summary>
        public static string PreviewText(MarketRates rates, ResourceType give, ResourceType get, double amount)
        {
            if (rates == null || rates.Rate(give, get) <= 0.0 || !IsWholePositive(amount)) return "";
            double got = rates.Received(give, get, amount);
            return NumberFormatter.Format(amount) + " " + ResourceNames.Word(give, amount) + " → " +
                   NumberFormatter.Format(got) + " " + ResourceNames.Word(get, got);
        }

        /// <summary>
        /// The lines under the trade: what it gives, or why it cannot be done, and what you have of what it needs.
        /// </summary>
        public static string StatusText(ResourceWallet wallet, MarketRates rates, ResourceType? give, ResourceType? get,
                                        ResourceSources sources, double amount)
        {
            TradeBlock block = WhyNotTrade(wallet, rates, give, get, sources, amount);
            if (give == null || get == null || !IsPair(rates, give.Value, get.Value, sources)) return BlockText(block, give);
            // At least what the smallest trade takes: so a shortage is seen.
            double need = Math.Max(amount, MinAmount(rates, give.Value, get.Value));
            string have = CostText.Line(give.Value, wallet.Get(give.Value), need);
            double space = Space(wallet, get.Value);
            string first = block == TradeBlock.None ? PreviewText(rates, give.Value, get.Value, amount)
                : "<color=" + CostText.Red + ">" + BlockText(block, give, space) + "</color>";
            // The amount is held down by the storage: say so.
            if (block == TradeBlock.None && MaxFitting(wallet, rates, give.Value, get.Value) < MaxAmount(wallet, give.Value))
                first += "  (" + Texts.Get("market.onlyFit", NumberFormatter.Format(space)) + ")";
            return first + "\n" + have;
        }

        /// <summary>The text over the slider: never empty (the hint of the next step instead).</summary>
        public static string PreviewLine(string text, bool hasGive, bool hasGet)
        {
            if (!string.IsNullOrWhiteSpace(text)) return text;
            return Texts.Get(!hasGive ? "market.chooseGive" : !hasGet ? "market.chooseGet" : "market.setAmount");
        }

        /// <summary>The two lines under the panels: the first (never empty) and the second (what you have; may be empty).</summary>
        public static string PreviewParts(string text, bool hasGive, bool hasGet, out string second)
        {
            string t = text ?? "";
            int cut = t.IndexOf('\n');
            string first = cut < 0 ? t : t.Substring(0, cut);
            second = cut < 0 ? "" : t.Substring(cut + 1).Replace("\n", "   ");
            return PreviewLine(first, hasGive, hasGet);
        }

        /// <summary>The question of the confirmation window.</summary>
        public static string ConfirmText(MarketRates rates, ResourceType give, ResourceType get, double amount)
        {
            if (PreviewText(rates, give, get, amount).Length == 0) return "";
            return "Are you sure?\nTrade " + NumberFormatter.Format(amount) + " " + give +
                   " for " + NumberFormatter.Format(rates.Received(give, get, amount)) + " " + get + "?";
        }

        /// <summary>
        /// Gives amount pieces and receives the whole pieces they are worth. All or nothing: on an error the
        /// wallet is not changed. A trade that would give 0 pieces is refused.
        /// </summary>
        public static bool TryTrade(ResourceWallet wallet, MarketRates rates, ResourceType give, ResourceType get, double amount,
                                    ResourceSources sources, out double received, out string error)
        {
            received = 0.0;
            error = null;
            if (wallet == null || !IsPair(rates, give, get, sources)) { error = "no such trade"; return false; }
            if (!IsWholePositive(amount)) { error = "the amount must be a whole number above 0"; return false; }
            double gain = rates.Received(give, get, amount);
            if (gain < 1.0) { error = "amount too small"; return false; }
            if (gain > Space(wallet, get)) { error = "storage full"; return false; }
            if (!wallet.TrySpend(give, amount)) { error = "not enough resources"; return false; }
            wallet.Add(get, gain);
            received = gain;
            return true;
        }

        static bool IsWholePositive(double amount)
        {
            return amount > 0.0 && !double.IsInfinity(amount) && Math.Floor(amount) == amount;
        }
    }
}
