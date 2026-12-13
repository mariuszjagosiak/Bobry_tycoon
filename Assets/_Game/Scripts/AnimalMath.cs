using System;
using System.Collections.Generic;

namespace BeaverTown
{
    public enum AnimalKind { Mouse = 0, Squirrel = 1, Hedgehog = 2, Hare = 3 }

    /// <summary>The animals that pay on the bridges (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class AnimalSettings
    {
        /// <summary>Heights of the standing animals, as a part of the standing beaver.</summary>
        public float mouse = 0.35f;
        public float squirrel = 0.55f;
        public float hedgehog = 0.5f;
        public float hare = 0.85f;
        /// <summary>Units per second.</summary>
        public float walkSpeed = 1.5f;
        /// <summary>While a bridge is upgraded: how far before the ramp the first animal waits, and the next ones behind it (map pixels).</summary>
        public float animalWaitGap = 40f;
        /// <summary>The most animals that wait at one bridge; the others vanish.</summary>
        public int animalWaitMax = 3;
        /// <summary>An animal appears and goes this far beyond the edge of the world (map pixels).</summary>
        public float animalEdgeMargin = 20f;
        /// <summary>The most animals on the whole map at once (at most 3 of them on one bridge).</summary>
        public int maxOnMap = 6;
        /// <summary>Seconds it takes to appear and to disappear.</summary>
        public float animalFadeSeconds = 0.5f;
        /// <summary>Seconds it stands in the middle and pays.</summary>
        public float paySeconds = 0.8f;
        /// <summary>The feet stand this far under the walking line, so they overlap the front rail a little.</summary>
        public float feetDrop = 0.04f;
        /// <summary>Size of the resource icon and seconds it floats.</summary>
        public float iconSize = 0.35f;
        public float iconSeconds = 1f;
        public float iconRise = 0.4f;
    }

    /// <summary>
    /// The way of one animal: points from its start on land, over the bridge, to its end on land (units, from
    /// the middle of the bridge). The points deckFrom .. deckTo are the bridge with its ramps.
    /// </summary>
    public class AnimalPath
    {
        public readonly float[] X, Y;
        readonly float[] far; // the way up to each point
        public readonly float DeckStart, DeckEnd, PayAt;

        public AnimalPath(IList<float> x, IList<float> y, int deckFrom, int deckTo)
        {
            X = new float[x.Count];
            Y = new float[x.Count];
            far = new float[x.Count];
            for (int i = 0; i < x.Count; i++)
            {
                X[i] = x[i];
                Y[i] = y[i];
                if (i == 0) continue;
                float dx = X[i] - X[i - 1], dy = Y[i] - Y[i - 1];
                far[i] = far[i - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
            }
            DeckStart = far[deckFrom];
            DeckEnd = far[deckTo];
            // It pays in the middle of the bridge.
            int middle = deckFrom;
            for (int i = deckFrom; i <= deckTo; i++)
                if (Math.Abs(X[i]) < Math.Abs(X[middle])) middle = i;
            PayAt = far[middle];
        }

        public float Length => far[far.Length - 1];

        /// <summary>The point this far along the way; dx = the direction to the right there.</summary>
        public void At(float distance, out float x, out float y, out float dx)
        {
            int i = 1;
            while (i < far.Length - 1 && far[i] < distance) i++;
            float piece = far[i] - far[i - 1];
            float t = piece > 0f ? Math.Max(0f, Math.Min(1f, (distance - far[i - 1]) / piece)) : 0f;
            x = X[i - 1] + (X[i] - X[i - 1]) * t;
            y = Y[i - 1] + (Y[i] - Y[i - 1]) * t;
            dx = X[i] - X[i - 1];
        }
    }

    /// <summary>Where one animal is on its way.</summary>
    public struct AnimalStep
    {
        /// <summary>From the middle of the bridge (units, right and up are positive).</summary>
        public float X, Y;
        /// <summary>The direction to the right (negative: it walks left).</summary>
        public float Dx;
        public float Distance;
        /// <summary>On the bridge or a ramp (not on the land before or after).</summary>
        public bool OnBridge;
        /// <summary>Cell of the sheet: 0 walk A, 1 stand, 2 walk B, 3 pay.</summary>
        public int Cell;
        public float Alpha;
        public bool Paying;
        public bool Done;
    }

    /// <summary>The walk of a paying animal (no Unity code).</summary>
    public static class AnimalMath
    {
        public const int Cells = 4;
        public const int StandCell = 1;
        public const int PayCell = 3;
        public const int MaxPerBridge = 3;
        public const float WalkFps = 8f;
        static readonly int[] WalkCells = { 0, 1, 2, 1 };

        /// <summary>The animal of a toll guest; a new kind of guest looks like a squirrel.</summary>
        public static AnimalKind KindFor(string guest)
        {
            switch (guest)
            {
                case "mouse": return AnimalKind.Mouse;
                case "hedgehog": return AnimalKind.Hedgehog;
                case "hare": return AnimalKind.Hare;
                default: return AnimalKind.Squirrel;
            }
        }

        public static float HeightInBeavers(AnimalSettings s, AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Mouse: return s.mouse;
                case AnimalKind.Hedgehog: return s.hedgehog;
                case AnimalKind.Hare: return s.hare;
                default: return s.squirrel;
            }
        }

        public static bool MayAppear(int onBridge) => onBridge < MaxPerBridge;

        /// <summary>
        /// Slower animals stay longer, so more of them may be there at once: every toll that had an animal at
        /// full speed still has one. 3 on a bridge at speed 0.6 become 5.
        /// </summary>
        public static int Places(int atFullSpeed, float speedFactor) =>
            (int)Math.Ceiling(atFullSpeed / Math.Max(0.1f, Math.Min(1f, speedFactor)) - 0.001f);

        /// <summary>onBridge = walking to, over or from this bridge; onMap = all of them.</summary>
        public static bool MayAppear(int onBridge, int onMap, int maxOnMap, float speedFactor = 1f) =>
            onBridge < Places(MaxPerBridge, speedFactor) && onMap < Places(maxOnMap, speedFactor);

        /// <summary>When an upgrade starts, an animal that has not reached the first ramp yet does not go onto it.</summary>
        public static bool TurnsBack(float distance, float deckStart) => distance < deckStart;

        /// <summary>
        /// Where the animals wait that were on their way to a bridge when its upgrade started. toRamp = how far
        /// each still is from the ramp. The result is how far before the ramp it stops: the nearest one gap before
        /// it, the next ones gap behind each other; one that is past its place stands where it is. Below 0 = no
        /// room for it (more than max), it vanishes.
        /// </summary>
        public static float[] WaitStops(IList<float> toRamp, float gap, int max)
        {
            var order = new List<int>();
            for (int i = 0; i < toRamp.Count; i++) order.Add(i);
            order.Sort((a, b) => toRamp[a] != toRamp[b] ? toRamp[a].CompareTo(toRamp[b]) : a.CompareTo(b));
            var stops = new float[toRamp.Count];
            float last = 0f;
            for (int k = 0; k < order.Count; k++)
            {
                int i = order[k];
                if (k >= max) { stops[i] = -1f; continue; }
                last = Math.Max(0f, Math.Min(toRamp[i], Math.Max(gap * (k + 1), last + gap)));
                stops[i] = last;
            }
            return stops;
        }

        /// <summary>The walking time after dt more seconds, never past the place to wait (stop = how far along the way).</summary>
        public static float WalkOn(float time, float dt, float stop, float speed) =>
            Math.Min(time + dt, Math.Max(0f, stop) / Math.Max(0.05f, speed));

        /// <summary>The picture of an animal may be this much higher than the standing one.</summary>
        public const float PoseRoom = 1.3f;

        /// <summary>
        /// The row (map pixels) of the feet where a way begins and ends. The world is rows 0 .. worldRows and the
        /// camera never looks beyond it. An animal is drawn above its feet: at the top it is out of the world
        /// once its feet are, at the bottom only when all of it (pictureRows high) is under the edge. It fades
        /// while it walks fadeRows, and that is all done beyond that point, so it is never seen.
        /// </summary>
        public static float EdgeRow(int direction, float worldRows, float pictureRows, float margin, float fadeRows) =>
            direction < 0 ? -(margin + fadeRows) : worldRows + pictureRows * PoseRoom + margin + fadeRows;

        /// <summary>
        /// Along its way with a stop to pay in the middle of the bridge. It fades in at the start and out at
        /// the end, both on land.
        /// </summary>
        public static AnimalStep At(AnimalSettings s, AnimalPath path, float time, float speedFactor = 1f, bool pays = true)
        {
            float pause = pays ? s.paySeconds : 0f; // without tolls it does not stop on the bridge
            float speed = Math.Max(0.05f, s.walkSpeed * speedFactor);
            float toPay = path.PayAt / speed;
            float total = path.Length / speed + pause;
            float t = Math.Max(0f, Math.Min(total, time));
            var step = new AnimalStep();

            if (t < toPay)
            {
                step.Distance = t * speed;
                step.Cell = Walk(t);
            }
            else if (t < toPay + pause)
            {
                step.Distance = path.PayAt;
                step.Cell = PayCell;
                step.Paying = true;
            }
            else
            {
                step.Distance = (t - pause) * speed;
                step.Cell = Walk(t - toPay - pause);
            }
            path.At(step.Distance, out step.X, out step.Y, out step.Dx);
            step.OnBridge = step.Distance >= path.DeckStart && step.Distance <= path.DeckEnd;
            float fade = Math.Max(0.01f, s.animalFadeSeconds);
            step.Alpha = Math.Max(0f, Math.Min(1f, Math.Min(time / fade, (total - time) / fade)));
            step.Done = time >= total;
            return step;
        }

        // The way along the bank is a row of points this far apart.
        const float BankStep = 25f;
        // Kept over the asked distance from the water, as the bank wanders between two points.
        const float BankSpare = 6f;

        /// <summary>
        /// The way on land from the end of a bridge to the edge of the world: along the bank, up (direction -1)
        /// or down (+1), to the row edgeRow, at least waterGap pixels from the water and around the obstacles of
        /// nav. The first point is the end of the bridge (the ramp leads from it to the bank).
        /// </summary>
        public static List<NavPoint> ToEdge(NavMap nav, Func<float, float> bankColumn, NavPoint end, bool rightBank,
                                            float waterGap, int direction, float edgeRow)
        {
            float side = rightBank ? 1f : -1f, room = waterGap + BankSpare;
            var line = new List<NavPoint> { end };
            for (int i = 1; i < 1000; i++)
            {
                float row = end.Y + direction * BankStep * i;
                bool last = direction < 0 ? row <= edgeRow : row >= edgeRow;
                if (last) row = edgeRow;
                line.Add(new NavPoint(bankColumn(row) + side * room, row));
                if (last) break;
            }
            if (nav == null) return line;

            // Around whatever is in the way, then on along the bank.
            var way = new List<NavPoint> { line[0], line[1] };
            int at = 1;
            while (at < line.Count - 1)
            {
                if (nav.Clear(line[at], line[at + 1]))
                {
                    way.Add(line[++at]);
                    continue;
                }
                int free = at + 1;
                while (free < line.Count - 1 && nav.Blocked(line[free].X, line[free].Y)) free++;
                List<NavPoint> around = nav.Path(line[at], line[free]);
                for (int i = 1; i < around.Count; i++) way.Add(around[i]);
                at = free;
            }
            return way;
        }

        static int Walk(float t) => WalkCells[(int)(Math.Floor(t * WalkFps) % WalkCells.Length)];
    }
}
