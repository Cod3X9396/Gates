using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// The parts picked with a Shift+drag box, plus copy and paste.
    /// <see cref="Board"/> tells it about the mouse and keyboard.
    /// </summary>
    public class Selection
    {
        GameManager Gm => GameManager.I;
        Circuit Circuit => Gm.Circuit;

        readonly List<Part> _parts = new List<Part>();
        Vector2 _boxStart;
        SpriteRenderer _box;

        // Kept as text, so it survives switching boards.
        static string _clipboard;

        public int Count => _parts.Count;
        public bool Contains(Part p) => p != null && p.Selected;

        // ---------------------------------------------------------------- choosing

        public void Clear()
        {
            foreach (var p in _parts) if (p != null) p.Selected = false;
            _parts.Clear();
        }

        /// <summary>Forgets a part that's about to be removed from the board.</summary>
        public void Forget(Part p) => _parts.Remove(p);

        void Add(Part p)
        {
            // Challenge switches and lamps are fixed in place, so they can't be part of a group.
            if (p == null || p.Locked || p.Selected) return;
            p.Selected = true;
            _parts.Add(p);
        }

        public void Flip(Part p)
        {
            if (!Contains(p)) { Add(p); return; }
            p.Selected = false;
            _parts.Remove(p);
        }

        public void SelectAll()
        {
            foreach (var p in Circuit.Parts) Add(p);
        }

        public void BeginBox(Vector2 at)
        {
            _boxStart = at;
            if (_box == null) _box = Art.MakeSprite(null, "SelectBox", Art.Square, new Color(0.35f, 0.65f, 1f, 0.16f), Vector2.one, 45);
            _box.gameObject.SetActive(true);
            DragBox(at);
        }

        public void DragBox(Vector2 to)
        {
            Vector2 min = Vector2.Min(_boxStart, to), max = Vector2.Max(_boxStart, to);
            _box.transform.position = (min + max) / 2f;
            _box.transform.localScale = new Vector3(Mathf.Max(0.02f, max.x - min.x), Mathf.Max(0.02f, max.y - min.y), 1f);

            Clear();
            foreach (var p in Circuit.Parts)
            {
                var c = p.Cell;
                if (c.x + p.HalfW > min.x && c.x - p.HalfW < max.x && c.y + p.HalfH > min.y && c.y - p.HalfH < max.y) Add(p);
            }
        }

        public void EndBox()
        {
            if (_box != null) _box.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- moving and deleting

        /// <summary>True if nothing is in the way of moving the whole group by <paramref name="delta"/>.</summary>
        public bool CanMove(Vector2Int delta)
        {
            foreach (var p in _parts)
            {
                var c = p.Cell + delta;
                foreach (var other in Circuit.Parts)
                {
                    if (other.Selected) continue;
                    if (Mathf.Abs(other.Cell.x - c.x) < other.HalfW + p.HalfW && Mathf.Abs(other.Cell.y - c.y) < other.HalfH + p.HalfH) return false;
                }
            }
            return true;
        }

        public void Move(Vector2Int delta)
        {
            foreach (var p in _parts) p.SetCell(p.Cell + delta);
            foreach (var p in _parts) p.RedrawWires();
        }

        public void Delete()
        {
            if (Count == 0) return;
            Gm.RecordUndo();
            var doomed = _parts.ToArray();
            Gm.Board.ResetInteraction(); // also clears the selection
            foreach (var p in doomed) Circuit.RemovePart(p);
            Gm.Hud.Toast($"Deleted {Plural(doomed.Length)}. (Ctrl+Z to undo)");
            Sfx.Play("delete");
        }

        public static string Plural(int n) => n == 1 ? "1 part" : $"{n} parts";

        // ---------------------------------------------------------------- copy and paste

        /// <summary>Copies the selected parts (or just <paramref name="hovered"/> if none are selected) and the wires between them.</summary>
        public bool Copy(Part hovered)
        {
            var what = new List<Part>(_parts);
            if (what.Count == 0 && hovered != null && !hovered.Locked) what.Add(hovered);
            if (what.Count == 0)
            {
                Gm.Hud.Toast("Nothing selected. Hold Shift and drag a box around some parts first.");
                return false;
            }
            _clipboard = JsonUtility.ToJson(SaveSystem.ToData(Circuit, what));
            Gm.Hud.Toast($"Copied {Plural(what.Count)}. Ctrl+V to paste.");
            Sfx.Play("click");
            return true;
        }

        public void Cut(Part hovered)
        {
            if (Count == 0) Add(hovered);
            if (Copy(null)) Delete();
        }

        /// <summary>Copies and pastes in one go, leaving whatever was copied before alone.</summary>
        public void Duplicate(Part hovered, Vector2Int near)
        {
            string keep = _clipboard;
            if (Copy(hovered)) Paste(near);
            _clipboard = keep;
        }

        /// <summary>Adds the copied parts centred on a cell, or as close to it as they fit, and selects them.</summary>
        public void Paste(Vector2Int at)
        {
            if (string.IsNullOrEmpty(_clipboard)) { Gm.Hud.Toast("Nothing copied yet. Select some parts and press Ctrl+C."); return; }
            var data = JsonUtility.FromJson<CircuitData>(_clipboard);

            // In a challenge, leave out parts that aren't allowed there.
            int all = data.parts.Count;
            if (Gm.Active != null)
                data.parts.RemoveAll(p => p.type == (int)PartType.Chip ? !Gm.Active.IsAllowedChip(p.chip) : !Gm.IsAllowed((PartType)p.type));
            int skipped = all - data.parts.Count;
            if (data.parts.Count == 0) { Refuse("Those parts aren't allowed in this challenge."); return; }

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (var p in data.parts)
            {
                var def = p.type == (int)PartType.Chip ? Chips.Find(p.chip) : null;
                var half = def != null ? new Vector2(Part.ChipHalfW, Part.ChipHalfH(def)) : PartInfo.HalfSize((PartType)p.type, p.param);
                min = Vector2.Min(min, new Vector2(p.x, p.y) - half);
                max = Vector2.Max(max, new Vector2(p.x, p.y) + half);
            }
            var centre = (min + max) / 2f;
            var offset = at - new Vector2Int(Mathf.RoundToInt(centre.x), Mathf.RoundToInt(centre.y));
            if (!FindRoom(min, max, ref offset)) { Refuse("There's no room to paste here. Try an emptier spot."); return; }

            Gm.RecordUndo();
            Gm.Board.SetTool(Board.ToolMode.Select);
            Clear();
            foreach (var p in SaveSystem.Spawn(Circuit, data, offset, false)) Add(p);
            Gm.Hud.Toast($"Pasted {Plural(Count)}. Drag to move them." + (skipped > 0 ? $"  ({skipped} not allowed here)" : ""));
            Sfx.Play("place");
        }

        void Refuse(string why)
        {
            Gm.Hud.Toast(why, Art.Danger);
            Sfx.Play("error");
        }

        /// <summary>
        /// Looks in growing squares around the wanted spot for the nearest place the whole group fits.
        /// The group is treated as one solid block, so a copy never gets tangled up in other circuits.
        /// </summary>
        bool FindRoom(Vector2 min, Vector2 max, ref Vector2Int offset)
        {
            for (int ring = 0; ring <= 80; ring++)
            {
                bool found = false;
                int bestD = int.MaxValue;
                var best = offset;
                for (int dx = -ring; dx <= ring; dx++)
                    for (int dy = -ring; dy <= ring; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring) continue;
                        int d = dx * dx + dy * dy;
                        var tryAt = offset + new Vector2Int(dx, dy);
                        if (d >= bestD || !IsFree(min + tryAt, max + tryAt)) continue;
                        found = true;
                        bestD = d;
                        best = tryAt;
                    }
                if (found) { offset = best; return true; }
            }
            return false;
        }

        bool IsFree(Vector2 min, Vector2 max)
        {
            foreach (var p in Circuit.Parts)
                if (p.Cell.x + p.HalfW > min.x && p.Cell.x - p.HalfW < max.x && p.Cell.y + p.HalfH > min.y && p.Cell.y - p.HalfH < max.y) return false;
            return true;
        }
    }
}
