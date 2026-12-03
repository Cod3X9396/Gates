using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogicLab
{
    /// <summary>
    /// Builds the on-screen interface (uGUI) from code: top bar, toolbar, challenge panel,
    /// save slots, pause menu, trophies, settings, help, text prompts and toast messages.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        GameManager Gm => GameManager.I;

        Canvas _canvas;
        RectTransform _canvasRect;
        Text _modeText, _hoverText, _statusText, _toastText;
        CanvasGroup _toastGroup;
        float _toastTimer;

        // Achievement banner
        RectTransform _achBanner;
        Text _achText;
        float _achTimer;
        readonly Queue<Achievements.Info> _achQueue = new Queue<Achievements.Info>();

        Button _selectBtn, _deleteBtn, _pauseBtn, _speedBtn, _undoBtn, _redoBtn;
        RectTransform _toolbar;
        readonly Dictionary<PartType, Button> _partButtons = new Dictionary<PartType, Button>();

        GameObject _challengePanel;
        Text _chTitle, _chDesc, _chAllowed, _chTable, _chResult;

        // Modals (full-screen dimmers with a box)
        readonly List<GameObject> _modals = new List<GameObject>();
        GameObject _listModal, _helpModal, _savesModal, _menuModal, _trophyModal, _settingsModal, _promptModal;
        Transform _listContent, _savesContent, _trophyContent;
        Text _trophyTitle, _volumeText, _fullscreenText, _pulsesText;
        Text _promptTitle;
        InputField _promptField;
        Action<string> _promptCallback;
        int _pendingDelete = -1;

        public bool ModalOpen
        {
            get
            {
                foreach (var m in _modals) if (m != null && m.activeSelf) return true;
                return false;
            }
        }

        /// <summary>True while the player is typing a name, so the board ignores the keyboard.</summary>
        public bool IsTyping => _promptModal != null && _promptModal.activeSelf;

        const string HelpText =
            "<b>BUILDING</b>\n" +
            "•  Pick a part on the bottom bar (keys <b>1</b>-<b>0</b>, <b>Shift+1</b>-<b>4</b>), then click the board to place it.\n" +
            "•  <b>Wire</b> parts by dragging from a dot on the RIGHT of a part (output) to a dot on the LEFT of another (input).\n" +
            "•  <b>Click a SWITCH</b> to flip it. <b>Hold a BUTTON</b> to press it. <b>Drag</b> a part to move it.\n" +
            "•  <b>Right-click</b> a part or wire to delete it (or use the Delete tool, <b>X</b>).\n" +
            "•  <b>Double-click</b> a part (or hover it and press <b>L</b>) to give it a label.\n" +
            "•  <b>Ctrl+Z</b> undo, <b>Ctrl+Y</b> redo.\n\n" +
            "<b>CAMERA</b>   Drag empty space or use <b>WASD</b> / arrows.  <b>Scroll</b> to zoom.  <b>F</b> frames everything.\n\n" +
            "<b>SIMULATION</b>   <b>Space</b> pause   •   <b>.</b> step one tick   •   <b>[</b> / <b>]</b> slower / faster\n\n" +
            "<b>SAVING</b>   <b>Saves</b> button or <b>F9</b>: five named slots.   <b>F5</b> / <b>Ctrl+S</b>: quick-save to the current slot.\n" +
            "Your board is also kept automatically when you quit.\n\n" +
            "<b>OTHER</b>   <b>Esc</b> menu   •   <b>F11</b> fullscreen   •   <b>H</b> this help\n\n" +
            "<b>FUN THINGS TO TRY</b>\n" +
            "•  Wire a NOT gate's output back into its own input: a blinker!  Two NORs in a loop make a memory latch.\n" +
            "•  BUZZERS play a different note depending on how high they sit. Feed them from clocks to make music.\n" +
            "•  A DISPLAY shows four signals as a hex digit (0-F). Can you build a counter?\n" +
            "•  Open <b>Challenges</b> to learn how computers are built from gates, and collect all the <b>Trophies</b>.";

        void Awake()
        {
            BuildCanvas();
            BuildTopBar();
            BuildToolbar();
            BuildChallengePanel();

            _hoverText = Label(_canvas.transform, "", 20, Art.TextDim, TextAnchor.MiddleCenter);
            Place(_hoverText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 118), new Vector2(1500, 30));

            var toastBg = Panel(_canvas.transform, "Toast", new Color(0.05f, 0.06f, 0.09f, 0.92f));
            Place(toastBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(900, 50));
            toastBg.raycastTarget = false;
            _toastGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0;
            _toastGroup.blocksRaycasts = false;
            _toastText = Label(toastBg.transform, "", 22, Art.TextColor, TextAnchor.MiddleCenter);
            Stretch(_toastText.rectTransform, 8);

            BuildAchievementBanner();

            // Modals last so they draw on top. The prompt is last of all: it opens over other modals.
            BuildChallengeList();
            BuildSaves();
            BuildTrophies();
            BuildSettings();
            BuildMenu();
            BuildHelp();
            BuildPrompt();

            // Messages stay readable above any open panel.
            _toastGroup.transform.SetAsLastSibling();
            _achBanner.SetAsLastSibling();
        }

        void Update()
        {
            if (Gm == null) return;
            if (Gm.Board != null) _hoverText.text = ModalOpen ? "" : Gm.Board.HoverInfo;

            if (_toastTimer > 0)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.4f);
            }

            UpdateAchievementBanner();

            var c = Gm.Circuit;
            _statusText.text = c.Paused
                ? "<color=#FF6B6B><b>PAUSED</b></color>  (Space to resume, . to step)"
                : $"Parts: {c.Parts.Count}   Wires: {c.Wires.Count}   Tick: {c.TickCount}";

            if (_undoBtn != null)
            {
                _undoBtn.interactable = Gm.CanUndo;
                _redoBtn.interactable = Gm.CanRedo;
            }

            // Shrink the toolbar to fit narrow windows.
            if (_toolbar != null && _canvasRect != null)
            {
                float avail = _canvasRect.rect.width - 40f;
                float w = _toolbar.rect.width;
                float s = w > avail && w > 0 ? avail / w : 1f;
                _toolbar.localScale = new Vector3(s, s, 1f);
            }

            if (IsTyping && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                SubmitPrompt();
        }

        // ---------------------------------------------------------------- public API

        public void Toast(string message) => Toast(message, Art.TextColor);

        public void Toast(string message, Color color)
        {
            if (_toastText == null) return;
            _toastText.text = message;
            _toastText.color = color;
            _toastTimer = 3f;
            _toastGroup.alpha = 1f;
        }

        public void RefreshToolbar()
        {
            if (Gm == null || Gm.Board == null) return;
            var board = Gm.Board;
            SetActiveLook(_selectBtn, board.Tool == Board.ToolMode.Select);
            SetActiveLook(_deleteBtn, board.Tool == Board.ToolMode.Delete);
            foreach (var kv in _partButtons)
            {
                bool allowed = Gm.IsAllowed(kv.Key) && (Gm.Active == null || PartInfo.IsGate(kv.Key));
                kv.Value.gameObject.SetActive(allowed);
                SetActiveLook(kv.Value, board.Tool == Board.ToolMode.Place && board.PlaceType == kv.Key);
            }
        }

        public void RefreshMode()
        {
            var ch = Gm.Active;
            if (ch != null) _modeText.text = $"Challenge: {ch.Name}";
            else if (Gm.CurrentSlot >= 0)
                _modeText.text = $"Sandbox:  <color=#FFE58C>{Escape(Gm.CurrentSlotName)}</color>  <color=#6B7489>(slot {Gm.CurrentSlot + 1}, F5 to save)</color>";
            else _modeText.text = "Sandbox: build anything you like  <color=#6B7489>(unsaved, press Saves to keep it)</color>";

            _challengePanel.SetActive(ch != null);
            if (ch != null)
            {
                _chTitle.text = ch.Name + (ch.Solved ? "  <color=#5CFF94>(solved)</color>" : "");
                _chDesc.text = ch.Description;
                _chAllowed.text = "Allowed gates: " + ch.AllowedText();
                _chTable.text = "<b>Goal</b>\n" + ch.TruthTable();
                _chResult.text = "Flip the switches to try it out, then press <b>Run Test</b> (T).";
            }
            if (_savesModal != null && _savesModal.activeSelf) RebuildSaves();
            RefreshToolbar();
        }

        public void ShowTestResult(string text)
        {
            _chResult.text = text;
            if (Gm.Active != null)
                _chTitle.text = Gm.Active.Name + (Gm.Active.Solved ? "  <color=#5CFF94>(solved)</color>" : "");
        }

        public void ToggleHelp() => SetHelpVisible(!_helpModal.activeSelf);

        public void SetHelpVisible(bool visible)
        {
            if (visible) ShowModal(_helpModal);
            else _helpModal.SetActive(false);
        }

        /// <summary>Closes the text prompt if one is open, otherwise every modal.</summary>
        public void CloseModals()
        {
            if (IsTyping) { ClosePrompt(); return; }
            foreach (var m in _modals) m.SetActive(false);
        }

        public void TogglePause()
        {
            Gm.Circuit.Paused = !Gm.Circuit.Paused;
            RefreshPause();
            Sfx.Play("click");
        }

        public void RefreshPause()
        {
            _pauseBtn.GetComponentInChildren<Text>().text = Gm.Circuit.Paused ? "Resume" : "Pause";
        }

        public static string SpeedText(float s) => s < 1f ? (s == 0.25f ? "1/4x" : "1/2x") : $"{s:0}x";

        public void RefreshSpeed()
        {
            _speedBtn.GetComponentInChildren<Text>().text = "Speed " + SpeedText(Gm.Circuit.Speed);
        }

        public void ToggleFullscreen()
        {
            if (Screen.fullScreen)
            {
                // A window that fits on smaller (laptop) screens too.
                int w = Mathf.Min(1600, Mathf.RoundToInt(Display.main.systemWidth * 0.85f));
                int h = Mathf.Min(900, Mathf.RoundToInt(Display.main.systemHeight * 0.8f));
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
            else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            Invoke(nameof(RefreshSettings), 0.2f);
        }

        public void ShowAchievement(Achievements.Info info) => _achQueue.Enqueue(info);

        // ---------------------------------------------------------------- canvas, bars

        void BuildCanvas()
        {
            var go = new GameObject("HUD", typeof(RectTransform));
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _canvasRect = (RectTransform)go.transform;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

#if UNITY_2023_1_OR_NEWER
            bool hasEventSystem = FindAnyObjectByType<EventSystem>() != null;
#else
            bool hasEventSystem = FindObjectOfType<EventSystem>() != null;
#endif
            if (!hasEventSystem)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        void BuildTopBar()
        {
            var title = Label(_canvas.transform, "LOGIC LAB", 40, Art.TextColor, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -18), new Vector2(600, 50));
            _modeText = Label(_canvas.transform, "", 22, Art.TextDim, TextAnchor.UpperLeft);
            Place(_modeText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -66), new Vector2(1000, 30));

            var row = UIObj("TopButtons", _canvas.transform);
            Place(RT(row), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -18), new Vector2(1200, 56));
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childAlignment = TextAnchor.UpperRight;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            Btn(row.transform, "Challenges", OpenChallengeList, 150, 52);
            Btn(row.transform, "Saves", OpenSaves, 100, 52);
            Btn(row.transform, "Trophies", OpenTrophies, 120, 52);
            Btn(row.transform, "Clear", () => Gm.ClearBoard(), 90, 52);
            _pauseBtn = Btn(row.transform, "Pause", TogglePause, 110, 52);
            _speedBtn = Btn(row.transform, "Speed 1x", () => Gm.CycleSpeed(+1), 130, 52);
            Btn(row.transform, "Menu", OpenMenu, 100, 52);
            Btn(row.transform, "?", ToggleHelp, 56, 52);

            _statusText = Label(_canvas.transform, "", 19, Art.TextDim, TextAnchor.UpperRight);
            Place(_statusText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -82), new Vector2(700, 28));
        }

        void BuildToolbar()
        {
            var bar = Panel(_canvas.transform, "Toolbar", Art.PanelColor);
            _toolbar = bar.rectTransform;
            Place(bar.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(100, 92));
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(10, 10, 10, 10);
            h.spacing = 6;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = bar.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            _selectBtn = Btn(bar.transform, "Select\n<size=14><color=#8A93A6>Q</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Select), 84, 72, 19);
            _deleteBtn = Btn(bar.transform, "Delete\n<size=14><color=#8A93A6>X</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Delete), 84, 72, 19);
            _undoBtn = Btn(bar.transform, "Undo\n<size=14><color=#8A93A6>Ctrl+Z</color></size>", () => Gm.Undo(), 78, 72, 18);
            _redoBtn = Btn(bar.transform, "Redo\n<size=14><color=#8A93A6>Ctrl+Y</color></size>", () => Gm.Redo(), 78, 72, 18);

            for (int i = 0; i < PartInfo.All.Length; i++)
            {
                if (i == 0 || i == 3 || i == 10)
                {
                    var gap = UIObj("Gap", bar.transform);
                    gap.AddComponent<LayoutElement>().preferredWidth = 8;
                }
                var type = PartInfo.All[i];
                string key = i < 9 ? (i + 1).ToString() : i == 9 ? "0" : "Shift+" + (i - 9);
                string name = PartInfo.Name(type);
                int size = name.Length > 6 ? 15 : name.Length > 4 ? 17 : 19;
                var b = Btn(bar.transform, $"<size={size}>{name}</size>\n<size=13><color=#8A93A6>{key}</color></size>",
                    () => Gm.Board.SetTool(Board.ToolMode.Place, type), 82, 72, 19);
                // a coloured strip matching the part
                var strip = Panel(b.transform, "Strip", PartInfo.BodyColor(type));
                strip.raycastTarget = false;
                Place(strip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(62, 6));
                _partButtons[type] = b;
            }
        }

        void BuildChallengePanel()
        {
            var panel = Panel(_canvas.transform, "ChallengePanel", Art.PanelColor);
            _challengePanel = panel.gameObject;
            Place(panel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -110), new Vector2(480, 200));
            var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(20, 20, 18, 18);
            v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _chTitle = Label(panel.transform, "", 28, Art.TextColor, TextAnchor.UpperLeft, FontStyle.Bold);
            _chDesc = Label(panel.transform, "", 20, Art.TextColor, TextAnchor.UpperLeft);
            _chAllowed = Label(panel.transform, "", 18, new Color(1f, 0.85f, 0.5f), TextAnchor.UpperLeft);
            _chTable = Label(panel.transform, "", 20, Art.TextDim, TextAnchor.UpperLeft);

            var row = Row(panel.transform);
            var runBtn = Btn(row, "<b>Run Test</b> (T)", () => Gm.RunTest(), 180, 50);
            runBtn.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
            Btn(row, "Reset", () => Gm.ResetChallenge(), 110, 50);
            Btn(row, "Exit", () => Gm.ExitChallenge(), 110, 50);

            _chResult = Label(panel.transform, "", 19, Art.TextColor, TextAnchor.UpperLeft);
            _challengePanel.SetActive(false);
        }

        void BuildAchievementBanner()
        {
            var bg = Panel(_canvas.transform, "Trophy", new Color(0.32f, 0.25f, 0.08f, 0.96f));
            bg.raycastTarget = false;
            _achBanner = bg.rectTransform;
            Place(_achBanner, new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(620, 84));
            var edge = Panel(bg.transform, "Edge", new Color(1f, 0.82f, 0.3f));
            edge.raycastTarget = false;
            Place(edge.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(10, 84));
            _achText = Label(bg.transform, "", 22, Art.TextColor, TextAnchor.MiddleCenter);
            Stretch(_achText.rectTransform, 10);
        }

        void UpdateAchievementBanner()
        {
            if (_achTimer <= 0f && _achQueue.Count > 0)
            {
                var a = _achQueue.Dequeue();
                _achText.text = $"<color=#FFD24D><b>TROPHY UNLOCKED:  {a.Title}</b></color>\n<size=18>{a.Description}</size>";
                _achTimer = 4f;
            }
            float shown = 0f;
            if (_achTimer > 0f)
            {
                _achTimer -= Time.unscaledDeltaTime;
                float t = 4f - _achTimer;
                shown = Mathf.Clamp01(Mathf.Min(t / 0.25f, _achTimer / 0.35f));
            }
            // Slides down from above the screen.
            _achBanner.anchoredPosition = new Vector2(0, Mathf.Lerp(10f, -200f, Smooth(shown)));
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        // ---------------------------------------------------------------- challenges

        void BuildChallengeList()
        {
            _listModal = Modal("ChallengeList", 640, out var box);
            Title(box, "CHALLENGES");
            Sub(box, "Each puzzle gives you input switches and output lamps.\nBuild the circuit in between.");

            var content = UIObj("List", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(290, 66);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _listContent = content.transform;

            Btn(box, "Close", () => _listModal.SetActive(false), 590, 50);
        }

        void OpenChallengeList()
        {
            foreach (Transform child in _listContent) Destroy(child.gameObject);
            foreach (var ch in Challenges.All)
            {
                var c = ch;
                int best = PlayerPrefs.GetInt("best_" + c.Id, -1);
                string mark = c.Solved ? $"\n<size=15><color=#5CFF94>solved - best: {best} gates</color></size>" : "";
                var b = Btn(_listContent, c.Name + mark, () =>
                {
                    _listModal.SetActive(false);
                    Gm.StartChallenge(c);
                }, 290, 66, 20);
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                b.GetComponentInChildren<Text>().rectTransform.offsetMin = new Vector2(16, 0);
            }
            ShowModal(_listModal);
        }

        // ---------------------------------------------------------------- save slots

        void BuildSaves()
        {
            _savesModal = Modal("Saves", 940, out var box);
            Title(box, "SAVED CIRCUITS");
            Sub(box, $"You have {SaveSystem.SlotCount} slots. Give each circuit a name so you can find it again.");
            var content = UIObj("Slots", box);
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            _savesContent = content.transform;

            var row = Row(box);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Btn(row, "New empty circuit", () => { _savesModal.SetActive(false); Gm.NewCircuit(); }, 280, 50);
            Btn(row, "Close", () => _savesModal.SetActive(false), 200, 50);
        }

        public void OpenSaves()
        {
            _pendingDelete = -1;
            RebuildSaves();
            ShowModal(_savesModal);
        }

        void RebuildSaves()
        {
            foreach (Transform child in _savesContent) Destroy(child.gameObject);
            bool inChallenge = Gm.Active != null;
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                int slot = i;
                var file = SaveSystem.ReadSlot(slot);
                bool current = slot == Gm.CurrentSlot && file != null && !inChallenge;

                var bg = Panel(_savesContent, "Slot", current ? new Color(0.16f, 0.24f, 0.2f) : new Color(0.08f, 0.09f, 0.12f));
                bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 78;
                var h = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(18, 12, 12, 12);
                h.spacing = 8;
                h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;

                string info = file == null
                    ? $"<color=#6B7489><b>{slot + 1}.</b>  Empty slot</color>"
                    : $"<b>{slot + 1}.  {Escape(file.name)}</b>{(current ? "  <color=#5CFF94>(open now)</color>" : "")}\n" +
                      $"<size=16><color=#8A93A6>{file.parts} parts, {file.wires} wires   ·   {SaveSystem.FriendlyTime(file.savedAt)}</color></size>";
                var label = Label(bg.transform, info, 22, Art.TextColor, TextAnchor.MiddleLeft);
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

                var save = Btn(bg.transform, file == null ? "Save here" : "Save", () =>
                {
                    string suggested = file != null ? file.name
                        : !string.IsNullOrEmpty(Gm.CurrentSlotName) ? Gm.CurrentSlotName
                        : $"Circuit {slot + 1}";
                    string title = file == null ? $"Name this circuit (slot {slot + 1})" : $"Save over \"{file.name}\"?  Name it:";
                    Prompt(title, suggested, "My awesome circuit", name => Gm.SaveToSlot(slot, name));
                }, 120, 52, 20);
                SetEnabled(save, !inChallenge);

                var load = Btn(bg.transform, "Load", () => { _savesModal.SetActive(false); Gm.LoadFromSlot(slot); }, 100, 52, 20);
                SetEnabled(load, file != null);
                if (file != null) load.GetComponent<Image>().color = new Color(0.2f, 0.45f, 0.75f);

                var rename = Btn(bg.transform, "Rename", () =>
                    Prompt($"Rename slot {slot + 1}", file.name, "New name", name => Gm.RenameSlot(slot, name)), 110, 52, 20);
                SetEnabled(rename, file != null);

                bool confirming = _pendingDelete == slot;
                var del = Btn(bg.transform, confirming ? "Sure?" : "Delete", () =>
                {
                    if (_pendingDelete == slot) { _pendingDelete = -1; Gm.DeleteSlot(slot); }
                    else { _pendingDelete = slot; RebuildSaves(); }
                }, 100, 52, 20);
                SetEnabled(del, file != null);
                if (confirming) del.GetComponent<Image>().color = new Color(0.75f, 0.25f, 0.25f);
            }
            if (inChallenge)
            {
                var note = Label(_savesContent, "<color=#FFD966>You're in a challenge. Loading a slot exits it; saving works in the Sandbox.</color>", 18, Art.TextColor, TextAnchor.MiddleCenter);
                note.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            }
        }

        public static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");

        // ---------------------------------------------------------------- text prompt

        void BuildPrompt()
        {
            _promptModal = Modal("Prompt", 640, out var box);
            _promptTitle = Title(box, "");
            _promptTitle.fontSize = 28;

            var bg = Panel(box, "Input", new Color(0.05f, 0.06f, 0.08f));
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
            _promptField = bg.gameObject.AddComponent<InputField>();
            _promptField.targetGraphic = bg;
            var text = Label(bg.transform, "", 26, Art.TextColor, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform, 14);
            var ph = Label(bg.transform, "", 26, new Color(0.45f, 0.5f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Italic);
            Stretch(ph.rectTransform, 14);
            _promptField.textComponent = text;
            _promptField.placeholder = ph;
            _promptField.characterLimit = SaveSystem.MaxNameLength;
            _promptField.lineType = InputField.LineType.SingleLine;
            _promptField.caretColor = Art.TextColor;
            _promptField.customCaretColor = true;
            _promptField.selectionColor = new Color(0.25f, 0.55f, 0.95f, 0.5f);

            var row = Row(box);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var ok = Btn(row, "<b>OK</b>  (Enter)", SubmitPrompt, 260, 52);
            ok.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
            Btn(row, "Cancel  (Esc)", ClosePrompt, 260, 52);
            _promptModal.SetActive(false);
        }

        /// <summary>Asks the player to type a short name. <paramref name="onOk"/> runs only if they press OK / Enter.</summary>
        public void Prompt(string title, string initial, string placeholder, Action<string> onOk)
        {
            _promptTitle.text = title;
            ((Text)_promptField.placeholder).text = placeholder;
            _promptField.text = initial ?? "";
            _promptCallback = onOk;
            _promptModal.SetActive(true);
            _promptModal.transform.SetAsLastSibling();
            _promptField.Select();
            _promptField.ActivateInputField();
        }

        void SubmitPrompt()
        {
            if (!IsTyping) return;
            var cb = _promptCallback;
            string text = _promptField.text;
            ClosePrompt();
            cb?.Invoke(text);
        }

        void ClosePrompt()
        {
            _promptCallback = null;
            _promptModal.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ---------------------------------------------------------------- menu, trophies, settings, help

        void BuildMenu()
        {
            _menuModal = Modal("Menu", 480, out var box);
            Title(box, "LOGIC LAB");
            void Item(string text, UnityAction action) => Btn(box, text, action, 430, 56, 24);
            Item("Resume", () => _menuModal.SetActive(false));
            Item("New empty circuit", () => { _menuModal.SetActive(false); Gm.NewCircuit(); });
            Item("Saved circuits", OpenSaves);
            Item("Challenges", OpenChallengeList);
            Item("Trophies", OpenTrophies);
            Item("Settings", OpenSettings);
            Item("How to play", () => SetHelpVisible(true));
            var quit = Btn(box, "Quit to desktop", () => Gm.Quit(), 430, 56, 24);
            quit.GetComponent<Image>().color = new Color(0.55f, 0.22f, 0.24f);
        }

        public void OpenMenu() => ShowModal(_menuModal);

        void BuildTrophies()
        {
            _trophyModal = Modal("Trophies", 960, out var box);
            _trophyTitle = Title(box, "TROPHIES");
            var content = UIObj("List", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(445, 74);
            grid.spacing = new Vector2(10, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _trophyContent = content.transform;
            Btn(box, "Close", () => _trophyModal.SetActive(false), 900, 50);
        }

        void OpenTrophies()
        {
            foreach (Transform child in _trophyContent) Destroy(child.gameObject);
            foreach (var a in Achievements.All)
            {
                bool got = Achievements.IsUnlocked(a.Id);
                var bg = Panel(_trophyContent, "Trophy", got ? new Color(0.3f, 0.24f, 0.08f) : new Color(0.08f, 0.09f, 0.12f));
                var t = Label(bg.transform,
                    got ? $"<color=#FFD24D><b>{a.Title}</b>  <size=15>UNLOCKED</size></color>\n<size=16>{a.Description}</size>"
                        : $"<color=#8A93A6><b>{a.Title}</b></color>\n<size=16><color=#6B7489>{a.Description}</color></size>",
                    21, Art.TextColor, TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 14);
            }
            _trophyTitle.text = $"TROPHIES  <color=#FFD24D>{Achievements.UnlockedCount} / {Achievements.All.Length}</color>";
            ShowModal(_trophyModal);
        }

        void BuildSettings()
        {
            _settingsModal = Modal("Settings", 640, out var box);
            Title(box, "SETTINGS");

            var vol = Row(box);
            _volumeText = Label(vol, "", 24, Art.TextColor, TextAnchor.MiddleLeft);
            _volumeText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Btn(vol, "-", () => ChangeVolume(-0.1f), 64, 52, 28);
            Btn(vol, "+", () => ChangeVolume(+0.1f), 64, 52, 28);

            var fs = Row(box);
            _fullscreenText = Label(fs, "", 24, Art.TextColor, TextAnchor.MiddleLeft);
            _fullscreenText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Btn(fs, "Toggle (F11)", ToggleFullscreen, 200, 52);

            var pulses = Row(box);
            _pulsesText = Label(pulses, "", 24, Art.TextColor, TextAnchor.MiddleLeft);
            _pulsesText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Btn(pulses, "Toggle", () =>
            {
                Wire.ShowPulses = !Wire.ShowPulses;
                PlayerPrefs.SetInt("pulses", Wire.ShowPulses ? 1 : 0);
                RefreshSettings();
            }, 200, 52);

            Sub(box, "Saves are stored in:\n<size=15>" + Escape(Application.persistentDataPath) + "</size>");
            Btn(box, "Close", () => _settingsModal.SetActive(false), 590, 50);
        }

        void OpenSettings()
        {
            RefreshSettings();
            ShowModal(_settingsModal);
        }

        void ChangeVolume(float delta)
        {
            AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + delta) * 10f) / 10f);
            PlayerPrefs.SetFloat("volume", AudioListener.volume);
            RefreshSettings();
        }

        void RefreshSettings()
        {
            _volumeText.text = $"Volume: <b>{Mathf.RoundToInt(AudioListener.volume * 100)}%</b>";
            _fullscreenText.text = $"Fullscreen: <b>{(Screen.fullScreen ? "On" : "Off")}</b>";
            _pulsesText.text = $"Signal pulses on wires: <b>{(Wire.ShowPulses ? "On" : "Off")}</b>";
        }

        void BuildHelp()
        {
            _helpModal = Modal("Help", 1180, out var box);
            Title(box, "HOW TO PLAY LOGIC LAB");
            Label(box, HelpText, 20, Art.TextColor, TextAnchor.UpperLeft);
            Btn(box, "Let's build!", () => _helpModal.SetActive(false), 1130, 54, 24);
        }

        /// <summary>Shows one modal and hides the others.</summary>
        void ShowModal(GameObject modal)
        {
            if (IsTyping) ClosePrompt();
            foreach (var m in _modals) m.SetActive(m == modal);
            Sfx.Play("click", 0.3f);
        }

        /// <summary>A full-screen dimmer with a centred box that grows to fit its contents.</summary>
        GameObject Modal(string name, float width, out Transform box)
        {
            var dim = Panel(_canvas.transform, name, new Color(0, 0, 0, 0.6f));
            dim.sprite = null;
            Stretch(dim.rectTransform);
            var panel = Panel(dim.transform, "Box", Art.PanelColor);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 400));
            var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(25, 25, 22, 22);
            v.spacing = 14;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            box = panel.transform;
            dim.gameObject.SetActive(false);
            _modals.Add(dim.gameObject);
            return dim.gameObject;
        }

        // ---------------------------------------------------------------- UI helpers

        static Text Title(Transform box, string text)
        {
            var t = Label(box, text, 34, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            return t;
        }

        static void Sub(Transform box, string text) => Label(box, text, 19, Art.TextDim, TextAnchor.MiddleCenter);

        static Transform Row(Transform parent)
        {
            var row = UIObj("Row", parent);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            return row.transform;
        }

        static GameObject UIObj(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static RectTransform RT(GameObject go) => (RectTransform)go.transform;

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float pad = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        static Image Panel(Transform parent, string name, Color color)
        {
            var go = UIObj(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = Art.Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.5f;
            img.color = color;
            return img;
        }

        static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var go = UIObj("Text", parent);
            var t = go.AddComponent<Text>();
            t.font = Art.Font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        static Button Btn(Transform parent, string label, UnityAction onClick, float width, float height, int fontSize = 22)
        {
            var img = Panel(parent, "Button", Art.ButtonColor);
            img.rectTransform.sizeDelta = new Vector2(width, height);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            colors.selectedColor = new Color(0.92f, 0.92f, 0.92f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.45f);
            colors.colorMultiplier = 1.3f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None }; // keep Space/arrows for the game
            btn.onClick.AddListener(() =>
            {
                Sfx.Play("click", 0.4f);
                // Deselect first so Space/Enter don't "press" the button again
                // (and so a text box the click opens keeps its focus).
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            });
            btn.onClick.AddListener(onClick);

            var text = Label(img.transform, label, fontSize, Art.TextColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 4);
            return btn;
        }

        /// <summary>Enables or greys out a button, including its label.</summary>
        static void SetEnabled(Button b, bool enabled)
        {
            b.interactable = enabled;
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = enabled ? Art.TextColor : new Color(0.45f, 0.49f, 0.58f);
            if (!enabled) b.GetComponent<Image>().color = new Color(0.13f, 0.145f, 0.19f);
        }

        static void SetActiveLook(Button b, bool active)
        {
            if (b == null) return;
            b.GetComponent<Image>().color = active ? Art.ButtonActive : Art.ButtonColor;
        }
    }
}
