using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Creates the whole game when you press Play: camera, grid, simulation, controls and UI.
    /// Also runs Sandbox vs Challenge mode.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public Circuit Circuit { get; private set; }
        public Board Board { get; private set; }
        public Hud Hud { get; private set; }
        public Camera Cam { get; private set; }

        public Challenge Active { get; private set; }
        string _sandboxJson;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            SetupCamera();
            CreateGrid();
            Sfx.Init(gameObject);

            Circuit = gameObject.AddComponent<Circuit>();
            Board = gameObject.AddComponent<Board>();
            Hud = gameObject.AddComponent<Hud>();
        }

        void Start()
        {
            bool firstRun = PlayerPrefs.GetInt("seen_intro", 0) == 0;
            if (!SaveSystem.LoadSandbox(Circuit)) BuildDemo();
            Hud.RefreshMode();
            if (firstRun)
            {
                Hud.SetHelpVisible(true);
                PlayerPrefs.SetInt("seen_intro", 1);
                PlayerPrefs.Save();
            }
            else
            {
                Hud.Toast("Welcome back! Press H for controls.");
            }
            CheckInputSettings();
        }

        /// <summary>
        /// This game reads the mouse and keyboard with Unity's classic Input Manager.
        /// If the project is set to "Input System Package (New)" only, explain how to fix it.
        /// </summary>
        void CheckInputSettings()
        {
            try
            {
                Input.GetKey(KeyCode.Space);
            }
            catch (System.InvalidOperationException)
            {
                const string msg = "Input is switched off! In Unity: Edit > Project Settings > Player > Other Settings > " +
                                   "Active Input Handling = \"Both\", then let Unity restart.";
                Debug.LogError("[Logic Lab] " + msg);
                Hud.SetHelpVisible(false);
                Hud.Toast(msg, Art.Danger);
                Board.enabled = false;
            }
        }

        void OnApplicationQuit()
        {
            if (Active == null) SaveSystem.SaveSandbox(Circuit);
            else SaveChallengeWork();
        }

        void SetupCamera()
        {
            Cam = Camera.main;
            if (Cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                Cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            Cam.orthographic = true;
            Cam.orthographicSize = 9f;
            Cam.transform.position = new Vector3(0, 0, -10);
            Cam.transform.rotation = Quaternion.identity;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Art.Background;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 100f;

            // The default scene has a 3D light we don't need.
            foreach (var l in FindLights()) l.gameObject.SetActive(false);
        }

        static Light[] FindLights()
        {
#if UNITY_2023_1_OR_NEWER
            return FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
            return FindObjectsOfType<Light>();
#endif
        }

        void CreateGrid()
        {
            const float size = 600f;
            var go = new GameObject("Grid");
            var mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-size / 2, -size / 2), new Vector3(size / 2, -size / 2),
                    new Vector3(-size / 2, size / 2), new Vector3(size / 2, size / 2)
                },
                // One texture repeat per world unit, so grid lines land on whole numbers
                // (the edges of each 2x2 part footprint).
                uv = new[]
                {
                    new Vector2(0, 0), new Vector2(size, 0),
                    new Vector2(0, size), new Vector2(size, size)
                },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Art.SpriteMat) { mainTexture = Art.GridTexture, color = Art.GridLine };
            mr.sharedMaterial = mat;
            mr.sortingOrder = -100;
            go.transform.position = new Vector3(0, 0, 1);
        }

        void BuildDemo()
        {
            var a = Circuit.AddPart(PartType.Switch, new Vector2Int(-7, 2));
            var b = Circuit.AddPart(PartType.Switch, new Vector2Int(-7, -2));
            var xor = Circuit.AddPart(PartType.Xor, new Vector2Int(0, 2));
            var and = Circuit.AddPart(PartType.And, new Vector2Int(0, -2));
            var sum = Circuit.AddPart(PartType.Lamp, new Vector2Int(7, 2));
            var carry = Circuit.AddPart(PartType.Lamp, new Vector2Int(7, -2));
            a.SetLabel("A");
            b.SetLabel("B");
            sum.SetLabel("Sum");
            carry.SetLabel("Carry");
            Circuit.Connect(a.Outputs[0], xor.Inputs[0]);
            Circuit.Connect(b.Outputs[0], xor.Inputs[1]);
            Circuit.Connect(a.Outputs[0], and.Inputs[0]);
            Circuit.Connect(b.Outputs[0], and.Inputs[1]);
            Circuit.Connect(xor.Outputs[0], sum.Inputs[0]);
            Circuit.Connect(and.Outputs[0], carry.Inputs[0]);
        }

        public bool IsAllowed(PartType t)
        {
            if (Active == null) return true;
            return Active.IsAllowed(t);
        }

        // ---------------------------------------------------------------- sandbox

        public void SaveSandbox()
        {
            if (Active != null) { Hud.Toast("Saving works in Sandbox mode. Your challenge work is kept automatically."); return; }
            if (SaveSystem.SaveSandbox(Circuit)) { Hud.Toast("Sandbox saved."); Sfx.Play("place"); }
            else { Hud.Toast("Could not save.", Art.Danger); Sfx.Play("error"); }
        }

        public void LoadSandbox()
        {
            if (Active != null) { Hud.Toast("Exit the challenge first."); return; }
            if (SaveSystem.LoadSandbox(Circuit)) { Hud.Toast("Sandbox loaded."); Sfx.Play("place"); }
            else { Hud.Toast("No save yet. Press Save first.", Art.Danger); Sfx.Play("error"); }
        }

        public void ClearBoard()
        {
            Circuit.Clear(keepLocked: Active != null);
            Hud.Toast(Active != null ? "Cleared your gates." : "Board cleared.");
            Sfx.Play("delete");
        }

        // ---------------------------------------------------------------- challenges

        public void StartChallenge(Challenge c)
        {
            if (Active == null) _sandboxJson = SaveSystem.ToJson(Circuit);
            else SaveChallengeWork();

            Active = c;
            Circuit.Paused = false;

            string work = PlayerPrefs.GetString("work_" + c.Id, "");
            if (!string.IsNullOrEmpty(work)) SaveSystem.FromJson(Circuit, work);
            if (!TerminalsValid()) SpawnTerminals();

            // Shift the view right a little so the challenge panel doesn't cover the inputs.
            Cam.transform.position = new Vector3(-2.5f, 0, -10);
            Cam.orthographicSize = Mathf.Max(10f, Mathf.Max(c.Inputs.Length, c.Outputs.Length) * 2.2f + 3f);
            Board.SetTool(Board.ToolMode.Select);
            Hud.RefreshMode();
            Hud.Toast($"Challenge: {c.Name}");
            Sfx.Play("place");
        }

        public void ExitChallenge()
        {
            if (Active == null) return;
            SaveChallengeWork();
            Active = null;
            SaveSystem.FromJson(Circuit, _sandboxJson);
            Cam.orthographicSize = 9f;
            Hud.RefreshMode();
            Hud.Toast("Back in the Sandbox.");
        }

        void SaveChallengeWork()
        {
            if (Active == null) return;
            PlayerPrefs.SetString("work_" + Active.Id, SaveSystem.ToJson(Circuit));
            PlayerPrefs.Save();
        }

        void SpawnTerminals()
        {
            Circuit.Clear(false);
            var c = Active;
            for (int i = 0; i < c.Inputs.Length; i++)
            {
                var p = Circuit.AddPart(PartType.Switch, new Vector2Int(-9, Row(i, c.Inputs.Length)));
                p.Locked = true;
                p.SetLabel(c.Inputs[i]);
            }
            for (int i = 0; i < c.Outputs.Length; i++)
            {
                var p = Circuit.AddPart(PartType.Lamp, new Vector2Int(11, Row(i, c.Outputs.Length)));
                p.Locked = true;
                p.SetLabel(c.Outputs[i]);
            }
        }

        static int Row(int i, int count) => (count - 1) * 2 - i * 4;

        bool TerminalsValid()
        {
            var (ins, outs) = Terminals();
            for (int i = 0; i < ins.Count; i++) if (ins[i] == null) return false;
            for (int i = 0; i < outs.Count; i++) if (outs[i] == null) return false;
            return true;
        }

        /// <summary>Finds the challenge's locked switches and lamps, in the order the challenge lists them.</summary>
        (List<Part> ins, List<Part> outs) Terminals()
        {
            var ins = new List<Part>();
            var outs = new List<Part>();
            foreach (var name in Active.Inputs) ins.Add(FindTerminal(PartType.Switch, name));
            foreach (var name in Active.Outputs) outs.Add(FindTerminal(PartType.Lamp, name));
            return (ins, outs);
        }

        Part FindTerminal(PartType type, string label)
        {
            foreach (var p in Circuit.Parts)
                if (p.Locked && p.Type == type && p.Label == label) return p;
            return null;
        }

        public void ResetChallenge()
        {
            if (Active == null) return;
            Circuit.Clear(keepLocked: true);
            Hud.Toast("Challenge reset.");
            Sfx.Play("delete");
        }

        /// <summary>Tries every input combination and checks the lamps against the truth table.</summary>
        public void RunTest()
        {
            if (Active == null) return;
            var c = Active;
            var (ins, outs) = Terminals();
            if (ins.Contains(null) || outs.Contains(null))
            {
                SpawnTerminals();
                (ins, outs) = Terminals();
            }

            var saved = new bool[ins.Count];
            for (int i = 0; i < ins.Count; i++) saved[i] = ins[i].State;

            var sb = new StringBuilder();
            bool allPass = true;
            int n = c.Inputs.Length;
            for (int m = 0; m < (1 << n); m++)
            {
                var combo = Challenge.Combo(m, n);
                for (int i = 0; i < n; i++) ins[i].State = combo[i];

                Circuit.RunTicks(60); // let the signal settle
                var got = new bool[outs.Count];
                for (int o = 0; o < outs.Count; o++) got[o] = outs[o].LampLit;

                bool stable = true;
                for (int k = 0; k < 8; k++)
                {
                    Circuit.Tick();
                    for (int o = 0; o < outs.Count; o++)
                        if (outs[o].LampLit != got[o]) stable = false;
                }

                var want = c.Solve(combo);
                bool rowPass = stable;
                for (int o = 0; o < outs.Count; o++) if (got[o] != want[o]) rowPass = false;
                allPass &= rowPass;

                for (int i = 0; i < n; i++) sb.Append(c.Inputs[i]).Append('=').Append(combo[i] ? 1 : 0).Append(' ');
                sb.Append("->  ");
                for (int o = 0; o < outs.Count; o++)
                    sb.Append(c.Outputs[o]).Append('=').Append(got[o] ? 1 : 0).Append(' ');
                if (rowPass) sb.Append("  <color=#5CFF94>OK</color>");
                else if (!stable) sb.Append("  <color=#FF6B6B>FLICKERS</color>");
                else
                {
                    sb.Append("  <color=#FF6B6B>WRONG</color> <color=#9AA3B5>(want ");
                    for (int o = 0; o < outs.Count; o++) sb.Append(want[o] ? 1 : 0);
                    sb.Append(")</color>");
                }
                sb.Append('\n');
            }

            for (int i = 0; i < ins.Count; i++) ins[i].State = saved[i];

            int gates = 0;
            foreach (var p in Circuit.Parts) if (!p.Locked) gates++;

            if (allPass)
            {
                c.Solved = true;
                string key = "best_" + c.Id;
                int best = PlayerPrefs.GetInt(key, int.MaxValue);
                bool record = gates < best;
                if (record) { PlayerPrefs.SetInt(key, gates); PlayerPrefs.Save(); }
                sb.Insert(0, $"<color=#5CFF94><b>SOLVED!</b></color>  Gates used: {gates}{(record ? "  (new best!)" : "")}\n\n");
                Sfx.Play("success", 0.7f);
                Hud.Toast($"Solved {c.Name}!", Art.SignalOn);
                SaveChallengeWork();
            }
            else
            {
                sb.Insert(0, "<color=#FF6B6B><b>Not yet.</b></color>  Check the rows marked WRONG.\n\n");
                Sfx.Play("fail");
            }
            Hud.ShowTestResult(sb.ToString());
        }
    }
}
