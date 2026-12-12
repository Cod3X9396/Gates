using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// A chip the player made from a circuit, like a function in code.
    /// The circuit's SWITCHES and BUTTONS become the chip's inputs and its LAMPS become the outputs,
    /// in top-to-bottom order. Their labels name the pins.
    /// </summary>
    [Serializable]
    public class ChipDef
    {
        public string name;
        public string[] inputs;     // pin names
        public string[] outputs;
        public int[] inputIds;      // ids of the switches / buttons inside, in pin order
        public int[] outputIds;     // ids of the lamps inside, in pin order
        public CircuitData circuit = new CircuitData();

        public int Rows => Mathf.Max(2, Mathf.Max(inputs.Length, outputs.Length));

        public Color Color
        {
            get
            {
                // A steady colour per name, so the same chip always looks the same.
                int h = 17;
                foreach (char ch in name) h = h * 31 + ch;
                float hue = (h & 0xFFFF) / 65535f;
                return Color.HSVToRGB(hue, 0.42f, 0.5f);
            }
        }
    }

    [Serializable]
    class ChipLibraryFile
    {
        public List<ChipDef> chips = new List<ChipDef>();
    }

    /// <summary>The player's chip library, stored in chips.json next to the save slots.</summary>
    public static class Chips
    {
        public const int MaxChips = 16;
        public const int MaxPins = 8;
        public const int MaxNameLength = 12;
        const int MaxDepth = 8; // chips inside chips inside chips...

        static List<ChipDef> _all;

        public static string LibraryPath => Path.Combine(Application.persistentDataPath, "chips.json");

        public static List<ChipDef> All
        {
            get
            {
                if (_all == null) Load();
                return _all;
            }
        }

        /// <summary>Finds a chip by name: the built-in ones first, then yours.</summary>
        public static ChipDef Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var builtin = Builtins.Find(name);
            if (builtin != null) return builtin;
            foreach (var c in All) if (string.Equals(c.name, name, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        static void Load()
        {
            _all = new List<ChipDef>();
            try
            {
                if (!File.Exists(LibraryPath)) return;
                var file = JsonUtility.FromJson<ChipLibraryFile>(File.ReadAllText(LibraryPath));
                if (file?.chips == null) return;
                foreach (var c in file.chips)
                    if (c != null && !string.IsNullOrEmpty(c.name) && c.inputs != null && c.outputs != null
                        && c.inputIds != null && c.outputIds != null && c.circuit != null)
                        _all.Add(c);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not read chips: {e.Message}");
            }
        }

        static bool Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
                string tmp = LibraryPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(new ChipLibraryFile { chips = _all }, true));
                if (File.Exists(LibraryPath)) File.Delete(LibraryPath);
                File.Move(tmp, LibraryPath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not save chips: {e.Message}");
                return false;
            }
        }

        public static string CleanName(string name)
        {
            name = (name ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength).Trim();
            return name;
        }

        /// <summary>
        /// Turns the board into a chip. Returns null on success, or a message saying what's wrong.
        /// Making a chip with an existing name replaces it, like redefining a function.
        /// </summary>
        public static string Make(string name, Circuit circuit, out ChipDef made)
        {
            made = null;
            name = CleanName(name);
            if (name.Length == 0) return "Give the chip a name.";
            if (Builtins.Find(name) != null) return $"\"{name}\" is the name of a built-in chip. Pick another.";

            var ins = new List<Part>();
            var outs = new List<Part>();
            foreach (var p in circuit.Parts)
            {
                if (PartInfo.IsInputDevice(p.Type)) ins.Add(p);
                else if (p.Type == PartType.Lamp) outs.Add(p);
            }
            if (outs.Count == 0) return "A chip needs at least one LAMP: lamps become its outputs.";
            if (ins.Count > MaxPins || outs.Count > MaxPins) return $"A chip can have at most {MaxPins} inputs and {MaxPins} outputs.";

            // Pins go top to bottom (left to right for parts on the same row).
            Comparison<Part> order = (a, b) => a.Cell.y != b.Cell.y ? b.Cell.y.CompareTo(a.Cell.y) : a.Cell.x.CompareTo(b.Cell.x);
            ins.Sort(order);
            outs.Sort(order);

            // A chip can't contain itself, even by way of another chip.
            foreach (var p in circuit.Parts)
                if (p.Type == PartType.Chip && (string.Equals(p.ChipName, name, StringComparison.OrdinalIgnoreCase) || Uses(p.Def, name, 0)))
                    return $"\"{name}\" can't contain itself. Pick a different name.";

            var existing = Find(name);
            if (existing == null && All.Count >= MaxChips) return $"Your library is full ({MaxChips} chips). Delete one first.";

            var def = new ChipDef
            {
                name = existing?.name ?? name,
                inputs = PinNames(ins, "In"),
                outputs = PinNames(outs, "Out"),
                inputIds = ins.ConvertAll(p => p.Id).ToArray(),
                outputIds = outs.ConvertAll(p => p.Id).ToArray(),
                circuit = SaveSystem.ToData(circuit),
            };
            if (existing != null) All[All.IndexOf(existing)] = def;
            else All.Add(def);
            if (!Save()) return "Could not save the chip.";
            made = def;
            return null;
        }

        static string[] PinNames(List<Part> parts, string prefix)
        {
            var names = new string[parts.Count];
            for (int i = 0; i < parts.Count; i++)
                names[i] = string.IsNullOrEmpty(parts[i].Label) ? $"{prefix}{i + 1}" : parts[i].Label;
            return names;
        }

        /// <summary>True if the chip (or any chip inside it) is called <paramref name="name"/>.</summary>
        public static bool Uses(ChipDef def, string name, int depth)
        {
            if (def == null || depth > MaxDepth) return false;
            foreach (var pd in def.circuit.parts)
            {
                if (pd.type != (int)PartType.Chip) continue;
                if (string.Equals(pd.chip, name, StringComparison.OrdinalIgnoreCase)) return true;
                if (Uses(Find(pd.chip), name, depth + 1)) return true;
            }
            return false;
        }

        /// <summary>True if the chip has another chip inside it.</summary>
        public static bool HasChipInside(ChipDef def)
        {
            foreach (var pd in def.circuit.parts) if (pd.type == (int)PartType.Chip) return true;
            return false;
        }

        public static bool Delete(ChipDef def)
        {
            if (!All.Remove(def)) return false;
            return Save();
        }

        /// <summary>Names of other chips that use this one inside them.</summary>
        public static List<string> UsedBy(ChipDef def)
        {
            var list = new List<string>();
            foreach (var c in All)
                if (c != def && Uses(c, def.name, 0)) list.Add(c.name);
            return list;
        }

        internal static int Depth => MaxDepth;
    }

    /// <summary>
    /// The logic inside one placed chip: a small copy of the circuit it was made from, without any graphics.
    /// It follows the same rules as the board (every part takes one tick), so a chip behaves exactly
    /// like the gates it was built from.
    /// </summary>
    public class ChipSim
    {
        class Node
        {
            public PartType Type;
            public int[] SrcNode, SrcPin;   // where each input pin's wire comes from (-1 = nothing)
            public bool[] Out, Next, In;
            public bool State, LastPulse, ClockState;
            public int ClockCounter;
            public bool InitialState;
            public bool[] InitialOut;
            public ChipSim Sub;
            public int Param;      // clock speed
            public int[] Program;  // ROM
            public int Number, InitialNumber; // NUMBER (a constant inside a chip), RANDOM, COUNTER
            public bool LastDown, DotB;
            public PixelScreen Screen;
        }

        Node[] _nodes;
        int[] _inputNodes, _outputNodes;

        public static ChipSim Build(ChipDef def, int depth = 0)
        {
            if (def == null || depth > Chips.Depth) return null;
            var sim = new ChipSim();
            var index = new Dictionary<int, int>();
            var nodes = new List<Node>();
            foreach (var pd in def.circuit.parts)
            {
                if (!Enum.IsDefined(typeof(PartType), pd.type)) continue;
                var type = (PartType)pd.type;
                ChipSim sub = null;
                int ins, outs;
                if (type == PartType.Chip)
                {
                    var inner = Chips.Find(pd.chip);
                    sub = Build(inner, depth + 1);
                    if (sub == null) continue;
                    ins = inner.inputs.Length;
                    outs = inner.outputs.Length;
                }
                else
                {
                    ins = PartInfo.InputCount(type, pd.param);
                    outs = PartInfo.OutputCount(type, pd.param);
                }
                var n = new Node
                {
                    Type = type, Sub = sub,
                    SrcNode = new int[ins], SrcPin = new int[ins], In = new bool[ins],
                    Out = new bool[outs], Next = new bool[outs],
                    InitialState = pd.state && PartInfo.SavesState(type),
                    Param = pd.param,
                    Program = type == PartType.Rom ? Isa.FromHex(pd.rom) : null,
                    Number = pd.num, InitialNumber = pd.num,
                    Screen = type == PartType.Screen ? new PixelScreen() : null,
                };
                for (int i = 0; i < ins; i++) n.SrcNode[i] = -1;
                if (outs > 0 && (PartInfo.IsGate(type) || PartInfo.IsMemory(type))) n.Out[0] = pd.state;
                n.InitialOut = (bool[])n.Out.Clone();
                n.State = n.InitialState;
                index[pd.id] = nodes.Count;
                nodes.Add(n);
            }
            foreach (var wd in def.circuit.wires)
            {
                if (!index.TryGetValue(wd.fromPart, out int a) || !index.TryGetValue(wd.toPart, out int b)) continue;
                if (wd.fromPin < 0 || wd.fromPin >= nodes[a].Out.Length || wd.toPin < 0 || wd.toPin >= nodes[b].In.Length) continue;
                nodes[b].SrcNode[wd.toPin] = a;
                nodes[b].SrcPin[wd.toPin] = wd.fromPin;
                if (wd.toPin >= 6 && wd.toPin < 12) nodes[b].DotB = true;
            }
            sim._nodes = nodes.ToArray();
            sim._inputNodes = Map(def.inputIds, index);
            sim._outputNodes = Map(def.outputIds, index);
            return sim;
        }

        static int[] Map(int[] ids, Dictionary<int, int> index)
        {
            var r = new int[ids.Length];
            for (int i = 0; i < ids.Length; i++) r[i] = index.TryGetValue(ids[i], out int n) ? n : -1;
            return r;
        }

        /// <summary>Back to how it was when the chip was made: memory forgets, clocks restart.</summary>
        public void Reset()
        {
            foreach (var n in _nodes)
            {
                n.State = n.InitialState;
                n.LastPulse = n.LastDown = n.ClockState = false;
                n.Number = n.InitialNumber;
                n.Screen?.Reset();
                n.ClockCounter = 0;
                Array.Copy(n.InitialOut, n.Out, n.Out.Length);
                Array.Clear(n.Next, 0, n.Next.Length);
                Array.Clear(n.In, 0, n.In.Length);
                n.Sub?.Reset();
            }
        }

        /// <summary>
        /// One tick. The chip's input pins drive its switches straight away, and the outputs are the
        /// values reaching its lamps after the tick, so a chip with one gate inside reacts in one tick, like the gate.
        /// </summary>
        public void Tick(bool[] inputs, bool[] outputs)
        {
            for (int i = 0; i < _inputNodes.Length; i++)
            {
                int n = _inputNodes[i];
                if (n >= 0 && _nodes[n].Out.Length > 0) _nodes[n].Out[0] = i < inputs.Length && inputs[i];
            }

            foreach (var n in _nodes)
                for (int i = 0; i < n.In.Length; i++)
                    n.In[i] = n.SrcNode[i] >= 0 && _nodes[n.SrcNode[i]].Out[n.SrcPin[i]];

            foreach (var n in _nodes)
            {
                switch (n.Type)
                {
                    case PartType.Switch:
                    case PartType.Button:
                        n.Next[0] = n.Out[0]; // set from the chip's inputs above
                        break;
                    case PartType.Clock:
                        if (++n.ClockCounter >= Part.HalfPeriodFor(n.Param)) { n.ClockCounter = 0; n.ClockState = !n.ClockState; }
                        n.Next[0] = n.ClockState;
                        break;
                    case PartType.Toggle:
                        if (n.In[1]) n.State = false;
                        else if (n.LastPulse && !n.In[0]) n.State = !n.State;
                        n.LastPulse = n.In[0];
                        n.Next[0] = n.State;
                        break;
                    case PartType.Memory:
                        if (n.In[1]) n.State = n.In[0];
                        n.Next[0] = n.State;
                        break;
                    case PartType.Chip:
                        n.Sub.Tick(n.In, n.Next);
                        break;
                    case PartType.Rom:
                        int addr = (n.In[0] ? 8 : 0) | (n.In[1] ? 4 : 0) | (n.In[2] ? 2 : 0) | (n.In[3] ? 1 : 0);
                        Isa.ToPins(n.Program[addr], n.Next);
                        break;
                    case PartType.Screen:
                        n.Screen.Tick(n.In, n.DotB);
                        n.Next[0] = n.Screen.Hit;
                        break;
                    case PartType.Random:
                        if (n.In[0] && !n.LastPulse) n.Number = Gadgets.Roll(n.Next.Length);
                        n.LastPulse = n.In[0];
                        goto case PartType.Number;
                    case PartType.Counter:
                        n.Number = Gadgets.Count(n.Number, (1 << n.Next.Length) - 1, n.In[0] && !n.LastPulse, n.In[1] && !n.LastDown, n.In[2]);
                        n.LastPulse = n.In[0];
                        n.LastDown = n.In[1];
                        goto case PartType.Number;
                    case PartType.Number:
                        for (int i = 0; i < n.Next.Length; i++) n.Next[i] = (n.Number & PartInfo.BitValue(n.Next.Length, i)) != 0;
                        break;
                    case PartType.Lamp:
                    case PartType.Buzzer:
                    case PartType.Display:
                    case PartType.Decimal:
                    case PartType.Keypad: // nothing can press it in there
                        break;
                    default:
                        n.Next[0] = PartInfo.Eval(n.Type, n.In.Length > 0 && n.In[0], n.In.Length > 1 && n.In[1]);
                        break;
                }
            }

            foreach (var n in _nodes)
                for (int i = 0; i < n.Out.Length; i++) n.Out[i] = n.Next[i];

            for (int o = 0; o < outputs.Length; o++)
            {
                int n = o < _outputNodes.Length ? _outputNodes[o] : -1;
                var lamp = n >= 0 ? _nodes[n] : null;
                outputs[o] = lamp != null && lamp.SrcNode[0] >= 0 && _nodes[lamp.SrcNode[0]].Out[lamp.SrcPin[0]];
            }
        }
    }
}
