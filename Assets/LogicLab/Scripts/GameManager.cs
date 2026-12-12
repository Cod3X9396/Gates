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

        /// <summary>The save slot (0-4) the current sandbox came from or was last saved to; -1 if none.</summary>
        public int CurrentSlot { get; private set; } = -1;
        public string CurrentSlotName { get; private set; }

        // Undo / redo: snapshots of the whole board as JSON.
        const int MaxHistory = 100;
        readonly List<string> _undo = new List<string>();
        readonly List<string> _redo = new List<string>();
        float _pollTimer;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            Application.runInBackground = true;
            AudioListener.volume = PlayerPrefs.GetFloat("volume", 0.8f);
            Wire.ShowPulses = PlayerPrefs.GetInt("pulses", 1) == 1;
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
            Builtins.MarkUnlockedAsSeen();
            if (!SaveSystem.LoadAutosave(Circuit)) BuildDemo();
            CurrentSlot = PlayerPrefs.GetInt("current_slot", -1);
            var slot = CurrentSlot >= 0 ? SaveSystem.ReadSlot(CurrentSlot) : null;
            if (slot == null) CurrentSlot = -1;
            else CurrentSlotName = slot.name;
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

        void Update()
        {
            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer <= 0f)
            {
                _pollTimer = 0.25f;
                Achievements.Poll(Circuit);
            }
        }

        void OnApplicationQuit() => AutosaveNow();

        void OnApplicationPause(bool paused)
        {
            if (paused) AutosaveNow();
        }

        /// <summary>Keeps "where you left off" so the game reopens exactly as you left it.</summary>
        public void AutosaveNow()
        {
            if (Active == null) SaveSystem.SaveAutosave(Circuit);
            else
            {
                SaveChallengeWork();
                if (_sandboxJson != null)
                {
                    try { System.IO.File.WriteAllText(SaveSystem.AutosavePath, _sandboxJson); }
                    catch (System.Exception e) { Debug.LogWarning("[Logic Lab] " + e.Message); }
                }
            }
            PlayerPrefs.SetInt("current_slot", CurrentSlot);
            PlayerPrefs.Save();
        }

        public void Quit()
        {
            AutosaveNow();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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

        // ---------------------------------------------------------------- undo / redo

        /// <summary>
        /// Gives a NUMBER, DECIMAL, RANDOM or COUNTER a different number of bit pins. The part is rebuilt in the same spot.
        /// Pins are added or removed at the TOP (the biggest bits), so every wire stays on the bit with
        /// the same value: the 1s wire stays on the 1s pin. Returns the new part (or the old one if there's no room).
        /// </summary>
        public Part ResizePart(Part part, int bits)
        {
            if (part == null || !PartInfo.HasBits(part.Type)) return part;
            bits = Mathf.Clamp(bits, 1, PartInfo.MaxBits);
            if (bits == part.Bits) return part;
            var half = PartInfo.HalfSize(part.Type, bits);
            if (!Circuit.CanPlace(part.Cell, half.x, half.y, part))
            {
                Hud.Toast("No room to make it taller here. Move it somewhere emptier first.", Art.Danger);
                Sfx.Play("error");
                return part;
            }
            RecordUndo();

            int shift = bits - part.Bits; // pin i (from the top) becomes pin i + shift
            var wires = new List<(int fromPart, int fromPin, int toPart, int toPin)>();
            foreach (var w in part.AllWires())
            {
                int fromPin = w.From.Owner == part ? w.From.Index + shift : w.From.Index;
                // (Only a DECIMAL's inputs are bits. ROLL, +1, -1 and RST stay where they are.)
                int toPin = w.To.Owner == part && part.Type == PartType.Decimal ? w.To.Index + shift : w.To.Index;
                if (fromPin < 0 || toPin < 0) continue; // that bit was removed
                wires.Add((w.From.Owner.Id, fromPin, w.To.Owner.Id, toPin));
            }
            int id = part.Id, number = part.Number;
            var cell = part.Cell;
            string label = part.Label;
            bool locked = part.Locked;
            var type = part.Type;
            Circuit.RemovePart(part);

            var fresh = Circuit.AddPart(type, cell, id, false, null, bits);
            fresh.Locked = locked;
            fresh.SetLabel(label);
            fresh.WakeUp();
            fresh.Number = number & fresh.MaxNumber; // fewer bits drop the biggest ones, like the pins
            foreach (var (fromPart, fromPin, toPart, toPin) in wires)
            {
                var a = Circuit.FindPart(fromPart);
                var b = Circuit.FindPart(toPart);
                if (a == null || b == null || fromPin >= a.Outputs.Length || toPin >= b.Inputs.Length) continue;
                Circuit.Connect(a.Outputs[fromPin], b.Inputs[toPin]);
            }
            return fresh;
        }

        /// <summary>Call BEFORE changing the board so the change can be undone.</summary>
        public void RecordUndo() => RecordUndo(SaveSystem.ToJson(Circuit));

        public void RecordUndo(string snapshot)
        {
            _undo.Add(snapshot);
            if (_undo.Count > MaxHistory) _undo.RemoveAt(0);
            _redo.Clear();
        }

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public void Undo()
        {
            if (!StepHistory(_undo, _redo)) { Hud.Toast("Nothing to undo."); return; }
            Achievements.Unlock("undo");
            Hud.Toast("Undone.");
        }

        public void Redo()
        {
            if (!StepHistory(_redo, _undo)) { Hud.Toast("Nothing to redo."); return; }
            Hud.Toast("Redone.");
        }

        bool StepHistory(List<string> from, List<string> to)
        {
            if (from.Count == 0) { Sfx.Play("error", 0.3f); return false; }
            Board.ResetInteraction();
            to.Add(SaveSystem.ToJson(Circuit));
            string json = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            SaveSystem.FromJson(Circuit, json, animate: false);
            Sfx.Play("undo");
            return true;
        }

        void ClearHistory()
        {
            _undo.Clear();
            _redo.Clear();
        }

        // ---------------------------------------------------------------- simulation controls

        public void CycleSpeed(int dir = 1)
        {
            int n = Circuit.Speeds.Length;
            Circuit.SpeedIndex = (Circuit.SpeedIndex + dir + n) % n;
            if (Circuit.SpeedIndex == n - 1) Achievements.Unlock("overclock");
            Hud.RefreshSpeed();
            Hud.Toast($"Simulation speed: {Hud.SpeedText(Circuit.Speed)}");
            Sfx.Play("click");
        }

        public void StepOnce()
        {
            if (!Circuit.Paused) { Hud.TogglePause(); }
            Circuit.Tick();
            Hud.Toast($"Stepped 1 tick (tick {Circuit.TickCount}).");
        }

        // ---------------------------------------------------------------- save slots

        public void SaveToSlot(int slot, string name)
        {
            if (Active != null) { Hud.Toast("Exit the challenge first. Challenge work is kept automatically."); Sfx.Play("error"); return; }
            if (SaveSystem.SaveSlot(slot, name, Circuit))
            {
                CurrentSlot = slot;
                CurrentSlotName = SaveSystem.CleanName(name, slot);
                AutosaveNow();
                Hud.RefreshMode();
                Hud.Toast($"Saved \"{Hud.Escape(CurrentSlotName)}\" to slot {slot + 1}.", Art.SignalOn);
                Sfx.Play("save");
                Achievements.OnSaved();
            }
            else { Hud.Toast("Could not save.", Art.Danger); Sfx.Play("error"); }
        }

        public void LoadFromSlot(int slot)
        {
            if (Active != null) ExitChallenge(silent: true);
            var file = SaveSystem.ReadSlot(slot);
            if (file == null) { Hud.Toast("That slot is empty.", Art.Danger); Sfx.Play("error"); return; }
            RecordUndo();
            Board.ResetInteraction();
            SaveSystem.FromData(Circuit, file.circuit);
            CurrentSlot = slot;
            CurrentSlotName = file.name;
            AutosaveNow();
            Board.FrameAll();
            Hud.RefreshMode();
            Hud.Toast($"Loaded \"{Hud.Escape(file.name)}\". (Ctrl+Z to go back)");
            Sfx.Play("load");
            ReportMissingChips();
        }

        public void RenameSlot(int slot, string name)
        {
            if (!SaveSystem.RenameSlot(slot, name)) { Hud.Toast("Could not rename.", Art.Danger); Sfx.Play("error"); return; }
            if (slot == CurrentSlot) CurrentSlotName = SaveSystem.CleanName(name, slot);
            Hud.RefreshMode();
            Sfx.Play("click");
        }

        public void DeleteSlot(int slot)
        {
            if (!SaveSystem.DeleteSlot(slot)) { Hud.Toast("Could not delete.", Art.Danger); Sfx.Play("error"); return; }
            if (slot == CurrentSlot) { CurrentSlot = -1; CurrentSlotName = null; }
            Hud.RefreshMode();
            Hud.Toast($"Slot {slot + 1} deleted.");
            Sfx.Play("delete");
        }

        /// <summary>F5: save over the current slot, or pick one if there isn't one yet.</summary>
        public void QuickSave()
        {
            if (Active != null) { Hud.Toast("Exit the challenge first. Challenge work is kept automatically."); return; }
            if (CurrentSlot >= 0 && SaveSystem.ReadSlot(CurrentSlot) != null) SaveToSlot(CurrentSlot, CurrentSlotName);
            else Hud.OpenSaves();
        }

        /// <summary>Starts a fresh, empty sandbox (the old one can be brought back with Ctrl+Z).</summary>
        public void NewCircuit()
        {
            if (Active != null) ExitChallenge(silent: true);
            RecordUndo();
            Board.ResetInteraction();
            Circuit.Clear(false);
            CurrentSlot = -1;
            CurrentSlotName = null;
            Board.FrameAll();
            Hud.RefreshMode();
            Hud.Toast("New circuit. (Ctrl+Z brings the old one back)");
            Sfx.Play("delete");
        }

        // ---------------------------------------------------------------- chips

        /// <summary>The chip last opened with Edit, so "Make chip" can suggest its name again.</summary>
        public string EditingChip { get; private set; }

        /// <summary>Turns the board into a chip (or replaces the chip with that name).</summary>
        public void MakeChip(string name)
        {
            if (Active != null) { Hud.Toast("Chips are made in the Sandbox.", Art.Danger); Sfx.Play("error"); return; }
            bool replacing = Chips.Find(name) != null;
            string error = Chips.Make(name, Circuit, out var def);
            if (error != null) { Hud.Toast(error, Art.Danger); Sfx.Play("error"); return; }
            EditingChip = def.name;
            Hud.Toast($"{(replacing ? "Updated" : "Made")} chip \"{Hud.Escape(def.name)}\": {def.inputs.Length} in, {def.outputs.Length} out. Place it from CHIPS (C).", Art.SignalOn);
            Sfx.Play("success", 0.6f);
            Achievements.Unlock("chip_made");
            Hud.OpenChips();
        }

        /// <summary>Opens a chip's circuit on the board so you can change it, then make it again with the same name.</summary>
        public void EditChip(ChipDef def)
        {
            if (Active != null) ExitChallenge(silent: true);
            RecordUndo();
            Board.ResetInteraction();
            SaveSystem.FromData(Circuit, def.circuit);
            CurrentSlot = -1;
            CurrentSlotName = null;
            bool builtin = Builtins.Find(def.name) == def;
            if (!builtin) EditingChip = def.name;
            Board.FrameAll();
            Hud.RefreshMode();
            Hud.Toast(builtin
                ? $"Inside \"{Hud.Escape(def.name)}\": hover parts to see how it works. (Ctrl+Z to go back)"
                : $"Editing \"{Hud.Escape(def.name)}\". Change it, then CHIPS > Make chip with the same name. (Ctrl+Z to go back)");
            Sfx.Play("load");
            ReportMissingChips();
        }

        public void DeleteChip(ChipDef def)
        {
            if (!Chips.Delete(def)) { Hud.Toast("Could not delete the chip.", Art.Danger); Sfx.Play("error"); return; }
            if (EditingChip == def.name) EditingChip = null;
            if (Board.PlaceChip == def) Board.SetTool(Board.ToolMode.Select);
            Hud.Toast($"Deleted chip \"{Hud.Escape(def.name)}\". Copies already on this board keep working.");
            Sfx.Play("delete");
        }

        // ---------------------------------------------------------------- the computer

        /// <summary>The first ROM on the board, or null.</summary>
        public Part FindRom()
        {
            foreach (var p in Circuit.Parts) if (p.Type == PartType.Rom) return p;
            return null;
        }

        /// <summary>Runs the board's ROM program and checks it against a programming puzzle.</summary>
        public bool CheckProgram(ProgramPuzzle puzzle)
        {
            var rom = FindRom();
            if (rom == null)
            {
                Hud.Toast("There's no ROM on the board. Load the Computer example first (Guide or Examples).", Art.Danger);
                Sfx.Play("error");
                return false;
            }
            var got = Isa.Run(rom.Program, 400, puzzle.Expect.Length);
            bool ok = got.Count == puzzle.Expect.Length;
            for (int i = 0; ok && i < got.Count; i++) if (got[i] != puzzle.Expect[i]) ok = false;
            if (ok)
            {
                bool first = !puzzle.Solved;
                puzzle.Solved = true;
                Hud.Toast($"\"{puzzle.Name}\" solved! Watch your computer run it (press ] to speed up).", Art.SignalOn);
                Sfx.Play("success", 0.7f);
                if (first) Achievements.OnProgramSolved();
            }
            else
            {
                string shown = got.Count == 0 ? "nothing (it never runs OUT)" : string.Join(", ", got);
                Hud.Toast($"Not yet. Your program shows: {shown}.  Want: {string.Join(", ", puzzle.Expect)}", Art.Danger);
                Sfx.Play("fail");
            }
            return ok;
        }

        /// <summary>Tells the player if a load skipped chips that were deleted from the library.</summary>
        void ReportMissingChips()
        {
            if (SaveSystem.MissingChips == 0) return;
            Hud.Toast($"{SaveSystem.MissingChips} chip(s) were left out because they're no longer in your library.", Art.Danger);
            SaveSystem.MissingChips = 0;
        }

        /// <summary>Loads one of the built-in example circuits as a new unsaved sandbox (Ctrl+Z goes back).</summary>
        public void LoadExample(Examples.Info example)
        {
            if (Active != null) ExitChallenge(silent: true);
            RecordUndo();
            Board.ResetInteraction();
            Circuit.Clear(false);
            example.Build(Circuit);
            CurrentSlot = -1;
            CurrentSlotName = null;
            Board.FrameAll();
            Hud.RefreshMode();
            Hud.Toast($"Example: {example.Name}. Hover parts to see how they work. (Ctrl+Z to go back)");
            Sfx.Play("load");
        }

        public void ClearBoard()
        {
            RecordUndo();
            Board.ResetInteraction();
            Circuit.Clear(keepLocked: Active != null);
            Hud.Toast(Active != null ? "Cleared your gates. (Ctrl+Z to undo)" : "Board cleared. (Ctrl+Z to undo)");
            Sfx.Play("delete");
        }

        // ---------------------------------------------------------------- challenges

        public void StartChallenge(Challenge c)
        {
            if (Active == null) _sandboxJson = SaveSystem.ToJson(Circuit);
            else SaveChallengeWork();

            Active = c;
            Circuit.Paused = false;
            Hud.RefreshPause();
            Board.ResetInteraction();
            ClearHistory();

            string work = PlayerPrefs.GetString("work_" + c.Id, "");
            SaveSystem.FromJson(Circuit, work); // (an empty board if there's no work yet)
            if (!TerminalsValid()) SpawnTerminals();

            // Shift the view right a little so the challenge panel doesn't cover the inputs.
            Cam.transform.position = new Vector3(-2.5f, 0, -10);
            Cam.orthographicSize = Mathf.Max(10f, Mathf.Max(c.Inputs.Length, c.Outputs.Length) * 2.2f + 3f);
            Board.SetTool(Board.ToolMode.Select);
            Hud.RefreshMode();
            Hud.Toast($"Challenge: {c.Name}");
            Sfx.Play("place");
        }

        /// <summary>Starts (or goes back to) an endless puzzle.</summary>
        public void StartEndless(int level) => StartChallenge(Endless.Current(level));

        float _skipAskedAt = -10f;

        /// <summary>Swaps the endless puzzle for a new one. Asks first if that would end a streak.</summary>
        public void NextEndless()
        {
            if (Active == null || !Active.IsEndless) return;
            int level = Active.Level, streak = Endless.Streak(level);
            if (!Active.Solved && streak > 0 && Time.unscaledTime - _skipAskedAt > 4f)
            {
                _skipAskedAt = Time.unscaledTime;
                Hud.Toast($"Skipping ends your streak of {streak}. Press Skip again if you're sure.", Art.Danger);
                return;
            }
            _skipAskedAt = -10f;
            // StartChallenge keeps the board it replaces. The old puzzle isn't needed, but the sandbox is.
            string sandbox = _sandboxJson;
            Active = null;
            StartChallenge(Endless.Next(level));
            _sandboxJson = sandbox;
        }

        public void ExitChallenge() => ExitChallenge(false);

        public void ExitChallenge(bool silent)
        {
            if (Active == null) return;
            SaveChallengeWork();
            Active = null;
            Board.ResetInteraction();
            ClearHistory();
            SaveSystem.FromJson(Circuit, _sandboxJson);
            _sandboxJson = null;
            Cam.orthographicSize = 9f;
            Board.FrameAll();
            Hud.RefreshMode();
            if (!silent) Hud.Toast("Back in the Sandbox.");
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
            RecordUndo();
            Board.ResetInteraction();
            Circuit.Clear(keepLocked: true);
            Hud.Toast("Challenge reset. (Ctrl+Z to undo)");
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

            if (c.IsTimed)
            {
                RunTimedTest(c, ins, outs, saved);
                return;
            }

            var sb = new StringBuilder();
            bool allPass = true;
            int n = c.Inputs.Length;
            bool big = n > 4 || c.IsEndless && n > 3; // big tables only list the wrong rows
            int fails = 0;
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
                    Circuit.RunTicks(1);
                    for (int o = 0; o < outs.Count; o++)
                        if (outs[o].LampLit != got[o]) stable = false;
                }

                var want = c.Solve(combo);
                bool rowPass = stable;
                for (int o = 0; o < outs.Count; o++) if (got[o] != want[o]) rowPass = false;
                allPass &= rowPass;
                if (!rowPass) fails++;
                if (big && (rowPass || fails > 6)) continue;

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
            if (big)
                sb.Append(fails == 0 ? $"<color=#5CFF94>All {1 << n} combinations OK.</color>\n"
                                     : $"<color=#9AA3B5>{fails} of {1 << n} combinations wrong{(fails > 6 ? " (first 6 shown)" : "")}.</color>\n");
            FinishTest(c, allPass, sb);
        }

        /// <summary>
        /// Timed challenges: switch everything on fresh, then walk through the steps in order.
        /// The lamps must match after each step, so the circuit has to remember what happened before.
        /// </summary>
        void RunTimedTest(Challenge c, List<Part> ins, List<Part> outs, bool[] saved)
        {
            foreach (var p in Circuit.Parts) p.PowerOn();

            var lines = new List<string>();
            int failAt = -1;
            for (int k = 0; k < c.Steps.Length && failAt < 0; k++)
            {
                var step = c.Steps[k];
                for (int i = 0; i < ins.Count; i++) ins[i].State = step.In[i];
                Circuit.RunTicks(30);
                var got = new bool[outs.Count];
                for (int o = 0; o < outs.Count; o++) got[o] = outs[o].LampLit;
                bool stable = true;
                for (int t = 0; t < 8; t++)
                {
                    Circuit.RunTicks(1);
                    for (int o = 0; o < outs.Count; o++)
                        if (outs[o].LampLit != got[o]) stable = false;
                }

                bool pass = stable;
                for (int o = 0; o < outs.Count; o++) if (got[o] != step.Out[o]) pass = false;

                var sb = new StringBuilder();
                sb.Append($"{k + 1}.  ");
                for (int i = 0; i < ins.Count; i++) sb.Append(c.Inputs[i]).Append('=').Append(step.In[i] ? 1 : 0).Append(' ');
                sb.Append("->  ");
                for (int o = 0; o < outs.Count; o++) sb.Append(c.Outputs[o]).Append('=').Append(got[o] ? 1 : 0).Append(' ');
                if (pass) sb.Append("  <color=#5CFF94>OK</color>");
                else if (!stable) sb.Append("  <color=#FF6B6B>FLICKERS</color>");
                else
                {
                    sb.Append("  <color=#FF6B6B>WRONG</color> <color=#9AA3B5>(want ");
                    for (int o = 0; o < outs.Count; o++) sb.Append(step.Out[o] ? 1 : 0);
                    sb.Append(")</color>");
                }
                lines.Add(sb.ToString());
                if (!pass) failAt = k;
            }

            for (int i = 0; i < ins.Count; i++) ins[i].State = saved[i];

            // Keep the report short: a few steps leading up to the first mistake (or the last few if all passed).
            var report = new StringBuilder();
            int from = failAt >= 0 ? Mathf.Max(0, failAt - 5) : Mathf.Max(0, lines.Count - 4);
            if (from > 0) report.Append($"<color=#9AA3B5>(steps 1-{from} OK)</color>\n");
            for (int k = from; k < lines.Count; k++) report.Append(lines[k]).Append('\n');
            if (failAt >= 0) report.Append($"<color=#9AA3B5>Stopped at step {failAt + 1} of {c.Steps.Length}.</color>\n");
            FinishTest(c, failAt < 0, report);
        }

        void FinishTest(Challenge c, bool allPass, StringBuilder sb)
        {
            int gates = 0;
            foreach (var p in Circuit.Parts) if (!p.Locked) gates++;

            if (allPass)
            {
                bool first = !c.Solved;
                c.Solved = true;
                if (c.IsEndless)
                {
                    if (first) Endless.OnSolved(c);
                    Hud.RefreshMode(); // shows the new streak
                }
                string key = "best_" + c.Id;
                int best = PlayerPrefs.GetInt(key, int.MaxValue);
                bool record = gates < best;
                if (record) { PlayerPrefs.SetInt(key, gates); PlayerPrefs.Save(); }
                string par;
                if (gates < c.Par) par = $"<color=#FFD24D><b>BEAT PAR ({c.Par})!</b> Amazing!</color>";
                else if (gates == c.Par) par = $"<color=#FFD24D><b>PERFECT!</b> You matched par ({c.Par}).</color>";
                else par = $"<color=#9AA3B5>Par is {c.Par}. Can you use fewer parts?</color>";
                sb.Insert(0, $"<color=#5CFF94><b>SOLVED!</b></color>  Parts used: {gates}{(record ? "  (new best!)" : "")}\n{par}\n\n");
                Sfx.Play("success", 0.7f);
                Hud.Toast($"Solved {c.Name}!", Art.SignalOn);
                SaveChallengeWork();
                Achievements.OnChallengeSolved();
                Builtins.AnnounceUnlocks();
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
