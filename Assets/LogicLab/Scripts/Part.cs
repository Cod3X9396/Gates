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

    /// <summary>One placed component on the board: a gate, switch, clock or lamp.</summary>
    public class Part : MonoBehaviour
    {
        public const float Size = 2f;      // footprint in grid cells
        public const int ClockHalfPeriod = 10; // ticks per half cycle (20 ticks/s => 1 Hz)

        public PartType Type;
        public int Id;
        public Vector2Int Cell;
        public bool Locked;     // challenge terminals can't be moved or deleted
        public string Label;    // e.g. "A", "B", "Sum"
        public bool State;      // switch on/off

        public Pin[] Inputs;
        public Pin[] Outputs;

        bool[] _next;
        int _clockCounter;
        bool _clockState;

        SpriteRenderer _body, _glow, _outline;
        TextMesh _mainText;
        float _pop;      // placement pop animation
        float _flash;    // brief flash when toggled
        bool _hover;

        public void Build(PartType type, int id, Vector2Int cell)
        {
            Type = type;
            Id = id;
            name = $"{type} #{id}";
            SetCell(cell);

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
                case PartType.Clock:
                    _mainText = Art.MakeText(transform, "CLK", new Vector3(0, 0.05f, 0), 0.45f, Art.TextColor, 30);
                    break;
                case PartType.Lamp:
                    break;
                default:
                    _mainText = Art.MakeText(transform, PartInfo.Name(type), Vector3.zero, 0.42f, Color.white, 30);
                    break;
            }

            Inputs = MakePins(PartInfo.InputCount(type), true);
            Outputs = MakePins(PartInfo.OutputCount(type), false);
            _next = new bool[Outputs.Length];
            _pop = 0f;
            transform.localScale = Vector3.one * 0.6f;
        }

        public void SetLabel(string label)
        {
            Label = label;
            if (string.IsNullOrEmpty(label)) return;
            Art.MakeText(transform, label, new Vector3(0, 1.35f, 0), 0.5f, new Color(1f, 0.9f, 0.55f), 30);
        }

        public void SetCell(Vector2Int cell)
        {
            Cell = cell;
            transform.position = new Vector3(cell.x, cell.y, 0);
        }

        Pin[] MakePins(int count, bool input)
        {
            var pins = new Pin[count];
            for (int i = 0; i < count; i++)
            {
                float y = count == 1 ? 0f : (i == 0 ? 0.5f : -0.5f);
                var go = new GameObject(input ? $"In{i}" : $"Out{i}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(input ? -1f : 1f, y, 0);
                Art.MakeSprite(go.transform, "Ring", Art.Circle, new Color(0.05f, 0.06f, 0.08f), new Vector2(0.42f, 0.42f), 19);
                var dot = Art.MakeSprite(go.transform, "Dot", Art.Circle, Art.SignalOff, new Vector2(0.3f, 0.3f), 20);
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

        /// <summary>Simulation step 1: work out next outputs from the current inputs.</summary>
        public void ComputeNext()
        {
            switch (Type)
            {
                case PartType.Switch:
                    _next[0] = State;
                    break;
                case PartType.Clock:
                    if (++_clockCounter >= ClockHalfPeriod)
                    {
                        _clockCounter = 0;
                        _clockState = !_clockState;
                    }
                    _next[0] = _clockState;
                    break;
                case PartType.Lamp:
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

        public bool LampLit => Type == PartType.Lamp && Inputs[0].Value;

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
                case PartType.Clock:
                    _mainText.color = Outputs[0].Value ? Art.SignalOn : Art.TextDim;
                    break;
                case PartType.Lamp:
                    bool lit = LampLit;
                    _body.color = Color.Lerp(_body.color, lit ? new Color(1f, 0.88f, 0.35f) : new Color(0.3f, 0.32f, 0.38f), Time.deltaTime * 18f);
                    var g = _glow.color;
                    g.a = Mathf.Lerp(g.a, lit ? 0.55f : 0f, Time.deltaTime * 12f);
                    _glow.color = g;
                    break;
            }

            float outlineAlpha = _hover ? 0.35f : (Locked ? 0.12f : 0f);
            _outline.color = new Color(1, 1, 1, Mathf.Lerp(_outline.color.a, outlineAlpha, Time.deltaTime * 15f));
        }
    }
}
