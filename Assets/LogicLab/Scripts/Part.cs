using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>A connection point on a part. Inputs take at most one wire; outputs can feed many.</summary>
    public class Pin
    {
        public Part Owner;
        public bool IsInput;
        public int Index;
        public bool Value;
        public Transform Transform;
        public SpriteRenderer Dot;
        public Wire InWire;                              // inputs only
        public readonly List<Wire> OutWires = new List<Wire>(); // outputs only

        public Vector3 Position => Transform.position;
    }

    /// <summary>One placed component on the board: a gate, switch, button, clock, lamp, buzzer or display.</summary>
    public class Part : MonoBehaviour
    {
        public const float Size = 2f;      // footprint in grid cells

        public PartType Type;
        public int Id;
        public Vector2Int Cell;
        public bool Locked;     // challenge terminals can't be moved or deleted
        public string Label;    // e.g. "A", "B", "Sum"
        public bool State;      // switch on/off, button held, or the bit a TOGGLE / MEMORY remembers
        public int Param;       // CLOCK: speed setting (see ClockSpeeds). NUMBER / DECIMAL: how many bits
        public int Number;      // NUMBER, RANDOM, COUNTER: the value it sends out

        /// <summary>SCREEN only: its pixels and dots.</summary>
        public PixelScreen Screen { get; private set; }
        readonly SpriteRenderer[] _pixels = new SpriteRenderer[PixelScreen.Size * PixelScreen.Size];
        bool[] _screenIn;

        // KEYPAD: one bit per key, in pin order
        SpriteRenderer[] _pads;
        int _keys, _mousePad, _tapped; // _tapped remembers presses shorter than a tick
        bool _lastDown;
        int _wake;                     // ticks left in which pulses are ignored after a load

        /// <summary>True when the player has box-selected this part.</summary>
        public bool Selected;

        /// <summary>How many bit pins a NUMBER, DECIMAL, RANDOM or COUNTER has.</summary>
        public int Bits => PartInfo.BitsOf(Param);

        /// <summary>The biggest number a NUMBER can hold with its bits.</summary>
        public int MaxNumber => (1 << Bits) - 1;

        /// <summary>The number on a DECIMAL's inputs, or -1 for other parts.</summary>
        public int DecimalValue
        {
            get
            {
                if (Type != PartType.Decimal) return -1;
                int v = 0;
                for (int i = 0; i < Inputs.Length; i++) if (Inputs[i].Value) v |= PartInfo.BitValue(Inputs.Length, i);
                return v;
            }
        }

        /// <summary>Sets a NUMBER's value, wrapping around past its biggest number.</summary>
        public void SetNumber(int value)
        {
            if (Type != PartType.Number) return;
            int count = MaxNumber + 1;
            Number = ((value % count) + count) % count;
            _flash = 1f;
        }
        public int[] Program = new int[Isa.Size]; // ROM: 16 six-bit instructions

        /// <summary>Clock speeds: ticks per half cycle, and their names. 20 ticks = 1 second.</summary>
        public static readonly int[] ClockHalfPeriods = { 10, 20, 40, 5, 2 };
        public static readonly string[] ClockSpeedNames = { "1 Hz", "1/2 Hz", "1/4 Hz", "2 Hz", "5 Hz" };
        public static int HalfPeriodFor(int param) => ClockHalfPeriods[Mathf.Clamp(param, 0, ClockHalfPeriods.Length - 1)];

        /// <summary>The address on a ROM's inputs (0-15), or -1 for other parts.</summary>
        public int RomAddress
        {
            get
            {
                if (Type != PartType.Rom) return -1;
                int a = 0;
                for (int i = 0; i < 4; i++) if (Inputs[i].Value) a |= 8 >> i;
                return a;
            }
        }

        public Pin[] Inputs;
        public Pin[] Outputs;

        // Chips only
        public ChipDef Def { get; private set; }
        public string ChipName => Def?.name;
        ChipSim _sim;
        bool[] _chipIn;

        /// <summary>Half the footprint in grid cells: 1 x 1 for normal parts (2x2), bigger for chips.</summary>
        public float HalfW { get; private set; } = 1f;
        public float HalfH { get; private set; } = 1f;

        public static float ChipHalfW => 1.5f;
        public static float ChipHalfH(ChipDef def) => def.Rows / 2f;

        /// <summary>Name shown in hover text: "AND", or a chip's own name.</summary>
        public string DisplayName => Type == PartType.Chip ? $"CHIP \"{ChipName}\"" : PartInfo.Name(Type);

        public string PinName(bool input, int index)
        {
            if (PartInfo.HasBits(Type) && !(input && PartInfo.RemembersNumber(Type))) return $"{PartInfo.BitValue(Bits, index)}s bit";
            if (Type != PartType.Chip) return PartInfo.PinName(Type, input, index);
            var names = input ? Def.inputs : Def.outputs;
            return index < names.Length ? names[index] : "";
        }

        bool[] _next;
        int _clockCounter;
        bool _clockState;
        bool _lastBuzzIn;
        bool _lastPulse;

        SpriteRenderer _body, _glow, _outline;
        TextMesh _mainText, _subText, _labelText;
        float _pop;      // placement pop animation
        float _flash;    // brief flash when toggled / beeping
        bool _hover;

        /// <summary>The value the display is showing (0-15), or -1 for other parts.</summary>
        public int DisplayValue
        {
            get
            {
                if (Type != PartType.Display) return -1;
                int v = 0;
                for (int i = 0; i < 4; i++) if (Inputs[i].Value) v |= 8 >> i;
                return v;
            }
        }

        public bool LampLit => Type == PartType.Lamp && Inputs[0].Value;

        public void Build(PartType type, int id, Vector2Int cell, bool animate = true, ChipDef chip = null, int param = 0)
        {
            Type = type;
            Id = id;
            Param = param;
            name = $"{type} #{id}";
            SetCell(cell);

            if (type == PartType.Chip)
            {
                BuildChip(chip, animate);
                return;
            }
            if (type == PartType.Rom)
            {
                BuildRom(animate);
                return;
            }
            if (PartInfo.HasBits(type))
            {
                BuildBitsPart(animate);
                return;
            }
            if (type == PartType.Screen)
            {
                BuildScreen(animate);
                return;
            }
            if (type == PartType.Keypad)
            {
                BuildKeypad(animate);
                return;
            }

            var bodyColor = PartInfo.BodyColor(type);
            _outline = Art.MakeSprite(transform, "Outline", Art.Rounded, new Color(1, 1, 1, 0), new Vector2(2.05f, 2.05f), 9);

            if (type == PartType.Lamp)
            {
                _glow = Art.MakeSprite(transform, "Glow", Art.Glow, new Color(1f, 0.85f, 0.3f, 0f), new Vector2(4.2f, 4.2f), 8);
                Art.MakeSprite(transform, "Base", Art.Rounded, new Color(0.14f, 0.15f, 0.2f), new Vector2(1.8f, 1.8f), 10);
                _body = Art.MakeSprite(transform, "Bulb", Art.Circle, Color.gray, new Vector2(1.25f, 1.25f), 11);
            }
            else
            {
                _body = Art.MakeSprite(transform, "Body", Art.Rounded, bodyColor, new Vector2(1.8f, 1.8f), 10);
                // subtle top highlight for a bit of depth
                Art.MakeSprite(transform, "Shine", Art.Rounded, new Color(1, 1, 1, 0.08f), new Vector2(1.6f, 0.7f), 11, new Vector3(0, 0.45f, 0));
            }

            switch (type)
            {
                case PartType.Switch:
                    _mainText = Art.MakeText(transform, "0", new Vector3(0, 0.1f, 0), 0.9f, Art.TextColor, 30);
                    Art.MakeText(transform, "SWITCH", new Vector3(0, -0.6f, 0), 0.24f, Art.TextDim, 30);
                    break;
                case PartType.Button:
                    _glow = Art.MakeSprite(transform, "Cap", Art.Circle, new Color(0.85f, 0.3f, 0.35f), new Vector2(1.0f, 1.0f), 12, new Vector3(0, 0.12f, 0));
                    Art.MakeText(transform, "BUTTON", new Vector3(0, -0.62f, 0), 0.24f, Art.TextDim, 30);
                    break;
                case PartType.Clock:
                    _mainText = Art.MakeText(transform, "CLK", new Vector3(0, 0.12f, 0), 0.45f, Art.TextColor, 30);
                    _subText = Art.MakeText(transform, ClockSpeedNames[0], new Vector3(0, -0.55f, 0), 0.22f, Art.TextDim, 30);
                    break;
                case PartType.Lamp:
                    break;
                case PartType.Buzzer:
                    int note = PartInfo.BuzzerNote(cell.y);
                    _mainText = Art.MakeText(transform, PartInfo.NoteName(note), new Vector3(0, 0.12f, 0), 0.6f, Art.TextColor, 30);
                    _subText = Art.MakeText(transform, "BUZZER", new Vector3(0, -0.6f, 0), 0.24f, Art.TextDim, 30);
                    break;
                case PartType.Display:
                    _glow = Art.MakeSprite(transform, "Glow", Art.Glow, new Color(1f, 0.35f, 0.25f, 0f), new Vector2(3f, 3f), 8);
                    _mainText = Art.MakeText(transform, "0", new Vector3(0.15f, 0.02f, 0), 1.25f, new Color(1f, 0.35f, 0.25f), 30);
                    string[] bits = { "8", "4", "2", "1" };
                    for (int i = 0; i < 4; i++)
                        Art.MakeText(transform, bits[i], new Vector3(-0.68f, 0.75f - i * 0.5f, 0), 0.22f, Art.TextDim, 30);
                    break;
                case PartType.Toggle:
                case PartType.Memory:
                    _mainText = Art.MakeText(transform, "0", new Vector3(0.1f, 0.12f, 0), 0.8f, Art.TextColor, 30);
                    _subText = Art.MakeText(transform, PartInfo.Name(type), new Vector3(0, -0.6f, 0), 0.22f, Art.TextDim, 30);
                    string[] pins = type == PartType.Toggle ? new[] { "P", "C" } : new[] { "D", "W" };
                    for (int i = 0; i < 2; i++)
                        Art.MakeText(transform, pins[i], new Vector3(-0.68f, 0.5f - i, 0), 0.22f, Art.TextDim, 30);
                    break;
                default:
                    _mainText = Art.MakeText(transform, PartInfo.Name(type), Vector3.zero, 0.42f, Color.white, 30);
                    break;
            }

            Inputs = MakePins(PartInfo.InputCount(type), true);
            Outputs = MakePins(PartInfo.OutputCount(type), false);
            _next = new bool[Outputs.Length];
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        void BuildChip(ChipDef def, bool animate)
        {
            Def = def;
            HalfW = ChipHalfW;
            HalfH = ChipHalfH(def);
            float w = HalfW * 2f, h = HalfH * 2f;
            _outline = Art.MakeSprite(transform, "Outline", Art.Rounded, new Color(1, 1, 1, 0), new Vector2(w + 0.05f, h + 0.05f), 9);
            _body = Art.MakeSprite(transform, "Body", Art.Rounded, def.Color, new Vector2(w - 0.2f, h - 0.2f), 10);
            Art.MakeSprite(transform, "Shine", Art.Rounded, new Color(1, 1, 1, 0.08f), new Vector2(w - 0.4f, 0.6f), 11, new Vector3(0, HalfH - 0.45f, 0));
            // little "legs" along the top and bottom edges, so it reads as a chip
            for (int i = -2; i <= 2; i++)
            {
                Art.MakeSprite(transform, "Leg", Art.Square, new Color(0.05f, 0.06f, 0.08f, 0.6f), new Vector2(0.14f, 0.12f), 11, new Vector3(i * 0.45f, HalfH - 0.16f, 0));
                Art.MakeSprite(transform, "Leg", Art.Square, new Color(0.05f, 0.06f, 0.08f, 0.6f), new Vector2(0.14f, 0.12f), 11, new Vector3(i * 0.45f, -HalfH + 0.16f, 0));
            }

            // The name, split over two lines if it's long.
            string title = def.name;
            int space = title.IndexOf(' ');
            if (title.Length > 7 && space > 0) title = title.Substring(0, space) + "\n" + title.Substring(space + 1);
            int longest = 0;
            foreach (var line in title.Split('\n')) longest = Mathf.Max(longest, line.Length);
            _mainText = Art.MakeText(transform, title, Vector3.zero, Mathf.Clamp(2.2f / Mathf.Max(1, longest), 0.18f, 0.42f), Color.white, 30);

            Inputs = MakeChipPins(def.inputs, true);
            Outputs = MakeChipPins(def.outputs, false);
            _next = new bool[Outputs.Length];
            _chipIn = new bool[Inputs.Length];
            _sim = ChipSim.Build(def);
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        void BuildRom(bool animate)
        {
            var half = PartInfo.HalfSize(PartType.Rom);
            HalfW = half.x;
            HalfH = half.y;
            float w = HalfW * 2f, h = HalfH * 2f;
            _outline = Art.MakeSprite(transform, "Outline", Art.Rounded, new Color(1, 1, 1, 0), new Vector2(w + 0.05f, h + 0.05f), 9);
            _body = Art.MakeSprite(transform, "Body", Art.Rounded, PartInfo.BodyColor(PartType.Rom), new Vector2(w - 0.2f, h - 0.2f), 10);
            Art.MakeSprite(transform, "Shine", Art.Rounded, new Color(1, 1, 1, 0.07f), new Vector2(w - 0.4f, 0.6f), 11, new Vector3(0, HalfH - 0.45f, 0));
            Art.MakeText(transform, "ROM", new Vector3(0, 1.6f, 0), 0.45f, Color.white, 30);
            _mainText = Art.MakeText(transform, "", new Vector3(0, 0.1f, 0), 0.34f, Art.SignalOn, 30);
            _subText = Art.MakeText(transform, "", new Vector3(0, -0.6f, 0), 0.24f, Art.TextDim, 30);
            Inputs = MakeChipPins(new[] { "A3", "A2", "A1", "A0" }, true);
            Outputs = MakeChipPins(new[] { "OP1", "OP0", "N3", "N2", "N1", "N0" }, false);
            _next = new bool[Outputs.Length];
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        static readonly Color DotA = new Color(1f, 0.87f, 0.3f), DotB = new Color(1f, 0.42f, 0.75f);
        static readonly Color PixelOff = new Color(0.09f, 0.11f, 0.15f), PixelLit = new Color(0.3f, 0.8f, 0.5f);

        /// <summary>The outline, body and highlight shared by the bigger parts.</summary>
        void BuildBox(Vector2 half)
        {
            HalfW = half.x;
            HalfH = half.y;
            float w = HalfW * 2f, h = HalfH * 2f;
            _outline = Art.MakeSprite(transform, "Outline", Art.Rounded, new Color(1, 1, 1, 0), new Vector2(w + 0.05f, h + 0.05f), 9);
            _body = Art.MakeSprite(transform, "Body", Art.Rounded, PartInfo.BodyColor(Type), new Vector2(w - 0.2f, h - 0.2f), 10);
        }

        void BuildScreen(bool animate)
        {
            BuildBox(PartInfo.HalfSize(Type));
            const float pitch = 0.96f;
            var centre = new Vector3(0.1f, 0f, 0f);
            Art.MakeSprite(transform, "Glass", Art.Rounded, new Color(0.03f, 0.04f, 0.06f), Vector2.one * (pitch * PixelScreen.Size + 0.25f), 11, centre);
            for (int i = 0; i < _pixels.Length; i++)
            {
                float x = (i % PixelScreen.Size - 3.5f) * pitch, y = (i / PixelScreen.Size - 3.5f) * pitch;
                _pixels[i] = Art.MakeSprite(transform, "Pixel", Art.Square, PixelOff, Vector2.one * (pitch - 0.08f), 12, centre + new Vector3(x, y, 0));
            }

            string[] names = { "X4", "X2", "X1", "Y4", "Y2", "Y1", "X4", "X2", "X1", "Y4", "Y2", "Y1", "DRAW", "CLR" };
            Inputs = MakeChipPins(names, true, 0.62f, i => i < 6 ? DotA : i < 12 ? DotB : Color.white);
            Outputs = MakeChipPins(new[] { "HIT" }, false);
            Screen = new PixelScreen();
            _screenIn = new bool[Inputs.Length];
            _next = new bool[1];
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        static readonly Vector2[] PadSpots =
            { new Vector2(-0.55f, 1.3f), new Vector2(-0.55f, -0.3f), new Vector2(-1.35f, 0.5f), new Vector2(0.25f, 0.5f), new Vector2(-0.55f, -1.5f) };

        void BuildKeypad(bool animate)
        {
            BuildBox(PartInfo.HalfSize(Type));
            Art.MakeText(transform, "KEYPAD", new Vector3(-0.55f, 2.05f, 0), 0.22f, Art.TextDim, 30);
            _pads = new SpriteRenderer[5];
            float[] turn = { 90f, -90f, 180f, 0f };
            for (int i = 0; i < 5; i++)
            {
                _pads[i] = Art.MakeSprite(transform, "Pad", Art.Circle, Color.gray, Vector2.one * 0.78f, 12, PadSpots[i]);
                var t = Art.MakeText(transform, i < 4 ? ">" : "FIRE", PadSpots[i], i < 4 ? 0.5f : 0.2f, Color.white, 30);
                if (i < 4) t.transform.localRotation = Quaternion.Euler(0, 0, turn[i]);
            }
            Inputs = new Pin[0];
            Outputs = MakeChipPins(PartInfo.KeypadPins, false);
            _next = new bool[5];
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        /// <summary>Which keypad button is at a world position, or -1.</summary>
        public int PadAt(Vector2 world)
        {
            if (Type != PartType.Keypad) return -1;
            Vector2 local = world - (Vector2)transform.position;
            for (int i = 0; i < PadSpots.Length; i++) if (Vector2.Distance(local, PadSpots[i]) < 0.42f) return i;
            return -1;
        }

        /// <summary>Holds one keypad button with the mouse; -1 lets go.</summary>
        public void PressPad(int pad)
        {
            int mask = pad < 0 ? 0 : 1 << pad;
            if (mask != 0 && mask != _mousePad) Sfx.Play("click", 0.3f);
            _tapped |= mask;
            _mousePad = mask;
        }

        /// <summary>The keyboard keys held right now, one bit per pin.</summary>
        public void SetKeys(int mask)
        {
            _tapped |= mask & ~_keys;
            _keys = mask;
        }

        /// <summary>Call after loading: the next few ticks settle the wires without counting as pulses.</summary>
        public void WakeUp() => _wake = Gadgets.WakeTicks;

        /// <summary>NUMBER, DECIMAL, RANDOM and COUNTER: a tall box with one pin per bit, labelled with what each bit is worth.</summary>
        void BuildBitsPart(bool animate)
        {
            int bits = Bits;
            var half = PartInfo.HalfSize(Type, Param);
            HalfW = half.x;
            HalfH = half.y;
            float w = HalfW * 2f, h = HalfH * 2f;
            bool number = Type == PartType.Number, isDecimal = Type == PartType.Decimal;
            _outline = Art.MakeSprite(transform, "Outline", Art.Rounded, new Color(1, 1, 1, 0), new Vector2(w + 0.05f, h + 0.05f), 9);
            _body = Art.MakeSprite(transform, "Body", Art.Rounded, PartInfo.BodyColor(Type), new Vector2(w - 0.2f, h - 0.2f), 10);
            Art.MakeSprite(transform, "Shine", Art.Rounded, new Color(1, 1, 1, 0.07f), new Vector2(w - 0.4f, 0.5f), 11, new Vector3(0, HalfH - 0.4f, 0));
            if (isDecimal)
                _glow = Art.MakeSprite(transform, "Glow", Art.Glow, new Color(0.4f, 0.9f, 1f, 0f), new Vector2(w + 1f, Mathf.Min(h, 4f) + 1f), 8);

            bool roomy = HalfH > 1f;
            Art.MakeText(transform, PartInfo.Name(Type), new Vector3(0, HalfH - 0.38f, 0), 0.2f, Art.TextDim, 30);
            float shift = number ? -0.22f : isDecimal ? 0.22f : 0f; // keep the value clear of the pin labels
            _mainText = Art.MakeText(transform, "0", new Vector3(shift, roomy ? 0.05f : -0.12f, 0), roomy ? 0.62f : 0.42f,
                isDecimal ? new Color(0.45f, 0.92f, 1f) : Art.TextColor, 30);
            if (roomy) _subText = Art.MakeText(transform, "", new Vector3(shift, -HalfH + 0.4f, 0), 0.17f, Art.TextDim, 30);

            var names = new string[bits];
            for (int i = 0; i < bits; i++)
            {
                int v = PartInfo.BitValue(bits, i);
                names[i] = v < 10000 ? v.ToString() : "b" + (bits - 1 - i);
            }
            Inputs = MakeChipPins(isDecimal ? names : Type == PartType.Random ? new[] { "ROLL" }
                                : Type == PartType.Counter ? new[] { "+1", "-1", "RST" } : new string[0], true);
            Outputs = MakeChipPins(isDecimal ? new string[0] : names, false);
            _next = new bool[Outputs.Length];
            _pop = animate ? 0f : 1f;
            transform.localScale = Vector3.one * (animate ? 0.6f : 1f);
        }

        /// <summary>The binary for a value, in groups of four: "1010 0011".</summary>
        public static string Binary(int value, int bits)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = bits - 1; i >= 0; i--)
            {
                sb.Append(((value >> i) & 1) == 1 ? '1' : '0');
                if (i > 0 && i % 4 == 0) sb.Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>Cycles a CLOCK through its speeds.</summary>
        public void CycleClockSpeed()
        {
            if (Type != PartType.Clock) return;
            Param = (Param + 1) % ClockHalfPeriods.Length;
            _clockCounter = 0;
            _flash = 1f;
            if (_subText != null) _subText.text = ClockSpeedNames[Param];
        }

        Pin[] MakeChipPins(string[] names, bool input, float spacing = 1f, System.Func<int, Color> tint = null)
        {
            int count = names.Length;
            var pins = new Pin[count];
            for (int i = 0; i < count; i++)
            {
                float y = ((count - 1) / 2f - i) * spacing;
                var go = new GameObject(input ? $"In{i}" : $"Out{i}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(input ? -HalfW : HalfW, y, 0);
                Art.MakeSprite(go.transform, "Ring", Art.Circle, new Color(0.05f, 0.06f, 0.08f), new Vector2(0.42f, 0.42f), 19);
                var dot = Art.MakeSprite(go.transform, "Dot", Art.Circle, Art.SignalOff, new Vector2(0.3f, 0.3f), 20);
                pins[i] = new Pin { Owner = this, IsInput = input, Index = i, Transform = go.transform, Dot = dot };
                string label = names[i].Length > 4 && Type != PartType.Keypad ? names[i].Substring(0, 4) : names[i];
                var t = Art.MakeText(transform, label, new Vector3(input ? -HalfW + 0.42f : HalfW - 0.42f, y, 0), 0.2f, new Color(1, 1, 1, 0.6f), 30);
                if (tint != null) t.color = tint(i);
                t.anchor = input ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                t.transform.localPosition += new Vector3(input ? -0.1f : 0.1f, 0, 0);
            }
            return pins;
        }

        public void SetLabel(string label)
        {
            Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
            if (_labelText == null)
            {
                if (Label == null) return;
                _labelText = Art.MakeText(transform, "", new Vector3(0, HalfH + 0.35f, 0), 0.5f, new Color(1f, 0.9f, 0.55f), 30);
            }
            _labelText.text = Label ?? "";
        }

        public void SetCell(Vector2Int cell)
        {
            Cell = cell;
            transform.position = new Vector3(cell.x, cell.y, 0);
            if (Type == PartType.Buzzer && _mainText != null)
                _mainText.text = PartInfo.NoteName(PartInfo.BuzzerNote(cell.y));
        }

        Pin[] MakePins(int count, bool input)
        {
            var pins = new Pin[count];
            float ring = count > 2 ? 0.36f : 0.42f;
            float dotSize = count > 2 ? 0.26f : 0.3f;
            for (int i = 0; i < count; i++)
            {
                float y = count == 1 ? 0f : count == 2 ? (i == 0 ? 0.5f : -0.5f) : 0.75f - i * 0.5f;
                var go = new GameObject(input ? $"In{i}" : $"Out{i}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(input ? -1f : 1f, y, 0);
                Art.MakeSprite(go.transform, "Ring", Art.Circle, new Color(0.05f, 0.06f, 0.08f), new Vector2(ring, ring), 19);
                var dot = Art.MakeSprite(go.transform, "Dot", Art.Circle, Art.SignalOff, new Vector2(dotSize, dotSize), 20);
                pins[i] = new Pin { Owner = this, IsInput = input, Index = i, Transform = go.transform, Dot = dot };
            }
            return pins;
        }

        public IEnumerable<Wire> AllWires()
        {
            foreach (var p in Inputs) if (p.InWire != null) yield return p.InWire;
            foreach (var p in Outputs) foreach (var w in p.OutWires) yield return w;
        }

        public void RedrawWires()
        {
            foreach (var w in AllWires()) w.Redraw();
        }

        public void Toggle()
        {
            if (Type != PartType.Switch) return;
            State = !State;
            _flash = 1f;
            Sfx.Play(State ? "toggleOn" : "toggleOff");
        }

        /// <summary>Pushes or releases a BUTTON.</summary>
        public void SetPressed(bool pressed)
        {
            if (Type != PartType.Button || State == pressed) return;
            State = pressed;
            _flash = pressed ? 1f : 0f;
            Sfx.Play(pressed ? "toggleOn" : "toggleOff", 0.4f);
        }

        /// <summary>
        /// Puts the part back to how it is when first switched on: memory forgets, clocks restart,
        /// outputs go OFF. Switches and buttons keep their position. Used before timed challenge tests.
        /// </summary>
        public void PowerOn()
        {
            if (!PartInfo.IsInputDevice(Type)) State = false;
            _clockCounter = 0;
            _clockState = false;
            _lastPulse = _lastDown = false;
            _lastBuzzIn = false;
            if (PartInfo.RemembersNumber(Type)) Number = 0;
            Screen?.Reset();
            for (int i = 0; i < Outputs.Length; i++) { Outputs[i].Value = false; _next[i] = false; }
            foreach (var pin in Inputs) pin.Value = false;
            _sim?.Reset();
        }

        /// <summary>Sets a gate's output straight away (used when loading, so latches keep their value).</summary>
        public void SetOutput(bool value)
        {
            if (Outputs.Length == 0) return;
            Outputs[0].Value = value;
            _next[0] = value;
        }

        /// <summary>Simulation step 1: work out next outputs from the current inputs.</summary>
        public void ComputeNext()
        {
            switch (Type)
            {
                case PartType.Switch:
                case PartType.Button:
                    _next[0] = State;
                    break;
                case PartType.Clock:
                    if (++_clockCounter >= HalfPeriodFor(Param))
                    {
                        _clockCounter = 0;
                        _clockState = !_clockState;
                    }
                    _next[0] = _clockState;
                    break;
                case PartType.Buzzer:
                    bool on = Inputs[0].Value;
                    if (on && !_lastBuzzIn && !Circuit.Silent)
                    {
                        Sfx.PlayNote(PartInfo.BuzzerNote(Cell.y));
                        _flash = 1f;
                        Achievements.AddBeep();
                    }
                    _lastBuzzIn = on;
                    break;
                case PartType.Lamp:
                case PartType.Display:
                    break;
                case PartType.Rom:
                    Isa.ToPins(Program[RomAddress], _next);
                    break;
                case PartType.Random:
                case PartType.Counter:
                    bool first = Inputs[0].Value;
                    bool second = Inputs.Length > 1 && Inputs[1].Value;
                    bool up = first && !_lastPulse, down = second && !_lastDown;
                    _lastPulse = first;
                    _lastDown = second;
                    if (_wake > 0) { _wake--; up = down = false; }
                    int old = Number;
                    if (Type == PartType.Counter) Number = Gadgets.Count(Number, MaxNumber, up, down, Inputs[2].Value);
                    else if (up) Number = Gadgets.Roll(Bits);
                    if (Number != old || up || down) _flash = 1f;
                    goto case PartType.Number;
                case PartType.Number:
                    for (int i = 0; i < _next.Length; i++) _next[i] = (Number & PartInfo.BitValue(_next.Length, i)) != 0;
                    break;
                case PartType.Keypad:
                    int held = _keys | _mousePad | _tapped;
                    _tapped = 0;
                    for (int i = 0; i < _next.Length; i++) _next[i] = (held & (1 << i)) != 0;
                    break;
                case PartType.Screen:
                    bool dotB = false;
                    for (int i = 0; i < Inputs.Length; i++)
                    {
                        _screenIn[i] = Inputs[i].Value;
                        if (i >= 6 && i < 12 && Inputs[i].InWire != null) dotB = true;
                    }
                    Screen.Tick(_screenIn, dotB);
                    _next[0] = Screen.Hit;
                    if (Screen.B >= 0 && Screen.B == Screen.A && !Circuit.Silent) Achievements.DotsTouched = true;
                    break;
                case PartType.Decimal:
                    break;
                case PartType.Chip:
                    if (_sim == null) break;
                    for (int i = 0; i < Inputs.Length; i++) _chipIn[i] = Inputs[i].Value;
                    _sim.Tick(_chipIn, _next);
                    break;
                case PartType.Toggle:
                    bool pulse = Inputs[0].Value;
                    if (Inputs[1].Value) State = false;                       // Clear wins
                    else if (_lastPulse && !pulse) { State = !State; _flash = 1f; } // a pulse just ended
                    _lastPulse = pulse;
                    _next[0] = State;
                    break;
                case PartType.Memory:
                    if (Inputs[1].Value && State != Inputs[0].Value) { State = Inputs[0].Value; _flash = 1f; }
                    _next[0] = State;
                    break;
                default:
                    bool a = Inputs.Length > 0 && Inputs[0].Value;
                    bool b = Inputs.Length > 1 && Inputs[1].Value;
                    _next[0] = PartInfo.Eval(Type, a, b);
                    break;
            }
        }

        /// <summary>Simulation step 2: publish the new outputs.</summary>
        public void ApplyNext()
        {
            for (int i = 0; i < Outputs.Length; i++) Outputs[i].Value = _next[i];
        }

        public void SetHover(bool hover) => _hover = hover;

        void Update()
        {
            // Pop-in animation with a little overshoot.
            if (_pop < 1f)
            {
                _pop = Mathf.Min(1f, _pop + Time.deltaTime * 6f);
                float s = 1f + Mathf.Sin(_pop * Mathf.PI) * 0.12f;
                transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, _pop) * s;
                RedrawWires(); // pins move while we scale, so keep wire ends attached
            }
            _flash = Mathf.Max(0f, _flash - Time.deltaTime * 5f);

            // Visuals follow the simulation state.
            foreach (var p in Inputs) p.Dot.color = p.Value ? Art.SignalOn : Art.SignalOff;
            foreach (var p in Outputs) p.Dot.color = p.Value ? Art.SignalOn : Art.SignalOff;

            switch (Type)
            {
                case PartType.Switch:
                    _mainText.text = State ? "1" : "0";
                    _mainText.color = State ? Art.SignalOn : Art.TextDim;
                    _body.color = Color.Lerp(State ? new Color(0.18f, 0.42f, 0.3f) : PartInfo.BodyColor(Type), Color.white, _flash * 0.4f);
                    break;
                case PartType.Button:
                    _glow.color = State ? new Color(0.45f, 1f, 0.6f) : new Color(0.85f, 0.3f, 0.35f);
                    _glow.transform.localScale = Vector3.one * (State ? 0.86f : 1f);
                    break;
                case PartType.Clock:
                    _mainText.color = Outputs[0].Value ? Art.SignalOn : Art.TextDim;
                    _subText.text = ClockSpeedNames[Mathf.Clamp(Param, 0, ClockSpeedNames.Length - 1)];
                    _body.color = Color.Lerp(PartInfo.BodyColor(Type), Color.white, _flash * 0.35f);
                    break;
                case PartType.Screen:
                    for (int i = 0; i < _pixels.Length; i++)
                    {
                        // Where the dots touch, they blink between both colours.
                        bool a = i == Screen.A, b = i == Screen.B;
                        bool showB = b && (!a || Mathf.Repeat(Time.unscaledTime, 0.3f) < 0.15f);
                        var colour = showB ? DotB : a ? DotA : Screen.IsLit(i) ? PixelLit : PixelOff;
                        if (_pixels[i].color != colour) _pixels[i].color = colour;
                    }
                    break;
                case PartType.Keypad:
                    for (int i = 0; i < _pads.Length; i++)
                        _pads[i].color = Outputs[i].Value ? new Color(0.25f, 0.75f, 0.45f) : i == 4 ? new Color(0.65f, 0.25f, 0.3f) : new Color(0.16f, 0.12f, 0.18f);
                    break;
                case PartType.Random:
                case PartType.Counter:
                case PartType.Number:
                    _mainText.text = Number.ToString();
                    if (_subText != null) _subText.text = Binary(Number, Bits);
                    _body.color = Color.Lerp(PartInfo.BodyColor(Type), Color.white, _flash * 0.3f);
                    break;
                case PartType.Decimal:
                    int dv = DecimalValue;
                    _mainText.text = dv.ToString();
                    if (_subText != null) _subText.text = Binary(dv, Bits);
                    var tg = _glow.color;
                    tg.a = Mathf.Lerp(tg.a, dv == 0 ? 0.05f : 0.22f, Time.deltaTime * 10f);
                    _glow.color = tg;
                    break;
                case PartType.Rom:
                    int addr = RomAddress;
                    _mainText.text = $"{addr}: {Isa.Disassemble(Program[addr])}";
                    _subText.text = "double-click to edit";
                    break;
                case PartType.Lamp:
                    bool lit = LampLit;
                    _body.color = Color.Lerp(_body.color, lit ? new Color(1f, 0.88f, 0.35f) : new Color(0.3f, 0.32f, 0.38f), Time.deltaTime * 18f);
                    var g = _glow.color;
                    g.a = Mathf.Lerp(g.a, lit ? 0.55f : 0f, Time.deltaTime * 12f);
                    _glow.color = g;
                    break;
                case PartType.Buzzer:
                    _body.color = Color.Lerp(PartInfo.BodyColor(Type), new Color(1f, 0.8f, 0.4f), _flash * 0.7f);
                    _mainText.color = Inputs[0].Value ? Art.SignalOn : Art.TextColor;
                    _body.transform.localScale = Vector3.one * (1f + _flash * 0.08f);
                    break;
                case PartType.Toggle:
                case PartType.Memory:
                    _mainText.text = State ? "1" : "0";
                    _mainText.color = State ? Art.SignalOn : Art.TextDim;
                    _body.color = Color.Lerp(PartInfo.BodyColor(Type), Color.white, _flash * 0.35f);
                    break;
                case PartType.Display:
                    int v = DisplayValue;
                    _mainText.text = v.ToString("X");
                    float target = v == 0 ? 0.12f : 0.3f;
                    var dg = _glow.color;
                    dg.a = Mathf.Lerp(dg.a, target, Time.deltaTime * 10f);
                    _glow.color = dg;
                    break;
            }

            float outlineAlpha = Selected ? 1f : _hover ? 0.35f : (Locked ? 0.12f : 0f);
            var edge = Selected ? Art.ButtonActive : Color.white;
            _outline.color = new Color(edge.r, edge.g, edge.b, Mathf.Lerp(_outline.color.a, outlineAlpha, Time.deltaTime * 15f));
        }
    }
}
