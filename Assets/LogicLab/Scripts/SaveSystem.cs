using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LogicLab
{
    [Serializable]
    public class PartData
    {
        public int id;
        public int type;
        public int x, y;
        public bool state;
        public bool locked;
        public string label;
    }

    [Serializable]
    public class WireData
    {
        public int fromPart, fromPin, toPart, toPin;
    }

    [Serializable]
    public class CircuitData
    {
        public List<PartData> parts = new List<PartData>();
        public List<WireData> wires = new List<WireData>();
    }

    /// <summary>One of the five named save slots, as written to disk.</summary>
    [Serializable]
    public class SlotFile
    {
        public string name;
        public string savedAt; // ISO 8601, local time
        public int parts, wires;
        public CircuitData circuit = new CircuitData();
    }

    /// <summary>
    /// Saves and loads circuits as JSON: five named slots the player manages,
    /// plus an automatic "where you left off" save used when the game starts.
    /// Files live in Application.persistentDataPath
    /// (on Windows: %USERPROFILE%\AppData\LocalLow\LogicLab\Logic Lab).
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 5;
        public const int MaxNameLength = 24;

        public static string AutosavePath => Path.Combine(Application.persistentDataPath, "autosave.json");
        static string LegacySandboxPath => Path.Combine(Application.persistentDataPath, "sandbox.json");
        public static string SlotPath(int slot) => Path.Combine(Application.persistentDataPath, $"slot{slot + 1}.json");

        // ---------------------------------------------------------------- circuit <-> data

        public static CircuitData ToData(Circuit c)
        {
            var data = new CircuitData();
            foreach (var p in c.Parts)
                data.parts.Add(new PartData
                {
                    id = p.Id, type = (int)p.Type, x = p.Cell.x, y = p.Cell.y,
                    state = p.Type == PartType.Switch && p.State, locked = p.Locked, label = p.Label
                });
            foreach (var w in c.Wires)
                data.wires.Add(new WireData
                {
                    fromPart = w.From.Owner.Id, fromPin = w.From.Index,
                    toPart = w.To.Owner.Id, toPin = w.To.Index
                });
            return data;
        }

        public static string ToJson(Circuit c) => JsonUtility.ToJson(ToData(c));

        public static void FromData(Circuit c, CircuitData data, bool animate = true)
        {
            c.Clear(false);
            if (data == null) return;
            foreach (var pd in data.parts)
            {
                if (!Enum.IsDefined(typeof(PartType), pd.type)) continue;
                var p = c.AddPart((PartType)pd.type, new Vector2Int(pd.x, pd.y), pd.id, animate);
                p.State = pd.state && p.Type == PartType.Switch;
                p.Locked = pd.locked;
                p.SetLabel(pd.label);
            }
            foreach (var wd in data.wires)
            {
                var a = c.FindPart(wd.fromPart);
                var b = c.FindPart(wd.toPart);
                if (a == null || b == null) continue;
                if (wd.fromPin < 0 || wd.toPin < 0 || wd.fromPin >= a.Outputs.Length || wd.toPin >= b.Inputs.Length) continue;
                c.Connect(a.Outputs[wd.fromPin], b.Inputs[wd.toPin]);
            }
        }

        public static void FromJson(Circuit c, string json, bool animate = true)
        {
            if (string.IsNullOrEmpty(json)) { c.Clear(false); return; }
            FromData(c, JsonUtility.FromJson<CircuitData>(json), animate);
        }

        // ---------------------------------------------------------------- autosave

        public static bool SaveAutosave(Circuit c) => TryWrite(AutosavePath, ToJson(c));

        public static bool LoadAutosave(Circuit c)
        {
            try
            {
                string path = File.Exists(AutosavePath) ? AutosavePath : LegacySandboxPath;
                if (!File.Exists(path)) return false;
                FromJson(c, File.ReadAllText(path));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not load autosave: {e.Message}");
                return false;
            }
        }

        // ---------------------------------------------------------------- named slots

        /// <summary>Reads a slot's file, or returns null if the slot is empty or unreadable.</summary>
        public static SlotFile ReadSlot(int slot)
        {
            try
            {
                string path = SlotPath(slot);
                if (!File.Exists(path)) return null;
                var file = JsonUtility.FromJson<SlotFile>(File.ReadAllText(path));
                if (file == null) return null;
                if (string.IsNullOrWhiteSpace(file.name)) file.name = $"Circuit {slot + 1}";
                return file;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not read slot {slot + 1}: {e.Message}");
                return null;
            }
        }

        public static bool SaveSlot(int slot, string name, Circuit c)
        {
            var data = ToData(c);
            var file = new SlotFile
            {
                name = CleanName(name, slot),
                savedAt = DateTime.Now.ToString("s"),
                parts = data.parts.Count,
                wires = data.wires.Count,
                circuit = data
            };
            return TryWrite(SlotPath(slot), JsonUtility.ToJson(file, true));
        }

        public static bool LoadSlot(int slot, Circuit c)
        {
            var file = ReadSlot(slot);
            if (file == null) return false;
            FromData(c, file.circuit);
            return true;
        }

        public static bool RenameSlot(int slot, string name)
        {
            var file = ReadSlot(slot);
            if (file == null) return false;
            file.name = CleanName(name, slot);
            return TryWrite(SlotPath(slot), JsonUtility.ToJson(file, true));
        }

        public static bool DeleteSlot(int slot)
        {
            try
            {
                string path = SlotPath(slot);
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not delete slot {slot + 1}: {e.Message}");
                return false;
            }
        }

        public static string CleanName(string name, int slot)
        {
            name = (name ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            return name.Length == 0 ? $"Circuit {slot + 1}" : name;
        }

        /// <summary>A friendly "saved at" string, e.g. "Today 14:05" or "3 Dec 2026".</summary>
        public static string FriendlyTime(string iso)
        {
            if (!DateTime.TryParse(iso, out var t)) return "";
            var today = DateTime.Today;
            if (t.Date == today) return "Today " + t.ToString("HH:mm");
            if (t.Date == today.AddDays(-1)) return "Yesterday " + t.ToString("HH:mm");
            return t.ToString("d MMM yyyy");
        }

        static bool TryWrite(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // Write to a temp file first so a crash mid-save can't wipe the old save.
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Logic Lab] Could not save {Path.GetFileName(path)}: {e.Message}");
                return false;
            }
        }
    }
}
