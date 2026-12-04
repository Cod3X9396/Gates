using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Chips that come with the game: the building blocks of the computer.
    /// Each one is a real circuit of gates (or smaller chips), so "Look inside" shows exactly how it works.
    /// You unlock each one by solving the Guide challenge where you build it yourself.
    /// </summary>
    public static class Builtins
    {
        public class Entry
        {
            public ChipDef Def;
            public string UnlockedBy; // challenge id
            public string Summary;
        }

        static List<Entry> _all;

        public static List<Entry> All
        {
            get
            {
                if (_all == null) Create();
                return _all;
            }
        }

        public static Entry Get(string name)
        {
            foreach (var e in All) if (string.Equals(e.Def.name, name, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static ChipDef Find(string name) => Get(name)?.Def;

        public static bool IsUnlocked(Entry e)
        {
            foreach (var c in Challenges.All) if (c.Id == e.UnlockedBy) return c.Solved;
            return true;
        }

        public static string UnlockHint(Entry e)
        {
            foreach (var c in Challenges.All) if (c.Id == e.UnlockedBy) return $"Solve \"{c.Name}\" to unlock";
            return "";
        }

        /// <summary>Shows a banner for chips that just became unlocked. Call after a challenge is solved.</summary>
        public static void AnnounceUnlocks()
        {
            foreach (var e in All)
            {
                if (!IsUnlocked(e) || PlayerPrefs.GetInt("unlock_seen_" + e.Def.name, 0) == 1) continue;
                PlayerPrefs.SetInt("unlock_seen_" + e.Def.name, 1);
                GameManager.I?.Hud?.ShowBanner("NEW CHIP UNLOCKED", e.Def.name, e.Summary + "  Find it in CHIPS (C).");
            }
            PlayerPrefs.Save();
        }

        /// <summary>At start-up, chips you already have count as announced.</summary>
        public static void MarkUnlockedAsSeen()
        {
            foreach (var e in All)
                if (IsUnlocked(e)) PlayerPrefs.SetInt("unlock_seen_" + e.Def.name, 1);
        }

        // ---------------------------------------------------------------- the chips

        static void Create()
        {
            _all = new List<Entry>();
            Add(HalfAdd(), "half_adder", "Adds two bits: Sum and Carry.");
            Add(FullAdd(), "full_adder", "Adds three bits (A + B + carry in).");
            Add(Add4(), "add4", "Adds two 4-bit numbers.");
            Add(Mux(), "mux", "Picks A (S off) or B (S on).");
            Add(Mux4(), "mux", "Picks between two 4-bit numbers.");
            Add(DFlip(), "dff", "Remembers D at the instant CLK turns on.");
            Add(Reg4(), "reg4", "Remembers a 4-bit number when LD is on and the clock ticks.");
            Add(Pc4(), "count15", "Counts up every clock tick, or jumps to D when LD is on.");
        }

        static void Add(ChipDef def, string unlockedBy, string summary) =>
            _all.Add(new Entry { Def = def, UnlockedBy = unlockedBy, Summary = summary });

        /// <summary>Small helper for writing circuits in code.</summary>
        class Builder
        {
            readonly CircuitData _c = new CircuitData();
            readonly List<int> _ins = new List<int>(), _outs = new List<int>();
            readonly List<string> _inNames = new List<string>(), _outNames = new List<string>();
            int _next = 1;

            public int Part(PartType t, int x, int y, string label = null)
            {
                int id = _next++;
                _c.parts.Add(new PartData { id = id, type = (int)t, x = x, y = y, label = label });
                return id;
            }

            public int Chip(string name, int x, int y)
            {
                int id = _next++;
                _c.parts.Add(new PartData { id = id, type = (int)PartType.Chip, x = x, y = y, chip = name });
                return id;
            }

            public int In(string name, int x, int y)
            {
                int id = Part(PartType.Switch, x, y, name);
                _ins.Add(id);
                _inNames.Add(name);
                return id;
            }

            public int Out(string name, int x, int y)
            {
                int id = Part(PartType.Lamp, x, y, name);
                _outs.Add(id);
                _outNames.Add(name);
                return id;
            }

            public void W(int from, int fromPin, int to, int toPin) =>
                _c.wires.Add(new WireData { fromPart = from, fromPin = fromPin, toPart = to, toPin = toPin });

            public ChipDef Def(string name) => new ChipDef
            {
                name = name,
                inputs = _inNames.ToArray(), outputs = _outNames.ToArray(),
                inputIds = _ins.ToArray(), outputIds = _outs.ToArray(),
                circuit = _c
            };
        }

        static ChipDef HalfAdd()
        {
            var b = new Builder();
            int a = b.In("A", -8, 2), bb = b.In("B", -8, -2);
            int xor = b.Part(PartType.Xor, 0, 2), and = b.Part(PartType.And, 0, -2);
            int s = b.Out("Sum", 8, 2), c = b.Out("Carry", 8, -2);
            b.W(a, 0, xor, 0); b.W(bb, 0, xor, 1);
            b.W(a, 0, and, 0); b.W(bb, 0, and, 1);
            b.W(xor, 0, s, 0); b.W(and, 0, c, 0);
            return b.Def("HALF ADD");
        }

        static ChipDef FullAdd()
        {
            var b = new Builder();
            int a = b.In("A", -12, 4), bb = b.In("B", -12, 0), cin = b.In("Cin", -12, -4);
            int h1 = b.Chip("HALF ADD", -4, 2), h2 = b.Chip("HALF ADD", 3, -2);
            int or = b.Part(PartType.Or, 9, -6);
            int s = b.Out("Sum", 14, 0), c = b.Out("Carry", 14, -6);
            b.W(a, 0, h1, 0); b.W(bb, 0, h1, 1);
            b.W(h1, 0, h2, 0); b.W(cin, 0, h2, 1);
            b.W(h1, 1, or, 0); b.W(h2, 1, or, 1);
            b.W(h2, 0, s, 0); b.W(or, 0, c, 0);
            return b.Def("FULL ADD");
        }

        static ChipDef Add4()
        {
            var b = new Builder();
            var a = new int[4];
            var bb = new int[4];
            for (int k = 3; k >= 0; k--) a[k] = b.In("A" + k, -14, 2 + k * 4);       // A3 at the top
            for (int k = 3; k >= 0; k--) bb[k] = b.In("B" + k, -14, -14 + k * 4);
            var fa = new int[4];
            for (int k = 0; k < 4; k++) fa[k] = b.Chip("FULL ADD", 0, -10 + k * 7);    // bit 0 at the bottom
            var s = new int[4];
            for (int k = 3; k >= 0; k--) s[k] = b.Out("S" + k, 12, -10 + k * 7);
            int c = b.Out("C", 12, 16);
            for (int k = 0; k < 4; k++)
            {
                b.W(a[k], 0, fa[k], 0);
                b.W(bb[k], 0, fa[k], 1);
                if (k > 0) b.W(fa[k - 1], 1, fa[k], 2); // carry ripples up
                b.W(fa[k], 0, s[k], 0);
            }
            b.W(fa[3], 1, c, 0);
            return b.Def("ADD 4");
        }

        static ChipDef Mux()
        {
            var b = new Builder();
            int sel = b.In("S", -8, 4), a = b.In("A", -8, 0), bb = b.In("B", -8, -4);
            int not = b.Part(PartType.Not, -2, 5);
            int and1 = b.Part(PartType.And, 3, 1), and2 = b.Part(PartType.And, 3, -4);
            int or = b.Part(PartType.Or, 8, -1);
            int q = b.Out("Q", 13, -1);
            b.W(sel, 0, not, 0);
            b.W(a, 0, and1, 0); b.W(not, 0, and1, 1);
            b.W(bb, 0, and2, 0); b.W(sel, 0, and2, 1);
            b.W(and1, 0, or, 0); b.W(and2, 0, or, 1);
            b.W(or, 0, q, 0);
            return b.Def("MUX");
        }

        static ChipDef Mux4()
        {
            var b = new Builder();
            int sel = b.In("S", -14, 18);
            var a = new int[4];
            var bb = new int[4];
            for (int k = 3; k >= 0; k--) a[k] = b.In("A" + k, -14, 2 + k * 4);
            for (int k = 3; k >= 0; k--) bb[k] = b.In("B" + k, -14, -14 + k * 4);
            for (int k = 3; k >= 0; k--)
            {
                int m = b.Chip("MUX", 0, -9 + k * 6);
                int q = b.Out("Q" + k, 10, -9 + k * 6);
                b.W(sel, 0, m, 0);
                b.W(a[k], 0, m, 1);
                b.W(bb[k], 0, m, 2);
                b.W(m, 0, q, 0);
            }
            return b.Def("MUX 4");
        }

        static ChipDef DFlip()
        {
            var b = new Builder();
            int d = b.In("D", -8, 3), clk = b.In("CLK", -8, -3);
            int not = b.Part(PartType.Not, -3, -4);
            int master = b.Part(PartType.Memory, 2, 2, "first");
            int slave = b.Part(PartType.Memory, 8, -1, "second");
            int q = b.Out("Q", 14, -1);
            b.W(d, 0, master, 0); b.W(not, 0, master, 1);  // copies D while the clock is OFF
            b.W(clk, 0, not, 0);
            b.W(master, 0, slave, 0); b.W(clk, 0, slave, 1); // copies that while the clock is ON
            b.W(slave, 0, q, 0);
            return b.Def("D FLIP");
        }

        static ChipDef Reg4()
        {
            var b = new Builder();
            var d = new int[4];
            for (int k = 3; k >= 0; k--) d[k] = b.In("D" + k, -16, 2 + k * 4);
            int ld = b.In("LD", -16, -4), clk = b.In("CLK", -16, -8);
            for (int k = 3; k >= 0; k--)
            {
                int y = -12 + k * 8;
                int m = b.Chip("MUX", -6, y);
                int f = b.Chip("D FLIP", 4, y);
                int q = b.Out("Q" + k, 13, y);
                b.W(ld, 0, m, 0);     // S: LD picks...
                b.W(f, 0, m, 1);      // A: the old value (keep)
                b.W(d[k], 0, m, 2);   // B: the new value (load)
                b.W(m, 0, f, 0);
                b.W(clk, 0, f, 1);
                b.W(f, 0, q, 0);
            }
            return b.Def("REG 4");
        }

        static ChipDef Pc4()
        {
            var b = new Builder();
            var d = new int[4];
            for (int k = 3; k >= 0; k--) d[k] = b.In("D" + k, -22, 2 + k * 4);
            int ld = b.In("LD", -22, -4), clk = b.In("CLK", -22, -8);
            int one = b.Part(PartType.Not, -12, -18, "always 1"); // a NOT with nothing in is always ON
            var flips = new int[4];
            var halves = new int[4];
            for (int k = 0; k < 4; k++)
            {
                int y = -12 + k * 8;
                halves[k] = b.Chip("HALF ADD", -12, y + 1);
                int m = b.Chip("MUX", -2, y);
                flips[k] = b.Chip("D FLIP", 7, y);
                b.W(ld, 0, m, 0);
                b.W(halves[k], 0, m, 1);  // A: count up
                b.W(d[k], 0, m, 2);       // B: jump
                b.W(m, 0, flips[k], 0);
                b.W(clk, 0, flips[k], 1);
            }
            for (int k = 0; k < 4; k++)
            {
                b.W(flips[k], 0, halves[k], 0);                          // current value...
                if (k == 0) b.W(one, 0, halves[k], 1);                   // ...plus 1
                else b.W(halves[k - 1], 1, halves[k], 1);                // ...plus the carry
            }
            for (int k = 3; k >= 0; k--)
            {
                int q = b.Out("Q" + k, 15, -12 + k * 8);
                b.W(flips[k], 0, q, 0);
            }
            return b.Def("PC 4");
        }
    }
}
