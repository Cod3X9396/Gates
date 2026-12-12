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
        readonly Queue<(string header, string title, string desc)> _achQueue = new Queue<(string, string, string)>();

        Button _selectBtn, _deleteBtn, _pauseBtn, _speedBtn, _undoBtn, _redoBtn;
        RectTransform _toolbar;
        readonly Dictionary<PartType, Button> _partButtons = new Dictionary<PartType, Button>();

        GameObject _challengePanel;
        Text _chTitle, _chDesc, _chAllowed, _chTable, _chResult;

        // Modals (full-screen dimmers with a box)
        readonly List<GameObject> _modals = new List<GameObject>();
        GameObject _listModal, _helpModal, _savesModal, _menuModal, _trophyModal, _settingsModal, _promptModal, _examplesModal, _chipsModal;
        Transform _chipsContent, _chipsBuiltin;
        Text _chipsTitle, _chipsSub, _chipsBuiltinHeader, _chipsUserHeader;
        Button _chipsMakeBtn;

        // Guide
        GameObject _guideModal, _chapterModal;
        Transform _guideList, _chapterActions;
        Text _guideTitle, _chapterTitle, _chapterBody;
        Button _chapterPrev, _chapterNext;
        int _chapterIndex;

        // ROM editor
        GameObject _romModal;

        // NUMBER / DECIMAL settings
        GameObject _numModal, _numFieldRow;
        Part _numPart;
        Text _numTitle, _numInfo, _numBits;
        InputField _numField;
        Part _romPart;
        bool _romUndoRecorded;
        readonly Image[] _romRows = new Image[Isa.Size];
        readonly Text[] _romOp = new Text[Isa.Size], _romVal = new Text[Isa.Size], _romBits = new Text[Isa.Size];
        Button _chipsBtn, _nextBtn;
        readonly Button[] _endlessBtns = new Button[Endless.Levels.Length];
        ChipDef _pendingChipDelete;
        Text _listTitle;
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
            "•  Pick a part on the bottom bar (or press the key shown on it), then click the board to place it.\n" +
            "•  <b>Wire</b> parts by dragging from a dot on the RIGHT of a part (output) to a dot on the LEFT of another (input).\n" +
            "•  <b>Click a SWITCH</b> to flip it. <b>Hold a BUTTON</b> to press it. <b>Drag</b> a part to move it.\n" +
            "•  <b>Right-click</b> a part or wire to delete it (or use the Delete tool, <b>X</b>).\n" +
            "•  <b>Double-click</b> a part (or hover it and press <b>L</b>) to give it a label. Double-click a CLOCK to change its speed, a ROM to program it.\n" +
            "•  <b>Shift+drag</b> a box to select parts, then drag them together or press <b>Delete</b>. <b>Ctrl+click</b> adds or removes one.\n" +
            "•  <b>Ctrl+C</b> copy, <b>Ctrl+X</b> cut, <b>Ctrl+V</b> paste, <b>Ctrl+D</b> duplicate, <b>Ctrl+A</b> all.   <b>Ctrl+Z</b> undo, <b>Ctrl+Y</b> redo.\n\n" +
            "<b>CAMERA</b>   Drag empty space or use <b>WASD</b> / arrows.  <b>Scroll</b> to zoom.  <b>F</b> frames everything.\n\n" +
            "<b>SIMULATION</b>   <b>Space</b> pause   •   <b>.</b> step one tick   •   <b>[</b> / <b>]</b> slower / faster\n\n" +
            "<b>SAVING</b>   <b>Saves</b> button or <b>F9</b>: five named slots.   <b>F5</b> / <b>Ctrl+S</b>: quick-save to the current slot.\n" +
            "Your board is also kept automatically when you quit.\n\n" +
            "<b>OTHER</b>   <b>Esc</b> menu   •   <b>F11</b> fullscreen   •   <b>H</b> this help\n\n" +
            "<b>FUN THINGS TO TRY</b>\n" +
            "•  Wire a NOT gate's output back into its own input: a blinker!  Two NORs in a loop make a memory latch.\n" +
            "•  BUZZERS play a different note depending on how high they sit. Feed them from clocks to make music.\n" +
            "•  TOGGLE and MEMORY parts <b>remember</b> a bit. Chain TOGGLEs into a DISPLAY to build a counter!\n" +
            "•  <b>Make a game:</b> steer dots on a SCREEN with a KEYPAD, COUNTERS and RANDOM. Try <b>Catch the dot</b> in Examples!\n" +
            "•  <b>NUMBER</b> turns a number into binary and <b>DECIMAL</b> turns binary back. Double-click either to pick how many bits.\n" +
            "•  <b>Guide</b>: build a real computer step by step, unlocking chips as you go. Then program it!\n" +
            "•  Stuck or curious? Load a ready-made circuit from <b>Examples</b> and take it apart.\n" +
            "•  <b>CHIPS</b> (<b>C</b>): turn any circuit into one reusable part. Switches become its inputs, lamps its outputs.\n" +
            "•  Open <b>Challenges</b> to learn how computers are built. Use as few parts as par for a <b>PERFECT</b>. <b>Endless</b> puzzles never run out.";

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
            BuildExamples();
            BuildChips();
            BuildGuide();
            BuildRom();
            BuildNumberSettings();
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
            UpdateRomHighlight();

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
            if (_chipsBtn != null)
            {
                _chipsBtn.gameObject.SetActive(Gm.Active == null || Gm.Active.AllowedChips.Length > 0);
                SetActiveLook(_chipsBtn, board.Tool == Board.ToolMode.Place && board.PlaceType == PartType.Chip);
            }
            foreach (var kv in _partButtons)
            {
                bool allowed = Gm.IsAllowed(kv.Key) && (Gm.Active == null || PartInfo.IsGate(kv.Key) || PartInfo.IsMemory(kv.Key));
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
                _nextBtn.gameObject.SetActive(ch.IsEndless);
                if (ch.IsEndless)
                {
                    _chDesc.text += $"\nStreak: <color=#FFD24D><b>{Endless.Streak(ch.Level)}</b></color>   Best: {Endless.BestStreak(ch.Level)}";
                    _nextBtn.GetComponentInChildren<Text>().text = ch.Solved ? "<b>Next</b>" : "Skip";
                    _nextBtn.GetComponent<Image>().color = ch.Solved ? Art.ButtonActive : Art.ButtonColor;
                }
                _chAllowed.text = "Allowed: " + ch.AllowedText() + $"   <color=#9AA3B5>Par: {ch.Par} parts</color>";
                _chTable.text = ch.IsTimed ? "<b>Goal, step by step</b>\n" + ch.Goal() : "<b>Goal</b>\n" + ch.Goal();
                _chResult.text = ch.IsTimed
                    ? "Flip the switches in this order to try it, then press <b>Run Test</b> (T)."
                    : "Flip the switches to try it out, then press <b>Run Test</b> (T).";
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

        public void ShowAchievement(Achievements.Info info) => ShowBanner("TROPHY UNLOCKED", info.Title, info.Description);

        /// <summary>The gold banner that slides down from the top (trophies, new chips).</summary>
        public void ShowBanner(string header, string title, string description) => _achQueue.Enqueue((header, title, description));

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

            var guide = Btn(row.transform, "<b>Guide</b>", OpenGuide, 110, 52);
            guide.GetComponent<Image>().color = new Color(0.55f, 0.43f, 0.12f);
            Btn(row.transform, "Challenges", OpenChallengeList, 150, 52);
            Btn(row.transform, "Examples", OpenExamples, 130, 52);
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
            h.padding = new RectOffset(8, 8, 10, 10);
            h.spacing = 3;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = bar.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            _selectBtn = Btn(bar.transform, "Select\n<size=14><color=#8A93A6>Q</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Select), 64, 72, 17);
            _deleteBtn = Btn(bar.transform, "Delete\n<size=14><color=#8A93A6>X</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Delete), 64, 72, 17);
            _undoBtn = Btn(bar.transform, "Undo\n<size=14><color=#8A93A6>Ctrl+Z</color></size>", () => Gm.Undo(), 58, 72, 16);
            _redoBtn = Btn(bar.transform, "Redo\n<size=14><color=#8A93A6>Ctrl+Y</color></size>", () => Gm.Redo(), 58, 72, 16);

            for (int i = 0; i < PartInfo.All.Length; i++)
            {
                if (i == 0 || i == 3 || i == 10 || i == 14 || i == 17 || i == 19)
                {
                    var gap = UIObj("Gap", bar.transform);
                    gap.AddComponent<LayoutElement>().preferredWidth = 8;
                }
                var type = PartInfo.All[i];
                string key = i < 9 ? (i + 1).ToString() : i == 9 ? "0" : i < 19 ? "Shift+" + (i - 9) : new[] { "Shift+0", "K", "R", "N" }[i - 19];
                string name = PartInfo.Name(type);
                int size = name.Length > 6 ? 12 : name.Length > 5 ? 13 : name.Length > 4 ? 15 : 18;
                var b = Btn(bar.transform, $"<size={size}>{name}</size>\n<size=13><color=#8A93A6>{key}</color></size>",
                    () => Gm.Board.SetTool(Board.ToolMode.Place, type), 60, 72, 18);
                b.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Overflow; // keep long names on one line
                // a coloured strip matching the part
                var strip = Panel(b.transform, "Strip", PartInfo.BodyColor(type));
                strip.raycastTarget = false;
                Place(strip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(46, 6));
                _partButtons[type] = b;
            }

            var chipGap = UIObj("Gap", bar.transform);
            chipGap.AddComponent<LayoutElement>().preferredWidth = 8;
            _chipsBtn = Btn(bar.transform, "<size=16><b>CHIPS</b></size>\n<size=13><color=#8A93A6>C</color></size>", OpenChips, 64, 72, 18);
            var chipStrip = Panel(_chipsBtn.transform, "Strip", new Color(0.55f, 0.75f, 1f));
            chipStrip.raycastTarget = false;
            Place(chipStrip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(52, 6));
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
            var runBtn = Btn(row, "<b>Run Test</b> (T)", () => Gm.RunTest(), 165, 50, 20);
            runBtn.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
            _nextBtn = Btn(row, "Skip", () => Gm.NextEndless(), 85, 50, 20);
            Btn(row, "Reset", () => Gm.ResetChallenge(), 80, 50, 20);
            Btn(row, "Exit", () => Gm.ExitChallenge(), 70, 50, 20);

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
                _achText.text = $"<color=#FFD24D><b>{a.header}:  {a.title}</b></color>\n<size=18>{a.desc}</size>";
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
            _listModal = Modal("ChallengeList", 960, out var box);
            _listTitle = Title(box, "CHALLENGES");
            Sub(box, "Each puzzle gives you input switches and output lamps. Build the circuit in between.\n" +
                     "Puzzles 13-18 are <b>timed</b>: the circuit has to remember. Use as few parts as par for a <color=#FFD24D>PERFECT</color>.");

            Label(box, "<b>ENDLESS</b>   <size=17><color=#9AA3B5>A new made-up puzzle every time. How long can you keep a streak going?</color></size>",
                20, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleLeft);
            var endless = Row(box);
            for (int i = 0; i < _endlessBtns.Length; i++)
            {
                int level = i;
                _endlessBtns[i] = Btn(endless, "", () =>
                {
                    _listModal.SetActive(false);
                    Gm.StartEndless(level);
                }, 295, 64, 20);
                _endlessBtns[i].GetComponent<Image>().color = new Color(0.36f, 0.25f, 0.5f);
            }

            var content = UIObj("List", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(295, 64);
            grid.spacing = new Vector2(10, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _listContent = content.transform;

            Btn(box, "Close", () => _listModal.SetActive(false), 905, 50);
        }

        void OpenChallengeList()
        {
            foreach (Transform child in _listContent) Destroy(child.gameObject);
            for (int i = 0; i < _endlessBtns.Length; i++)
                _endlessBtns[i].GetComponentInChildren<Text>().text =
                    $"<b>{Endless.Levels[i]}</b>\n<size=15><color=#D9C8F0>streak {Endless.Streak(i)}  -  best {Endless.BestStreak(i)}</color></size>";
            int solved = 0, perfect = 0;
            foreach (var ch in Challenges.All)
            {
                var c = ch;
                if (c.Solved) solved++;
                if (c.Perfect) perfect++;
                string mark = c.Perfect ? $"\n<size=15><color=#FFD24D>PERFECT - {c.Best} parts (par {c.Par})</color></size>"
                            : c.Solved ? $"\n<size=15><color=#5CFF94>solved - best {c.Best} (par {c.Par})</color></size>"
                            : $"\n<size=15><color=#6B7489>par {c.Par}{(c.IsTimed ? "  -  timed" : "")}</color></size>";
                var b = Btn(_listContent, c.Name + mark, () =>
                {
                    _listModal.SetActive(false);
                    Gm.StartChallenge(c);
                }, 295, 64, 19);
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                b.GetComponentInChildren<Text>().rectTransform.offsetMin = new Vector2(16, 0);
            }
            _listTitle.text = $"CHALLENGES  <color=#5CFF94>{solved}/{Challenges.All.Length}</color>  <color=#FFD24D>{perfect} perfect</color>";
            ShowModal(_listModal);
        }

        // ---------------------------------------------------------------- examples

        void BuildExamples()
        {
            _examplesModal = Modal("Examples", 1280, out var box);
            Title(box, "EXAMPLE CIRCUITS");
            Sub(box, "Load one to see how it works, then change it. It replaces the board, but Ctrl+Z brings yours back.");
            var content = UIObj("List", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(608, 100);
            grid.spacing = new Vector2(10, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var ex in Examples.All)
            {
                var e = ex;
                var b = Btn(content.transform, $"<b>{e.Name}</b>\n<size=16><color=#9AA3B5>{e.Description}</color></size>", () =>
                {
                    _examplesModal.SetActive(false);
                    Gm.LoadExample(e);
                }, 608, 100, 21);
                var t = b.GetComponentInChildren<Text>();
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(18, 4);
                t.rectTransform.offsetMax = new Vector2(-18, -4);
            }
            Btn(box, "Close", () => _examplesModal.SetActive(false), 1226, 50);
        }

        public void OpenExamples() => ShowModal(_examplesModal);

        // ---------------------------------------------------------------- chips

        void BuildChips()
        {
            _chipsModal = Modal("Chips", 1000, out var box);
            _chipsTitle = Title(box, "CHIPS");
            _chipsSub = Label(box, "", 18, Art.TextDim, TextAnchor.MiddleCenter);
            _chipsMakeBtn = Btn(box, "<b>Make chip from this board</b>", AskMakeChip, 950, 52, 22);
            _chipsMakeBtn.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);

            _chipsBuiltinHeader = Label(box, "", 19, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Bold);
            _chipsBuiltin = ChipGrid(box);
            _chipsUserHeader = Label(box, "", 19, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Bold);
            _chipsContent = ChipGrid(box);

            Btn(box, "Close", () => _chipsModal.SetActive(false), 950, 48);
        }

        static Transform ChipGrid(Transform box)
        {
            var content = UIObj("Grid", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(470, 54);
            grid.spacing = new Vector2(10, 6);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return content.transform;
        }

        public void OpenChips()
        {
            if (Gm.Active != null && Gm.Active.AllowedChips.Length == 0)
            {
                Toast("This challenge wants you to build from gates. No chips here!", Art.Danger);
                Sfx.Play("error");
                return;
            }
            _pendingChipDelete = null;
            RebuildChips();
            ShowModal(_chipsModal);
        }

        /// <summary>One chip in the list: a coloured strip, its name and pins, then buttons.</summary>
        Transform ChipCell(Transform grid, ChipDef def, string info)
        {
            var bg = Panel(grid, "Chip", new Color(0.08f, 0.09f, 0.12f));
            var h = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(0, 6, 3, 3);
            h.spacing = 6;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var swatch = Panel(bg.transform, "Swatch", def.Color);
            swatch.raycastTarget = false;
            var le = swatch.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 10;
            le.preferredHeight = 48;
            var t = Label(bg.transform, info, 19, Art.TextColor, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var tle = t.gameObject.AddComponent<LayoutElement>();
            tle.flexibleWidth = 1;
            tle.preferredHeight = 48;
            return bg.transform;
        }

        void RebuildChips()
        {
            foreach (Transform child in _chipsBuiltin) Destroy(child.gameObject);
            foreach (Transform child in _chipsContent) Destroy(child.gameObject);
            var ch = Gm.Active;
            bool sandbox = ch == null;

            _chipsSub.text = sandbox
                ? "Like a function in code: build a circuit once, then reuse it as one part.\n" +
                  "Its <b>SWITCHES</b> become the chip's inputs and its <b>LAMPS</b> its outputs (top to bottom). Label them to name the pins."
                : $"Chips you may use in \"{Escape(ch.Name)}\":";
            _chipsMakeBtn.gameObject.SetActive(sandbox);
            _chipsUserHeader.gameObject.SetActive(sandbox);
            _chipsContent.gameObject.SetActive(sandbox);

            int unlocked = 0;
            foreach (var e in Builtins.All)
            {
                var entry = e;
                if (!sandbox && !ch.IsAllowedChip(e.Def.name)) continue;
                bool open = !sandbox || Builtins.IsUnlocked(e);
                if (Builtins.IsUnlocked(e)) unlocked++;
                string info = open
                    ? $"<b>{e.Def.name}</b>\n<size=14><color=#9AA3B5>{e.Summary}</color></size>"
                    : $"<color=#6B7489><b>{e.Def.name}</b>  (locked)\n<size=14>{Builtins.UnlockHint(e)}</size></color>";
                var cell = ChipCell(_chipsBuiltin, e.Def, info);
                if (open)
                {
                    var place = Btn(cell, "Place", () => { _chipsModal.SetActive(false); Gm.Board.SetChipTool(entry.Def); }, 74, 44, 18);
                    place.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.8f);
                }
                // Looking inside is always allowed: it's how you learn. Placing needs the unlock.
                if (sandbox) Btn(cell, "Inside", () => { _chipsModal.SetActive(false); Gm.EditChip(entry.Def); }, 74, 44, 18);
            }
            _chipsBuiltinHeader.text = sandbox
                ? $"BUILT-IN CHIPS  <color=#9AA3B5>{unlocked} / {Builtins.All.Count} unlocked. Unlock them in the Guide; \"Inside\" shows how they work.</color>"
                : "";
            _chipsBuiltinHeader.gameObject.SetActive(sandbox);

            if (!sandbox) { _chipsTitle.text = "CHIPS"; return; }

            var all = Chips.All;
            _chipsTitle.text = "CHIPS";
            _chipsUserHeader.text = $"YOUR CHIPS  <color=#9AA3B5>{all.Count} / {Chips.MaxChips}</color>";
            if (all.Count == 0)
            {
                var hint = Label(_chipsContent, "<color=#6B7489>None yet. Build something (like a half adder), then Make chip!</color>", 17, Art.TextDim, TextAnchor.MiddleCenter);
                hint.horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }
            foreach (var chip in all)
            {
                var def = chip;
                var cell = ChipCell(_chipsContent, def,
                    $"<b>{Escape(def.name)}</b>\n<size=14><color=#9AA3B5>{def.inputs.Length} in, {def.outputs.Length} out</color></size>");
                var place = Btn(cell, "Place", () => { _chipsModal.SetActive(false); Gm.Board.SetChipTool(def); }, 70, 44, 18);
                place.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.8f);
                Btn(cell, "Edit", () => { _chipsModal.SetActive(false); Gm.EditChip(def); }, 58, 44, 18);
                bool confirming = _pendingChipDelete == def;
                var del = Btn(cell, confirming ? "Sure?" : "Del", () =>
                {
                    if (_pendingChipDelete != def)
                    {
                        _pendingChipDelete = def;
                        var users = Chips.UsedBy(def);
                        if (users.Count > 0) Toast($"Careful: {Escape(string.Join(", ", users))} use(s) this chip and will stop working. Click again to delete.", Art.Danger);
                        else Toast("Click again to delete. Saved boards that use it will lose it.");
                    }
                    else
                    {
                        _pendingChipDelete = null;
                        Gm.DeleteChip(def);
                    }
                    RebuildChips();
                }, 62, 44, 18);
                if (confirming) del.GetComponent<Image>().color = new Color(0.6f, 0.2f, 0.22f);
            }
        }

        void AskMakeChip()
        {
            string suggestion = Gm.EditingChip ?? "";
            Prompt("Name your chip (e.g. Half Adder)", suggestion, $"Up to {Chips.MaxNameLength} letters. Same name = replace it.", name => Gm.MakeChip(name));
        }

        // ---------------------------------------------------------------- the guide

        void BuildGuide()
        {
            _guideModal = Modal("Guide", 900, out var box);
            _guideTitle = Title(box, "BUILD A COMPUTER");
            Sub(box, "From a single gate to a working computer, one step at a time. Each chapter explains an idea, then you build it.");
            var content = UIObj("Chapters", box);
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 5;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _guideList = content.transform;
            Btn(box, "Close", () => _guideModal.SetActive(false), 850, 48);

            _chapterModal = Modal("Chapter", 1120, out var cbox);
            _chapterTitle = Title(cbox, "");
            _chapterBody = Label(cbox, "", 21, Art.TextColor, TextAnchor.UpperLeft);
            var actions = UIObj("Actions", cbox);
            var av = actions.AddComponent<VerticalLayoutGroup>();
            av.spacing = 6;
            av.childControlWidth = av.childControlHeight = true;
            av.childForceExpandWidth = true;
            av.childForceExpandHeight = false;
            actions.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _chapterActions = actions.transform;
            var nav = Row(cbox);
            Btn(nav, "< All chapters", OpenGuide, 220, 48);
            _chapterPrev = Btn(nav, "< Previous", () => OpenChapter(_chapterIndex - 1), 180, 48);
            _chapterNext = Btn(nav, "Next >", () => OpenChapter(_chapterIndex + 1), 180, 48);
            Btn(nav, "Close", () => _chapterModal.SetActive(false), 160, 48);
        }

        public void OpenGuide()
        {
            foreach (Transform child in _guideList) Destroy(child.gameObject);
            int next = Guide.NextIndex;
            for (int i = 0; i < Guide.All.Length; i++)
            {
                int index = i;
                var ch = Guide.All[i];
                bool done = Guide.IsDone(ch);
                string status = done ? "<color=#5CFF94>DONE</color>" : i == next ? "<color=#FFD24D>NEXT</color>" : "";
                var b = Btn(_guideList, $"{ch.Title}", () => OpenChapter(index), 850, 44, 21);
                var t = b.GetComponentInChildren<Text>();
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(18, 0);
                var st = Label(b.transform, status, 17, Art.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
                Stretch(st.rectTransform, 4);
                st.rectTransform.offsetMax = new Vector2(-18, 0);
                if (i == next && !done) b.GetComponent<Image>().color = new Color(0.27f, 0.25f, 0.14f);
            }
            _guideTitle.text = $"BUILD A COMPUTER  <color=#FFD24D>{Guide.DoneCount} / {Guide.Countable}</color>";
            ShowModal(_guideModal);
        }

        public void OpenChapter(int index)
        {
            index = Mathf.Clamp(index, 0, Guide.All.Length - 1);
            _chapterIndex = index;
            var ch = Guide.All[index];
            _chapterTitle.text = ch.Title + (Guide.IsDone(ch) ? "  <color=#5CFF94>(done)</color>" : "");
            _chapterBody.text = ch.Body;
            foreach (Transform child in _chapterActions) Destroy(child.gameObject);
            foreach (var action in ch.Actions) AddChapterAction(action);
            _chapterPrev.interactable = index > 0;
            _chapterNext.interactable = index < Guide.All.Length - 1;
            ShowModal(_chapterModal);
        }

        void AddChapterAction(string action)
        {
            int colon = action.IndexOf(':');
            string kind = colon < 0 ? action : action.Substring(0, colon);
            string arg = colon < 0 ? "" : action.Substring(colon + 1);
            switch (kind)
            {
                case "challenge":
                    Challenge c = null;
                    foreach (var x in Challenges.All) if (x.Id == arg) c = x;
                    if (c == null) return;
                    var row = Row(_chapterActions);
                    var b = Btn(row, $"Build it:  <b>{c.Name}</b>", () => { CloseModals(); Gm.StartChallenge(c); }, 640, 48);
                    b.GetComponent<Image>().color = new Color(0.2f, 0.4f, 0.3f);
                    Label(row, c.Perfect ? "<color=#FFD24D>PERFECT</color>" : c.Solved ? "<color=#5CFF94>solved</color>" : "<color=#6B7489>not solved yet</color>",
                        19, Art.TextColor, TextAnchor.MiddleLeft);
                    break;
                case "example":
                    var ex = Examples.Find(arg);
                    if (ex == null) return;
                    var eb = Btn(_chapterActions, $"Load the <b>{ex.Name}</b> (replaces the board; Ctrl+Z brings yours back)", () => { CloseModals(); Gm.LoadExample(ex); }, 1060, 48);
                    eb.GetComponent<Image>().color = new Color(0.25f, 0.4f, 0.65f);
                    break;
                case "rom":
                    Btn(_chapterActions, "Write the program (opens the ROM on the board)", () =>
                    {
                        var rom = Gm.FindRom();
                        if (rom == null) { Toast("No ROM on the board yet. Load the computer first!", Art.Danger); Sfx.Play("error"); }
                        else OpenRom(rom);
                    }, 1060, 48);
                    break;
                case "puzzle":
                    var p = ProgramPuzzle.Find(arg);
                    if (p == null) return;
                    var prow = Row(_chapterActions);
                    var lbl = Label(prow, $"{(p.Solved ? "<color=#5CFF94>SOLVED</color>  " : "")}<b>{p.Name}</b>: <color=#9AA3B5>{p.Description}</color>", 18, Art.TextColor, TextAnchor.MiddleLeft);
                    lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 900;
                    int keep = _chapterIndex;
                    Btn(prow, "Check", () => { Gm.CheckProgram(p); OpenChapter(keep); }, 140, 44);
                    break;
            }
        }

        // ---------------------------------------------------------------- NUMBER / DECIMAL settings

        void BuildNumberSettings()
        {
            _numModal = Modal("Translator", 660, out var box);
            _numTitle = Title(box, "NUMBER");
            _numInfo = Label(box, "", 20, Art.TextDim, TextAnchor.MiddleCenter);

            var bg = Panel(box, "Input", new Color(0.05f, 0.06f, 0.08f));
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
            _numField = bg.gameObject.AddComponent<InputField>();
            _numField.targetGraphic = bg;
            var text = Label(bg.transform, "", 30, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.supportRichText = false;
            Stretch(text.rectTransform, 14);
            var ph = Label(bg.transform, "Type a number", 26, new Color(0.45f, 0.5f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Italic);
            Stretch(ph.rectTransform, 14);
            _numField.textComponent = text;
            _numField.placeholder = ph;
            _numField.contentType = InputField.ContentType.IntegerNumber;
            _numField.characterLimit = 6;
            _numField.caretColor = Art.TextColor;
            _numField.customCaretColor = true;
            _numField.selectionColor = new Color(0.25f, 0.55f, 0.95f, 0.5f);
            _numField.onEndEdit.AddListener(ApplyNumberText);
            _numFieldRow = bg.gameObject;

            var row = Row(box);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var cap = Label(row, "Bits (one pin each):", 22, Art.TextColor, TextAnchor.MiddleRight);
            cap.gameObject.AddComponent<LayoutElement>().preferredWidth = 250;
            Btn(row, "-", () => ChangeBits(-1), 60, 52, 28);
            _numBits = Label(row, "8", 30, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            _numBits.gameObject.AddComponent<LayoutElement>().preferredWidth = 70;
            Btn(row, "+", () => ChangeBits(+1), 60, 52, 28);

            var done = Btn(box, "<b>Done</b>", CloseNumberSettings, 610, 52);
            done.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
        }

        public void OpenNumberSettings(Part part)
        {
            if (part == null || !PartInfo.HasBits(part.Type)) return;
            _numPart = part;
            bool number = part.Type == PartType.Number;
            _numFieldRow.SetActive(number);
            _numField.text = part.Number.ToString();
            RefreshNumberSettings();
            ShowModal(_numModal);
            if (number)
            {
                _numField.Select();
                _numField.ActivateInputField();
            }
        }

        void ApplyNumberText(string typed)
        {
            if (_numPart == null || _numPart.Type != PartType.Number) return;
            if (!int.TryParse((typed ?? "").Trim(), out int value)) { RefreshNumberSettings(); return; }
            int biggest = (1 << PartInfo.MaxBits) - 1;
            if (value < 0) value = 0;
            if (value > biggest)
            {
                Toast($"The biggest number {PartInfo.MaxBits} bits can hold is {biggest}.", Art.Danger);
                value = biggest;
            }
            if (value == _numPart.Number) { RefreshNumberSettings(); return; }
            // Not enough bits for this number? Add more pins so it fits.
            int needed = 1;
            while ((1 << needed) - 1 < value) needed++;
            if (needed > _numPart.Bits)
            {
                var grown = Gm.ResizePart(_numPart, needed);
                if (grown == _numPart) { RefreshNumberSettings(); return; } // no room
                _numPart = grown;
                Toast($"{value} needs {needed} bits, so the NUMBER grew to {needed} pins.");
            }
            else Gm.RecordUndo();
            _numPart.SetNumber(value);
            RefreshNumberSettings();
        }

        void ChangeBits(int delta)
        {
            if (_numPart == null) { _numModal.SetActive(false); return; }
            _numPart = Gm.ResizePart(_numPart, _numPart.Bits + delta);
            Sfx.Play("click", 0.4f);
            RefreshNumberSettings();
        }

        void RefreshNumberSettings()
        {
            if (_numPart == null) return;
            bool number = _numPart.Type == PartType.Number;
            int bits = _numPart.Bits, max = _numPart.MaxNumber;
            string what = number ? "number to binary" : _numPart.Type == PartType.Decimal ? "binary to number"
                        : _numPart.Type == PartType.Random ? "random numbers" : "counts up and down";
            _numTitle.text = $"{PartInfo.Name(_numPart.Type)}  <size=20><color=#9AA3B5>{what}</color></size>";
            _numBits.text = bits.ToString();
            if (number)
            {
                _numField.text = _numPart.Number.ToString();
                _numInfo.text = $"<b>{_numPart.Number}</b> in binary is <b><color=#5CFF94>{Part.Binary(_numPart.Number, bits)}</color></b>\n" +
                                $"<size=16>{bits} bits hold 0 to {max}. Each pin is one bit; the top pin is worth {PartInfo.BitValue(bits, 0)}.</size>";
            }
            else if (_numPart.Type != PartType.Decimal)
            {
                _numInfo.text = $"{bits} bits: {(_numPart.Type == PartType.Random ? "rolls" : "counts")} <b>0 to {max}</b>\n" +
                                "<size=16>A SCREEN's X and Y use 3 bits each (0 to 7).</size>";
            }
            else
            {
                int v = _numPart.DecimalValue;
                _numInfo.text = $"Showing <b>{v}</b>  (binary <b><color=#5CFF94>{Part.Binary(v, bits)}</color></b>)\n" +
                                $"<size=16>{bits} input pins read 0 to {max}. The top pin is worth {PartInfo.BitValue(bits, 0)}.</size>";
            }
        }

        void CloseNumberSettings()
        {
            if (_numFieldRow.activeSelf) ApplyNumberText(_numField.text);
            _numModal.SetActive(false);
        }

        // ---------------------------------------------------------------- ROM program editor

        void BuildRom()
        {
            _romModal = Modal("Rom", 1100, out var box);
            Title(box, "PROGRAM (ROM)");
            Sub(box, "The computer starts at line 0 and runs one line per clock tick. The green line is the one running now.\n" +
                     "<b>LDI n</b>: A = n      <b>ADD n</b>: A = A + n      <b>OUT</b>: show A on OUT      <b>JMP n</b>: go to line n");
            var content = UIObj("Lines", box);
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(515, 44);
            grid.spacing = new Vector2(16, 5);
            grid.startAxis = GridLayoutGroup.Axis.Vertical;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 8;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < Isa.Size; i++)
            {
                int line = i;
                var bg = Panel(content.transform, "Line", new Color(0.08f, 0.09f, 0.12f));
                _romRows[i] = bg;
                var h = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(10, 8, 2, 2);
                h.spacing = 6;
                h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
                var num = Label(bg.transform, line.ToString(), 20, Art.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
                num.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;
                var op = Btn(bg.transform, "LDI", () => RomEdit(line, w => Isa.Make(Isa.Op(w) + 1, Isa.N(w))), 92, 38, 20);
                _romOp[i] = op.GetComponentInChildren<Text>();
                Btn(bg.transform, "-", () => RomEdit(line, w => Isa.Make(Isa.Op(w), Isa.N(w) - 1)), 40, 38, 24);
                var val = Label(bg.transform, "0", 21, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
                val.gameObject.AddComponent<LayoutElement>().preferredWidth = 44;
                _romVal[i] = val;
                Btn(bg.transform, "+", () => RomEdit(line, w => Isa.Make(Isa.Op(w), Isa.N(w) + 1)), 40, 38, 24);
                var bits = Label(bg.transform, "", 16, Art.TextDim, TextAnchor.MiddleLeft);
                bits.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                _romBits[i] = bits;
            }

            var row = Row(box);
            Btn(row, "Sample: count up", () => RomSet(Isa.CountUp()), 260, 48);
            Btn(row, "Clear all", () => RomSet(new int[Isa.Size]), 200, 48);
            var close = Btn(row, "Done", () => _romModal.SetActive(false), 260, 48);
            close.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
        }

        public void OpenRom(Part rom)
        {
            _romPart = rom;
            _romUndoRecorded = false; // set on the first edit; closing after an edit restarts the computer
            RefreshRom();
            ShowModal(_romModal);
        }

        void RomEdit(int line, Func<int, int> change)
        {
            if (_romPart == null) { _romModal.SetActive(false); return; }
            if (!_romUndoRecorded) { Gm.RecordUndo(); _romUndoRecorded = true; }
            _romPart.Program[line] = change(_romPart.Program[line]) & 63;
            Sfx.Play("click", 0.3f);
            RefreshRom();
        }

        void RomSet(int[] program)
        {
            if (_romPart == null) { _romModal.SetActive(false); return; }
            if (!_romUndoRecorded) { Gm.RecordUndo(); _romUndoRecorded = true; }
            for (int i = 0; i < Isa.Size; i++) _romPart.Program[i] = program[i] & 63;
            RefreshRom();
        }

        void RefreshRom()
        {
            if (_romPart == null) return;
            for (int i = 0; i < Isa.Size; i++)
            {
                int w = _romPart.Program[i];
                int op = Isa.Op(w);
                _romOp[i].text = Isa.Names[op];
                _romVal[i].text = Isa.UsesN(op) ? Isa.N(w).ToString() : "-";
                string bin = System.Convert.ToString(w, 2).PadLeft(6, '0');
                _romBits[i].text = $"{bin.Substring(0, 2)} {bin.Substring(2)}";
            }
        }

        void UpdateRomHighlight()
        {
            if (_romModal == null) return;
            if (!_romModal.activeSelf)
            {
                // Closed after an edit: restart the computer so it runs the new program from line 0.
                if (_romUndoRecorded && _romPart != null)
                {
                    _romUndoRecorded = false;
                    foreach (var p in Gm.Circuit.Parts) p.PowerOn();
                    Toast("Program saved. The computer restarts from line 0.", Art.SignalOn);
                }
                return;
            }
            if (_romPart == null) { _romModal.SetActive(false); return; } // the board was replaced (undo, load)
            int addr = _romPart.RomAddress;
            for (int i = 0; i < Isa.Size; i++)
                _romRows[i].color = i == addr ? new Color(0.14f, 0.32f, 0.22f) : new Color(0.08f, 0.09f, 0.12f);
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
            Item("Guide: build a computer", OpenGuide);
            Item("New empty circuit", () => { _menuModal.SetActive(false); Gm.NewCircuit(); });
            Item("Saved circuits", OpenSaves);
            Item("Challenges", OpenChallengeList);
            Item("Example circuits", OpenExamples);
            Item("My chips", OpenChips);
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
            grid.cellSize = new Vector2(296, 80);
            grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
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
                    got ? $"<color=#FFD24D><b>{a.Title}</b></color>\n<size=15>{a.Description}</size>"
                        : $"<color=#8A93A6><b>{a.Title}</b></color>\n<size=15><color=#6B7489>{a.Description}</color></size>",
                    19, Art.TextColor, TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 10);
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
