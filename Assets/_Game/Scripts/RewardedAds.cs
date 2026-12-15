using System;

namespace BeaverTown
{
    /// <summary>
    /// Ads the player may watch for a reward. They are always a choice: without one the game goes on as usual.
    /// A real ad service only has to implement this.
    /// </summary>
    public interface IRewardedAds
    {
        /// <summary>An ad can be shown now.</summary>
        bool Available { get; }

        /// <summary>Shows an ad; finished(true) = it was watched and the reward is due.</summary>
        void Show(Action<bool> finished);
    }

    public class NoRewardedAds : IRewardedAds
    {
        public bool Available => false;

        public void Show(Action<bool> finished) => finished?.Invoke(false);
    }

    /// <summary>Green or gray, and why it is gray (a key of Texts, or null).</summary>
    public struct AdButtonState
    {
        public bool Enabled;
        public string NoteKey;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class RewardedAds
    {
        static IRewardedAds current = new NoRewardedAds();

        /// <summary>The text under a grey ad button (a key of Texts), or null while an ad can be shown.</summary>
        public static string NoteKey(bool online, bool available) => available ? null : online ? "ad.later" : "ad.offline";

        /// <summary>Does the device have a network at all (set by the game; null = yes).</summary>
        public static Func<bool> NetworkUp;

        public static bool Online => (Connection.Gate == null || Connection.Gate.Online) && (NetworkUp == null || NetworkUp());

        /// <summary>wanted = there is something to speed up and no ad was used for it yet.</summary>
        public static AdButtonState Button(bool wanted, bool online, bool available) => new AdButtonState
        {
            Enabled = wanted && available,
            NoteKey = wanted ? NoteKey(online, available) : null
        };

        /// <summary>The same for the ads of the running game. Ask before the button is drawn and while it shows.</summary>
        public static AdButtonState Button(bool wanted) => Button(wanted, Online, Current.Available);

        public static IRewardedAds Current
        {
            get => current;
            set => current = value ?? new NoRewardedAds();
        }
    }
}
