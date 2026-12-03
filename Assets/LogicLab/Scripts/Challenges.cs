using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LogicLab
{
    public class Challenge
    {
        public string Id;
        public string Name;
        public string Description;
        public string[] Inputs;
        public string[] Outputs;
        public PartType[] Allowed;
        public Func<bool[], bool[]> Solve; // the correct answer for each input combination

        public bool Solved
        {
            get => PlayerPrefs.GetInt("solved_" + Id, 0) == 1;
            set { PlayerPrefs.SetInt("solved_" + Id, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public bool IsAllowed(PartType t) => Array.IndexOf(Allowed, t) >= 0;

        public string AllowedText()
        {
            var names = new List<string>();
            foreach (var t in Allowed) names.Add(PartInfo.Name(t));
            return string.Join(", ", names);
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

        public static readonly Challenge[] All =
        {
            new Challenge
            {
                Id = "wire", Name = "1. Hello, Wire",
                Description = "Connect the switch A to the lamp Q.\nDrag from A's green output dot to Q's input dot.",
                Inputs = new[] { "A" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { i[0] }
            },
            new Challenge
            {
                Id = "not_nand", Name = "2. Opposite Day",
                Description = "Make Q the opposite of A, using only NAND gates.\nHint: wire one switch into BOTH inputs of a NAND.",
                Inputs = new[] { "A" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { !i[0] }
            },
            new Challenge
            {
                Id = "and_nand", Name = "3. AND from NAND",
                Description = "Q should be ON only when A and B are both ON.\nOnly NAND gates allowed.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] && i[1] }
            },
            new Challenge
            {
                Id = "or_nand", Name = "4. OR from NAND",
                Description = "Q should be ON when A or B (or both) is ON.\nOnly NAND gates allowed. Flip the inputs first...",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] || i[1] }
            },
            new Challenge
            {
                Id = "xor_basic", Name = "5. Different?",
                Description = "Q should be ON when A and B are different.\nUse NOT, AND and OR.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = Basic,
                Solve = i => new[] { i[0] != i[1] }
            },
            new Challenge
            {
                Id = "xor_nand", Name = "6. XOR from NAND",
                Description = "Same as before, but only NAND gates.\nIt can be done with just 4.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NandOnly,
                Solve = i => new[] { i[0] != i[1] }
            },
            new Challenge
            {
                Id = "xnor_nor", Name = "7. Same? (NOR only)",
                Description = "Q should be ON when A and B are the same.\nOnly NOR gates allowed.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Q" }, Allowed = NorOnly,
                Solve = i => new[] { i[0] == i[1] }
            },
            new Challenge
            {
                Id = "half_adder", Name = "8. Half Adder",
                Description = "Add two bits. S is the sum bit, C is the carry.\n1 + 1 = 10 in binary, so S=0 and C=1.",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "S", "C" }, Allowed = AllGates,
                Solve = i => new[] { i[0] != i[1], i[0] && i[1] }
            },
            new Challenge
            {
                Id = "majority", Name = "9. Majority Vote",
                Description = "Q should be ON when at least two of A, B, C are ON.",
                Inputs = new[] { "A", "B", "C" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { (i[0] ? 1 : 0) + (i[1] ? 1 : 0) + (i[2] ? 1 : 0) >= 2 }
            },
            new Challenge
            {
                Id = "mux", Name = "10. Selector",
                Description = "When S is OFF, Q copies A. When S is ON, Q copies B.\nThis is called a multiplexer.",
                Inputs = new[] { "S", "A", "B" }, Outputs = new[] { "Q" }, Allowed = AllGates,
                Solve = i => new[] { i[0] ? i[2] : i[1] }
            },
            new Challenge
            {
                Id = "full_adder", Name = "11. Full Adder",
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
                Id = "decoder", Name = "12. Decoder",
                Description = "Two inputs pick one of four lamps.\nLight Y0 for 00, Y1 for 01, Y2 for 10, Y3 for 11 (A is the left bit).",
                Inputs = new[] { "A", "B" }, Outputs = new[] { "Y0", "Y1", "Y2", "Y3" }, Allowed = AllGates,
                Solve = i => new[] { !i[0] && !i[1], !i[0] && i[1], i[0] && !i[1], i[0] && i[1] }
            },
        };
    }
}
