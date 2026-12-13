using System.Collections.Generic;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>The texts of the interface (key -> English), in one place for later translations.</summary>
    public static class Texts
    {
        static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "common.ok", "OK" },
            { "common.close", "Close" },
            { "common.cancel", "Cancel" },

            { "hud.level", "Level {0}" },
            { "hud.xp", "{0} / {1}" },
            { "hud.slots", "Task slots: {0}/{1}" },

            { "orders.button", "Orders" },
            { "orders.title", "Orders" },
            { "orders.card", "Order {0}" },
            { "orders.wait", "New order in {0}" },
            { "orders.reward", "+{0} XP" },
            { "orders.deliver", "Deliver" },
            { "orders.skip", "Skip" },
            { "orders.line", "{0}: {1} → {2}" },
            { "orders.noBridge", "Build a bridge to welcome animal visitors" },
            { "orders.locked", "Upgrade a bridge to level {0} to welcome the {1}" },
            { "orders.ad", "Watch ad" },
            { "orders.boosted", "Ad used" },
            { "orders.daily", "Daily order" },
            { "orders.dailyWait", "New daily order in {0}" },
            { "orders.dailyLocked", "Welcome two kinds of animals to get a daily order" },
            { "animal.mouse", "Mouse" },
            { "animal.squirrel", "Squirrel" },
            { "animal.hedgehog", "Hedgehog" },
            { "animal.hare", "Hare" },

            { "market.button", "Market" },
            { "storage.button", "Storage" },
            { "storage.title", "Storage" },
            { "storage.amountLimit", "{0} / {1}" },
            { "storage.full", "Storage full" },
            { "storage.tooSmall", "Storage too small (need {0})" },
            { "storage.hint", "Level up or build storage to raise the limit" },
            { "cost.line", "{0}: {1}" },
            { "market.title", "Riverside Market" },
            { "market.give", "You give" },
            { "market.get", "You get" },
            { "market.max", "Max" },
            { "market.trade", "Trade" },
            { "market.yes", "Yes, trade" },
            { "market.locked", "Not available yet" },
            { "market.lockedShort", "Locked" },
            { "market.none", "No trades yet. Build a dam to get new resources." },
            { "market.notEnough", "Not enough resources" },
            { "market.chooseGive", "Choose what you give" },
            { "market.chooseGet", "Choose what you get" },
            { "market.noPair", "No trade offered for this pair" },
            { "market.notEnoughOf", "Not enough {0}" },
            { "market.setAmount", "Set an amount" },
            { "market.tooSmall", "Amount too small" },
            { "market.onlyFit", "Only {0} fit" },
            { "market.done", "Traded: {0} {1} → {2} {3}" },

            { "trip.title", "Send beavers to the forest" },
            { "trip.send", "Send" },
            { "trip.free", "Free beavers: {0}" },
            { "trip.freeMax", "Free beavers: {0}  (max {1})" },
            { "trip.load", "Load: {0} wood" },
            { "trip.time", "Time: {0}" },
            { "trip.boostTitle", "Boost trip" },
            { "trip.boostLeft", "Remaining {0}, after boost {1}" },
            { "trip.busy", "All beavers are busy." },
            { "trip.line", "{0} beaver {1}" },
            { "trip.lines", "{0} beavers {1}" },
            { "trip.lineWaiting", "{0} beaver waiting" },
            { "trip.linesWaiting", "{0} beavers waiting" },
            { "trip.waiting", "Storage full. The beavers wait with the wood." },

            { "boost.watch", "Boost (watch ad)" },
            { "boost.no", "No thanks" },
            { "boost.already", "Already boosted." },
            { "ad.title", "Placeholder ad" },
            { "ad.note", "(This is a fake ad. There is no real ad yet.)" },

            { "slots.full", "All task slots are busy" },
            { "slots.none", "No free task slot" },

            { "bridge.boostTitle", "Boost construction" },
            { "bridge.buildTitle", "Build {0}" },
            { "bridge.upgradeTitle", "Upgrade {0}" },
            { "bridge.build", "Build" },
            { "bridge.upgrade", "Upgrade" },
            { "bridge.maxTitle", "{0} - Level {1}" },
            { "bridge.interval", "One animal every {0}." },
            { "bridge.needLevel", "Requires level {0}" },
            { "bridge.waitAnimals", "Waiting for animals to leave" },
            { "bridge.visitors", "Animals cross it and place orders." },
            { "time.connect", "Connect to the internet to collect" },
            { "connection.checking", "Checking connection\u2026" },
            { "connection.title", "Connection required" },
            { "connection.note", "Turn off airplane mode or check your signal to play." },
            { "connection.retry", "Try again" },
            { "ad.offline", "No ad available. Check your internet connection." },
            { "ad.later", "No ad available right now. Try again later." },
            { "save.unreadable", "Your save could not be read. Start a new game?" },
            { "save.newStart", "Start new game" },
            { "save.newer", "This save is from a newer version. Update the game to continue." },
            { "bridge.levels", "Level {0} → {1}" },
            { "bridge.freeBuilders", "Free beavers: {0}  (max {1})" },
            { "bridge.cost", "Wood: {0}" },
            { "bridge.noWood", "Not enough wood" },
            { "bridge.builders", "Builders: {0}" },
            { "bridge.progress", "Progress {0}%" },
            { "bridge.pays", "A {0} pays {1}." },
            { "bridge.and", " and " },

            { "sign.level", "Level {0}" },
            { "sign.cost", "{0} wood" },
            { "sign.building", "Building" },
            { "sign.upgrading", "Upgrading" },
            { "sign.max", "Max level" },
            { "building.underConstruction", "Under construction" },
            { "building.upgrading", "Upgrading" }
        };

        public static bool Has(string key) => English.ContainsKey(key);

        /// <summary>The text of a key with {0}, {1}, ... filled in. An unknown key shows itself.</summary>
        public static string Get(string key, params object[] args)
        {
            if (!English.TryGetValue(key, out string text)) return key;
            return args == null || args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
        }
    }
}
