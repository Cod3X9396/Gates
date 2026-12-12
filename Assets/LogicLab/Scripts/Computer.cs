using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// The instruction set of the little 4-bit computer you build in the Guide.
    /// Each instruction is 6 bits: a 2-bit opcode and a 4-bit number N.
    ///   00 LDI n   A = n
    ///   01 ADD n   A = A + n   (wraps around past 15)
    ///   10 OUT     OUT = A     (shows A on the OUT display)
    ///   11 JMP n   jump to address n
    /// </summary>
    public static class Isa
    {
        public const int Size = 16; // instructions in a ROM
        public const int LDI = 0, ADD = 1, OUT = 2, JMP = 3;
        public static readonly string[] Names = { "LDI", "ADD", "OUT", "JMP" };
        public static readonly string[] Help =
        {
            "LDI n: load the number n into A",
            "ADD n: add n to A (15 + 1 wraps to 0)",
            "OUT: copy A to the OUT display",
            "JMP n: jump to instruction n",
        };

        public static int Op(int word) => (word >> 4) & 3;
        public static int N(int word) => word & 15;
        public static int Make(int op, int n) => ((op & 3) << 4) | (n & 15);
        public static bool UsesN(int op) => op != OUT;

        public static string Disassemble(int word)
        {
            int op = Op(word);
            return op == OUT ? "OUT" : $"{Names[op]} {N(word)}";
        }

        /// <summary>Sets ROM output pins from an instruction: OP1, OP0, N3, N2, N1, N0.</summary>
        public static void ToPins(int word, bool[] pins)
        {
            for (int i = 0; i < 6 && i < pins.Length; i++) pins[i] = ((word >> (5 - i)) & 1) == 1;
        }

        public static string ToHex(int[] program)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Size; i++) sb.Append((i < program.Length ? program[i] & 63 : 0).ToString("X2"));
            return sb.ToString();
        }

        public static int[] FromHex(string hex)
        {
            var p = new int[Size];
            if (string.IsNullOrEmpty(hex)) return p;
            for (int i = 0; i < Size && i * 2 + 1 < hex.Length; i++)
                if (int.TryParse(hex.Substring(i * 2, 2), System.Globalization.NumberStyles.HexNumber, null, out int v)) p[i] = v & 63;
            return p;
        }

        public static int[] CountUp() => new[] { Make(LDI, 0), Make(OUT, 0), Make(ADD, 1), Make(JMP, 1), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        /// <summary>Runs a program the way the computer would and lists the numbers it shows on OUT.</summary>
        public static List<int> Run(int[] program, int steps, int maxOuts)
        {
            var outs = new List<int>();
            int pc = 0, a = 0;
            for (int s = 0; s < steps && outs.Count < maxOuts; s++)
            {
                int w = program[pc & 15];
                int n = N(w);
                switch (Op(w))
                {
                    case LDI: a = n; pc++; break;
                    case ADD: a = (a + n) & 15; pc++; break;
                    case OUT: outs.Add(a); pc++; break;
                    case JMP: pc = n; break;
                }
                pc &= 15;
            }
            return outs;
        }
    }

    /// <summary>A programming puzzle: write a ROM program that makes OUT show these numbers.</summary>
    public class ProgramPuzzle
    {
        public string Id, Name, Description;
        public int[] Expect;

        public bool Solved
        {
            get => PlayerPrefs.GetInt("prog_" + Id, 0) == 1;
            set { PlayerPrefs.SetInt("prog_" + Id, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static readonly ProgramPuzzle[] All =
        {
            new ProgramPuzzle { Id = "hello7", Name = "Hello, Seven", Description = "Make OUT show 7.", Expect = new[] { 7 } },
            new ProgramPuzzle { Id = "threes", Name = "Count by Threes", Description = "OUT should show 0, 3, 6, 9, 12, 15.", Expect = new[] { 0, 3, 6, 9, 12, 15 } },
            new ProgramPuzzle
            {
                Id = "countdown", Name = "Countdown",
                Description = "OUT should show 9, 8, 7 ... down to 0. There's no subtract, but adding 15 to a 4-bit number takes away 1 (it wraps around)!",
                Expect = new[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 0 }
            },
            new ProgramPuzzle { Id = "powers", Name = "Powers of Two", Description = "OUT should show 1, 2, 4, 8, then again and again.", Expect = new[] { 1, 2, 4, 8, 1, 2, 4, 8 } },
            new ProgramPuzzle { Id = "bounce", Name = "Bounce", Description = "OUT should go 0, 1, 2, 3, 2, 1, 0, 1, 2, 3 ... up and down forever.", Expect = new[] { 0, 1, 2, 3, 2, 1, 0, 1, 2, 3 } },
        };

        public static ProgramPuzzle Find(string id)
        {
            foreach (var p in All) if (p.Id == id) return p;
            return null;
        }

        public static int SolvedCount
        {
            get
            {
                int n = 0;
                foreach (var p in All) if (p.Solved) n++;
                return n;
            }
        }
    }
}
