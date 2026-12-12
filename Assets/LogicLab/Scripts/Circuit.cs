using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Owns all parts and wires and runs the simulation.
    /// Every tick, each gate reads its inputs and updates its output, so a signal
    /// takes one tick per gate to travel. That delay is what makes feedback loops
    /// (latches, oscillators) work instead of freezing the game.
    /// </summary>
    public class Circuit : MonoBehaviour
    {
        public const float TickRate = 20f;

        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Wire> Wires = new List<Wire>();
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f, 8f };

        public bool Paused;
        public long TickCount;
        public int SpeedIndex = 2; // 1x
        public float Speed => Speeds[SpeedIndex];

        /// <summary>True while the challenge tester runs ticks instantly, so buzzers stay quiet.</summary>
        public static bool Silent;

        int _nextId = 1;
        float _accumulator;
        Transform _partRoot, _wireRoot;

        void Awake()
        {
            _partRoot = new GameObject("Parts").transform;
            _wireRoot = new GameObject("Wires").transform;
        }

        void Update()
        {
            if (Paused) return;
            _accumulator += Time.deltaTime * TickRate * Speed;
            const int maxSteps = 20;
            int steps = 0;
            while (_accumulator >= 1f && steps < maxSteps)
            {
                Tick();
                _accumulator -= 1f;
                steps++;
            }
            if (steps == maxSteps) _accumulator = 0f; // don't spiral if the game hitches
        }

        public void Tick()
        {
            // 1. Every input pin reads the wire feeding it.
            foreach (var p in Parts)
                foreach (var pin in p.Inputs)
                    pin.Value = pin.InWire != null && pin.InWire.From.Value;
            // 2. Every part decides its next output.
            foreach (var p in Parts) p.ComputeNext();
            // 3. Outputs change all at once.
            foreach (var p in Parts) p.ApplyNext();
            TickCount++;
        }

        // ---------------------------------------------------------------- building

        public Part AddPart(PartType type, Vector2Int cell, int id = 0, bool animate = true, ChipDef chip = null, int param = 0)
        {
            if (id <= 0) id = _nextId;
            _nextId = Mathf.Max(_nextId, id + 1);
            var go = new GameObject();
            go.transform.SetParent(_partRoot, false);
            var part = go.AddComponent<Part>();
            part.Build(type, id, cell, animate, chip, param);
            Parts.Add(part);
            return part;
        }

        public void RemovePart(Part part)
        {
            foreach (var w in new List<Wire>(part.AllWires())) RemoveWire(w);
            Parts.Remove(part);
            Destroy(part.gameObject);
        }

        /// <summary>Connects two pins (in either order). Returns null if the pins can't be joined.</summary>
        public Wire Connect(Pin a, Pin b)
        {
            if (a == null || b == null || a == b || a.IsInput == b.IsInput) return null;
            Pin from = a.IsInput ? b : a;
            Pin to = a.IsInput ? a : b;
            if (to.InWire != null)
            {
                if (to.InWire.From == from) return null; // already connected
                RemoveWire(to.InWire); // an input can only listen to one wire
            }
            var go = new GameObject();
            go.transform.SetParent(_wireRoot, false);
            var wire = go.AddComponent<Wire>();
            wire.Init(from, to);
            from.OutWires.Add(wire);
            to.InWire = wire;
            Wires.Add(wire);
            return wire;
        }

        public void RemoveWire(Wire wire)
        {
            if (wire == null) return;
            wire.From?.OutWires.Remove(wire);
            if (wire.To != null && wire.To.InWire == wire)
            {
                wire.To.InWire = null;
                wire.To.Value = false;
            }
            Wires.Remove(wire);
            Destroy(wire.gameObject);
        }

        public void Clear(bool keepLocked)
        {
            foreach (var p in new List<Part>(Parts))
                if (!keepLocked || !p.Locked) RemovePart(p);
            if (!keepLocked)
            {
                _nextId = 1;
                TickCount = 0;
            }
        }

        // ---------------------------------------------------------------- queries

        /// <summary>True if a part of the given half-size fits at <paramref name="cell"/> without overlapping another.</summary>
        public bool CanPlace(Vector2Int cell, float halfW, float halfH, Part ignore = null)
        {
            foreach (var p in Parts)
            {
                if (p == ignore) continue;
                if (Mathf.Abs(p.Cell.x - cell.x) < p.HalfW + halfW && Mathf.Abs(p.Cell.y - cell.y) < p.HalfH + halfH) return false;
            }
            return true;
        }

        public bool CanPlace(Vector2Int cell, Part ignore = null) =>
            CanPlace(cell, ignore != null ? ignore.HalfW : 1f, ignore != null ? ignore.HalfH : 1f, ignore);

        public Part PartAt(Vector2 world)
        {
            foreach (var p in Parts)
            {
                Vector2 d = world - (Vector2)p.transform.position;
                if (Mathf.Abs(d.x) <= p.HalfW - 0.1f && Mathf.Abs(d.y) <= p.HalfH - 0.1f) return p;
            }
            return null;
        }

        public Pin PinAt(Vector2 world, float radius = 0.32f)
        {
            Pin best = null;
            float bestD = radius;
            foreach (var p in Parts)
            {
                foreach (var pin in p.Inputs) Check(pin);
                foreach (var pin in p.Outputs) Check(pin);
            }
            return best;

            void Check(Pin pin)
            {
                float d = Vector2.Distance(world, pin.Position);
                if (d < bestD) { bestD = d; best = pin; }
            }
        }

        public Wire WireAt(Vector2 world, float tolerance = 0.18f)
        {
            Wire best = null;
            float bestD = tolerance;
            foreach (var w in Wires)
            {
                float d = w.DistanceTo(world);
                if (d < bestD) { bestD = d; best = w; }
            }
            return best;
        }

        public Part FindPart(int id)
        {
            foreach (var p in Parts) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Runs ticks instantly (used by the challenge tester).</summary>
        public void RunTicks(int n)
        {
            Silent = true;
            try { for (int i = 0; i < n; i++) Tick(); }
            finally { Silent = false; }
        }

        /// <summary>True if a signal leaving <paramref name="from"/> can travel around and reach it again.</summary>
        public bool HasLoopThrough(Part from)
        {
            var seen = new HashSet<Part>();
            var stack = new Stack<Part>();
            foreach (var o in from.Outputs) foreach (var w in o.OutWires) stack.Push(w.To.Owner);
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                if (p == from) return true;
                if (!seen.Add(p)) continue;
                foreach (var o in p.Outputs) foreach (var w in o.OutWires) stack.Push(w.To.Owner);
            }
            return false;
        }
    }
}
