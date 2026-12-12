using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LogicLab
{
    /// <summary>One step of a timed challenge: set the switches, wait, then check the lamps.</summary>
    public class Step
    {
        public bool[] In, Out;
        public Step(bool[] i, bool[] o) { In = i; Out = o; }
    }

    public class Challenge
    {
        public string Id;
        public string Name;
        public string Description;
        public string[] Inputs;
        public string[] Outputs;
        public PartType[] Allowed;
        public string[] AllowedChips = new string[0]; // built-in chips you may use
        public string GoalText;                       // shown instead of a huge truth table
        public Func<bool[], bool[]> Solve; // the correct answer for each input combination
        public Step[] Steps;                // timed challenges: inputs change in this order and the circuit must remember
        public int Par;                     // the fewest parts we know of; match it for a PERFECT

        public int Level = -1;              // endless puzzles: which difficulty they came from

        public bool IsEndless => Level >= 0;
        public bool IsTimed => Steps != null;
        public int Best => PlayerPrefs.GetInt("best_" + Id, -1);
        public bool Perfect => Solved && Best >= 0 && Best <= Par;

        public bool Solved
        {
            get => PlayerPrefs.GetInt("solved_" + Id, 0) == 1;
            set { PlayerPrefs.SetInt("solved_" + Id, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public bool IsAllowed(PartType t) => t == PartType.Chip ? AllowedChips.Length > 0 : Array.IndexOf(Allowed, t) >= 0;
        public bool IsAllowedChip(string name) => Array.FindIndex(AllowedChips, c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase)) >= 0;

        public string AllowedText()
        {
            var names = new List<string>();
            foreach (var t in Allowed) names.Add(PartInfo.Name(t));
            foreach (var c in AllowedChips) names.Add($"<b>{c}</b> chip (in CHIPS)");
            return string.Join(", ", names);
        }

        /// <summary>The goal shown in the challenge panel: a truth table, or the steps of a timed test.</summary>
        public string Goal()
        {
            if (GoalText != null) return GoalText;
            if (!IsTimed) return TruthTable();
            var sb = new StringBuilder();
            sb.Append("step  ").Append(string.Join("  ", Inputs)).Append("   ->   ").Append(string.Join("  ", Outputs)).Append('\n');
            int shown = Mathf.Min(Steps.Length, 10);
            for (int k = 0; k < shown; k++)
            {
                sb.Append((k + 1).ToString().PadRight(6));
                for (int i = 0; i < Inputs.Length; i++) sb.Append(Pad(Steps[k].In[i] ? "1" : "0", Inputs[i])).Append("  ");
                sb.Append("   ->   ");
                for (int o = 0; o < Outputs.Length; o++) sb.Append(Pad(Steps[k].Out[o] ? "1" : "0", Outputs[o])).Append("  ");
                sb.Append('\n');
            }
            if (Steps.Length > shown) sb.Append($"... and so on ({Steps.Length} steps in all)\n");
            return sb.ToString();
        }

        public string TruthTable()
        {
            var sb = new StringBuilder();
            sb.Append(string.Join("  ", Inputs)).Append("   ->   ").Append(string.Join("  ", Outputs)).Append('\n');
            int n = Inputs.Length;
            for (int m = 0; m < (1 << n); m++)
            {
                var ins = Combo(m, n);
                var outs = Solve(ins);
                for (int i = 0; i < n; i++) sb.Append(Pad(ins[i] ? "1" : "0", Inputs[i])).Append("  ");
                sb.Append("   ->   ");
                for (int o = 0; o < outs.Length; o++) sb.Append(Pad(outs[o] ? "1" : "0", Outputs[o])).Append("  ");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        static string Pad(string v, string header) => v.PadRight(Mathf.Max(1, header.Length));

        /// <summary>Input combination number m as booleans; the first input is the most significant bit.</summary>
        public static bool[] Combo(int m, int n)
        {
            var r = new bool[n];
            for (int i = 0; i < n; i++) r[i] = ((m >> (n - 1 - i)) & 1) == 1;
            return r;
        }
    }

    /// <summary>The puzzle list. Each one gives you input switches and output lamps and asks you to fill in the middle.</summary>
    public static class Challenges
    {
        static readonly PartType[] NandOnly = { PartType.Nand };
        static readonly PartType[] NorOnly = { PartType.Nor };
        static readonly PartType[] Basic = { PartType.Not, PartType.And, PartType.Or };
        static readonly PartType[] AllGates =
            { PartType.Buffer, PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor };
        static readonly PartType[] GatesAndMemory =
            { PartType.Memory, PartType.Buffer, PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor };
        static readonly PartType[] GatesAndToggle =
            { PartType.Toggle, PartType.Buffer, PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor };

        // ---- helpers for timed challenges
        static bool[] B(params int[] v)
        {
            var r = new bool[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = v[i] != 0;
            return r;
        }

        static bool[] Bits(int value, int count)
        {
            var r = new bool[count];
            for (int i = 0; i < count; i++) r[i] = ((value >> (count - 1 - i)) & 1) == 1; // first output = biggest bit
            return r;
        }

        /// <summary>Steps for a counter: P goes ON then OFF, and the count goes up when each pulse ends.</summary>
        static Step[] CounterSteps(int pulses, int bits, int wrap)
        {
            var steps = new List<Step>();
            int count = 0;
            for (int k = 0; k < pulses; k++)
            {
                steps.Add(new Step(B(1), Bits(count, bits)));
                count = (count + 1) % wrap;
                steps.Add(new Step(B(0), Bits(count, bits)));
            }
            return steps.ToArray();
        }

        public static readonly Challenge[] All =
        {
            new Challenge
            {
                Id = "wire", Par = 0, Name = "1. Hello, Wire",
                Description = "Connect the switch A to the lamp Q.\nDrag from A's green output dot to Q's input dot.",
                Inputs = new[] { "A" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { i[0] }
            },
            new Challenge
            {
                Id = "not_nand", Par = 1, Name = "2. Opposite Day",
                Description = "Make Q the opposite of A, using only NAND gates.\nHint: wire one switch into BOTH inputs of a NAND.",
                Inputs = new[] { "A" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { !i[0] }
            },
            new Challenge
            {
                Id = "and_nand", Par = 2, Name = "3. AND from NAND",
                Description = "Q should be ON only when A and B are both ON.\nOnly NAND gates allowed.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] && i[1] }
            },
            new Challenge
            {
                Id = "or_nand", Par = 3, Name = "4. OR from NAND",
                Description = "Q should be ON when A or B (or both) is ON.\nOnly NAND gates allowed. Flip the inputs first...",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] || i[1] }
            },
            new Challenge
            {
                Id = "xor_basic", Par = 4, Name = "5. Different?",
                Description = "Q should be ON when A and B are different.\nUse NOT, AND and OR.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = Basic,
                Solve = i => new[] { i[0] != i[1] }
            },
            new Challenge
            {
                Id = "xor_nand", Par = 4, Name = "6. XOR from NAND",
                Description = "Same as before, but only NAND gates.\nIt can be done with just 4.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] != i[1] }
            },
            new Challenge
            {
                Id = "xnor_nor", Par = 4, Name = "7. Same? (NOR only)",
                Description = "Q should be ON when A and B are the same.\nOnly NOR gates allowed.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NorOnly,
                Solve = i => new[] { i[0] == i[1] }
            },
            new Challenge
            {
                Id = "half_adder", Par = 2, Name = "8. Half Adder",
                Description = "Add two bits. S is the sum bit, C is the carry.\n1 + 1 = 10 in binary, so S=0 and C=1.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "S", "C" }, Allowed = AllGates,
                Solve = i => new[] { i[0] != i[1], i[0] && i[1] }
            },
            new Challenge
            {
                Id = "majority", Par = 4, Name = "9. Majority Vote",
                Description = "Q should be ON when at least two of A, B, C are ON.",
                Inputs = new[] { "A", "B", "C" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { (i[0] ? 1 : 0) + (i[1] ? 1 : 0) + (i[2] ? 1 : 0) >= 2 }
            },
            new Challenge
            {
                Id = "mux", Par = 4, Name = "10. Selector",
                Description = "When S is OFF, Q copies A. When S is ON, Q copies B.\nThis is called a multiplexer.",
                Inputs = new[] { "S", "A", "B" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { i[0] ? i[2] : i[1] }
            },
            new Challenge
            {
                Id = "full_adder", Par = 5, Name = "11. Full Adder",
                Description = "Add three bits: A + B + Cin.\nS is the sum bit and C is the carry out. Two half adders help!",
                Inputs = new[] { "A", "B", "Cin" }, Outputs = new[] { "S", "C" }, Allowed = AllGates,
                Solve = i =>
                {
                    int sum = (i[0] ? 1 : 0) + (i[1] ? 1 : 0) + (i[2] ? 1 : 0);
                    return new[] { (sum & 1) == 1, sum >= 2 };
                }
            },
            new Challenge
            {
                Id = "decoder", Par = 5, Name = "12. Decoder",
                Description = "Two inputs pick one of four lamps.\nLight Y0 for 00, Y1 for 01, Y2 for 10, Y3 for 11 (A is the left bit).",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Y0", "Y1", "Y2", "Y3" }, Allowed = AllGates,
                Solve = i => new[] { !i[0] && !i[1], !i[0] && i[1], i[0] && !i[1], i[0] && i[1] }
            },
            new Challenge
            {
                Id = "sr_latch", Name = "13. Remember Me", Par = 2,
                Description = "Timed! Press S (set) and Q turns ON, and STAYS on after S goes OFF.\nPress R (reset) to turn it OFF again. Hint: two NOR gates wired into each other.",
                Inputs = new[] { "S", "R" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Steps = new[]
                {
                    new Step(B(0, 1), B(0)), new Step(B(0, 0), B(0)), new Step(B(1, 0), B(1)), new Step(B(0, 0), B(1)),
                    new Step(B(0, 1), B(0)), new Step(B(0, 0), B(0)), new Step(B(1, 0), B(1)), new Step(B(0, 0), B(1)),
                }
            },
            new Challenge
            {
                Id = "half_speed", Name = "14. Half Speed", Par = 1,
                Description = "Timed! A pulse is P going ON, then OFF. Q should flip at the end of every pulse.\nMeet the TOGGLE: it remembers one bit and flips when a pulse ends.",
                Inputs = new[] { "P" }, Outputs = new[] { "Q" }, Allowed = GatesAndToggle,
                Steps = CounterSteps(4, 1, 2)
            },
            new Challenge
            {
                Id = "count3", Name = "15. Count to 3", Par = 2,
                Description = "Timed! Count the pulses on P in binary: 00, 01, 10, 11, then back to 00.\nB0 flips every pulse. B1 flips when B0 goes from 1 back to 0 (that's a carry!).",
                Inputs = new[] { "P" }, Outputs = new[] { "B1", "B0" }, Allowed = GatesAndToggle,
                Steps = CounterSteps(5, 2, 4)
            },
            new Challenge
            {
                Id = "count15", Name = "16. Count to F", Par = 4,
                Description = "Timed! A 4-bit counter: count pulses from 0 up to 15 (F in hex), then wrap to 0.\nKeep chaining what worked for Count to 3.",
                Inputs = new[] { "P" }, Outputs = new[] { "B3", "B2", "B1", "B0" }, Allowed = GatesAndToggle,
                Steps = CounterSteps(17, 4, 16)
            },
            new Challenge
            {
                Id = "dice", Name = "17. Dice Counter", Par = 4,
                Description = "Timed! Count 0, 1, 2, 3, 4, 5, then back to 0, like a six-sided die.\nA TOGGLE's Clear input sets it to 0. When should you clear?",
                Inputs = new[] { "P" }, Outputs = new[] { "B2", "B1", "B0" }, Allowed = GatesAndToggle,
                Steps = CounterSteps(8, 3, 6)
            },
            new Challenge
            {
                Id = "d_latch", Name = "18. Build a Memory", Par = 4,
                Description = "Timed! While W (write) is ON, Q copies D. When W is OFF, Q keeps its value.\nThat's what the MEMORY part does. Build it from gates! Your latch from 13 helps.",
                Inputs = new[] { "D", "W" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Steps = new[]
                {
                    new Step(B(0, 1), B(0)), new Step(B(0, 0), B(0)), new Step(B(1, 0), B(0)), new Step(B(1, 1), B(1)),
                    new Step(B(1, 0), B(1)), new Step(B(0, 0), B(1)), new Step(B(0, 1), B(0)), new Step(B(0, 0), B(0)),
                    new Step(B(1, 0), B(0)), new Step(B(1, 1), B(1)), new Step(B(1, 0), B(1)),
                }
            },

            // ---- The computer (see the Guide)
            new Challenge
            {
                Id = "add4", Name = "19. 4-Bit Adder", Par = 4,
                Description = "Add two 4-bit numbers: A3 A2 A1 A0 plus B3 B2 B1 B0.\nUse four FULL ADD chips: each one's Carry goes into the next one's Cin.",
                Inputs = new[] { "A3", "A2", "A1", "A0", "B3", "B2", "B1", "B0" }, Outputs = new[] { "S3", "S2", "S1", "S0", "C" },
                Allowed = AllGates, AllowedChips = new[] { "FULL ADD", "HALF ADD" },
                GoalText = "<b>Goal</b>\nS3 S2 S1 S0 = A + B, and C = 1 if the answer is over 15.\n" +
                           "Example: 0111 (7) + 0101 (5) = 1100 (12)\n" +
                           "Example: 1111 (15) + 0001 (1) = 0000, C = 1 (16)\n" +
                           "<color=#9AA3B5>The test tries all 256 combinations!</color>",
                Solve = i =>
                {
                    int a = 0, b = 0;
                    for (int k = 0; k < 4; k++) { if (i[k]) a |= 8 >> k; if (i[4 + k]) b |= 8 >> k; }
                    int s = a + b;
                    return new[] { (s & 8) != 0, (s & 4) != 0, (s & 2) != 0, (s & 1) != 0, s > 15 };
                }
            },
            new Challenge
            {
                Id = "dff", Name = "20. Edge Trigger", Par = 3,
                Description = "Timed! Q copies D only at the instant CLK turns ON, and ignores D the rest of the time.\nHint: two MEMORY parts. The first copies D while CLK is OFF; the second copies the first while CLK is ON.",
                Inputs = new[] { "D", "CLK" }, Outputs = new[] { "Q" }, Allowed = GatesAndMemory,
                Steps = new[]
                {
                    new Step(B(0, 0), B(0)), new Step(B(1, 0), B(0)), new Step(B(1, 1), B(1)), new Step(B(0, 1), B(1)),
                    new Step(B(0, 0), B(1)), new Step(B(0, 1), B(0)), new Step(B(1, 1), B(0)), new Step(B(1, 0), B(0)),
                    new Step(B(1, 1), B(1)), new Step(B(1, 0), B(1)), new Step(B(0, 0), B(1)), new Step(B(0, 1), B(0)),
                }
            },
            new Challenge
            {
                Id = "reg4", Name = "21. Register", Par = 8,
                Description = "Timed! Store a 4-bit number. When CLK turns ON: if LD is ON, Q takes D; if LD is OFF, Q keeps its value.\nPer bit: a MUX picks the new D (LD on) or the old Q (LD off), and feeds a D FLIP.",
                Inputs = new[] { "D3", "D2", "D1", "D0", "LD", "CLK" }, Outputs = new[] { "Q3", "Q2", "Q1", "Q0" },
                Allowed = AllGates, AllowedChips = new[] { "D FLIP", "MUX" },
                Steps = new[]
                {
                    R(0, 1, 0, 0), R(5, 1, 0, 0), R(5, 1, 1, 5), R(5, 1, 0, 5),
                    R(15, 0, 0, 5), R(15, 0, 1, 5), R(15, 0, 0, 5), R(15, 1, 0, 5),
                    R(15, 1, 1, 15), R(15, 1, 0, 15), R(9, 1, 0, 15), R(9, 1, 1, 9),
                    R(3, 1, 1, 9), R(3, 1, 0, 9), R(3, 1, 1, 3),
                }
            },
            new Challenge
            {
                Id = "control", Name = "22. Control Unit", Par = 4,
                Description = "The brain of the computer. Turn the opcode (OP1 OP0) into control signals:\n" +
                              "LDA: write register A (LDI and ADD).  USEN: A takes N, not the sum (LDI).\n" +
                              "OUTW: write the OUT display (OUT).  JMP: jump (JMP).",
                Inputs = new[] { "OP1", "OP0" }, Outputs = new[] { "LDA", "USEN", "OUTW", "JMP" }, Allowed = AllGates,
                Solve = i => new[] { !i[0], !i[0] && !i[1], i[0] && !i[1], i[0] && i[1] }
            },
        };

        /// <summary>A register test step: D as a number, LD, CLK, and the expected Q.</summary>
        static Step R(int d, int ld, int clk, int q)
        {
            var ins = new bool[6];
            Array.Copy(Bits(d, 4), ins, 4);
            ins[4] = ld != 0;
            ins[5] = clk != 0;
            return new Step(ins, Bits(q, 4));
        }
    }
}
