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
        public string HoverInfo { get; private set; } = "";

        enum Drag { None, Wire, Move, Pan }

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
            Gm.Hud.RefreshToolbar();
        }

        void Update()
        {
            if (Gm == null || Gm.Hud == null) return;
            Vector3 mouse = MouseWorld();
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool modal = Gm.Hud.ModalOpen;

            HandleKeys();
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

        void HandleKeys()
        {
            var hud = Gm.Hud;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hud.ModalOpen) hud.CloseModals();
                else if (_drag == Drag.Wire) CancelWire();
                else SetTool(ToolMode.Select);
            }
            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F1)) hud.ToggleHelp();
            if (hud.ModalOpen) return;

            if (Input.GetKeyDown(KeyCode.Q)) SetTool(ToolMode.Select);
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete)) SetTool(ToolMode.Delete);

            for (int i = 0; i < PartInfo.All.Length && i < 10; i++)
            {
                var key = i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i;
                if (Input.GetKeyDown(key)) SetTool(ToolMode.Place, PartInfo.All[i]);
            }

            if (Input.GetKeyDown(KeyCode.Space)) hud.TogglePause();
            if (Input.GetKeyDown(KeyCode.T) && Gm.Active != null) Gm.RunTest();
            if (Input.GetKeyDown(KeyCode.F5)) Gm.SaveSandbox();
            if (Input.GetKeyDown(KeyCode.F9)) Gm.LoadSandbox();
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Home)) FrameAll();

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                        || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (!ctrl)
            {
                Vector3 move = Vector3.zero;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1;
                Cam.transform.position += move.normalized * (Cam.orthographicSize * 1.4f * Time.unscaledDeltaTime);
            }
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
            foreach (var p in Circuit.Parts) b.Encapsulate(p.transform.position);
            b.Expand(5f);
            Cam.transform.position = new Vector3(b.center.x, b.center.y, -10);
            float sizeForWidth = b.size.x / (2f * Cam.aspect);
            Cam.orthographicSize = Mathf.Clamp(Mathf.Max(b.size.y / 2f, sizeForWidth), 5f, 40f);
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
                    if (part != null)
                    {
                        _drag = Drag.Move;
                        _movePart = part;
                        _moveOrigin = part.Cell;
                        _moveOffset = part.transform.position - mouse;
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
                            var cell = Snap(mouse + _moveOffset);
                            if (cell != _movePart.Cell && Circuit.CanPlace(cell, _movePart))
                            {
                                _movePart.SetCell(cell);
                                _movePart.RedrawWires();
                            }
                        }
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
                    case Drag.Move:
                        if (_movePart != null)
                        {
                            if (!_moved)
                            {
                                if (_movePart.Type == PartType.Switch) _movePart.Toggle();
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
            if (!Circuit.CanPlace(cell))
            {
                Sfx.Play("error", 0.4f);
                return;
            }
            Circuit.AddPart(PlaceType, cell);
            Sfx.Play("place");
        }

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
                Circuit.RemovePart(part);
                Sfx.Play("delete");
                return true;
            }
            var wire = Circuit.WireAt(mouse);
            if (wire != null)
            {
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
            if (target != null && Circuit.Connect(_wireStart, target) != null)
            {
                Sfx.Play("wire");
            }
            else if (_moved && Circuit.PinAt(mouse) != _wireStart)
            {
                Gm.Hud.Toast("Wires go from an OUTPUT (right side) to an INPUT (left side).");
            }
            CancelWire();
        }

        void CancelWire()
        {
            _preview.enabled = false;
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
                HoverInfo = $"{side} of {PartInfo.Name(pin.Owner.Type)}  ({(pin.Value ? "ON" : "OFF")}) - drag to wire it";
            }
            else if (part != null)
            {
                string extra = part.Locked ? "  [fixed]" : "";
                string label = string.IsNullOrEmpty(part.Label) ? "" : $" \"{part.Label}\"";
                HoverInfo = $"{PartInfo.Name(part.Type)}{label}: {PartInfo.Hint(part.Type)}{extra}";
            }
            else if (wire != null)
            {
                HoverInfo = $"Wire ({(wire.Value ? "ON" : "OFF")}) - right-click to delete";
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
            bool ok = Circuit.CanPlace(cell);
            var c = ok ? PartInfo.BodyColor(PlaceType) : Art.Danger;
            c.a = 0.4f;
            _ghost.color = c;
            _ghostText.text = PartInfo.Name(PlaceType);
            _ghostText.color = new Color(1, 1, 1, 0.7f);
            _ghostText.characterSize = (PlaceType == PartType.Switch || PlaceType == PartType.Clock ? 0.3f : 0.42f) / 6.4f;
        }
    }
}
