using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LogicLab
{
    /// <summary>
    /// Handles mouse and keyboard on the board: placing parts, drawing wires, moving,
    /// deleting, toggling switches, and moving the camera.
    /// </summary>
    public class Board : MonoBehaviour
    {
        public enum ToolMode { Select, Place, Delete }

        public ToolMode Tool { get; private set; } = ToolMode.Select;
        public PartType PlaceType { get; private set; } = PartType.And;
        /// <summary>The chip being placed, when PlaceType is Chip.</summary>
        public ChipDef PlaceChip { get; private set; }
        public string HoverInfo { get; private set; } = "";

        enum Drag { None, Wire, Move, Pan, Box }

        public readonly Selection Selection = new Selection();

        GameManager Gm => GameManager.I;
        Circuit Circuit => Gm.Circuit;
        Camera Cam => Gm.Cam;

        const float ClickThresholdPixels = 6f;

        // Left button state
        Drag _drag;
        Pin _wireStart;
        Part _movePart;
        Vector3 _moveOffset;
        Vector2Int _moveOrigin;
        Vector3 _pressScreen, _lastScreen;
        bool _moved;
        string _pressSnapshot;   // board before a drag-move, for undo
        bool _moveRecorded;
        Part _heldButton;
        int _pressedPad = -1;    // the KEYPAD button under the last press, or -1

        // Double-click to label a part
        Part _lastClickPart;
        float _lastClickTime;

        // Right / middle button state
        bool _rightDown, _rightPanning;
        Vector3 _rightPressScreen, _rightLastScreen;
        Vector3 _middleLastScreen;

        // Hover
        Part _hoverPart;
        Pin _hoverPin;
        Wire _hoverWire;

        // Visual helpers
        SpriteRenderer _ghost;
        TextMesh _ghostText;
        LineRenderer _preview;
        readonly List<Vector3> _pts = new List<Vector3>();

        void Start()
        {
            var ghostGo = new GameObject("Ghost");
            _ghost = Art.MakeSprite(ghostGo.transform, "Body", Art.Rounded, Color.white, new Vector2(1.8f, 1.8f), 40);
            _ghostText = Art.MakeText(ghostGo.transform, "", Vector3.zero, 0.42f, Color.white, 41);
            _ghost.transform.parent.gameObject.SetActive(false);

            var prevGo = new GameObject("WirePreview");
            _preview = Wire.CreateLine(prevGo, 35);
            _preview.enabled = false;
        }

        /// <summary>Drops any drag in progress (used when the board is rebuilt by undo, load, etc).</summary>
        public void ResetInteraction()
        {
            CancelWire();
            ReleaseButton();
            Selection.Clear();
            Selection.EndBox();
            _drag = Drag.None;
            _movePart = null;
            _hoverPart = null;
            _hoverPin = null;
            _hoverWire = null;
            _lastClickPart = null;
        }

        void ReleaseButton()
        {
            if (_heldButton != null)
            {
                _heldButton.SetPressed(false);
                _heldButton.PressPad(-1);
            }
            _heldButton = null;
        }

        public void SetTool(ToolMode tool, PartType type = PartType.And)
        {
            if (tool == ToolMode.Place && !Gm.IsAllowed(type))
            {
                Gm.Hud.Toast($"{PartInfo.Name(type)} isn't allowed in this challenge.", Art.Danger);
                Sfx.Play("error");
                return;
            }
            Tool = tool;
            if (tool == ToolMode.Place) PlaceType = type;
            if (tool != ToolMode.Select) Selection.Clear();
            Gm.Hud.RefreshToolbar();
        }

        /// <summary>Picks one of your chips to place.</summary>
        public void SetChipTool(ChipDef def)
        {
            if (def == null) return;
            if (Gm.Active != null && !Gm.Active.IsAllowedChip(def.name))
            {
                Gm.Hud.Toast($"The {def.name} chip isn't allowed in this challenge.", Art.Danger);
                Sfx.Play("error");
                return;
            }
            var builtin = Builtins.Get(def.name);
            if (Gm.Active == null && builtin != null && builtin.Def == def && !Builtins.IsUnlocked(builtin))
            {
                Gm.Hud.Toast($"{def.name} is locked. {Builtins.UnlockHint(builtin)}.", Art.Danger);
                Sfx.Play("error");
                return;
            }
            PlaceChip = def;
            Tool = ToolMode.Place;
            PlaceType = PartType.Chip;
            Gm.Hud.RefreshToolbar();
            Gm.Hud.Toast($"Placing chip \"{Hud.Escape(def.name)}\". Click the board. (Esc to stop)");
        }

        void Update()
        {
            if (Gm == null || Gm.Hud == null) return;
            Vector3 mouse = MouseWorld();
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool modal = Gm.Hud.ModalOpen;

            HandleKeys(mouse);
            SendKeysToKeypads();
            if (!modal)
            {
                HandleZoom(overUI);
                HandleMiddle(overUI);
                HandleRight(mouse, overUI);
                HandleLeft(mouse, overUI);
            }
            UpdateHover(mouse, overUI || modal);
            UpdateGhost(mouse, overUI || modal);
        }

        Vector3 MouseWorld()
        {
            var p = Cam.ScreenToWorldPoint(Input.mousePosition);
            p.z = 0;
            return p;
        }

        static Vector2Int Snap(Vector3 world) => new Vector2Int(Mathf.RoundToInt(world.x), Mathf.RoundToInt(world.y));

        void PanBy(ref Vector3 lastScreen)
        {
            Vector3 now = Input.mousePosition;
            Vector3 delta = Cam.ScreenToWorldPoint(lastScreen) - Cam.ScreenToWorldPoint(now);
            delta.z = 0;
            Cam.transform.position += delta;
            lastScreen = now;
        }

        // ---------------------------------------------------------------- keyboard

        static readonly KeyCode[] PadKeys = { KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Return };

        bool HasKeypad()
        {
            foreach (var p in Circuit.Parts) if (p.Type == PartType.Keypad) return true;
            return false;
        }

        void SendKeysToKeypads()
        {
            int keys = 0;
            if (!Gm.Hud.ModalOpen)
                for (int i = 0; i < PadKeys.Length; i++)
                    if (Input.GetKey(PadKeys[i]) || Input.GetKeyDown(PadKeys[i])) keys |= 1 << i;
            foreach (var p in Circuit.Parts) if (p.Type == PartType.Keypad) p.SetKeys(keys);
        }

        static bool ShiftHeld => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        static bool CtrlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);

        void HandleKeys(Vector3 mouse)
        {
            var hud = Gm.Hud;

            // While typing a name, the keyboard belongs to the text box.
            if (hud.IsTyping)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) hud.CloseModals();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hud.ModalOpen) hud.CloseModals();
                else if (_drag == Drag.Wire) CancelWire();
                else if (Tool != ToolMode.Select) SetTool(ToolMode.Select);
                else if (Selection.Count > 0) Selection.Clear();
                else hud.OpenMenu();
            }
            if (Input.GetKeyDown(KeyCode.F11)) hud.ToggleFullscreen();
            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F1)) hud.ToggleHelp();
            if (hud.ModalOpen) return;

            bool ctrl = CtrlHeld, shift = ShiftHeld;

            if (ctrl)
            {
                if (Input.GetKeyDown(KeyCode.Z)) { if (shift) Gm.Redo(); else Gm.Undo(); }
                if (Input.GetKeyDown(KeyCode.Y)) Gm.Redo();
                if (Input.GetKeyDown(KeyCode.S)) Gm.QuickSave();
                if (Input.GetKeyDown(KeyCode.O)) hud.OpenSaves();
                if (_drag != Drag.None) return; // finish the drag first
                if (Input.GetKeyDown(KeyCode.A)) { SetTool(ToolMode.Select); Selection.SelectAll(); }
                if (Input.GetKeyDown(KeyCode.C)) Selection.Copy(_hoverPart);
                if (Input.GetKeyDown(KeyCode.X)) Selection.Cut(_hoverPart);
                if (Input.GetKeyDown(KeyCode.V)) Selection.Paste(Snap(mouse));
                if (Input.GetKeyDown(KeyCode.D)) Selection.Duplicate(_hoverPart, Snap(mouse));
                return;
            }

            if (Input.GetKeyDown(KeyCode.Q)) SetTool(ToolMode.Select);
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete))
            {
                if (Selection.Count == 0) SetTool(ToolMode.Delete);
                else if (_drag == Drag.None) Selection.Delete();
            }

            // 1-9, 0 pick the first ten parts, with Shift the next ten. The last few have letters.
            for (int i = 0; i < 10; i++)
            {
                var key = i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i;
                if (!Input.GetKeyDown(key)) continue;
                int index = shift ? 10 + i : i;
                if (index < PartInfo.All.Length) SetTool(ToolMode.Place, PartInfo.All[index]);
            }

            if (Input.GetKeyDown(KeyCode.K)) SetTool(ToolMode.Place, PartType.Keypad);
            if (Input.GetKeyDown(KeyCode.R)) SetTool(ToolMode.Place, PartType.Random);
            if (Input.GetKeyDown(KeyCode.N)) SetTool(ToolMode.Place, PartType.Counter);

            if (Input.GetKeyDown(KeyCode.Space)) hud.TogglePause();
            if (Input.GetKeyDown(KeyCode.Period)) Gm.StepOnce();
            if (Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) Gm.CycleSpeed(+1);
            if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) Gm.CycleSpeed(-1);
            if (Input.GetKeyDown(KeyCode.T) && Gm.Active != null) Gm.RunTest();
            if (Input.GetKeyDown(KeyCode.F5)) Gm.QuickSave();
            if (Input.GetKeyDown(KeyCode.F9)) hud.OpenSaves();
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Home)) FrameAll();
            if (Input.GetKeyDown(KeyCode.L) && _hoverPart != null) AskLabel(_hoverPart);
            if (Input.GetKeyDown(KeyCode.C)) hud.OpenChips();

            // With a KEYPAD on the board the arrow keys belong to it; WASD still moves the camera.
            bool arrows = !HasKeypad();
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W) || arrows && Input.GetKey(KeyCode.UpArrow)) move.y += 1;
            if (Input.GetKey(KeyCode.S) || arrows && Input.GetKey(KeyCode.DownArrow)) move.y -= 1;
            if (Input.GetKey(KeyCode.A) || arrows && Input.GetKey(KeyCode.LeftArrow)) move.x -= 1;
            if (Input.GetKey(KeyCode.D) || arrows && Input.GetKey(KeyCode.RightArrow)) move.x += 1;
            Cam.transform.position += move.normalized * (Cam.orthographicSize * 1.4f * Time.unscaledDeltaTime);
        }

        void AskLabel(Part part)
        {
            if (part == null) return;
            if (part.Locked) { Gm.Hud.Toast("Challenge inputs and outputs keep their names."); return; }
            Gm.Hud.Prompt($"Label this {part.DisplayName}", part.Label ?? "", "Leave empty to remove the label", text =>
            {
                if (part == null) return;
                Gm.RecordUndo();
                part.SetLabel(text);
            });
        }

        void HandleZoom(bool overUI)
        {
            float scroll = Input.mouseScrollDelta.y;
            if (overUI || Mathf.Approximately(scroll, 0f)) return;
            Vector3 before = MouseWorld();
            Cam.orthographicSize = Mathf.Clamp(Cam.orthographicSize * Mathf.Pow(0.88f, scroll), 3f, 40f);
            Vector3 after = MouseWorld();
            Cam.transform.position += before - after;
        }

        /// <summary>Centres the camera on everything on the board.</summary>
        public void FrameAll()
        {
            if (Circuit.Parts.Count == 0)
            {
                Cam.transform.position = new Vector3(0, 0, -10);
                Cam.orthographicSize = 9f;
                return;
            }
            var b = new Bounds(Circuit.Parts[0].transform.position, Vector3.zero);
            foreach (var p in Circuit.Parts) b.Encapsulate(new Bounds(p.transform.position, new Vector3(p.HalfW, p.HalfH) * 2f));
            b.Expand(4f);
            Cam.transform.position = new Vector3(b.center.x, b.center.y, -10);
            // (A little extra height keeps parts clear of the bars at the top and bottom.)
            float sizeForWidth = b.size.x / (2f * Cam.aspect);
            Cam.orthographicSize = Mathf.Clamp(Mathf.Max(b.size.y * 0.58f, sizeForWidth), 5f, 40f);
        }

        // ---------------------------------------------------------------- mouse

        void HandleMiddle(bool overUI)
        {
            if (Input.GetMouseButtonDown(2) && !overUI) _middleLastScreen = Input.mousePosition;
            if (Input.GetMouseButton(2)) PanBy(ref _middleLastScreen);
        }

        void HandleRight(Vector3 mouse, bool overUI)
        {
            if (Input.GetMouseButtonDown(1) && !overUI)
            {
                _rightDown = true;
                _rightPanning = false;
                _rightPressScreen = _rightLastScreen = Input.mousePosition;
            }
            if (!_rightDown) return;

            if (Input.GetMouseButton(1))
            {
                if ((Input.mousePosition - _rightPressScreen).magnitude > ClickThresholdPixels) _rightPanning = true;
                if (_rightPanning) PanBy(ref _rightLastScreen);
            }
            if (Input.GetMouseButtonUp(1))
            {
                _rightDown = false;
                if (_rightPanning) return;
                // A right *click* (no drag): cancel what you're doing, or delete what's under the mouse.
                if (_drag == Drag.Wire) CancelWire();
                else if (!DeleteAt(mouse) && Tool != ToolMode.Select) SetTool(ToolMode.Select);
            }
        }

        void HandleLeft(Vector3 mouse, bool overUI)
        {
            if (Input.GetMouseButtonDown(0) && !overUI)
            {
                _pressScreen = _lastScreen = Input.mousePosition;
                _moved = false;
                _drag = Drag.None;

                var pin = Circuit.PinAt(mouse);
                if (Tool == ToolMode.Delete)
                {
                    DeleteAt(mouse);
                }
                else if (pin != null)
                {
                    _drag = Drag.Wire;
                    _wireStart = pin;
                    _preview.enabled = true;
                    Sfx.Play("click", 0.3f);
                }
                else if (Tool == ToolMode.Place && Circuit.PartAt(mouse) == null)
                {
                    TryPlace(mouse);
                }
                else
                {
                    var part = Circuit.PartAt(mouse);
                    if (part != null && CtrlHeld) Selection.Flip(part);
                    else if (part != null)
                    {
                        if (!Selection.Contains(part)) Selection.Clear();
                        _drag = Drag.Move;
                        _movePart = part;
                        _moveOrigin = part.Cell;
                        _moveOffset = part.transform.position - mouse;
                        _pressSnapshot = part.Locked ? null : SaveSystem.ToJson(Circuit);
                        _moveRecorded = false;
                        if (part.Type == PartType.Button)
                        {
                            _heldButton = part;
                            part.SetPressed(true);
                        }
                        _pressedPad = part.PadAt(mouse);
                        if (_pressedPad >= 0)
                        {
                            _heldButton = part;
                            part.PressPad(_pressedPad);
                        }
                    }
                    else if (ShiftHeld)
                    {
                        _drag = Drag.Box;
                        Selection.BeginBox(mouse);
                    }
                    else
                    {
                        _drag = Drag.Pan;
                    }
                }
            }

            if (_drag == Drag.None) return;

            if (Input.GetMouseButton(0))
            {
                if ((Input.mousePosition - _pressScreen).magnitude > ClickThresholdPixels) _moved = true;
                switch (_drag)
                {
                    case Drag.Wire:
                        DrawPreview(mouse);
                        break;
                    case Drag.Move:
                        if (_moved && _movePart != null && !_movePart.Locked)
                        {
                            ReleaseButton(); // dragging a button moves it instead of holding it
                            var cell = Snap(mouse + _moveOffset);
                            bool group = Selection.Contains(_movePart);
                            if (cell != _movePart.Cell && (group ? Selection.CanMove(cell - _movePart.Cell) : Circuit.CanPlace(cell, _movePart)))
                            {
                                if (!_moveRecorded && _pressSnapshot != null)
                                {
                                    Gm.RecordUndo(_pressSnapshot);
                                    _moveRecorded = true;
                                }
                                if (group) Selection.Move(cell - _movePart.Cell);
                                else
                                {
                                    _movePart.SetCell(cell);
                                    _movePart.RedrawWires();
                                }
                            }
                        }
                        break;
                    case Drag.Box:
                        Selection.DragBox(mouse);
                        break;
                    case Drag.Pan:
                        PanBy(ref _lastScreen);
                        break;
                }
            }

            if (Input.GetMouseButtonUp(0))
            {
                switch (_drag)
                {
                    case Drag.Wire:
                        FinishWire(mouse);
                        break;
                    case Drag.Box:
                        Selection.EndBox();
                        if (Selection.Count > 0) Sfx.Play("click", 0.4f);
                        break;
                    case Drag.Pan:
                        if (!_moved) Selection.Clear(); // a click on empty space
                        break;
                    case Drag.Move:
                        if (_movePart != null)
                        {
                            if (!_moved)
                            {
                                // (GetKeyUp too: a very quick Shift+click can release Shift in the same frame.)
                                bool shiftHeld = ShiftHeld
                                                 || Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift);
                                if (_movePart.Type == PartType.Switch) _movePart.Toggle();
                                else if (_movePart.Type == PartType.Number)
                                {
                                    _movePart.SetNumber(_movePart.Number + (shiftHeld ? -1 : 1));
                                    Sfx.Play("click", 0.4f);
                                }
                                // Double-click a part to give it a label. (Not on a KEYPAD's buttons: those get tapped fast.)
                                if (_pressedPad >= 0) _lastClickPart = null;
                                else if (_lastClickPart == _movePart && Time.unscaledTime - _lastClickTime < 0.35f)
                                {
                                    _lastClickPart = null;
                                    if (_movePart.Type == PartType.Rom) Gm.Hud.OpenRom(_movePart);
                                    else if (PartInfo.HasBits(_movePart.Type))
                                    {
                                        // The two clicks each changed a NUMBER by 1: take that back, then open its settings.
                                        if (_movePart.Type == PartType.Number) _movePart.SetNumber(_movePart.Number + (shiftHeld ? 2 : -2));
                                        Gm.Hud.OpenNumberSettings(_movePart);
                                    }
                                    else if (_movePart.Type == PartType.Clock)
                                    {
                                        Gm.RecordUndo();
                                        _movePart.CycleClockSpeed();
                                        Gm.Hud.Toast($"Clock speed: {Part.ClockSpeedNames[_movePart.Param]}  (L to label it)");
                                        Sfx.Play("click");
                                    }
                                    else AskLabel(_movePart);
                                }
                                else
                                {
                                    _lastClickPart = _movePart;
                                    _lastClickTime = Time.unscaledTime;
                                }
                            }
                            else if (_movePart.Locked)
                            {
                                Gm.Hud.Toast("Challenge inputs and outputs can't be moved.");
                            }
                            else if (_movePart.Cell != _moveOrigin)
                            {
                                Sfx.Play("place", 0.35f);
                            }
                        }
                        break;
                }
                _drag = Drag.None;
                _movePart = null;
                _pressSnapshot = null;
                ReleaseButton();
            }
        }

        void TryPlace(Vector3 mouse)
        {
            if (!Gm.IsAllowed(PlaceType))
            {
                Gm.Hud.Toast($"{PartInfo.Name(PlaceType)} isn't allowed in this challenge.", Art.Danger);
                Sfx.Play("error");
                return;
            }
            var cell = Snap(mouse);
            bool chip = PlaceType == PartType.Chip;
            if (chip && (PlaceChip == null || Chips.Find(PlaceChip.name) != PlaceChip)) { SetTool(ToolMode.Select); return; } // deleted or replaced
            if (!Circuit.CanPlace(cell, PlaceHalfW, PlaceHalfH))
            {
                Sfx.Play("error", 0.4f);
                return;
            }
            Gm.RecordUndo();
            Circuit.AddPart(PlaceType, cell, 0, true, chip ? PlaceChip : null, PartInfo.DefaultParam(PlaceType));
            Sfx.Play("place");
            Achievements.OnPartPlaced(PlaceType, Circuit.Parts.Count);
            if (chip) Achievements.OnChipPlaced(PlaceChip);
        }

        float PlaceHalfW => PlaceType == PartType.Chip && PlaceChip != null ? Part.ChipHalfW : PartInfo.HalfSize(PlaceType, PartInfo.DefaultParam(PlaceType)).x;
        float PlaceHalfH => PlaceType == PartType.Chip && PlaceChip != null ? Part.ChipHalfH(PlaceChip) : PartInfo.HalfSize(PlaceType, PartInfo.DefaultParam(PlaceType)).y;

        bool DeleteAt(Vector3 mouse)
        {
            var part = Circuit.PartAt(mouse);
            if (part != null)
            {
                if (part.Locked)
                {
                    Gm.Hud.Toast("Challenge inputs and outputs can't be deleted.");
                    Sfx.Play("error", 0.4f);
                    return true;
                }
                if (part == _hoverPart) _hoverPart = null;
                Selection.Forget(part);
                Gm.RecordUndo();
                Circuit.RemovePart(part);
                Sfx.Play("delete");
                return true;
            }
            var wire = Circuit.WireAt(mouse);
            if (wire != null)
            {
                if (wire == _hoverWire) _hoverWire = null;
                Gm.RecordUndo();
                Circuit.RemoveWire(wire);
                Sfx.Play("delete", 0.4f);
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- wiring

        /// <summary>Finds the pin to connect to: one right under the mouse, or the best free pin on the part under the mouse.</summary>
        Pin FindTarget(Vector3 mouse)
        {
            if (_wireStart == null) return null;
            var pin = Circuit.PinAt(mouse, 0.45f);
            // (A part may feed its own input: that's how you build an oscillator.)
            if (pin != null) return pin.IsInput != _wireStart.IsInput ? pin : null;

            var part = Circuit.PartAt(mouse);
            if (part == null || part == _wireStart.Owner) return null;
            var candidates = _wireStart.IsInput ? part.Outputs : part.Inputs;
            Pin best = null;
            float bestD = float.MaxValue;
            foreach (var c in candidates)
            {
                // Prefer empty inputs, then the closest.
                float d = Vector2.Distance(mouse, c.Position) + (c.IsInput && c.InWire != null ? 10f : 0f);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void DrawPreview(Vector3 mouse)
        {
            var target = FindTarget(mouse);
            Vector3 end = target != null ? target.Position : mouse;
            if (_wireStart.IsInput) Wire.Route(end, _wireStart.Position, _pts);
            else Wire.Route(_wireStart.Position, end, _pts);
            _preview.positionCount = _pts.Count;
            _preview.SetPositions(_pts.ToArray());
            var c = target != null ? Art.SignalOn : new Color(1, 1, 1, 0.5f);
            _preview.startColor = _preview.endColor = c;
        }

        void FinishWire(Vector3 mouse)
        {
            var target = FindTarget(mouse);
            string before = target != null ? SaveSystem.ToJson(Circuit) : null;
            Wire wire = target != null ? Circuit.Connect(_wireStart, target) : null;
            if (wire != null)
            {
                Gm.RecordUndo(before);
                Sfx.Play("wire");
                Achievements.OnWireConnected();
                if (Circuit.HasLoopThrough(wire.From.Owner)) Achievements.Unlock("loop");
            }
            else if (_moved && Circuit.PinAt(mouse) != _wireStart)
            {
                Gm.Hud.Toast("Wires go from an OUTPUT (right side) to an INPUT (left side).");
            }
            CancelWire();
        }

        void CancelWire()
        {
            if (_preview != null) _preview.enabled = false;
            _wireStart = null;
            if (_drag == Drag.Wire) _drag = Drag.None;
        }

        // ---------------------------------------------------------------- hover & ghost

        void UpdateHover(Vector3 mouse, bool blocked)
        {
            Pin pin = null;
            Part part = null;
            Wire wire = null;
            if (!blocked)
            {
                pin = Circuit.PinAt(mouse);
                if (pin == null) part = Circuit.PartAt(mouse);
                if (pin == null && part == null) wire = Circuit.WireAt(mouse);
            }

            if (_hoverPin != pin)
            {
                if (_hoverPin != null && _hoverPin.Transform != null) _hoverPin.Transform.localScale = Vector3.one;
                if (pin != null) pin.Transform.localScale = Vector3.one * 1.4f;
                _hoverPin = pin;
            }
            if (_hoverPart != part)
            {
                if (_hoverPart != null) _hoverPart.SetHover(false);
                if (part != null) part.SetHover(true);
                _hoverPart = part;
            }
            if (_hoverWire != wire)
            {
                if (_hoverWire != null) _hoverWire.SetHover(false);
                _hoverWire = wire;
            }
            if (_hoverWire != null) _hoverWire.SetHover(Tool == ToolMode.Delete || Input.GetMouseButton(1));

            if (pin != null)
            {
                string side = pin.IsInput ? "Input" : "Output";
                string pinName = pin.Owner.PinName(pin.IsInput, pin.Index);
                if (pinName.Length > 0) side += " " + pinName;
                HoverInfo = $"{side} of {PartInfo.Name(pin.Owner.Type)}  ({(pin.Value ? "ON" : "OFF")}) - drag to wire it";
            }
            else if (part != null)
            {
                string extra = part.Locked ? "  [fixed]" : "";
                string label = string.IsNullOrEmpty(part.Label) ? "" : $" \"{part.Label}\"";
                string tip = part.Locked || PartInfo.HasBits(part.Type) ? "" : "   <color=#6B7489>(double-click or L to label)</color>";
                string hint = part.Type == PartType.Chip
                    ? $"your own chip, {part.Inputs.Length} in / {part.Outputs.Length} out. Open CHIPS (C) to edit it."
                    : PartInfo.Hint(part.Type);
                HoverInfo = $"{part.DisplayName}{label}: {hint}{extra}{tip}";
            }
            else if (wire != null)
            {
                HoverInfo = $"Wire ({(wire.Value ? "ON" : "OFF")}) - right-click to delete";
            }
            else if (Selection.Count > 0)
            {
                HoverInfo = $"{Selection.Plural(Selection.Count)} selected: drag to move, Ctrl+C copy, Ctrl+X cut, Ctrl+V paste, Delete to remove";
            }
            else
            {
                HoverInfo = "";
            }
        }

        void UpdateGhost(Vector3 mouse, bool blocked)
        {
            var go = _ghost.transform.parent.gameObject;
            bool show = Tool == ToolMode.Place && !blocked && _drag != Drag.Wire && Circuit.PartAt(mouse) == null
                        && Circuit.PinAt(mouse) == null;
            go.SetActive(show);
            if (!show) return;

            var cell = Snap(mouse);
            go.transform.position = new Vector3(cell.x, cell.y, 0);
            bool ok = Circuit.CanPlace(cell, PlaceHalfW, PlaceHalfH);
            _ghost.size = new Vector2(PlaceHalfW * 2f - 0.2f, PlaceHalfH * 2f - 0.2f);
            // Lightened so dark parts (like DISPLAY) still show up on the dark board.
            var body = PlaceType == PartType.Chip && PlaceChip != null ? PlaceChip.Color : PartInfo.BodyColor(PlaceType);
            var c = ok ? Color.Lerp(body, Color.white, 0.25f) : Art.Danger;
            c.a = 0.45f;
            _ghost.color = c;
            string ghostName = PlaceType == PartType.Chip && PlaceChip != null ? PlaceChip.name : PartInfo.Name(PlaceType);
            _ghostText.text = ghostName;
            _ghostText.color = new Color(1, 1, 1, 0.7f);
            _ghostText.characterSize = (ghostName.Length > 6 ? 0.22f : ghostName.Length > 4 ? 0.3f : 0.42f) / 6.4f;
        }
    }
}
