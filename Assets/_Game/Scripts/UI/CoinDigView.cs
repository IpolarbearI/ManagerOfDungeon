using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// WF-03 코인 발굴 · WF-05 발굴 결과 (미니게임·파밍 와이어프레임 2026-12-04 · 기획서 v1.2 §3).
    /// 규칙은 CoinDigGame, 이 클래스는 그리기 · 입력만.
    /// - 위: 상태 줄(Day · 시각 · 솔 · 음식 · 게임 시간 정지), "코인 발굴"
    /// - 왼쪽 판: 도구(곡괭이 1칸 / 망치 십자 5칸) · 안내 · 연출 상태 칩(흙 덮임 · 일부 발굴 · 코인 발견 · 균열 위험 · 지반 붕괴)
    /// - 가운데: 10×8 격자. 마우스를 올리면 파괴 범위 강조, 누르면 판다. 판 코인 칸은 값이 보인다
    /// - 오른쪽 판: 균열 게이지(11 이상 빨강) · n/15 · 이번 판 발굴 솔 · 발견한 코인 수와 종류 · '나가기(횟수 유지)'
    /// - 끝: 가운데 알림 "코인을 모두 발굴했다!" / "지반이 붕괴한다!" + '결과 보기' → WF-05 결과 → '던전으로 복귀'
    /// 끝난 순간 onComplete(솔)로 솔 지급 · 오늘 1회 사용. '나가기' · ESC(끝나기 전)는 보상 없이 바로 나가고 횟수는 그대로.
    /// 시간이 멈춘 상태(timeScale 0)에서 돌아가므로 연출은 unscaled 시간.
    /// </summary>
    public sealed class CoinDigView
    {
        const float Tile = 96f;
        const float Gap = 3f;
        const float GridX = 480f;
        const float GridY = 190f;
        const float GridPad = 8f;   // 테두리 4 + 안쪽 여백 4

        static readonly Color DirtFill = new Color(0x6b / 255f, 0x4f / 255f, 0x33 / 255f, 1f);
        static readonly Color DirtLine = new Color(0x3b / 255f, 0x2a / 255f, 0x18 / 255f, 1f);
        static readonly Color OpenFill = new Color(0x2a / 255f, 0x21 / 255f, 0x18 / 255f, 1f);
        static readonly Color OpenLine = new Color(0x1a / 255f, 0x14 / 255f, 0x0e / 255f, 1f);
        static readonly Color CoinFill = new Color(0x4a / 255f, 0x3a / 255f, 0x10 / 255f, 1f);
        static readonly Color HoverFill = new Color(0xa0 / 255f, 0x7a / 255f, 0x4e / 255f, 1f);
        static readonly Color HoverLine = new Color(1f, 1f, 1f, 0.6f);
        static readonly string[] StateChips = { "흙 덮임", "일부 발굴", "코인 발견", "균열 위험", "지반 붕괴" };

        GameState _state;
        Font _font;
        CoinDigGame _game;
        DigTool _tool = DigTool.Pickaxe;
        System.Action<int> _onComplete;
        System.Action<int, bool> _onClosed;
        bool _completed;

        GameObject _root;
        CoinDigDriver _driver;
        RectTransform _stage;
        Text _hud;
        RectTransform _gridFrame;
        MinigameShake _shake;

        readonly Image[] _tileLine = new Image[CoinDigGame.Columns * CoinDigGame.Rows];
        readonly Image[] _tileFill = new Image[CoinDigGame.Columns * CoinDigGame.Rows];
        readonly GameObject[] _tileCoin = new GameObject[CoinDigGame.Columns * CoinDigGame.Rows];
        int _hoverCell = -1;

        WfButtonRef _pickaxe;
        WfButtonRef _hammer;
        readonly List<WfButtonRef> _chips = new List<WfButtonRef>();
        Image _crackFill;
        Text _crackText;
        Text _solText;
        Text _foundText;
        Text _kindsText;
        WfButtonRef _exit;
        GameObject _toast;
        GameObject _result;

        // ── 그림 화면 (2026-12-09, InternalAssets/minigame Frame 169) ──
        // 배경에 도구 판 · 안내 · 연출 상태 칩 · 균열 게이지 틀 · '나가기' 판이 그려져 있다.
        // 코드는 발굴판(10×8, 시안의 흙 · 균열 · 코인 칸 그림), 선택 표시, 게이지 채움, 숫자만 그린다.
        const float ArtTile = 90f;
        const float ArtGap = 6f;
        const float ArtBoardX = 474f, ArtBoardY = 130f, ArtBoardW = 972f, ArtBoardH = 858f;   // 시안의 9×8 칸을 덮는 판
        const float ArtGridLeft = 9f, ArtGridTop = 48f;                                       // 판 안 칸 시작
        const float ArtToolX = 199f, ArtToolW = 247f, ArtToolH = 90f;
        static readonly float[] ArtToolY = { 139f, 246f };                                    // 곡괭이 · 망치 판
        static readonly float[] ArtChipY = { 511f, 590f, 670f, 750f, 830f };                  // 연출 상태 칩 5개
        const float ArtChipH = 58f;
        const float ArtGaugeX = 1478f, ArtGaugeY = 193f, ArtGaugeW = 244f, ArtGaugeH = 8f;

        bool _art;
        Text[] _artHud;
        readonly Image[] _artTile = new Image[CoinDigGame.Columns * CoinDigGame.Rows];
        readonly Image[] _artHover = new Image[CoinDigGame.Columns * CoinDigGame.Rows];
        readonly GameObject[] _artToolGlow = new GameObject[2];
        readonly Button[] _artTool = new Button[2];
        readonly List<GameObject> _artChipGlow = new List<GameObject>();
        Image _artGauge;
        Text _artCrack;
        Text _artSol;
        Text _artFound;
        Text _artKinds;

        public bool IsOpen => _root != null;

        /// <param name="onComplete">판이 끝났을 때 1회(얻은 솔). 여기서 솔 지급 · 오늘 이용 처리를 한다.</param>
        /// <param name="onClosed">화면이 닫힐 때(얻은 솔, 끝까지 했는가).</param>
        public static CoinDigView Show(Transform canvasRoot, Font font, GameState state,
            System.Action<int> onComplete, System.Action<int, bool> onClosed)
        {
            var v = new CoinDigView();
            v.Build(canvasRoot, font != null ? font : PackAssets.KoreanFont(), state, onComplete, onClosed);
            return v;
        }

        /// <summary>ESC: 결과 화면이면 닫기, 끝 알림이면 결과 보기, 진행 중이면 '나가기'(횟수 유지).</summary>
        public void HandleEscape()
        {
            if (_root == null)
                return;
            if (_result != null)
                Close();
            else if (_completed)
                ShowResult();
            else
                Close();
        }

        /// <summary>닫는다. 끝나지 않은 판이면 보상 없이 나가는 것과 같다(횟수 유지).</summary>
        public void Close()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
            _onClosed?.Invoke(_completed ? _game.CollectedSol : 0, _completed);
        }

        // ───────────── 구성 ─────────────

        void Build(Transform canvasRoot, Font font, GameState state, System.Action<int> onComplete, System.Action<int, bool> onClosed)
        {
            _state = state;
            _font = font;
            _onComplete = onComplete;
            _onClosed = onClosed;
            _game = new CoinDigGame(state != null ? state.rng : null);

            if (MinigameArt.DigReady)
            {
                _art = true;
                BuildArt(canvasRoot);
                Refresh();
                return;
            }

            _stage = MinigameUi.WfStage(canvasRoot, "CoinDig", out _root);
            _driver = _root.AddComponent<CoinDigDriver>();
            _hud = MinigameUi.WfHud(_stage, _font, state);

            var title = MinigameUi.Label(_stage, "Title", _font, 44, MinigameUi.WfText, TextAnchor.MiddleLeft, 60f, 96f, 600f, 64f);
            title.text = "<b>코인 발굴</b>";

            BuildToolPanel();
            BuildGrid();
            BuildInfoPanel();
            Refresh();
        }

        void BuildArt(Transform canvasRoot)
        {
            _stage = MinigameArt.Stage(canvasRoot, "CoinDig", MinigameArt.DigBg, out _root);
            _driver = _root.AddComponent<CoinDigDriver>();
            _artHud = MinigameArt.Hud(_stage, _font, _state, false);

            // 도구 (배경의 곡괭이 · 망치 판 위에 선택 틀 + 누르는 곳)
            for (int i = 0; i < 2; i++)
            {
                var tool = i == 0 ? DigTool.Pickaxe : DigTool.Hammer;
                _artToolGlow[i] = MinigameArt.Glow(_stage, "ToolGlow" + i, ArtToolX, ArtToolY[i], ArtToolW, ArtToolH);
                _artTool[i] = MinigameArt.HotSpot(_stage, "Tool" + i, ArtToolX, ArtToolY[i], ArtToolW, ArtToolH, () => SetTool(tool));
            }

            // 연출 상태 칩: 지금 상태에 선택 틀 (표시 전용)
            for (int i = 0; i < ArtChipY.Length; i++)
                _artChipGlow.Add(MinigameArt.Glow(_stage, "ChipGlow" + i, ArtToolX, ArtChipY[i], ArtToolW, ArtChipH));

            // 발굴판: 시안의 9×8 칸을 덮는 판 위에 10×8 칸
            var board = MinigameUi.Box(_stage, "Board", ArtBoardX, ArtBoardY, ArtBoardW, ArtBoardH, new Color(0.42f, 0.29f, 0.18f, 1f));
            MinigameUi.Box(board.transform, "Inner", 3f, 3f, ArtBoardW - 6f, ArtBoardH - 6f, new Color(0.09f, 0.07f, 0.055f, 0.98f));
            _gridFrame = board.rectTransform;
            _shake = board.gameObject.AddComponent<MinigameShake>();

            for (int y = 0; y < CoinDigGame.Rows; y++)
            for (int x = 0; x < CoinDigGame.Columns; x++)
            {
                int cell = y * CoinDigGame.Columns + x;
                int cx = x, cy = y;
                var tile = MinigameArt.Img(board.transform, $"T{x}_{y}", MinigameArt.TileDirt,
                    ArtGridLeft + x * (ArtTile + ArtGap), ArtGridTop + y * (ArtTile + ArtGap), ArtTile, ArtTile);
                tile.raycastTarget = true;
                _artTile[cell] = tile;

                var hover = MinigameUi.Box(tile.transform, "Hover", 0f, 0f, ArtTile, ArtTile, new Color(1f, 0.92f, 0.7f, 0.35f));
                hover.enabled = false;
                _artHover[cell] = hover;

                var button = tile.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                button.onClick.AddListener(() => OnCell(cx, cy));
                tile.gameObject.AddComponent<CoinDigCellHover>().Bind(this, cell);
            }

            // 오른쪽: 균열 게이지 채움 · 숫자 (틀과 제목 글자는 배경)
            _artGauge = MinigameUi.Box(_stage, "GaugeFill", ArtGaugeX, ArtGaugeY, 0f, ArtGaugeH, MinigameArt.Teal);
            _artCrack = MinigameArt.Label(_stage, "Crack", _font, 24, MinigameArt.Soft, TextAnchor.MiddleLeft, 1468f, 220f, 220f, 34f);
            _artSol = MinigameArt.Label(_stage, "Sol", _font, 30, MinigameArt.Cream, TextAnchor.MiddleLeft, 1508f, 343f, 220f, 40f);
            _artFound = MinigameArt.Label(_stage, "Found", _font, 24, MinigameArt.Gold, TextAnchor.MiddleLeft, 1468f, 395f, 300f, 34f);
            _artKinds = MinigameArt.Label(_stage, "Kinds", _font, 21, MinigameArt.Cream, TextAnchor.MiddleLeft, 1438f, 437f, 330f, 34f);

            // '나가기(횟수 유지)' 판 (글자는 배경)
            MinigameArt.HotSpot(_stage, "Exit", 1473f, 486f, 247f, 62f, Close);
        }

        /// <summary>그림 칸: 흙(균열이 오를수록 금 간 칸이 늘어난다) / 걷힘 / 코인.</summary>
        void PaintArtTile(int cell, bool hover)
        {
            var tile = _artTile[cell];
            if (tile == null)
                return;
            int x = cell % CoinDigGame.Columns;
            int y = cell / CoinDigGame.Columns;
            bool dirt = _game.HasDirt(x, y);
            var coin = dirt ? null : _game.CoinAt(x, y);

            Sprite sprite;
            if (!dirt)
                sprite = MinigameArt.TileDug;
            else if (LooksCracked(cell))
                sprite = _game.Crack >= CoinDigGame.DangerCrack && MinigameArt.TileCrackWarn != null
                    ? MinigameArt.TileCrackWarn
                    : MinigameArt.TileCrack != null ? MinigameArt.TileCrack : MinigameArt.TileDirt;
            else
                sprite = MinigameArt.TileDirt;
            if (tile.sprite != sprite)
                tile.sprite = sprite;
            _artHover[cell].enabled = hover;

            if (coin != null && _tileCoin[cell] == null)
                _tileCoin[cell] = BuildArtCoin(tile.transform, coin.Value);
        }

        /// <summary>균열 게이지만큼 남은 흙 칸 일부에 금이 보인다 (칸마다 정해진 순서, 최대 약 60%). 보이기만 하고 규칙은 없다.</summary>
        bool LooksCracked(int cell)
        {
            int crack = Mathf.Min(_game.Crack, CoinDigGame.CrackLimit);
            if (crack <= 0)
                return false;
            int threshold = crack * 60 / CoinDigGame.CrackLimit;
            return (cell * 37 + 11) % 100 < threshold;
        }

        GameObject BuildArtCoin(Transform tile, int value)
        {
            var root = MinigameUi.Rect(tile, "Coin", 0f, 0f, ArtTile, ArtTile);
            var icon = MinigameArt.Img(root, "Icon", MinigameArt.Coin != null ? MinigameArt.Coin : MinigameUi.CoinSprite(value), 17f, 12f, 56f, 53f);
            icon.preserveAspect = true;
            // 10 = 구리 · 50 = 은 · 100 = 금(그림 그대로)
            icon.color = value >= 100 ? Color.white : value >= 50 ? new Color(0.84f, 0.9f, 1f, 1f) : new Color(1f, 0.72f, 0.55f, 1f);
            var text = MinigameArt.Label(root, "Value", _font, 20, MinigameArt.Gold, TextAnchor.MiddleCenter, 0f, 64f, ArtTile, 24f);
            text.text = $"<b>{value}</b>";
            return root.gameObject;
        }

        void RefreshArt(int stateIndex, int crack)
        {
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 0 ? DigTool.Pickaxe : DigTool.Hammer) == _tool;
                if (_artToolGlow[i] != null)
                    _artToolGlow[i].SetActive(on);
            }
            for (int i = 0; i < _artChipGlow.Count; i++)
                _artChipGlow[i].SetActive(i == stateIndex);

            if (_artGauge != null)
            {
                _artGauge.rectTransform.sizeDelta = new Vector2(ArtGaugeW * crack / CoinDigGame.CrackLimit, ArtGaugeH);
                _artGauge.color = crack >= CoinDigGame.DangerCrack ? MinigameArt.Red : MinigameArt.Teal;
            }
            if (_artCrack != null)
                _artCrack.text = $"{crack}/{CoinDigGame.CrackLimit}";
            if (_artSol != null)
                _artSol.text = $"$ {_game.CollectedSol}";
            if (_artFound != null)
                _artFound.text = $"<b>발견한 코인 {_game.CollectedCount}개</b>";
            if (_artKinds != null)
                _artKinds.text = $"10솔 ×{_game.CountCollected(10)}   50솔 ×{_game.CountCollected(50)}   100솔 ×{_game.CountCollected(100)}";
        }

        void BuildToolPanel()
        {
            var panel = MinigameUi.WfPanelBox(_stage, "ToolPanel", 60f, 190f, 380f, 780f);
            float w = 374f;

            var head = MinigameUi.Label(panel, "Tools", _font, 26, MinigameUi.WfMuted, TextAnchor.MiddleLeft, 20f, 14f, w - 40f, 40f);
            head.text = "도구";
            _pickaxe = MinigameUi.WfBtn(panel, "Pickaxe", _font, "곡괭이\n<size=20>1칸</size>", 28, 20f, 62f, w - 40f, 110f,
                () => SetTool(DigTool.Pickaxe));
            _hammer = MinigameUi.WfBtn(panel, "Hammer", _font, "망치\n<size=20>십자 5칸</size>", 28, 20f, 192f, w - 40f, 110f,
                () => SetTool(DigTool.Hammer));

            string amber = ColorUtility.ToHtmlStringRGB(MinigameUi.WfAmber);
            var note = MinigameUi.Label(panel, "Note", _font, 20, MinigameUi.WfMuted, TextAnchor.UpperLeft, 20f, 326f, w - 40f, 110f);
            note.text = "마우스를 올리면 파괴 범위가 강조됩니다.\n"
                + $"균열 증가: 곡괭이 +{CoinDigGame.PickaxeCrack} / 망치 +{CoinDigGame.HammerCrack} <color=#{amber}>[임시]</color>";

            var stateHead = MinigameUi.Label(panel, "StateHead", _font, 20, MinigameUi.WfMuted, TextAnchor.MiddleLeft, 20f, 460f, w - 40f, 32f);
            stateHead.text = "진행 상태";
            float chipW = (w - 40f - 10f) * 0.5f;
            for (int i = 0; i < StateChips.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var chip = MinigameUi.WfBtn(panel, "Chip" + i, _font, StateChips[i], 20, 20f + col * (chipW + 10f), 502f + row * 54f, chipW, 44f, null);
                // 표시 전용: 마우스를 받지 않는다 (누를 수 없음 · hover 없음)
                var chipGraphic = chip.Button.targetGraphic as Image;
                if (chipGraphic != null)
                    chipGraphic.raycastTarget = false;
                _chips.Add(chip);
            }
        }

        void BuildGrid()
        {
            float gw = CoinDigGame.Columns * Tile + (CoinDigGame.Columns - 1) * Gap + GridPad * 2f;
            float gh = CoinDigGame.Rows * Tile + (CoinDigGame.Rows - 1) * Gap + GridPad * 2f;
            var frame = MinigameUi.Box(_stage, "Grid", GridX, GridY, gw, gh, MinigameUi.WfLine);
            var inner = MinigameUi.Rect(frame.transform, "Inner", 4f, 4f, gw - 8f, gh - 8f);
            inner.gameObject.AddComponent<Image>().color = Color.black;
            _gridFrame = (RectTransform)frame.transform;
            _shake = frame.gameObject.AddComponent<MinigameShake>();

            for (int y = 0; y < CoinDigGame.Rows; y++)
            for (int x = 0; x < CoinDigGame.Columns; x++)
            {
                int cell = y * CoinDigGame.Columns + x;
                int cx = x, cy = y;
                var line = MinigameUi.Box(inner, $"T{x}_{y}", 4f + x * (Tile + Gap), 4f + y * (Tile + Gap), Tile, Tile, DirtLine, true);
                var fill = MinigameUi.Box(line.transform, "Fill", 2f, 2f, Tile - 4f, Tile - 4f, DirtFill);
                _tileLine[cell] = line;
                _tileFill[cell] = fill;

                var button = line.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                button.onClick.AddListener(() => OnCell(cx, cy));
                line.gameObject.AddComponent<CoinDigCellHover>().Bind(this, cell);
            }
        }

        void BuildInfoPanel()
        {
            var panel = MinigameUi.WfPanelBox(_stage, "InfoPanel", 1500f, 190f, 360f, 780f);
            float w = 354f;

            var head = MinigameUi.Label(panel, "CrackHead", _font, 26, MinigameUi.WfMuted, TextAnchor.MiddleLeft, 20f, 14f, w - 40f, 40f);
            head.text = "균열 게이지";
            var bar = MinigameUi.Box(panel, "Bar", 20f, 62f, w - 40f, 36f, MinigameUi.WfLine);
            var barInner = MinigameUi.Rect(bar.transform, "Inner", 3f, 3f, w - 46f, 30f);
            barInner.gameObject.AddComponent<Image>().color = Color.black;
            _crackFill = MinigameUi.Box(barInner, "Fill", 0f, 0f, 0f, 30f, MinigameUi.WfAmber);
            _crackText = MinigameUi.Label(panel, "Crack", _font, 26, MinigameUi.WfText, TextAnchor.MiddleLeft, 20f, 104f, w - 40f, 40f);

            MinigameUi.Box(panel, "Hr", 20f, 162f, w - 40f, 2f, MinigameUi.WfLine);

            var solHead = MinigameUi.Label(panel, "SolHead", _font, 26, MinigameUi.WfMuted, TextAnchor.MiddleLeft, 20f, 182f, w - 40f, 40f);
            solHead.text = "이번 판 발굴 솔";
            _solText = MinigameUi.Label(panel, "Sol", _font, 44, MinigameUi.WfAmber, TextAnchor.MiddleLeft, 20f, 226f, w - 40f, 60f);
            _foundText = MinigameUi.Label(panel, "Found", _font, 26, MinigameUi.WfMuted, TextAnchor.MiddleLeft, 20f, 306f, w - 40f, 40f);
            _kindsText = MinigameUi.Label(panel, "Kinds", _font, 22, MinigameUi.WfText, TextAnchor.UpperLeft, 20f, 350f, w - 40f, 100f);
            _kindsText.lineSpacing = 1.15f;

            _exit = MinigameUi.WfBtn(panel, "Exit", _font, "나가기(횟수 유지)", 26, 20f, 774f - 40f - 84f, w - 40f, 84f, Close,
                false, "던전으로 복귀 · 일일 횟수 차감 없음");
        }

        // ───────────── 입력 ─────────────

        void SetTool(DigTool tool)
        {
            if (_game.Over)
                return;
            _tool = tool;
            Refresh();
            ShowHover(_hoverCell);
        }

        internal void OnHover(int cell, bool enter)
        {
            if (enter)
                ShowHover(cell);
            else if (_hoverCell == cell)
                ShowHover(-1);
        }

        void ShowHover(int cell)
        {
            _hoverCell = cell;
            for (int i = 0; i < _tileLine.Length; i++)
                PaintTile(i, false);
            if (cell < 0 || _game.Over)
                return;
            int x = cell % CoinDigGame.Columns;
            int y = cell / CoinDigGame.Columns;
            foreach (var c in CoinDigGame.Footprint(_tool, x, y))
                PaintTile(c, true);
        }

        /// <summary>칸 색: 흙 / 걷힘 / 코인(값 표시) / 마우스 범위.</summary>
        void PaintTile(int cell, bool hover)
        {
            if (_art)
            {
                PaintArtTile(cell, hover);
                return;
            }
            if (_tileLine[cell] == null)
                return;
            int x = cell % CoinDigGame.Columns;
            int y = cell / CoinDigGame.Columns;
            bool dirt = _game.HasDirt(x, y);
            var coin = dirt ? null : _game.CoinAt(x, y);

            if (hover)
            {
                _tileLine[cell].color = HoverLine;
                _tileFill[cell].color = HoverFill;
            }
            else if (dirt)
            {
                _tileLine[cell].color = DirtLine;
                _tileFill[cell].color = DirtFill;
            }
            else
            {
                _tileLine[cell].color = OpenLine;
                _tileFill[cell].color = coin != null ? CoinFill : OpenFill;
            }

            if (coin != null && _tileCoin[cell] == null)
                _tileCoin[cell] = BuildCoin(_tileLine[cell].transform, coin.Value);
        }

        GameObject BuildCoin(Transform tile, int value)
        {
            var root = MinigameUi.Rect(tile, "Coin", 0f, 0f, Tile, Tile);
            var icon = MinigameUi.Box(root, "Icon", 18f, 8f, 60f, 60f, Color.white);
            icon.sprite = MinigameUi.CoinSprite(value);
            icon.preserveAspect = true;
            var text = MinigameUi.Label(root, "Value", _font, 26, MinigameUi.WfAmber, TextAnchor.MiddleCenter, 0f, 62f, Tile, 30f);
            text.text = $"<b>{value}</b>";
            return root.gameObject;
        }

        void OnCell(int x, int y)
        {
            if (_game.Over || !_game.CanDig(_tool, x, y))
                return;

            var result = _game.Dig(_tool, x, y);
            for (int i = 0; i < result.NewCoins.Count; i++)
                PopCoin(result.NewCoins[i]);

            _shake?.Shake(_tool == DigTool.Hammer ? 0.2f : 0.1f, _tool == DigTool.Hammer ? 5f : 2.5f);
            Refresh();
            ShowHover(_hoverCell);

            if (_game.Over)
                Finish();
        }

        void PopCoin(CoinDigGame.Coin coin)
        {
            float px = _art ? ArtGridLeft + coin.X * (ArtTile + ArtGap) : 4f + coin.X * (Tile + Gap) + 4f;
            float py = _art ? ArtGridTop + coin.Y * (ArtTile + ArtGap) : 4f + coin.Y * (Tile + Gap) + 4f;
            var pop = MinigameUi.Label(_gridFrame, "Pop", _font, 32, MinigameUi.WfAmber, TextAnchor.MiddleCenter, px - 40f, py + 20f, Tile + 80f, 48f);
            pop.text = $"<b>+{coin.Value}솔</b>";
            var outline = pop.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
            pop.gameObject.AddComponent<MinigameFloatUp>();
        }

        // ───────────── 끝 ─────────────

        void Finish()
        {
            if (_completed)
                return;
            _completed = true;
            ShowHover(-1);
            if (_pickaxe != null) _pickaxe.Interactable = false;
            if (_hammer != null) _hammer.Interactable = false;
            for (int i = 0; i < _artTool.Length; i++)
                if (_artTool[i] != null)
                    _artTool[i].interactable = false;
            if (_game.Collapsed)
                _shake?.Shake(0.6f, 12f);

            _onComplete?.Invoke(_game.CollectedSol);   // 솔 지급 · 오늘 1회 사용
            MinigameUi.WfHudRefresh(_hud, _state);
            Refresh();
            _driver.After(_game.Collapsed ? 0.5f : 0.25f, ShowToast);
        }

        /// <summary>가운데 알림 + '결과 보기' (와이어프레임 toast).</summary>
        void ShowToast()
        {
            if (_root == null || _toast != null || _result != null)
                return;
            const float w = 760f, h = 220f;
            if (_art)
            {
                ShowArtToast();
                return;
            }
            var box = MinigameUi.WfPanelBox(_stage, "Toast", (1920f - w) * 0.5f, 520f - 30f, w, h, new Color(0f, 0f, 0f, 0.85f), MinigameUi.WfAmber);
            _toast = box.parent.gameObject;
            var text = MinigameUi.Label(box, "Text", _font, 40, MinigameUi.WfText, TextAnchor.MiddleCenter, 0f, 18f, w - 6f, 60f);
            text.text = _game.Collapsed ? "지반이 붕괴한다!" : "코인을 모두 발굴했다!";
            MinigameUi.WfBtn(box, "ShowResult", _font, "결과 보기", 28, (w - 6f) * 0.5f - 140f, 106f, 280f, 80f, ShowResult, true);
        }

        void ShowArtToast()
        {
            const float w = 760f, h = 270f;
            var panel = MinigameArt.Img(_stage, "Toast", MinigameArt.Panel, (1920f - w) * 0.5f, 430f, w, h, true);
            panel.raycastTarget = true;
            _toast = panel.gameObject;
            var text = MinigameArt.Label(panel.transform, "Text", _font, 40, _game.Collapsed ? MinigameArt.Red : MinigameArt.Gold,
                TextAnchor.MiddleCenter, 0f, 46f, w, 64f);
            text.text = _game.Collapsed ? "<b>지반이 붕괴한다!</b>" : "<b>코인을 모두 발굴했다!</b>";
            MinigameArt.PlateButton(panel.transform, "ShowResult", _font, "결과 보기", 26, (w - 251f) * 0.5f, 150f, 251f, 58f, ShowResult, out _);
        }

        void ShowArtResult()
        {
            var stage = MinigameArt.Stage(_root.transform, "Result", MinigameArt.DigBg, out _result);
            MinigameUi.Stretch(stage, "Dim").gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.62f);
            MinigameArt.Hud(stage, _font, _state, false);

            const float w = 800f, h = 660f, x = 560f, y = 200f;
            var panel = MinigameArt.Img(stage, "Panel", MinigameArt.Panel, x, y, w, h, true);
            var t = panel.transform;
            bool clear = !_game.Collapsed;
            var title = MinigameArt.Label(t, "Title", _font, 48, clear ? MinigameArt.Green : MinigameArt.Red, TextAnchor.MiddleCenter, 0f, 50f, w, 70f);
            title.text = clear ? "<b>발굴 성공</b>" : "<b>지반 붕괴로 종료</b>";
            var icon = MinigameArt.Img(t, "Coin", MinigameArt.Coin != null ? MinigameArt.Coin : MinigameUi.CoinSprite(100), w * 0.5f - 40f, 140f, 80f, 76f);
            icon.preserveAspect = true;
            var coins = MinigameArt.Label(t, "Coins", _font, 26, MinigameArt.Cream, TextAnchor.MiddleCenter, 30f, 232f, w - 60f, 80f);
            coins.text = $"코인 {_game.CollectedCount}개\n10솔 ×{_game.CountCollected(10)}  /  50솔 ×{_game.CountCollected(50)}  /  100솔 ×{_game.CountCollected(100)}";
            var sol = MinigameArt.Label(t, "Sol", _font, 56, MinigameArt.Gold, TextAnchor.MiddleCenter, 0f, 322f, w, 84f);
            sol.text = $"<b>+{_game.CollectedSol} 솔</b>";
            var day = MinigameArt.Label(t, "Day", _font, 24, MinigameArt.Soft, TextAnchor.MiddleCenter, 0f, 414f, w, 44f);
            day.text = GameSession.TestMode ? "테스트 판 · 횟수 제한 없음" : $"오늘의 발굴 완료 ({MinigameService.CoinDigPerDay}/{MinigameService.CoinDigPerDay})";
            MinigameArt.PlateButton(t, "Return", _font, "던전으로 복귀", 26, (w - 280f) * 0.5f, 520f, 280f, 64f, Close, out _);
        }

        /// <summary>WF-05 발굴 결과.</summary>
        void ShowResult()
        {
            if (_root == null || _result != null)
                return;
            if (_art)
            {
                ShowArtResult();
                return;
            }

            var stage = MinigameUi.WfStage(_root.transform, "Result", out _result);
            MinigameUi.WfHud(stage, _font, _state);

            var panel = MinigameUi.WfPanelBox(stage, "Panel", 560f, 200f, 800f, 640f);
            float w = 794f;
            bool clear = !_game.Collapsed;
            var title = MinigameUi.Label(panel, "Title", _font, 48, clear ? MinigameUi.WfGreen : MinigameUi.WfRed, TextAnchor.MiddleCenter, 0f, 50f, w, 70f);
            title.text = clear ? "<b>발굴 성공</b>" : "<b>지반 붕괴로 종료</b>";
            var coins = MinigameUi.Label(panel, "Coins", _font, 26, MinigameUi.WfText, TextAnchor.MiddleCenter, 20f, 140f, w - 40f, 80f);
            coins.text = $"코인 {_game.CollectedCount}개\n10솔 ×{_game.CountCollected(10)} / 50솔 ×{_game.CountCollected(50)} / 100솔 ×{_game.CountCollected(100)}";
            var sol = MinigameUi.Label(panel, "Sol", _font, 56, MinigameUi.WfAmber, TextAnchor.MiddleCenter, 0f, 232f, w, 84f);
            sol.text = $"+{_game.CollectedSol} 솔";
            var day = MinigameUi.Label(panel, "Day", _font, 26, MinigameUi.WfMuted, TextAnchor.MiddleCenter, 0f, 330f, w, 44f);
            day.text = GameSession.TestMode ? "테스트 판 · 횟수 제한 없음" : $"오늘의 발굴 <b>완료 ({MinigameService.CoinDigPerDay}/{MinigameService.CoinDigPerDay})</b>";
            MinigameUi.WfBtn(panel, "Return", _font, "던전으로 복귀", 28, w * 0.5f - 160f, 470f, 320f, 84f, Close, true);
        }

        // ───────────── 정보 갱신 ─────────────

        void Refresh()
        {
            if (_pickaxe != null) _pickaxe.On = _tool == DigTool.Pickaxe;
            if (_hammer != null) _hammer.On = _tool == DigTool.Hammer;

            int stateIndex = _game.Collapsed ? 4
                : _game.Crack >= CoinDigGame.DangerCrack ? 3
                : _game.CollectedCount > 0 ? 2
                : _game.ClearedCount > 0 ? 1 : 0;
            for (int i = 0; i < _chips.Count; i++)
                _chips[i].On = i == stateIndex;

            int crack = Mathf.Min(_game.Crack, CoinDigGame.CrackLimit);
            if (_art)
                RefreshArt(stateIndex, crack);
            if (_crackFill != null)
            {
                float full = ((RectTransform)_crackFill.transform.parent).sizeDelta.x;
                _crackFill.rectTransform.sizeDelta = new Vector2(full * crack / CoinDigGame.CrackLimit, 30f);
                _crackFill.color = crack >= CoinDigGame.DangerCrack ? MinigameUi.WfRed : MinigameUi.WfAmber;
            }
            if (_crackText != null)
                _crackText.text = $"{crack}/{CoinDigGame.CrackLimit}";
            if (_solText != null)
                _solText.text = $"{_game.CollectedSol} 솔";
            if (_foundText != null)
                _foundText.text = $"발견한 코인 {_game.CollectedCount}개";
            if (_kindsText != null)
                _kindsText.text = $"10솔 ×{_game.CountCollected(10)}\n50솔 ×{_game.CountCollected(50)}\n100솔 ×{_game.CountCollected(100)}";

            for (int i = 0; i < _tileLine.Length; i++)
                PaintTile(i, false);
        }
    }

    /// <summary>발굴판 칸에 마우스가 들어오고 나갈 때 도구 범위를 다시 그린다.</summary>
    public sealed class CoinDigCellHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        CoinDigView _view;
        int _cell;

        public void Bind(CoinDigView view, int cell)
        {
            _view = view;
            _cell = cell;
        }

        public void OnPointerEnter(PointerEventData eventData) => _view?.OnHover(_cell, true);
        public void OnPointerExit(PointerEventData eventData) => _view?.OnHover(_cell, false);
    }

    /// <summary>시간이 멈춘 동안 잠깐 뒤에 할 일 (unscaled).</summary>
    public sealed class CoinDigDriver : MonoBehaviour
    {
        float _left = -1f;
        System.Action _action;

        public void After(float seconds, System.Action action)
        {
            _left = seconds;
            _action = action;
        }

        void Update()
        {
            if (_left < 0f)
                return;
            _left -= Time.unscaledDeltaTime;
            if (_left >= 0f)
                return;
            var a = _action;
            _action = null;
            a?.Invoke();
        }
    }
}
