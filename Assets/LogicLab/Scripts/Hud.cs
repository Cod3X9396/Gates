using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogicLab
{
    /// <summary>
    /// Builds the on-screen interface (uGUI) from code: toolbar, top bar,
    /// challenge panel, help screen and toast messages.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        GameManager Gm => GameManager.I;

        Canvas _canvas;
        Text _modeText, _hoverText, _statusText, _toastText;
        CanvasGroup _toastGroup;
        float _toastTimer;

        Button _selectBtn, _deleteBtn, _pauseBtn;
        readonly Dictionary<PartType, Button> _partButtons = new Dictionary<PartType, Button>();

        GameObject _challengePanel, _listModal, _helpModal;
        Text _chTitle, _chDesc, _chAllowed, _chTable, _chResult;
        Transform _listContent;

        public bool ModalOpen => (_listModal != null && _listModal.activeSelf) || (_helpModal != null && _helpModal.activeSelf);

        const string HelpText =
            "<b>BUILDING</b>\n" +
            "•  Pick a part on the bottom bar (or press <b>1</b>-<b>0</b>), then click the board to place it.\n" +
            "•  <b>Wire</b> parts by dragging from a dot on the RIGHT of a part (its output)\n" +
            "    to a dot on the LEFT of another part (its input).\n" +
            "•  <b>Click a SWITCH</b> to flip it ON/OFF. <b>Drag</b> a part to move it.\n" +
            "•  <b>Right-click</b> a part or wire to delete it (or use the Delete tool, <b>X</b>).\n\n" +
            "<b>CAMERA</b>\n" +
            "•  Drag empty space (any mouse button) or use <b>WASD</b> / arrows to move.\n" +
            "•  <b>Scroll</b> to zoom. <b>F</b> frames everything.\n\n" +
            "<b>OTHER KEYS</b>\n" +
            "•  <b>Space</b> pause   •  <b>Esc</b> cancel   •  <b>F5</b> save   •  <b>F9</b> load   •  <b>H</b> this help\n\n" +
            "<b>HOW IT WORKS</b>\n" +
            "Every wire carries a signal that is either <color=#5CFF94>ON (1)</color> or <color=#8A93A6>OFF (0)</color>.\n" +
            "Each gate looks at its inputs and decides its output. Hover over a part to see its rule.\n" +
            "Open <b>Challenges</b> (top right) to learn how computers are built from tiny gates like NAND!";

        void Awake()
        {
            BuildCanvas();
            BuildTopBar();
            BuildToolbar();
            BuildChallengePanel();
            BuildChallengeList();
            BuildHelp();

            _hoverText = Label(_canvas.transform, "", 20, Art.TextDim, TextAnchor.MiddleCenter);
            Place(_hoverText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 118), new Vector2(1400, 30));

            var toastBg = Panel(_canvas.transform, "Toast", new Color(0.05f, 0.06f, 0.09f, 0.92f));
            Place(toastBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(900, 50));
            toastBg.raycastTarget = false;
            _toastGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0;
            _toastGroup.blocksRaycasts = false;
            _toastText = Label(toastBg.transform, "", 22, Art.TextColor, TextAnchor.MiddleCenter);
            Stretch(_toastText.rectTransform, 8);
        }

        void Update()
        {
            if (Gm == null) return;
            if (Gm.Board != null) _hoverText.text = Gm.Board.HoverInfo;

            if (_toastTimer > 0)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.4f);
            }

            var c = Gm.Circuit;
            _statusText.text = c.Paused
                ? "<color=#FF6B6B><b>PAUSED</b></color>  (Space to resume)"
                : $"Parts: {c.Parts.Count}   Wires: {c.Wires.Count}";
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
            _modeText.text = ch == null ? "Sandbox: build anything you like" : $"Challenge: {ch.Name}";
            _challengePanel.SetActive(ch != null);
            if (ch != null)
            {
                _chTitle.text = ch.Name + (ch.Solved ? "  <color=#5CFF94>(solved)</color>" : "");
                _chDesc.text = ch.Description;
                _chAllowed.text = "Allowed gates: " + ch.AllowedText();
                _chTable.text = "<b>Goal</b>\n" + ch.TruthTable();
                _chResult.text = "Flip the switches to try it out, then press <b>Run Test</b> (T).";
            }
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
            _helpModal.SetActive(visible);
            if (visible) _listModal.SetActive(false);
        }

        public void CloseModals()
        {
            _helpModal.SetActive(false);
            _listModal.SetActive(false);
        }

        public void TogglePause()
        {
            Gm.Circuit.Paused = !Gm.Circuit.Paused;
            _pauseBtn.GetComponentInChildren<Text>().text = Gm.Circuit.Paused ? "Resume" : "Pause";
            Sfx.Play("click");
        }

        // ---------------------------------------------------------------- building the UI

        void BuildCanvas()
        {
            var go = new GameObject("HUD", typeof(RectTransform));
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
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
            Place(_modeText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -66), new Vector2(900, 30));

            var row = UIObj("TopButtons", _canvas.transform);
            Place(RT(row), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -18), new Vector2(900, 56));
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.UpperRight;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            Btn(row.transform, "Challenges", OpenChallengeList, 170, 52);
            Btn(row.transform, "Save", () => Gm.SaveSandbox(), 100, 52);
            Btn(row.transform, "Load", () => Gm.LoadSandbox(), 100, 52);
            Btn(row.transform, "Clear", () => Gm.ClearBoard(), 100, 52);
            _pauseBtn = Btn(row.transform, "Pause", TogglePause, 120, 52);
            Btn(row.transform, "?", ToggleHelp, 56, 52);

            _statusText = Label(_canvas.transform, "", 19, Art.TextDim, TextAnchor.UpperRight);
            Place(_statusText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -82), new Vector2(600, 28));
        }

        void BuildToolbar()
        {
            var bar = Panel(_canvas.transform, "Toolbar", Art.PanelColor);
            Place(bar.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(100, 92));
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(10, 10, 10, 10);
            h.spacing = 8;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = bar.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            _selectBtn = Btn(bar.transform, "Select\n<size=14><color=#8A93A6>Q</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Select), 96, 72, 20);
            _deleteBtn = Btn(bar.transform, "Delete\n<size=14><color=#8A93A6>X</color></size>", () => Gm.Board.SetTool(Board.ToolMode.Delete), 96, 72, 20);

            var gap = UIObj("Gap", bar.transform);
            gap.AddComponent<LayoutElement>().preferredWidth = 12;

            for (int i = 0; i < PartInfo.All.Length; i++)
            {
                var type = PartInfo.All[i];
                string key = i == 9 ? "0" : (i + 1).ToString();
                var b = Btn(bar.transform, $"{PartInfo.Name(type)}\n<size=14><color=#8A93A6>{key}</color></size>",
                    () => Gm.Board.SetTool(Board.ToolMode.Place, type), 96, 72, 19);
                // a coloured strip matching the part
                var strip = Panel(b.transform, "Strip", PartInfo.BodyColor(type));
                strip.raycastTarget = false;
                Place(strip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(70, 6));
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

            var row = UIObj("Buttons", panel.transform);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var runBtn = Btn(row.transform, "<b>Run Test</b> (T)", () => Gm.RunTest(), 180, 50);
            runBtn.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f);
            Btn(row.transform, "Reset", () => Gm.ResetChallenge(), 110, 50);
            Btn(row.transform, "Exit", () => Gm.ExitChallenge(), 110, 50);

            _chResult = Label(panel.transform, "", 19, Art.TextColor, TextAnchor.UpperLeft);
            _challengePanel.SetActive(false);
        }

        void BuildChallengeList()
        {
            _listModal = Modal("ChallengeList", 640, out var box);
            var title = Label(box, "CHALLENGES", 34, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            var sub = Label(box, "Each puzzle gives you input switches and output lamps.\nBuild the circuit in between.", 19, Art.TextDim, TextAnchor.MiddleCenter);
            sub.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;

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
            _helpModal.SetActive(false);
            _listModal.SetActive(true);
            Sfx.Play("click");
        }

        void BuildHelp()
        {
            _helpModal = Modal("Help", 980, out var box);
            var title = Label(box, "WELCOME TO LOGIC LAB", 34, Art.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            Label(box, HelpText, 21, Art.TextColor, TextAnchor.UpperLeft);
            Btn(box, "Let's build!", () => _helpModal.SetActive(false), 930, 54, 24);
            _helpModal.SetActive(false);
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
            return dim.gameObject;
        }

        // ---------------------------------------------------------------- UI helpers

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
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            colors.colorMultiplier = 1.3f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None }; // keep Space/arrows for the game
            btn.onClick.AddListener(() => Sfx.Play("click", 0.4f));
            btn.onClick.AddListener(onClick);
            // Deselect after clicking so Space/Enter don't "press" the button again.
            btn.onClick.AddListener(() => { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });

            var text = Label(img.transform, label, fontSize, Art.TextColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 4);
            return btn;
        }

        static void SetActiveLook(Button b, bool active)
        {
            if (b == null) return;
            b.GetComponent<Image>().color = active ? Art.ButtonActive : Art.ButtonColor;
        }
    }
}
