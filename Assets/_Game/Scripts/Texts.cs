using System.Collections.Generic;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>The texts of the interface (key -> English), in one place for later translations.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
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
            { "orders.line", "{0}\n{1} → {2}" },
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
            { "market.none", "No trades yet. Build a bridge to get new resources." },
            { "market.notEnough", "Not enough resources" },
            { "market.chooseGive", "Choose what you give" },
            { "market.chooseGet", "Choose what you get" },
            { "market.noPair", "No trade offered for this pair" },
            { "market.notEnoughOf", "Not enough {0}" },
            { "market.setAmount", "Set an amount" },
            { "market.tooSmall", "Amount too small" },
            { "market.onlyFit", "Only {0} fit" },
            { "market.done", "Traded: {0} {1} → {2} {3}" },

            { "trip.title.Wood", "Send beavers to the forest" },
            { "trip.title.Clay", "Send beavers to the clay pit" },
            { "trip.title.Flint", "Send beavers to the flint field" },
            { "trip.send", "Send" },
            { "trip.free", "Free beavers: {0}" },
            { "trip.freeMax", "Free beavers: {0}  (max {1})" },
            { "trip.load", "Load: {0} {1}" },
            { "common.locked", "Locked" },
            { "village.build", "Build" },
            { "village.building", "Building... {0}" },
            { "village.built", "Built" },
            { "village.locked", "Locked: needs a level {0} bridge" },
            { "village.lockedSign", "Bridge lv. {0}" },
            { "village.fog", "Unexplored shore\nBuild a bridge to reach it" },
            { "village.opened", "New plot open: {0}" },
            { "village.done", "{0} is ready!" },
            { "need.bridge", "Bridge level {0}" },
            { "need.building", "{0} level {1}" },
            { "need.profession", "Trained beaver: {0}" },
            { "need.invention", "Invention: {0}" },
            { "screen.Workshop", "Workshop" },
            { "screen.Academy", "Academy" },
            { "lodge.title", "Great Lodge" },
            { "lodge.unlocked", "Unlocked" },
            { "lodge.lockedLevel", "Reach level {0}" },
            { "lodge.locked", "Locked" },
            { "lodge.back", "Back" },
            { "lodge.underConstruction", "Under construction" },
            { "lodge.beavers", "Beavers: {0}" },
            { "lodge.houses", "Houses: {0}" },
            { "chamber.academy", "Academy" },
            { "chamber.academy.about", "Beavers learn professions here." },
            { "chamber.workshop", "Workshop" },
            { "chamber.workshop.about", "New tools and inventions are made here." },
            { "chamber.laboratory", "Laboratory" },
            { "chamber.laboratory.about", "New materials are researched here." },
            { "chamber.factory", "Factory" },
            { "chamber.factory.about", "Goods are made in large numbers here." },
            { "source.foresters_lodge", "Forester's Lodge" },
            { "source.foresters_lodge.about", "Wood" },
            { "source.clay_pit", "Clay Pit" },
            { "source.clay_pit.about", "Clay" },
            { "source.flint_field", "Flint Field" },
            { "source.flint_field.about", "Flint" },
            { "building.lodge", "Great Lodge" },
            { "building.lodge.about", "The heart of the village, where the beavers meet." },
            { "building.academy", "Academy" },
            { "building.academy.about", "Beavers learn professions here." },
            { "building.workshop", "Workshop" },
            { "building.workshop.about", "New tools and inventions are made here." },
            { "building.squirrel_house", "Squirrel's House" },
            { "building.squirrel_house.about", "The first home on the new shore." },
            { "building.mouse_house", "Mouse House" },
            { "building.mouse_house.about", "A home for the mice." },
            { "building.hedgehog_house", "Hedgehog House" },
            { "building.hedgehog_house.about", "A home for the hedgehogs." },
            { "building.hare_house", "Hare House" },
            { "building.hare_house.about", "A home for the hares." },
            { "building.willow_dam", "Great Willow Dam" },
            { "building.willow_dam.about", "The greatest work of the valley." },
            { "building.burrow", "Beaver Burrow" },
            { "building.burrow.about", "A cosy burrow dug into the bank." },
            { "building.laboratory", "Laboratory" },
            { "building.laboratory.about", "Research of new materials." },
            { "profession.lumberjack", "Lumberjack" },
            { "profession.second_lumberjack", "second Lumberjack" },
            { "profession.mason", "Mason" },
            { "invention.flint_axe", "Flint Axe" },
            { "invention.hand_saw", "Hand Saw" },
            { "invention.wheelbarrow", "Wheelbarrow" },
            { "invention.planks", "Planks" },
            { "invention.bricks", "Bricks" },
            { "invention.brick_mould", "Brick Mould" },
            { "invention.nutcracker", "Nutcracker" },
            { "event.hornets", "Drive the hornets away" },
            { "quests.button", "Quests" },
            { "quests.title", "Willow Bend" },
            { "quests.done", "Done" },
            { "quests.progress", "{0} / {1}" },
            { "quests.separator", ", " },
            { "building.beaver_home", "Beaver Home" },
            { "quests.locked", "Locked" },
            { "quests.complete", "Quest complete: {0}" },
            { "quest.first_crossing.title", "First Crossing" },
            { "quest.first_crossing.text", "Build a bridge over the river." },
            { "quest.new_shore.title", "A New Shore" },
            { "quest.new_shore.text", "Settle the far bank: a house and a burrow." },
            { "quest.great_lodge.title", "The Great Lodge" },
            { "quest.great_lodge.text", "Raise the lodge and the Academy, train a second Lumberjack." },
            { "quest.tools.title", "Tools of the Trade" },
            { "quest.tools.text", "Open the Workshop and invent better tools." },
            { "quest.planks_bricks.title", "Planks and Bricks" },
            { "quest.planks_bricks.text", "Make new materials and train a Mason." },
            { "quest.brick_bridge.title", "The Brick Bridge" },
            { "quest.brick_bridge.text", "Crack the nuts and build a mighty bridge." },
            { "quest.hornets.title", "Hornets at the Grove" },
            { "quest.hornets.text", "The first danger has come." },
            { "quest.willow_dam.title", "The Great Willow Dam" },
            { "quest.willow_dam.text", "The greatest work of the valley." },
            { "trip.returned", "Beavers returned: +{0} {1}" },
            { "trip.time", "Time: {0}" },
            { "trip.boostTitle", "Boost trip" },
            { "trip.boostLeft", "Remaining {0}, after boost {1}" },
            { "trip.busy", "All beavers are busy." },
            { "trip.line", "{0} beaver {1}" },
            { "trip.lines", "{0} beavers {1}" },
            { "trip.lineWaiting", "{0} beaver waiting" },
            { "trip.linesWaiting", "{0} beavers waiting" },
            { "trip.waiting", "Storage full. The beavers wait with their load." },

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

            { "sign.levelCost", "Lv {0}: {1}" },
            { "sign.levelMax", "Lv {0}: Max" },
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

    /// <summary>The writing of a bridge sign: two lines (the name, then the level and the cost), the cost followed by a picture of wood.</summary>
    public static class BridgeSignText
    {
        /// <summary>The width of the picture of wood after the cost, in font sizes.</summary>
        public const float IconEm = 0.9f;

        public struct Writing { public string Text; public bool CostIcon; }

        /// <summary>nextCost: the wood of the next level, or a negative number at the highest level.</summary>
        public static Writing Of(string name, int level, double nextCost)
        {
            bool hasNext = nextCost >= 0.0;
            string second = hasNext ? Texts.Get("sign.levelCost", level, NumberFormatter.Format(nextCost)) : Texts.Get("sign.levelMax", level);
            return new Writing { Text = name + "\n" + second, CostIcon = hasNext };
        }
    }
}
