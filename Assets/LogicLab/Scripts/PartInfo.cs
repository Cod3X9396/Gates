using UnityEngine;

namespace LogicLab
{
    public enum PartType
    {
        Switch, Clock, Lamp,
        Not, And, Or, Nand, Nor, Xor, Xnor
    }

    /// <summary>Static facts about each part type: pins, name, colour and logic.</summary>
    public static class PartInfo
    {
        public static readonly PartType[] All =
        {
            PartType.Switch, PartType.Clock, PartType.Lamp,
            PartType.Not, PartType.And, PartType.Or, PartType.Nand, PartType.Nor, PartType.Xor, PartType.Xnor
        };

        public static int InputCount(PartType t)
        {
            switch (t)
            {
                case PartType.Switch:
                case PartType.Clock: return 0;
                case PartType.Lamp:
                case PartType.Not: return 1;
                default: return 2;
            }
        }

        public static int OutputCount(PartType t) => t == PartType.Lamp ? 0 : 1;

        public static bool IsGate(PartType t) => t >= PartType.Not;

        public static string Name(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return "SWITCH";
                case PartType.Clock: return "CLOCK";
                case PartType.Lamp: return "LAMP";
                default: return t.ToString().ToUpperInvariant();
            }
        }

        public static string Hint(PartType t)
        {
            switch (t)
            {
                case PartType.Switch: return "Click it to flip between ON (1) and OFF (0).";
                case PartType.Clock: return "Flips ON and OFF by itself, once a second.";
                case PartType.Lamp: return "Lights up when its input is ON.";
                case PartType.Not: return "Output is the opposite of the input.";
                case PartType.And: return "ON only when BOTH inputs are ON.";
                case PartType.Or: return "ON when AT LEAST ONE input is ON.";
                case PartType.Nand: return "NOT-AND: OFF only when both inputs are ON. Can build every other gate!";
                case PartType.Nor: return "NOT-OR: ON only when both inputs are OFF.";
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
                case PartType.Clock: return new Color(0.35f, 0.26f, 0.45f);
                case PartType.Lamp: return new Color(0.2f, 0.22f, 0.28f);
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

        /// <summary>Logic for two-input (and NOT) gates.</summary>
        public static bool Eval(PartType t, bool a, bool b)
        {
            switch (t)
            {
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
    }
}
