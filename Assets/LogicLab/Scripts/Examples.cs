using System;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Ready-made circuits you can load from the Examples menu, to see how things work and remix them.
    /// Each one is built by a small function, so adding your own is easy.
    /// </summary>
    public static class Examples
    {
        public class Info
        {
            public string Name, Description;
            public Action<Circuit> Build;
            public Info(string name, string description, Action<Circuit> build) { Name = name; Description = description; Build = build; }
        }

        public const string ComputerName = "4-bit computer";

        public static Info Find(string name)
        {
            foreach (var e in All) if (e.Name == name) return e;
            return null;
        }

        public static readonly Info[] All =
        {
            new Info(ComputerName,
                "A real, working computer built from chips: program counter, ROM, control unit, adder and registers. Double-click the ROM to program it!",
                Computer),
            new Info("Catch the dot (game)",
                "Steer the yellow dot with the arrow keys and catch the pink one. Each catch scores a point and moves it somewhere random. Enter resets the score.",
                CatchGame),
            new Info("Drawing pad",
                "Move with the arrow keys and hold Enter to draw. The CLEAR button wipes the screen.",
                DrawingPad),
            new Info("Number translator",
                "Type a number into the NUMBER (double-click it) and watch it turn into binary on the lamps, then back into a number on the DECIMAL.",
                Translator),
            new Info("Binary counter",
                "A clock pulses a chain of TOGGLEs. Each one flips when the one before it goes from 1 to 0, so together they count 0-F. Hold Clear to reset.",
                Counter),
            new Info("Memory latch (NOR)",
                "Two NOR gates feeding each other remember one bit. Press SET and RESET. This is how memory works inside real chips.",
                NorLatch),
            new Info("MEMORY part",
                "Flip Data, then hold Write. The MEMORY copies Data while Write is held and keeps it after you let go.",
                MemoryDemo),
            new Info("Blinkers",
                "A NOT gate wired into itself blinks. Add BUF delays to the loop and it blinks slower.",
                Blinkers),
            new Info("Music box",
                "A clock and a TOGGLE counter play buzzers at different heights (different notes). Press ] to speed it up!",
                MusicBox),
            new Info("Full adder",
                "Adds three bits: A + B + Cin. Sum is the ones digit and Carry the twos digit. Chain these to add big numbers.",
                FullAdder),
        };

        static Part Add(Circuit c, PartType t, int x, int y, string label = null)
        {
            var p = c.AddPart(t, new Vector2Int(x, y));
            if (label != null) p.SetLabel(label);
            return p;
        }

        static void Wire(Circuit c, Part from, Part to, int toPin = 0) => c.Connect(from.Outputs[0], to.Inputs[toPin]);
        static void W(Circuit c, Part from, int fromPin, Part to, int toPin) => c.Connect(from.Outputs[fromPin], to.Inputs[toPin]);

        static Part Chip(Circuit c, string name, int x, int y, string label)
        {
            var p = c.AddPart(PartType.Chip, new Vector2Int(x, y), 0, true, Chips.Find(name));
            p.SetLabel(label);
            return p;
        }

        /// <summary>
        /// The 4-bit computer from the Guide. Every clock tick it runs one instruction from the ROM:
        /// the PC picks the address, the control unit decodes the opcode, and on the rising edge
        /// register A, the OUT register and the PC take their new values.
        /// </summary>
        static void Computer(Circuit c)
        {
            var clock = Add(c, PartType.Clock, -30, 6, "CLOCK");
            clock.Param = 1; // 1/2 Hz: slow enough for every signal to settle between ticks
            var pc = Chip(c, "PC 4", -22, 0, "PC");
            var rom = Add(c, PartType.Rom, -12, 0, "PROGRAM");
            rom.Program = Isa.CountUp();
            var pcDisp = Add(c, PartType.Display, -17, 9, "PC");

            // Control unit: opcode in, control signals out.
            var jmp = Add(c, PartType.And, -3, 13, "JUMP");      // OP1 AND OP0
            var lda = Add(c, PartType.Not, -3, 9, "LOAD A");     // NOT OP1     (LDI, ADD)
            var usen = Add(c, PartType.Nor, -3, 5, "USE N");     // NOR         (LDI)
            var outw = Add(c, PartType.Xor, 3, 11, "WRITE OUT"); // OP1 XOR JUMP (OUT)

            var add = Chip(c, "ADD 4", 4, -8, "ADD");
            var mux = Chip(c, "MUX 4", 12, -6, "SELECT");
            var regA = Chip(c, "REG 4", 20, -6, "A");
            var regOut = Chip(c, "REG 4", 20, -17, "OUT");
            var aDisp = Add(c, PartType.Display, 27, -6, "A");
            var outDisp = Add(c, PartType.Display, 27, -17, "OUT");

            for (int k = 0; k < 4; k++)
            {
                W(c, pc, k, rom, k);          // fetch: PC is the ROM address
                W(c, pc, k, pcDisp, k);
            }
            W(c, rom, 0, jmp, 0); W(c, rom, 1, jmp, 1);
            W(c, rom, 0, lda, 0);
            W(c, rom, 0, usen, 0); W(c, rom, 1, usen, 1);
            W(c, rom, 0, outw, 0); W(c, jmp, 0, outw, 1);
            for (int k = 0; k < 4; k++)
            {
                W(c, rom, 2 + k, pc, k);      // N: where to jump
                W(c, rom, 2 + k, add, 4 + k); // N: what to add
                W(c, rom, 2 + k, mux, 5 + k); // N: what to load
                W(c, regA, k, add, k);        // A + N
                W(c, add, k, mux, 1 + k);     // the sum
                W(c, mux, k, regA, k);        // the new A
                W(c, regA, k, regOut, k);
                W(c, regA, k, aDisp, k);
                W(c, regOut, k, outDisp, k);
            }
            W(c, jmp, 0, pc, 4);
            W(c, usen, 0, mux, 0);
            W(c, lda, 0, regA, 4);
            W(c, outw, 0, regOut, 4);
            W(c, clock, 0, pc, 5);
            W(c, clock, 0, regA, 5);
            W(c, clock, 0, regOut, 5);
        }

        static Part Bits(Circuit c, PartType t, int bits, int x, int y, string label)
        {
            var p = c.AddPart(t, new Vector2Int(x, y), 0, true, null, bits);
            p.SetLabel(label);
            return p;
        }

        /// <summary>A KEYPAD driving two 3-bit COUNTERs, which steer the yellow dot on a SCREEN.</summary>
        static (Part pad, Part screen) Steering(Circuit c)
        {
            var pad = Add(c, PartType.Keypad, -16, 1);
            var x = Bits(c, PartType.Counter, 3, -8, 4, "X");
            var y = Bits(c, PartType.Counter, 3, -8, -1, "Y");
            var screen = Add(c, PartType.Screen, 4, 0);
            x.Number = y.Number = 3;
            W(c, pad, 3, x, 0); W(c, pad, 2, x, 1); // right = +1, left = -1
            W(c, pad, 0, y, 0); W(c, pad, 1, y, 1); // up = +1, down = -1
            for (int i = 0; i < 3; i++) { W(c, x, i, screen, i); W(c, y, i, screen, 3 + i); }
            return (pad, screen);
        }

        static void CatchGame(Circuit c)
        {
            var (pad, screen) = Steering(c);
            var random = Bits(c, PartType.Random, 6, -8, -7, "Where the pink dot goes");
            random.Number = 46; // x 5, y 6
            for (int i = 0; i < 6; i++) W(c, random, i, screen, 6 + i);
            var score = Bits(c, PartType.Counter, 6, 14, 0, "");
            var shown = Bits(c, PartType.Decimal, 6, 20, 0, "SCORE");
            for (int i = 0; i < 6; i++) W(c, score, i, shown, i);
            W(c, screen, 0, random, 0); // a catch moves the pink dot...
            W(c, screen, 0, score, 0);  // ...and scores a point
            W(c, screen, 0, Add(c, PartType.Buzzer, 14, 6), 0);
            W(c, pad, 4, score, 2);
        }

        static void DrawingPad(Circuit c)
        {
            var (pad, screen) = Steering(c);
            W(c, pad, 4, screen, 12);
            W(c, Add(c, PartType.Button, -8, -6, "CLEAR"), 0, screen, 13);
        }

        static void Translator(Circuit c)
        {
            var num = c.AddPart(PartType.Number, new Vector2Int(-10, 0), 0, true, null, 8);
            num.Number = 42;
            num.SetLabel("Type a number");
            var dec = c.AddPart(PartType.Decimal, new Vector2Int(10, 0), 0, true, null, 8);
            dec.SetLabel("Back to a number");
            for (int i = 0; i < 8; i++)
            {
                // Two staggered columns, so the lamps line up with the pins (lamps are taller than a pin's spacing).
                var lamp = Add(c, PartType.Lamp, i % 2 == 0 ? -2 : 2, i < 4 ? 4 - i : 3 - i);
                W(c, num, i, lamp, 0);
                W(c, num, i, dec, i);
            }
        }

        static void Counter(Circuit c)
        {
            var clock = Add(c, PartType.Clock, -14, 2);
            var clear = Add(c, PartType.Button, -14, -4, "Clear");
            string[] names = { "1s", "2s", "4s", "8s" };
            var bits = new Part[4];
            for (int i = 0; i < 4; i++)
            {
                bits[i] = Add(c, PartType.Toggle, -8 + i * 5, 2, names[i]);
                Wire(c, i == 0 ? clock : bits[i - 1], bits[i], 0);
                Wire(c, clear, bits[i], 1);
            }
            var display = Add(c, PartType.Display, 14, -3);
            for (int i = 0; i < 4; i++) Wire(c, bits[3 - i], display, i); // display pins are 8s, 4s, 2s, 1s
        }

        static void NorLatch(Circuit c)
        {
            var set = Add(c, PartType.Button, -8, 3, "SET");
            var reset = Add(c, PartType.Button, -8, -3, "RESET");
            var top = Add(c, PartType.Nor, 0, 3);
            var bottom = Add(c, PartType.Nor, 0, -3);
            Wire(c, set, top, 0);
            Wire(c, bottom, top, 1);
            Wire(c, reset, bottom, 0);
            Wire(c, top, bottom, 1);
            Add(c, PartType.Lamp, 8, -3, "Q");
            Wire(c, bottom, c.Parts[c.Parts.Count - 1]);
            top.SetOutput(true); // start in a settled state (Q = 0) instead of flickering
        }

        static void MemoryDemo(Circuit c)
        {
            var data = Add(c, PartType.Switch, -8, 3, "Data");
            var write = Add(c, PartType.Button, -8, -3, "Write");
            var mem = Add(c, PartType.Memory, 0, 0);
            var lamp = Add(c, PartType.Lamp, 7, 0, "Q");
            Wire(c, data, mem, 0);
            Wire(c, write, mem, 1);
            Wire(c, mem, lamp);
        }

        static void Blinkers(Circuit c)
        {
            var fast = Add(c, PartType.Not, -4, 4);
            Wire(c, fast, fast);
            Wire(c, fast, Add(c, PartType.Lamp, 4, 4, "Fast"));

            var not = Add(c, PartType.Not, -10, -3);
            var b1 = Add(c, PartType.Buffer, -5, -3);
            var b2 = Add(c, PartType.Buffer, 0, -3);
            var b3 = Add(c, PartType.Buffer, 5, -3);
            Wire(c, not, b1);
            Wire(c, b1, b2);
            Wire(c, b2, b3);
            Wire(c, b3, not);
            Wire(c, b3, Add(c, PartType.Lamp, 10, -3, "Slow"));
        }

        static void MusicBox(Circuit c)
        {
            var clock = Add(c, PartType.Clock, -12, 0);
            var t0 = Add(c, PartType.Toggle, -6, 0);
            var t1 = Add(c, PartType.Toggle, 0, 0);
            var t2 = Add(c, PartType.Toggle, 6, 0);
            Wire(c, clock, t0);
            Wire(c, t0, t1);
            Wire(c, t1, t2);
            Wire(c, clock, Add(c, PartType.Buzzer, -12, -6));
            Wire(c, t0, Add(c, PartType.Buzzer, -6, 6));
            Wire(c, t1, Add(c, PartType.Buzzer, 0, -6));
            Wire(c, t2, Add(c, PartType.Buzzer, 6, -10));
            var and = Add(c, PartType.And, 4, 7);
            Wire(c, t0, and, 0);
            Wire(c, t1, and, 1);
            Wire(c, and, Add(c, PartType.Buzzer, 10, 10));
        }

        static void FullAdder(Circuit c)
        {
            var a = Add(c, PartType.Switch, -12, 4, "A");
            var b = Add(c, PartType.Switch, -12, 0, "B");
            var cin = Add(c, PartType.Switch, -12, -4, "Cin");
            var x1 = Add(c, PartType.Xor, -6, 2);
            var x2 = Add(c, PartType.Xor, 0, 1);
            var a1 = Add(c, PartType.And, -6, -3);
            var a2 = Add(c, PartType.And, 0, -4);
            var or = Add(c, PartType.Or, 5, -4);
            var sum = Add(c, PartType.Lamp, 9, 1, "Sum");
            var carry = Add(c, PartType.Lamp, 10, -4, "Carry");
            Wire(c, a, x1, 0); Wire(c, b, x1, 1);
            Wire(c, x1, x2, 0); Wire(c, cin, x2, 1);
            Wire(c, a, a1, 0); Wire(c, b, a1, 1);
            Wire(c, x1, a2, 0); Wire(c, cin, a2, 1);
            Wire(c, a1, or, 0); Wire(c, a2, or, 1);
            Wire(c, x2, sum); Wire(c, or, carry);
        }
    }
}
