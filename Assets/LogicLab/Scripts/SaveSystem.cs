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

    /// <summary>Saves and loads circuits as JSON.</summary>
    public static class SaveSystem
    {
        public static string SandboxPath => Path.Combine(Application.persistentDataPath, "sandbox.json");

        public static string ToJson(Circuit c)
        {
            var data = new CircuitData();
            foreach (var p in c.Parts)
                data.parts.Add(new PartData
                {
                    id = p.Id, type = (int)p.Type, x = p.Cell.x, y = p.Cell.y,
                    state = p.State, locked = p.Locked, label = p.Label
                });
            foreach (var w in c.Wires)
                data.wires.Add(new WireData
                {
                    fromPart = w.From.Owner.Id, fromPin = w.From.Index,
                    toPart = w.To.Owner.Id, toPin = w.To.Index
                });
            return JsonUtility.ToJson(data, true);
        }

        public static void FromJson(Circuit c, string json)
        {
            c.Clear(false);
            if (string.IsNullOrEmpty(json)) return;
            var data = JsonUtility.FromJson<CircuitData>(json);
            if (data == null) return;
            foreach (var pd in data.parts)
            {
                if (!Enum.IsDefined(typeof(PartType), pd.type)) continue;
                var p = c.AddPart((PartType)pd.type, new Vector2Int(pd.x, pd.y), pd.id);
                p.State = pd.state;
                p.Locked = pd.locked;
                p.SetLabel(pd.label);
            }
            foreach (var wd in data.wires)
            {
                var a = c.FindPart(wd.fromPart);
                var b = c.FindPart(wd.toPart);
                if (a == null || b == null) continue;
                if (wd.fromPin >= a.Outputs.Length || wd.toPin >= b.Inputs.Length) continue;
                c.Connect(a.Outputs[wd.fromPin], b.Inputs[wd.toPin]);
            }
        }

        public static bool SaveSandbox(Circuit c)
        {
            try
            {
                File.WriteAllText(SandboxPath, ToJson(c));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not save: {e.Message}");
                return false;
            }
        }

        public static bool LoadSandbox(Circuit c)
        {
            try
            {
                if (!File.Exists(SandboxPath)) return false;
                FromJson(c, File.ReadAllText(SandboxPath));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not load: {e.Message}");
                return false;
            }
        }
    }
}
