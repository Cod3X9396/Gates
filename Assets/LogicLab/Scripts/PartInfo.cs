using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Every kind of part. The numbers are stored in save files, so new types
    /// must always be added at the END of this list.
    /// </summary>
    public enum PartType
    {
        Switch, Clock, Lamp,
        Not, And, Or, Nand, Nor, Xor, Xnor,
        Buffer, Button, Buzzer, Display,
        Toggle, Memory,
        Chip,  // a chip; which one is stored by name
        Rom,   // program memory for the computer: 16 instructions
        Number,  // translator: a number you type, out as binary (Param = how many bits)
        Decimal, // translator: binary in, shown as a normal number (Param = how many bits)
        Screen,  // 8x8 pixels with two dots to steer
        Keypad,  // arrow keys + Enter
        Random,  // new random bits each time it's rolled (Param = how many bits)
        Counter  // counts up and down (Param = how many bits)
    }

    /// <summary>Static facts about each part type: pins, name, colour and logic.</summary>
    public static class PartInfo
    {
        /// <summary>Toolbar order. The first ten get the number keys 1-9, 0.</summary>
        public static readonly PartType[] All =
        {
            PartType.Switch, PartType.Clock, PartType.Lamp,
            PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor,
            PartType.Buffer, PartType.Button, PartType.Buzzer, PartType.Display,
            PartType.Toggle, PartType.Memory, PartType.Rom,
            PartType.Number, PartType.Decimal,
            PartType.Screen, PartType.Keypad, PartType.Random, PartType.Counter
        };

        /// <summary>NUMBER and DECIMAL can have 1 to 16 bit pins ("cells"); 8 when first placed.</summary>
        public const int MaxBits = 16, DefaultBits = 8;

        /// <summary>Parts whose number of bit pins you choose: it comes from their Param.</summary>
        public static bool HasBits(PartType t) => t == PartType.Number || t == PartType.Decimal || RemembersNumber(t);

        /// <summary>Parts that hold a number of their own while they run.</summary>
        public static bool RemembersNumber(PartType t) => t == PartType.Random || t == PartType.Counter;

        /// <summary>The Param a part starts with when you place it.</summary>
        public static int DefaultParam(PartType t) => RemembersNumber(t) ? 4 : 0;

        public static int BitsOf(int param) => param <= 0 ? DefaultBits : Mathf.Clamp(param, 1, MaxBits);

        /// <summary>What bit pin <paramref name="index"/> (counted from the top) is worth: the top one is the biggest.</summary>
        public static int BitValue(int bits, int index) => 1 << (bits - 1 - index);

        /// <summary>Every logic gate (the parts challenges can allow).</summary>
        public static readonly PartType[] Gates =
        {
            PartType.Buffer, PartType.Not, PartType.And, PartType.Or,
            PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor
        };

        public static int InputCount(PartType t, int param = 0)
        {
            switch (t)
            {
                case PartType.Number: return 0;
                case PartType.Decimal: return BitsOf(param);
                case PartType.Screen: return PixelScreen.InputPins;
                case PartType.Keypad: return 0;
                case PartType.Random: return 1;
                case PartType.Counter: return 3;
                case PartType.Switch:
                case PartType.Button:
                case PartType.Clock: return 0;
                case PartType.Lamp:
                case PartType.Buzzer:
                case PartType.Not:
                case PartType.Buffer: return 1;
                case PartType.Display:
                case PartType.Rom: return 4;
                default: return 2;
            }
        }

        public static int OutputCount(PartType t, int param = 0) =>
            t == PartType.Number || RemembersNumber(t) ? BitsOf(param) :
            t == PartType.Keypad ? 5 :
            t == PartType.Rom ? 6 : t == PartType.Lamp || t == PartType.Buzzer || t == PartType.Display || t == PartType.Decimal ? 0 : 1;

        /// <summary>Half the footprint in cells for parts bigger than the usual 2x2 (chips are sized by their pins).</summary>
        public static Vector2 HalfSize(PartType t, int param = 0)
        {
            if (t == PartType.Rom) return new Vector2(1.5f, 3f);
            if (t == PartType.Screen) return new Vector2(5f, 4.5f);
            if (t == PartType.Keypad) return new Vector2(2f, 2.5f);
            if (HasBits(t)) return new Vector2(1.5f, Mathf.Max(t == PartType.Counter ? 1.5f : 1f, BitsOf(param) / 2f));
            return Vector2.one;
        }

        public static bool IsGate(PartType t) => System.Array.IndexOf(Gates, t) >= 0;

        /// <summary>Parts that remember one bit: TOGGLE and MEMORY.</summary>
        public static bool IsMemory(PartType t) => t == PartType.Toggle || t == PartType.Memory;

        /// <summary>Parts whose State is kept in save files (switch position or stored bit).</summary>
        public static bool SavesState(PartType t) => t == PartType.Switch || IsMemory(t);

        /// <summary>Parts you click or hold to change their output.</summary>
        public static bool IsInputDevice(PartType t) => t == PartType.Switch || t == PartType.Button;

        public static string Name(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return "SWITCH";
                case PartType.Clock: return "CLOCK";
                case PartType.Lamp: return "LAMP";
                case PartType.Buffer: return "BUF";
                case PartType.Button: return "BUTTON";
                case PartType.Buzzer: return "BUZZER";
                case PartType.Display: return "DISPLAY";
                case PartType.Chip: return "CHIP";
                default: return t.ToString().ToUpperInvariant();
            }
        }

        /// <summary>Optional short name for a pin, shown when you hover it.</summary>
        public static string PinName(PartType t, bool input, int index)
        {
            if (t == PartType.Display && input) return new[] { "8s bit", "4s bit", "2s bit", "1s bit" }[index];
            if (t == PartType.Toggle && input) return index == 0 ? "Pulse" : "Clear";
            if (t == PartType.Memory && input) return index == 0 ? "Data" : "Write";
            if (t == PartType.Rom) return input ? new[] { "A3 (8s)", "A2 (4s)", "A1 (2s)", "A0 (1s)" }[index]
                                                : new[] { "OP1", "OP0", "N3 (8s)", "N2 (4s)", "N1 (2s)", "N0 (1s)" }[index];
            if (t == PartType.Keypad) return KeypadPins[index];
            if (t == PartType.Random && input) return "Roll";
            if (t == PartType.Counter && input) return new[] { "+1", "-1", "Reset" }[index];
            if (t == PartType.Screen)
            {
                if (!input) return "HIT";
                if (index >= 12) return index == 12 ? "DRAW" : "CLEAR";
                string dot = index < 6 ? "yellow dot" : "pink dot";
                return $"{dot} {(index % 6 < 3 ? "X" : "Y")} ({4 >> (index % 3)}s bit)";
            }
            if (input && InputCount(t) == 2) return index == 0 ? "A" : "B";
            return "";
        }

        public static readonly string[] KeypadPins = { "UP", "DOWN", "LEFT", "RIGHT", "FIRE" };

        public static string Hint(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return "Click it to flip between ON (1) and OFF (0).";
                case PartType.Button: return "ON only while you hold the mouse down on it.";
                case PartType.Clock: return "Flips ON and OFF by itself. Double-click it to change its speed.";
                case PartType.Lamp: return "Lights up when its input is ON.";
                case PartType.Buzzer: return "Beeps when its input turns ON. Its note depends on how high up the board it sits!";
                case PartType.Display: return "Shows the 4-bit number on its inputs (8+4+2+1) as a hex digit, 0-F.";
                case PartType.Buffer: return "Output copies the input, one tick later. Handy as a delay.";
                case PartType.Not: return "Output is the opposite of the input.";
                case PartType.And: return "ON only when BOTH inputs are ON.";
                case PartType.Or: return "ON when AT LEAST ONE input is ON.";
                case PartType.Nand: return "NOT-AND: OFF only when both inputs are ON. Can build every other gate!";
                case PartType.Nor: return "NOT-OR: ON only when both inputs are OFF. Can also build every other gate!";
                case PartType.Xor: return "ON when the inputs are DIFFERENT.";
                case PartType.Xnor: return "ON when the inputs are the SAME.";
                case PartType.Toggle: return "Remembers 1 bit. Flips each time a pulse ENDS (Pulse goes ON, then OFF). Chain them to count in binary! Clear sets it to 0.";
                case PartType.Memory: return "Remembers 1 bit. While Write is ON it copies Data. When Write turns OFF, it keeps that value.";
                case PartType.Rom: return "Holds a program of 16 instructions. The address inputs pick one; the outputs show it. Double-click to write the program.";
                case PartType.Number: return "Translator: turns a normal number into binary, one bit per pin (the top pin is worth the most). Click +1, Shift+click -1, double-click to type a number or change how many bits.";
                case PartType.Decimal: return "Translator: reads the binary on its pins (the top pin is worth the most) and shows it as a normal number. Double-click to change how many bits.";
                case PartType.Screen: return "X and Y steer the dots. DRAW leaves a trail. HIT is ON when the dots touch or yellow moves onto a drawing.";
                case PartType.Keypad: return "Press the arrow keys and Enter (FIRE), or click its buttons. Each output is ON while its key is held.";
                case PartType.Random: return "Picks a new random number each time Roll turns ON. Double-click to change how many bits.";
                case PartType.Counter: return "Counts up when +1 turns ON and down when -1 turns ON, wrapping around. Great for scores and moving dots. Double-click to change how many bits.";
            }
            return "";
        }

        public static Color BodyColor(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return new Color(0.23f, 0.27f, 0.36f);
                case PartType.Button: return new Color(0.3f, 0.25f, 0.33f);
                case PartType.Clock: return new Color(0.35f, 0.26f, 0.45f);
                case PartType.Lamp: return new Color(0.2f, 0.22f, 0.28f);
                case PartType.Buzzer: return new Color(0.42f, 0.3f, 0.2f);
                case PartType.Display: return new Color(0.1f, 0.11f, 0.14f);
                case PartType.Buffer: return new Color(0.42f, 0.48f, 0.56f);
                case PartType.Not: return new Color(0.75f, 0.33f, 0.36f);
                case PartType.And: return new Color(0.25f, 0.5f, 0.85f);
                case PartType.Or: return new Color(0.9f, 0.6f, 0.2f);
                case PartType.Nand: return new Color(0.18f, 0.62f, 0.62f);
                case PartType.Nor: return new Color(0.82f, 0.42f, 0.2f);
                case PartType.Xor: return new Color(0.6f, 0.38f, 0.85f);
                case PartType.Xnor: return new Color(0.78f, 0.36f, 0.66f);
                case PartType.Toggle: return new Color(0.42f, 0.36f, 0.1f);
                case PartType.Memory: return new Color(0.2f, 0.44f, 0.3f);
                case PartType.Rom: return new Color(0.16f, 0.2f, 0.32f);
                case PartType.Number: return new Color(0.16f, 0.3f, 0.4f);
                case PartType.Decimal: return new Color(0.12f, 0.14f, 0.2f);
                case PartType.Screen: return new Color(0.17f, 0.19f, 0.25f);
                case PartType.Keypad: return new Color(0.33f, 0.2f, 0.3f);
                case PartType.Random: return new Color(0.45f, 0.22f, 0.22f);
                case PartType.Counter: return new Color(0.2f, 0.35f, 0.24f);
            }
            return Color.gray;
        }

        /// <summary>Logic for the gates.</summary>
        public static bool Eval(PartType t, bool a, bool b)
        {
            switch (t)
            {
                case PartType.Buffer: return a;
                case PartType.Not: return !a;
                case PartType.And: return a && b;
                case PartType.Or: return a || b;
                case PartType.Nand: return !(a && b);
                case PartType.Nor: return !(a || b);
                case PartType.Xor: return a != b;
                case PartType.Xnor: return a == b;
            }
            return false;
        }

        /// <summary>The buzzer's note for a board row: a pentatonic scale, so any tune sounds nice.</summary>
        public static int BuzzerNote(int cellY)
        {
            int step = Mathf.FloorToInt(cellY / 2f) + 5;       // row 0 sits in the middle of the range
            step = Mathf.Clamp(step, 0, 14);
            int[] penta = { 0, 2, 4, 7, 9 };
            return (step / 5) * 12 + penta[step % 5];         // semitones above C4
        }

        public static string NoteName(int semitones)
        {
            string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            return names[semitones % 12] + (4 + semitones / 12);
        }
    }
}
