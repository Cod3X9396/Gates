namespace LogicLab
{
    /// <summary>
    /// "Build a Computer": a step-by-step guide from a single gate to a working 4-bit computer.
    /// Each chapter explains one idea and links to the challenge where you build it.
    /// Actions: "challenge:id", "example:name", "rom", "puzzle:id".
    /// </summary>
    public static class Guide
    {
        public class Chapter
        {
            public string Title, Body;
            public string[] Actions;
            public string[] Required = new string[0]; // challenge ids or "puzzle:id"; all must be solved
        }

        public static readonly Chapter[] All =
        {
            new Chapter
            {
                Title = "1. On and Off",
                Body = "Everything a computer does comes down to wires that are either <b>ON (1)</b> or <b>OFF (0)</b>. One of those is a <b>bit</b>.\n\n" +
                       "A <b>gate</b> looks at its inputs and decides its output. <b>AND</b> is ON only when both inputs are ON. <b>OR</b> is ON when either is. " +
                       "<b>NOT</b> flips its input.\n\n" +
                       "Every part of a real computer, even the one running this game, is gates wired together. " +
                       "By the end of this guide you'll have built one. Start small:",
                Actions = new[] { "challenge:wire", "challenge:not_nand", "challenge:and_nand" },
                Required = new[] { "wire", "not_nand", "and_nand" },
            },
            new Chapter
            {
                Title = "2. One Gate to Rule Them All",
                Body = "<b>NAND</b> (NOT-AND) is special: you can build <i>every</i> other gate out of NANDs alone. Real chips are often made almost entirely of them.\n\n" +
                       "Try building OR and XOR from nothing but NANDs. Stuck? Think about what flipping each input first does. " +
                       "(There's a famous rule called De Morgan's law: NOT(A AND B) is the same as (NOT A) OR (NOT B).)",
                Actions = new[] { "challenge:or_nand", "challenge:xor_nand" },
                Required = new[] { "or_nand", "xor_nand" },
            },
            new Chapter
            {
                Title = "3. Counting in Binary",
                Body = "Computers count with just 0 and 1. Each place is worth double the one to its right: <b>8, 4, 2, 1</b>.\n" +
                       "So <b>0101</b> = 4 + 1 = 5, and <b>1111</b> = 8 + 4 + 2 + 1 = 15 (F in hex, which is what the DISPLAY part shows).\n\n" +
                       "Adding two bits: 0+0 = 0, 0+1 = 1, and 1+1 = <b>10</b> (that's 2: write 0, carry 1).\n" +
                       "The sum bit is XOR and the carry is AND. Together they make a <b>half adder</b>.\n\n" +
                       "Solving it unlocks the <b>HALF ADD</b> chip, so you never have to build it again.",
                Actions = new[] { "challenge:half_adder" },
                Required = new[] { "half_adder" },
            },
            new Chapter
            {
                Title = "4. Carrying the One",
                Body = "Adding long numbers by hand, you carry a 1 into the next column. A <b>full adder</b> adds three bits: A, B and the carry coming in (Cin).\n\n" +
                       "Tip: two half adders and an OR gate will do it. Add A and B, then add Cin to that sum. If either step carried, carry out.\n\n" +
                       "Unlocks the <b>FULL ADD</b> chip.",
                Actions = new[] { "challenge:full_adder" },
                Required = new[] { "full_adder" },
            },
            new Chapter
            {
                Title = "5. A Real Adder",
                Body = "Chain four full adders and you can add 4-bit numbers. Each one's carry-out feeds the next one's carry-in, " +
                       "just like carrying in long addition. This is a <b>ripple-carry adder</b>, the heart of a computer's math.\n\n" +
                       "In this challenge you can place <b>FULL ADD</b> chips from the CHIPS button. Watch the carry ripple through!\n\n" +
                       "Unlocks the <b>ADD 4</b> chip.",
                Actions = new[] { "challenge:add4" },
                Required = new[] { "add4" },
            },
            new Chapter
            {
                Title = "6. Making Choices",
                Body = "A computer constantly chooses: \"use this number, or that one?\" A <b>multiplexer</b> (MUX) does it: " +
                       "when S is OFF, the output copies A; when S is ON, it copies B.\n\n" +
                       "Four of them side by side choose between two 4-bit numbers.\n\n" +
                       "Unlocks the <b>MUX</b> and <b>MUX 4</b> chips.",
                Actions = new[] { "challenge:mux" },
                Required = new[] { "mux" },
            },
            new Chapter
            {
                Title = "7. Remembering",
                Body = "Gates forget instantly: change the input and the output follows. To <b>remember</b>, feed a gate's output back into itself.\n\n" +
                       "Two NOR gates wired into each other make a <b>latch</b> that holds one bit. Press SET and it stays ON; press RESET and it stays OFF.\n\n" +
                       "The <b>MEMORY</b> part is a ready-made latch: while Write is ON it copies Data, and when Write turns OFF it keeps that value.",
                Actions = new[] { "challenge:sr_latch", "challenge:d_latch" },
                Required = new[] { "sr_latch", "d_latch" },
            },
            new Chapter
            {
                Title = "8. The Clock and the Flip-Flop",
                Body = "A computer works in steps, to the beat of a <b>clock</b>. But a latch has a problem: wire up \"A = A + 1\" and, while Write is ON, " +
                       "it adds 1 again and again and runs away!\n\n" +
                       "The fix is a <b>flip-flop</b>: it only takes its input at the instant the clock turns ON (the <b>rising edge</b>). " +
                       "Build one from two MEMORY parts: the first copies D while the clock is OFF, and the second copies the first while the clock is ON. " +
                       "So the output can only change at the moment the clock turns ON.\n\n" +
                       "Unlocks the <b>D FLIP</b> chip.",
                Actions = new[] { "challenge:dff" },
                Required = new[] { "dff" },
            },
            new Chapter
            {
                Title = "9. Registers",
                Body = "Four flip-flops side by side hold a 4-bit number: a <b>register</b>.\n\n" +
                       "Add a LOAD input so it only changes when you want it to: put a MUX in front of each flip-flop that picks " +
                       "the new value (LOAD on) or its own current value (LOAD off). Every clock tick it stores one or the other.\n\n" +
                       "Unlocks the <b>REG 4</b> chip.",
                Actions = new[] { "challenge:reg4" },
                Required = new[] { "reg4" },
            },
            new Chapter
            {
                Title = "10. The Program Counter",
                Body = "A computer runs a program one instruction at a time. The <b>program counter</b> (PC) holds the number (address) of the next instruction, " +
                       "and counts up by one every clock tick.\n\n" +
                       "You can already build counters with TOGGLEs! The <b>PC 4</b> chip is a register plus an adder that adds 1, " +
                       "with one extra trick: when LD is ON it loads a new address instead. That's a <b>jump</b>, and it's how loops work.\n\n" +
                       "Solve Count to F to unlock <b>PC 4</b>. (Use Look inside in CHIPS to see how it's made.)",
                Actions = new[] { "challenge:count3", "challenge:count15" },
                Required = new[] { "count15" },
            },
            new Chapter
            {
                Title = "11. Programs and the Control Unit",
                Body = "The <b>ROM</b> part holds a program of 16 instructions. Give it an address and it outputs that instruction as 6 bits: " +
                       "a 2-bit <b>opcode</b> (OP1 OP0) saying what to do, and a 4-bit number <b>N</b>.\n\n" +
                       "Our computer knows four instructions:\n" +
                       "   <b>LDI n</b>  (00)   A = n\n" +
                       "   <b>ADD n</b>  (01)   A = A + n\n" +
                       "   <b>OUT</b>     (10)   show A on the OUT display\n" +
                       "   <b>JMP n</b>  (11)   jump to instruction n\n\n" +
                       "The <b>control unit</b> turns the opcode into wires that tell each part what to do this tick. Build it!",
                Actions = new[] { "challenge:control" },
                Required = new[] { "control" },
            },
            new Chapter
            {
                Title = "12. Your Computer",
                Body = "Here it is: a working 4-bit computer, built from the chips you've unlocked. Every clock tick it runs one instruction:\n" +
                       "   1. <b>Fetch</b>: the PC's address goes into the ROM, which outputs that instruction.\n" +
                       "   2. <b>Decode</b>: the control unit sets LOAD A, USE N, WRITE OUT and JUMP.\n" +
                       "   3. <b>Execute</b>: ADD works out A + N, SELECT picks N or the sum, and on the clock's rising edge " +
                       "register A, the OUT register and the PC all take their new values.\n\n" +
                       "Load it, press <b>]</b> to speed it up, and hover any wire to see if it's ON. <b>Double-click the ROM</b> to write a program, then solve these puzzles:",
                Actions = new[] { "example:" + Examples.ComputerName, "rom", "puzzle:hello7", "puzzle:threes", "puzzle:countdown", "puzzle:powers", "puzzle:bounce" },
                Required = new[] { "puzzle:hello7", "puzzle:threes", "puzzle:countdown", "puzzle:powers", "puzzle:bounce" },
            },
            new Chapter
            {
                Title = "13. Going Further",
                Body = "You built a real computer. The one you're using now works the same way, just with 64-bit numbers and billions of gates.\n\n" +
                       "Ideas to try:\n" +
                       "   •  Use <b>Look inside</b> in CHIPS to see how each chip is made, all the way down to gates.\n" +
                       "   •  Add a second register B and wire an \"ADD B\" instruction.\n" +
                       "   •  Add a carry flag (ADD 4 has a C output) and a \"jump if carry\" instruction.\n" +
                       "   •  Build RAM: a few registers, a decoder to pick one, and a MUX to read it back.\n" +
                       "   •  Turn the whole computer into one chip!",
                Actions = new[] { "example:" + Examples.ComputerName },
            },
        };

        public static bool IsSolved(string req)
        {
            if (req.StartsWith("puzzle:")) return ProgramPuzzle.Find(req.Substring(7))?.Solved ?? false;
            foreach (var c in Challenges.All) if (c.Id == req) return c.Solved;
            return false;
        }

        public static bool IsDone(Chapter ch)
        {
            if (ch.Required.Length == 0) return false;
            foreach (var r in ch.Required) if (!IsSolved(r)) return false;
            return true;
        }

        public static int Countable
        {
            get
            {
                int n = 0;
                foreach (var ch in All) if (ch.Required.Length > 0) n++;
                return n;
            }
        }

        public static int DoneCount
        {
            get
            {
                int n = 0;
                foreach (var ch in All) if (IsDone(ch)) n++;
                return n;
            }
        }

        /// <summary>The first chapter that isn't finished yet.</summary>
        public static int NextIndex
        {
            get
            {
                for (int i = 0; i < All.Length; i++) if (All[i].Required.Length > 0 && !IsDone(All[i])) return i;
                return All.Length - 1;
            }
        }
    }
}
