using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>Connects one output pin to one input pin and draws itself as a right-angled line.</summary>
    public class Wire : MonoBehaviour
    {
        public Pin From; // an output pin
        public Pin To;   // an input pin

        /// <summary>Little glowing "data packets" that run along wires carrying ON. Toggle in Settings.</summary>
        public static bool ShowPulses = true;
        const float PulseSpeed = 5f;     // world units per second (scaled by the simulation speed)
        const float PulseSpacing = 2.5f; // world units between packets
        const int MaxPulses = 12;

        LineRenderer _line;
        readonly List<Vector3> _points = new List<Vector3>();
        readonly List<SpriteRenderer> _pulses = new List<SpriteRenderer>();
        float _length, _phase;
        bool _hover;

        public bool Value => From != null && From.Value;

        public void Init(Pin from, Pin to)
        {
            From = from;
            To = to;
            name = $"Wire {from.Owner.Id}->{to.Owner.Id}";
            _line = CreateLine(gameObject, 0);
            Redraw();
        }

        public static LineRenderer CreateLine(GameObject go, int order)
        {
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Art.SpriteMat;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.1f;
            lr.numCornerVertices = 3;
            lr.numCapVertices = 3;
            lr.sortingOrder = order;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        /// <summary>Builds a tidy orthogonal path from an output (on the right of a part) to an input (on the left).</summary>
        public static void Route(Vector3 a, Vector3 b, List<Vector3> pts)
        {
            pts.Clear();
            pts.Add(a);
            if (b.x >= a.x + 0.6f)
            {
                float midX = Mathf.Round((a.x + b.x) * 0.5f * 2f) / 2f;
                pts.Add(new Vector3(midX, a.y));
                pts.Add(new Vector3(midX, b.y));
            }
            else
            {
                // Target is behind us: loop around.
                float midY = (a.y + b.y) * 0.5f;
                if (Mathf.Abs(a.y - b.y) < 2.5f) midY = Mathf.Min(a.y, b.y) - 1.5f;
                pts.Add(new Vector3(a.x + 0.5f, a.y));
                pts.Add(new Vector3(a.x + 0.5f, midY));
                pts.Add(new Vector3(b.x - 0.5f, midY));
                pts.Add(new Vector3(b.x - 0.5f, b.y));
            }
            pts.Add(b);
        }

        public void Redraw()
        {
            if (From == null || To == null) return;
            Route(From.Position, To.Position, _points);
            _line.positionCount = _points.Count;
            _line.SetPositions(_points.ToArray());
            _length = 0f;
            for (int i = 0; i < _points.Count - 1; i++) _length += Vector3.Distance(_points[i], _points[i + 1]);
        }

        Vector3 PointAt(float d)
        {
            for (int i = 0; i < _points.Count - 1; i++)
            {
                float seg = Vector3.Distance(_points[i], _points[i + 1]);
                if (d <= seg) return Vector3.Lerp(_points[i], _points[i + 1], seg < 1e-5f ? 0f : d / seg);
                d -= seg;
            }
            return _points.Count > 0 ? _points[_points.Count - 1] : transform.position;
        }

        void UpdatePulses(bool on)
        {
            int want = on && ShowPulses && _length > 0.01f
                ? Mathf.Clamp(Mathf.FloorToInt(_length / PulseSpacing) + 1, 1, MaxPulses)
                : 0;
            while (_pulses.Count < want)
                _pulses.Add(Art.MakeSprite(transform, "Pulse", Art.Glow, new Color(0.75f, 1f, 0.85f, 0.9f), new Vector2(0.42f, 0.42f), 2));
            for (int i = 0; i < _pulses.Count; i++) _pulses[i].enabled = i < want;
            if (want == 0) return;

            var gm = GameManager.I;
            float speed = gm != null && gm.Circuit != null ? (gm.Circuit.Paused ? 0f : gm.Circuit.Speed) : 1f;
            _phase = (_phase + Time.deltaTime * PulseSpeed * Mathf.Sqrt(speed)) % PulseSpacing;
            for (int i = 0; i < want; i++)
            {
                float d = _phase + i * PulseSpacing;
                if (d > _length) { _pulses[i].enabled = false; continue; }
                _pulses[i].transform.position = PointAt(d);
            }
        }

        public float DistanceTo(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _points.Count - 1; i++)
                best = Mathf.Min(best, DistToSegment(p, _points[i], _points[i + 1]));
            return best;
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        public void SetHover(bool hover) => _hover = hover;

        void Update()
        {
            Color c = Value ? Art.SignalOn : Art.WireOff;
            if (_hover) c = Color.Lerp(c, Art.Danger, 0.6f);
            _line.startColor = _line.endColor = c;
            _line.widthMultiplier = Value ? 0.13f : 0.1f;
            UpdatePulses(Value);
        }
    }
}
