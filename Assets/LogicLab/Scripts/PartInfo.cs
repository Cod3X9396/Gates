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
        Buffer, Button, Buzzer, Display
    }

    /// <summary>Static facts about each part type: pins, name, colour and logic.</summary>
    public static class PartInfo
    {
        /// <summary>Toolbar order. The first ten get the number keys 1-9, 0.</summary>
        public static readonly PartType[] All =
        {
            PartType.Switch, PartType.Clock, PartType.Lamp,
            PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor,
            PartType.Buffer, PartType.Button, PartType.Buzzer, PartType.Display
        };

        /// <summary>Every logic gate (the parts challenges can allow).</summary>
        public static readonly PartType[] Gates =
        {
            PartType.Buffer, PartType.Not, PartType.And, PartType.Or,
            PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor
        };

        public static int InputCount(PartType t)
        {
            switch (t)
            {
                case PartType.Switch:
                case PartType.Button:
                case PartType.Clock: return 0;
                case PartType.Lamp:
                case PartType.Buzzer:
                case PartType.Not:
                case PartType.Buffer: return 1;
                case PartType.Display: return 4;
                default: return 2;
            }
        }

        public static int OutputCount(PartType t) =>
            t == PartType.Lamp || t == PartType.Buzzer || t == PartType.Display ? 0 : 1;

        public static bool IsGate(PartType t) => System.Array.IndexOf(Gates, t) >= 0;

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
                default: return t.ToString().ToUpperInvariant();
            }
        }

        /// <summary>Optional short name for a pin, shown when you hover it.</summary>
        public static string PinName(PartType t, bool input, int index)
        {
            if (t == PartType.Display && input) return new[] { "8s bit", "4s bit", "2s bit", "1s bit" }[index];
            if (input && InputCount(t) == 2) return index == 0 ? "A" : "B";
            return "";
        }

        public static string Hint(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return "Click it to flip between ON (1) and OFF (0).";
                case PartType.Button: return "ON only while you hold the mouse down on it.";
                case PartType.Clock: return "Flips ON and OFF by itself, once a second.";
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
