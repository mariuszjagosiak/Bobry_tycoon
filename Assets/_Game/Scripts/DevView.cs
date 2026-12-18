#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>The rules of the development view (whole map, no interface, a level at a click). Not in a released game.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class DevView
    {
        /// <summary>The camera may go out until the whole world is on the screen.</summary>
        public static bool ZoomOutToFit = true;

        /// <summary>The messages of the banner, for the scenarios to look at.</summary>
        public static readonly List<string> Messages = new List<string>();

        /// <summary>The messages of the banner are not drawn (the log of them is kept). Scenarios set it, for the pictures.</summary>
        public static bool HideBanner;

        /// <summary>
        /// The "Paths" button of the dev panel: the lines of the paths of the beavers (pieces, nodes, doors, work points) on every screen with beavers, the map and the Great Lodge, whether the grid is on or not.
        /// Not saved: every start has it off.
        /// </summary>
        public static bool PathsShown;

        /// <summary>The "Path names" button: the name and the place of every node next to its yellow dot (to read the paths from a picture). Not saved.</summary>
        public static bool PathNamesShown;

        /// <summary>"Hide UI" is on.</summary>
        public static bool UiHidden;

        /// <summary>The buttons of the dev panel are out of the picture (the scenarios hide them for a picture of the whole map).</summary>
        public static bool DevButtonsHidden;

        /// <summary>Is this screen canvas hidden by "Hide UI"? The dev tools and the screens that stop the game stay.</summary>
        public static bool Hides(string canvas) =>
            canvas != "DevCanvas" && canvas != "ConnectionCanvas" && canvas != "SaveProblemCanvas" && canvas != "AdCanvas";

        /// <summary>The zoom at which all of the world is in view. halfWidth and halfHeight: of the view at zoom 1.</summary>
        public static float WholeWorldZoom(float minZoom, float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            if (!(worldWidth > 0f) || !(worldHeight > 0f)) return minZoom;
            float all = System.Math.Min(2f * halfWidth / worldWidth, 2f * halfHeight / worldHeight);
            return System.Math.Min(minZoom, all);
        }

        /// <summary>The xp still missing to the next level (0 when there is no next one).</summary>
        public static double XpToNextLevel(double xp, IList<double> thresholds, double growth)
        {
            double next = XpLogic.ThresholdForLevel(XpLogic.LevelFromXp(xp, thresholds, growth) + 1, thresholds, growth);
            if (double.IsInfinity(next)) return 0.0;
            double amount = next - xp;
            while (xp + amount < next) amount += next * 1e-15; // rounding of very large numbers
            return amount;
        }
    }
}
#endif
