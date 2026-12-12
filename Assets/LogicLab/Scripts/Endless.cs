using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Endless puzzles: wires up a few random gates, hides them, and asks you to match their truth table.
    /// That means every puzzle has an answer. Each level keeps its own puzzle and streak.
    /// </summary>
    public static class Endless
    {
        public static readonly string[] Levels = { "Easy", "Medium", "Hard" };

        static readonly PartType[] Full = { PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor };
        static readonly PartType[] Basic = { PartType.Not, PartType.And, PartType.Or };
        static readonly PartType[] Inverting = { PartType.Not, PartType.Nand, PartType.Nor };

        static string Id(int level) => "endless_" + level;
        public static int Streak(int level) => PlayerPrefs.GetInt("endless_streak_" + level, 0);
        public static int BestStreak(int level) => PlayerPrefs.GetInt("endless_top_" + level, 0);

        /// <summary>The level's current puzzle. It stays the same until you press Next or Skip.</summary>
        public static Challenge Current(int level)
        {
            int seed = PlayerPrefs.GetInt("endless_seed_" + level, 0);
            return seed == 0 ? Next(level) : Make(level, seed);
        }

        /// <summary>Makes a new puzzle. Leaving an unsolved one behind ends the streak.</summary>
        public static Challenge Next(int level)
        {
            string id = Id(level);
            if (PlayerPrefs.GetInt("solved_" + id, 0) == 0) PlayerPrefs.SetInt("endless_streak_" + level, 0);
            foreach (var key in new[] { "solved_", "best_", "work_" }) PlayerPrefs.DeleteKey(key + id);
            int seed = new System.Random().Next(1, int.MaxValue);
            PlayerPrefs.SetInt("endless_seed_" + level, seed);
            PlayerPrefs.Save();
            return Make(level, seed);
        }

        /// <summary>Call the first time a puzzle is solved.</summary>
        public static void OnSolved(Challenge c)
        {
            int streak = Streak(c.Level) + 1;
            PlayerPrefs.SetInt("endless_streak_" + c.Level, streak);
            if (streak > BestStreak(c.Level)) PlayerPrefs.SetInt("endless_top_" + c.Level, streak);
            PlayerPrefs.Save();
            if (streak >= 5) Achievements.Unlock("streak5");
        }

        // ---------------------------------------------------------------- making puzzles

        /// <summary>A signal is stored as a bit mask: bit m is its value for input combination m.</summary>
        static int Apply(PartType t, int a, int b, int full)
        {
            switch (t)
            {
                case PartType.Not: return ~a & full;
                case PartType.And: return a & b;
                case PartType.Or: return a | b;
                case PartType.Nand: return ~(a & b) & full;
                case PartType.Nor: return ~(a | b) & full;
                case PartType.Xor: return a ^ b;
                default: return ~(a ^ b) & full;
            }
        }

        static Challenge Make(int level, int seed)
        {
            var rng = new System.Random(seed); // the same seed always makes the same puzzle
            int inputs = 3, outputs = 1;
            var gates = Full;
            if (level == 1 && rng.Next(3) == 0) gates = rng.Next(2) == 0 ? Basic : Inverting;
            if (level == 2) { if (rng.Next(2) == 0) inputs = 4; else outputs = 2; }

            int full = (1 << (1 << inputs)) - 1;
            var start = new List<int>();
            for (int i = 0; i < inputs; i++)
            {
                int mask = 0;
                for (int m = 0; m < (1 << inputs); m++) if (Challenge.Combo(m, inputs)[i]) mask |= 1 << m;
                start.Add(mask);
            }

            int[] want;
            int par;
            while (true)
            {
                int size = level == 0 ? 2 : level == 1 ? rng.Next(3, 5) : 5;
                want = RandomCircuit(rng, start, size, outputs, gates, full);
                if (want == null || !UsesEveryInput(want, inputs)) continue;

                // Is there a shorter answer? Checking every circuit of up to 3 gates is quick.
                par = size;
                for (int g = outputs; g <= 3 && g < size; g++)
                    if (CanBuild(new List<int>(start), want, g, gates, full)) { par = g; break; }
                if (par >= level + 2) break; // anything smaller is too easy for this level
            }

            var ins = new string[inputs];
            for (int i = 0; i < inputs; i++) ins[i] = ((char)('A' + i)).ToString();
            return new Challenge
            {
                Id = Id(level), Level = level, Par = par, Name = $"Endless: {Levels[level]}",
                Description = "A made-up puzzle! Match the table below.",
                Inputs = ins, Outputs = outputs == 1 ? new[] { "Q" } : new[] { "P", "Q" }, Allowed = gates,
                Solve = bits =>
                {
                    int m = 0;
                    foreach (bool b in bits) m = m * 2 + (b ? 1 : 0);
                    var r = new bool[outputs];
                    for (int o = 0; o < outputs; o++) r[o] = (want[o] >> m & 1) == 1;
                    return r;
                }
            };
        }

        /// <summary>Adds random gates one by one. Returns the last signals, or null if a gate turned out useless.</summary>
        static int[] RandomCircuit(System.Random rng, List<int> start, int size, int outputs, PartType[] gates, int full)
        {
            var signals = new List<int>(start);
            var used = new HashSet<int>();
            for (int g = 0; g < size; g++)
            {
                int a = rng.Next(signals.Count), b = rng.Next(signals.Count - 1);
                if (b >= a) b++;
                var type = gates[rng.Next(gates.Length)];
                int value = Apply(type, signals[a], signals[b], full);
                if (value == 0 || value == full || signals.Contains(value)) return null;
                used.Add(a);
                if (type != PartType.Not) used.Add(b);
                signals.Add(value);
            }
            for (int i = 0; i < signals.Count - outputs; i++) if (!used.Contains(i)) return null;
            return signals.GetRange(signals.Count - outputs, outputs).ToArray();
        }

        /// <summary>True if flipping each input can change a lamp, so no switch is there for nothing.</summary>
        static bool UsesEveryInput(int[] want, int inputs)
        {
            for (int i = 0; i < inputs; i++)
            {
                bool matters = false;
                foreach (int w in want)
                    for (int m = 0; m < (1 << inputs); m++)
                        if ((w >> m & 1) != (w >> (m ^ (1 << i)) & 1)) matters = true;
                if (!matters) return false;
            }
            return true;
        }

        /// <summary>Tries every circuit of up to <paramref name="left"/> more gates.</summary>
        static bool CanBuild(List<int> signals, int[] want, int left, PartType[] gates, int full)
        {
            int missing = 0;
            foreach (int w in want) if (!signals.Contains(w)) missing++;
            if (missing == 0) return true;
            if (missing > left) return false;

            int count = signals.Count;
            for (int a = 0; a < count; a++)
                for (int b = a; b < count; b++)
                    foreach (var t in gates)
                    {
                        if ((a == b) != (t == PartType.Not)) continue;
                        int value = Apply(t, signals[a], signals[b], full);
                        if (missing == left && Array.IndexOf(want, value) < 0) continue; // no gates to spare
                        if (signals.Contains(value)) continue;
                        signals.Add(value);
                        bool ok = CanBuild(signals, want, left - 1, gates, full);
                        signals.RemoveAt(signals.Count - 1);
                        if (ok) return true;
                    }
            return false;
        }
    }
}
