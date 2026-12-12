namespace LogicLab
{
    /// <summary>
    /// The logic of a SCREEN: 8x8 pixels, two steerable dots and a drawing that stays.
    /// Used by placed parts and by screens inside chips.
    /// Inputs: dot A's X and Y (3 bits each), dot B's X and Y (3 bits each), DRAW, CLEAR. Output: HIT.
    /// </summary>
    public class PixelScreen
    {
        public const int Size = 8, InputPins = 14;
        const int DrawPin = 12, ClearPin = 13;

        /// <summary>
        /// Counters and adders pass through wrong values for a moment while they change.
        /// A dot only moves once its position has held still for this many ticks, so it never jumps about.
        /// </summary>
        const int SettleTicks = 3;

        class Dot
        {
            public int Position = -1; // y * 8 + x, or -1 before the first reading settles
            int _candidate = -1, _held;

            /// <summary>Returns true on the tick the dot lands somewhere new.</summary>
            public bool Read(bool[] pins, int first)
            {
                int x = (pins[first] ? 4 : 0) | (pins[first + 1] ? 2 : 0) | (pins[first + 2] ? 1 : 0);
                int y = (pins[first + 3] ? 4 : 0) | (pins[first + 4] ? 2 : 0) | (pins[first + 5] ? 1 : 0);
                int now = y * Size + x;
                if (now != _candidate) { _candidate = now; _held = 1; }
                else if (_held < SettleTicks) _held++;
                if (_held < SettleTicks || now == Position) return false;
                Position = now;
                return true;
            }

            public void Reset() { Position = _candidate = -1; _held = 0; }
        }

        readonly Dot _a = new Dot(), _b = new Dot();
        bool _onDrawing;

        public ulong Pixels;
        public int A => _a.Position;
        public int B { get; private set; } = -1; // -1 = hidden
        public bool Hit { get; private set; }

        public void Tick(bool[] pins, bool dotBWired)
        {
            int before = _a.Position;
            if (_a.Read(pins, 0)) _onDrawing = before >= 0 && IsLit(_a.Position);
            _b.Read(pins, 6);
            B = dotBWired ? _b.Position : -1;

            if (pins[ClearPin]) { Pixels = 0; _onDrawing = false; }
            else if (pins[DrawPin] && _a.Position >= 0) Pixels |= 1UL << _a.Position;

            Hit = _onDrawing || (B >= 0 && B == _a.Position);
        }

        public bool IsLit(int position) => position >= 0 && (Pixels & (1UL << position)) != 0;

        public void Reset()
        {
            Pixels = 0;
            _a.Reset();
            _b.Reset();
            B = -1;
            _onDrawing = Hit = false;
        }
    }

    /// <summary>Shared rules for the RANDOM and COUNTER parts.</summary>
    public static class Gadgets
    {
        /// <summary>
        /// Wires take a few ticks to fill up after a board loads. Pulses seen before this many ticks
        /// are ignored, so loading a save never rolls dice or adds to a score.
        /// </summary>
        public const int WakeTicks = 6;

        static readonly System.Random Dice = new System.Random();

        public static int Roll(int bits) => Dice.Next(1 << bits);

        /// <summary>Adds or takes away 1 each time a pulse starts, wrapping around. Reset wins.</summary>
        public static int Count(int value, int max, bool upPulse, bool downPulse, bool reset)
        {
            if (reset) return 0;
            if (upPulse) value = value >= max ? 0 : value + 1;
            if (downPulse) value = value <= 0 ? max : value - 1;
            return value;
        }
    }
}
