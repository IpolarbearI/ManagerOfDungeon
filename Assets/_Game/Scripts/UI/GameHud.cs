using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 본 게임에서만 필요한 팝업(일시정지 · 전투 결과 · 엔딩 · 게임오버 · 기록)과 알림 배너.
    /// 기본 화면은 기존 DungeonRoomScreen을 그대로 쓰고, 이 컴포넌트는 그 위에 겹치는 창만 담당한다.
    /// 색·외곽선은 기존 화면(밝은 회색 패널 + 어두운 글자)에 맞췄다.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        const string CanvasName = "GameModalCanvas";
        const int LogLinesShown = 14;

        static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color WindowColor = new Color(0.97f, 0.97f, 0.94f, 0.98f);
        static readonly Color ButtonColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        static readonly Color LineColor = new Color(0.12f, 0.12f, 0.12f, 1f);
        static readonly Color TextDark = new Color(0.15f, 0.15f, 0.15f, 1f);
        static readonly Color BannerColor = new Color(0.16f, 0.16f, 0.18f, 0.94f);
        static readonly Color BannerText = new Color(1f, 0.878f, 0.588f, 1f);

        IGameFlowHost _director;
        Font _font;

        GameObject _bannerRoot;
        Text _banner;
        float _bannerUntil;

        GameObject _unlock;
        Text _unlockText;      // 아트가 없을 때만 쓰는 예전 카드 글자
        Text _unlockWho;       // "고블린 A · 새 전략 해금"
        Text _unlockName;      // "점사"
        Text _unlockDesc;      // 설명
        System.Action _unlockClosed;

        GameObject _modal;
        Text _modalTitle;
        Text _modalBody;
        Transform _modalButtons;

        PauseWindow _pause;

        // 방어 성공 화면 (DefenseSuccess 아트, 2191×1232 기준 디자인)
        const float DefenseArtWidth = 2191f;
        const float DefenseScale = 1920f / DefenseArtWidth;
        static readonly Color DefenseCream = new Color(1f, 0.878f, 0.588f, 1f);
        GameObject _defense;
        Text _defenseLines;
        GameObject _defenseFail;   // 방어 실패 (DefenseFail 아트, 배경 없이 게임 화면 위에)

        NewDayOverlay _newDay;

        // 엔딩 화면 (Ending 아트: 포탈 595×893 + 패널 595×433)
        // 게임 오버 화면 (GameOver 아트: 패널 310×616, 방어 성공과 같은 2191 기준 배율)
        GameObject _gameOver;
        Text _gameOverReason;
        Text _gameOverDays;

        GameObject _ending;
        Text _endingStory;
        Text _endingStats;

        /// <summary>팝업 캔버스(상인 창 등 다른 창을 이 위에 띄운다).</summary>
        public Transform ModalRoot => transform.Find(CanvasName);
        public Font UiFont => _font;

        public void Bind(IGameFlowHost director)
        {
            _director = director;
            _font = PackAssets.KoreanFont();
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void Update()
        {
            if (_bannerRoot != null && _bannerRoot.activeSelf && Time.unscaledTime > _bannerUntil)
                _bannerRoot.SetActive(false);
            RefreshBattleInfo();
        }

        // ───────────── 전투 정보 창 (Battle 아트 484×222) ─────────────
        // 왼쪽 아래 = 용사 파티 쪽, 오른쪽 아래 = 몬스터 쪽. 각 창은 그 편에서 선택한 유닛을 보여 준다.

        sealed class BattleInfoView
        {
            public GameObject Root;
            public Text Title;
            public Text Hp;
            public Text Action;
            public RectTransform Fill;
            public CombatUnit Unit;
        }

        BattleInfoView _heroInfo;
        BattleInfoView _monsterInfo;

        void BuildBattleInfo(Transform root)
        {
            _heroInfo = BuildBattleInfoView(root, "BattleHeroInfo", new Vector2(0f, 0f), new Vector2(20f, 20f));
            _monsterInfo = BuildBattleInfoView(root, "BattleMonsterInfo", new Vector2(1f, 0f), new Vector2(-20f, 20f));
        }

        BattleInfoView BuildBattleInfoView(Transform root, string name, Vector2 corner, Vector2 offset)
        {
            var view = new BattleInfoView();
            var sprite = PackAssets.TitleSprite(PackAssets.UiBattleInfoPanel);
            var panel = MakeRect(name, root, corner, corner, corner, offset, new Vector2(484f, 222f));
            panel.localScale = new Vector3(DefenseScale, DefenseScale, 1f);
            var image = panel.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            if (sprite != null)
                image.sprite = sprite;
            else
                image.color = new Color(0.17f, 0.13f, 0.11f, 0.95f);

            // 제목 "용사 A · 전사" / "고블린 A · 고블린" (Galmuri Bold)
            view.Title = InfoText(panel, "Title", 36f, 56f, 460f, 88f, 20, TextAnchor.MiddleLeft);
            view.Title.font = PackAssets.BoldFont();

            // HP 바 + "NNN / NNN"
            var track = MakeRect("HpTrack", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -111f), new Vector2(262f, 19f));
            track.gameObject.AddComponent<Image>().color = new Color(79f / 255f, 65f / 255f, 50f / 255f, 1f);
            view.Fill = MakeRect("Fill", track, Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            view.Fill.gameObject.AddComponent<Image>().color = DefenseCream;
            view.Hp = InfoText(panel, "Hp", 310f, 104f, 450f, 136f, 19, TextAnchor.MiddleRight);

            // "행동 : 점사 공격 중"
            view.Action = InfoText(panel, "Action", 36f, 157f, 460f, 189f, 19, TextAnchor.MiddleLeft);

            view.Root = panel.gameObject;
            view.Root.SetActive(false);
            return view;
        }

        Text InfoText(RectTransform panel, string name, float x0, float y0, float x1, float y1, int size, TextAnchor anchor)
        {
            var rt = MakeRect(name, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, -y0), new Vector2(x1 - x0, y1 - y0));
            var text = rt.gameObject.AddComponent<Text>();
            ConfigureText(text, size, anchor, DefenseCream);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        /// <summary>전투 정보 창에 유닛을 띄운다. 용사는 왼쪽, 몬스터는 오른쪽 창. 값은 매 프레임 실제 전투 상태로 갱신.</summary>
        public void ShowBattleInfo(CombatUnit unit, string title)
        {
            if (unit == null)
                return;
            var view = unit.Team == CombatTeam.Attacker ? _heroInfo : _monsterInfo;
            if (view == null)
                return;
            view.Unit = unit;
            view.Title.text = title;
            view.Root.SetActive(true);
            RefreshBattleInfo(view);
        }

        public void HideBattleInfo()
        {
            HideBattleInfo(_heroInfo);
            HideBattleInfo(_monsterInfo);
        }

        static void HideBattleInfo(BattleInfoView view)
        {
            if (view == null)
                return;
            view.Unit = null;
            if (view.Root != null)
                view.Root.SetActive(false);
        }

        void RefreshBattleInfo()
        {
            RefreshBattleInfo(_heroInfo);
            RefreshBattleInfo(_monsterInfo);
        }

        static void RefreshBattleInfo(BattleInfoView view)
        {
            if (view == null || view.Root == null || !view.Root.activeSelf)
                return;
            if (view.Unit == null)
            {
                HideBattleInfo(view);
                return;
            }

            var unit = view.Unit;
            float max = Mathf.Max(1f, unit.MaxHealth);
            // 마나는 용사 스킬이 들어오면 함께 보여 준다(지금은 쓰는 곳이 없어 숨김)
            view.Hp.text = $"{unit.DisplayHealth} / {unit.DisplayMaxHealth}";
            view.Fill.anchorMax = new Vector2(Mathf.Clamp01(unit.Health / max), 1f);
            view.Action.text = "행동 : " + unit.ActionText + (unit.IsSlowed ? " · 끈끈이" : string.Empty);
        }

        // ───────────── 배너 ─────────────

        public void Banner(string message)
        {
            if (_bannerRoot == null)
                return;
            _banner.text = message;
            _bannerRoot.SetActive(true);
            _bannerUntil = Time.unscaledTime + 2.5f;
        }

        // ───────────── 팝업 ─────────────

        /// <summary>상단 바 메뉴 버튼 / ESC: 일시정지(환경설정) 창.</summary>
        public void ShowPause()
        {
            _pause?.Show();
        }

        public void ShowResult(SettlementReport report)
        {
            if (report.Won && _defense != null)
            {
                ShowDefenseSuccess(report);
                return;
            }

            if (!report.Won && _defenseFail != null)
            {
                _defenseFail.SetActive(true);
                _defenseFail.transform.SetAsLastSibling();
                return;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < report.Lines.Count; i++)
                sb.AppendLine(report.Lines[i]);
            ShowModal(
                report.Won ? "방어 성공" : "방어 실패",
                sb.ToString(),
                new[] { "확인" },
                new UnityAction[] { () => _director.ConfirmResult() });
        }

        public void ShowEnding()
        {
            if (_ending != null)
            {
                ShowEndingScreen();
                return;
            }

            int days = BalanceConfig.TargetDays;
            ShowModal(
                "돌아갈 시간이다.",
                "마계로 돌아갈 수 있는 문이 열렸다.\n\n" +
                $"{days}일 전에는 아무것도 없던 던전이었지만, 지금 이곳에는 당신이 만든 공간과 함께 싸워온 몬스터들이 있다.",
                new[] { "마계로 돌아간다", "이 던전의 마왕으로 남는다" },
                new UnityAction[]
                {
                    () => _director.ChooseReturnToDemonRealm(),
                    () => _director.ChooseStay()
                });
        }

        public void ShowGameOver()
        {
            var s = _director.State;
            if (_gameOver != null)
            {
                _gameOverReason.text = "코인을 모두 잃었습니다.";
                _gameOverDays.text = $"DAY {s.day} 생존";
                _gameOver.SetActive(true);
                _gameOver.transform.SetAsLastSibling();
                return;
            }

            ShowModal(
                "던전이 함락되었다",
                $"Day {s.day}에 남은 코인을 모두 잃었습니다.\n같은 날 06:00 자동저장에서 이어하기로 다시 도전할 수 있습니다.",
                new[] { "메인 메뉴로" },
                new UnityAction[] { () => _director.ReturnToMenu() });
        }

        /// <summary>상단 편지 아이콘: 최근 운영 기록.</summary>
        public void ShowLog(List<string> log)
        {
            var sb = new StringBuilder();
            int start = Mathf.Max(0, log.Count - LogLinesShown);
            for (int i = start; i < log.Count; i++)
                sb.AppendLine(log[i]);
            ShowModal(
                "운영 기록",
                sb.Length > 0 ? sb.ToString() : "아직 기록이 없습니다.",
                new[] { "닫기" },
                new UnityAction[] { HideModal });
        }

        public bool UnlockOpen => _unlock != null && _unlock.activeSelf;

        /// <summary>전략 해금 팝업: 전략명·설명만 표시, 화면 아무 곳이나 클릭하면 닫힌다(11-10 개정).</summary>
        public void ShowStrategyUnlock(StrategyInfo info, string monsterName, System.Action onClosed)
        {
            if (_unlock == null || info == null)
            {
                onClosed?.Invoke();
                return;
            }

            if (_unlockName != null)
            {
                _unlockWho.text = $"{monsterName} · 새 전략 해금";
                _unlockName.text = info.Name;
                _unlockDesc.text = info.Description;
            }
            else
            {
                _unlockText.text =
                    $"<size=22>{monsterName} · 새 전략 해금</size>\n\n" +
                    $"<size=40><b>{info.Name}</b></size>\n\n" +
                    $"{info.Description}\n\n" +
                    "<size=18>(아무 곳이나 클릭)</size>";
            }
            _unlockClosed = onClosed;
            _unlock.SetActive(true);
            _unlock.transform.SetAsLastSibling();
        }

        void CloseStrategyUnlock()
        {
            if (_unlock != null)
                _unlock.SetActive(false);
            var callback = _unlockClosed;
            _unlockClosed = null;
            callback?.Invoke();
        }

        public void HideModal()
        {
            if (_modal != null)
                _modal.SetActive(false);
            if (_defense != null)
                _defense.SetActive(false);
            if (_defenseFail != null)
                _defenseFail.SetActive(false);
            if (_ending != null)
                _ending.SetActive(false);
            if (_gameOver != null)
                _gameOver.SetActive(false);
            _pause?.Hide();
        }

        /// <summary>확인 창: [확인 문구] [취소]. 어느 쪽을 눌러도 창은 닫힌다.</summary>
        public void ShowConfirm(string title, string body, string okLabel, System.Action onOk, System.Action onCancel)
        {
            ShowModal(title, body, new[] { okLabel, "취소" }, new UnityAction[]
            {
                () => { HideModal(); onOk?.Invoke(); },
                () => { HideModal(); onCancel?.Invoke(); }
            });
        }

        void ShowModal(string title, string body, string[] labels, UnityAction[] actions)
        {
            _modalTitle.text = title;
            _modalBody.text = body;
            for (int i = _modalButtons.childCount - 1; i >= 0; i--)
                Destroy(_modalButtons.GetChild(i).gameObject);
            for (int i = 0; i < labels.Length && i < actions.Length; i++)
                MakeButton(_modalButtons, labels[i], actions[i]);
            _modal.SetActive(true);
        }

        // ───────────── 구성 ─────────────

        void Build()
        {
            var old = transform.Find(CanvasName);
            if (old != null)
                Destroy(old.gameObject);

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // 기존 DungeonCanvas 위
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = canvasGo.transform;

            // 알림 배너 (상단 바 바로 아래)
            var banner = MakeRect("Banner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(760f, 60f));
            var bannerImage = banner.gameObject.AddComponent<Image>();
            bannerImage.color = BannerColor;
            bannerImage.raycastTarget = false;
            _banner = FillText(banner, 26, TextAnchor.MiddleCenter, BannerText);
            _bannerRoot = banner.gameObject;
            _bannerRoot.SetActive(false);

            // 팝업
            var modal = MakeRect("Modal", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            modal.gameObject.AddComponent<Image>().color = DimColor;
            var window = MakeRect("Window", modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f));
            window.gameObject.AddComponent<Image>().color = WindowColor;
            AddOutline(window.gameObject, 2f);

            var title = MakeRect("Title", window, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-60f, 56f));
            _modalTitle = title.gameObject.AddComponent<Text>();
            ConfigureText(_modalTitle, 34, TextAnchor.MiddleCenter, TextDark);

            var body = MakeRect("Body", window, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(-80f, -240f));
            _modalBody = body.gameObject.AddComponent<Text>();
            ConfigureText(_modalBody, 22, TextAnchor.UpperLeft, TextDark);

            var buttons = MakeRect("Buttons", window, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(-60f, 120f));
            var grid = buttons.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(370f, 48f);
            grid.spacing = new Vector2(16f, 14f);
            grid.childAlignment = TextAnchor.LowerCenter;
            _modalButtons = buttons;
            _modal = modal.gameObject;
            _modal.SetActive(false);

            BuildDefenseSuccess(root);
            BuildDefenseFail(root);
            BuildBattleInfo(root);
            BuildEnding(root);
            BuildGameOver(root);

            _newDay = new NewDayOverlay();
            _newDay.Build(root);

            _pause = new PauseWindow();
            _pause.Build(root, _director, _font, DimColor);

            // 전략 해금 팝업 (화면 전체가 닫기 버튼)
            var unlock = MakeRect("StrategyUnlock", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var unlockDim = unlock.gameObject.AddComponent<Image>();
            unlockDim.color = DimColor;
            var unlockButton = unlock.gameObject.AddComponent<Button>();
            unlockButton.targetGraphic = unlockDim;
            unlockButton.transition = Selectable.Transition.None;
            unlockButton.onClick.AddListener(CloseStrategyUnlock);
            var unlockSprite = PackAssets.TitleSprite(PackAssets.UiUnlockPanel);
            if (unlockSprite != null)
            {
                // Unlock 아트(526×541, 2191 기준): 책 · 마름모는 아트, 글자는 Galmuri로 실제 값
                var art = MakeRect("Card", unlock, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(526f, 541f));
                art.localScale = new Vector3(DefenseScale, DefenseScale, 1f);
                var artImage = art.gameObject.AddComponent<Image>();
                artImage.sprite = unlockSprite;
                artImage.raycastTarget = false;

                _unlockWho = UnlockLine(art, "Who", 196f, 224f, 20, _font, DefenseCream);
                _unlockName = UnlockLine(art, "Name", 244f, 328f, 68, PackAssets.BoldFont(), DefenseCream);
                _unlockDesc = UnlockLine(art, "Desc", 438f, 498f, 20, _font, DefenseCream);
                _unlockDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
                _unlockDesc.rectTransform.sizeDelta = new Vector2(500f, 60f);
                _unlockDesc.lineSpacing = 1.15f;
                var hint = UnlockLine(art, "Hint", 512f, 540f, 20, _font, new Color(DefenseCream.r, DefenseCream.g, DefenseCream.b, 0.7f));
                hint.text = "(아무 곳이나 클릭)";
            }
            else
            {
                var card = MakeRect("Card", unlock, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 360f));
                var cardImage = card.gameObject.AddComponent<Image>();
                cardImage.color = WindowColor;
                cardImage.raycastTarget = false;
                AddOutline(card.gameObject, 2f);
                _unlockText = FillText(card, 24, TextAnchor.MiddleCenter, TextDark);
            }
            _unlock = unlock.gameObject;
            _unlock.SetActive(false);
        }

        // ───────────── 하루 시작 화면 ─────────────

        /// <summary>"DAY N"을 잠깐 띄운다. 끝나면(또는 클릭으로 넘기면) onDone.</summary>
        public void ShowNewDay(int day, System.Action onDone)
        {
            if (_newDay == null)
            {
                onDone?.Invoke();
                return;
            }

            StartCoroutine(_newDay.Play(day, onDone));
        }

        // ───────────── 엔딩 화면 ─────────────

        /// <summary>목표 일수 생존: 실제 생존 일수 · 현재 몬스터 수 · 던전 총자산가치를 써서 보여 준다.</summary>
        void ShowEndingScreen()
        {
            var s = _director.State;
            int days = s != null ? s.day : BalanceConfig.TargetDays;
            int monsters = s != null ? s.monsters.Count : 0;
            int asset = s != null ? AssetCalculator.Total(s) : 0;

            _endingStory.text =
                "마계로 돌아갈 수 있는 문이 열렸다.\n" +
                $"{days}일 전에는 아무것도 없던 던전이었지만, 지금 이곳에는\n" +
                "당신이 만든 공간과 함께 싸워온 몬스터들이 있다.";
            _endingStats.text = $"DAY {days} 생존 · 몬스터 {monsters}마리 · 던전 총자산가치 {asset}";

            _ending.SetActive(true);
            _ending.transform.SetAsLastSibling();
        }

        void BuildEnding(Transform root)
        {
            var screen = MakeRect("Ending", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            screen.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.01f, 0.04f, 0.82f);

            // 왼쪽: 마계로 통하는 문(포탈)
            var portal = MakeRect("Portal", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, 0f), new Vector2(595f, 893f));
            var portalImage = portal.gameObject.AddComponent<Image>();
            portalImage.raycastTarget = false;
            portalImage.preserveAspect = true;
            var portalSprite = PackAssets.TitleSprite(PackAssets.UiEndingPortal);
            if (portalSprite != null)
                portalImage.sprite = portalSprite;
            else
                portalImage.color = new Color(0f, 0f, 0f, 0f);

            // 오른쪽: 제목 · 구분선 · 문구 · 버튼 2개 (아트 좌상단 기준 픽셀 좌표)
            var panel = MakeRect("Panel", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330f, 0f), new Vector2(595f, 433f));
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.raycastTarget = false;
            var panelSprite = PackAssets.TitleSprite(PackAssets.UiEndingPanel);
            if (panelSprite != null)
                panelImage.sprite = panelSprite;
            else
                panelImage.color = new Color(0f, 0f, 0f, 0f);

            var story = MakeRect("Story", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -124f), new Vector2(595f, 84f));
            _endingStory = story.gameObject.AddComponent<Text>();
            ConfigureText(_endingStory, 20, TextAnchor.UpperCenter, DefenseCream);
            _endingStory.horizontalOverflow = HorizontalWrapMode.Overflow;
            _endingStory.lineSpacing = 1.15f;

            var stats = MakeRect("Stats", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -240f), new Vector2(595f, 32f));
            _endingStats = stats.gameObject.AddComponent<Text>();
            ConfigureText(_endingStats, 22, TextAnchor.MiddleCenter, DefenseCream);
            _endingStats.fontStyle = FontStyle.Bold;
            _endingStats.horizontalOverflow = HorizontalWrapMode.Overflow;

            AddEndingButton(panel, "Return", 0f, 289f, () => _director.ChooseReturnToDemonRealm());
            AddEndingButton(panel, "Stay", 305f, 289f, () => _director.ChooseStay());

            _ending = screen.gameObject;
            _ending.SetActive(false);
        }

        static void AddEndingButton(RectTransform panel, string name, float x, float width, UnityAction action)
        {
            // 아트에 그려진 버튼(y 373~432) 위 클릭 영역
            var rt = MakeRect(name, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -373f), new Vector2(width, 60f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.white;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 0.12f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.2f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(action);
        }

        // ───────────── 방어 성공 화면 ─────────────

        /// <summary>
        /// 실제 정산 결과(유대감 · 쓰러진 몬스터 · 레벨업 · 보상 · 함정 재설치)를 아트 아래 문구 자리에 쓴다.
        /// 문구는 BattleSettlement가 만든 report.Lines 그대로라 전투마다 달라진다.
        /// </summary>
        void ShowDefenseSuccess(SettlementReport report)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < report.Lines.Count; i++)
            {
                string line = report.Lines[i];
                if (line.Contains("달성"))
                    line = "<color=#FF9BB0>" + line + "</color>";       // 유대감 레벨업 강조
                else if (line.Contains("실패"))
                    line = "<color=#E8866E>" + line + "</color>";       // 재설치 실패 등 경고
                if (i > 0)
                    sb.Append('\n');
                sb.Append(line);
            }

            int n = report.Lines.Count;
            _defenseLines.fontSize = n <= 4 ? 21 : 19;
            _defenseLines.lineSpacing = n <= 4 ? 1.75f : n <= 6 ? 1.3f : 1.1f;
            _defenseLines.text = sb.ToString();

            _defense.SetActive(true);
            _defense.transform.SetAsLastSibling();
        }

        void BuildDefenseSuccess(Transform root)
        {
            var screen = MakeRect("DefenseSuccess", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            // 배경(어두운 막 · 위아래 띠)은 쓰지 않는다 — 원래 게임 화면 위에 깃발 · 방어 성공 · 결과만 뜬다.
            // 투명한 막은 남겨서 결과가 떠 있는 동안 뒤 화면이 눌리지 않게 한다.
            var blocker = screen.gameObject.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0f);

            // 가운데 패널(깃발 · 방어 성공 · 구분선 · 확인 버튼). 아트 픽셀 좌표 그대로 쓰고 통째로 축소.
            var panel = MakeRect("Panel", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(714f, 618f));
            panel.localScale = new Vector3(DefenseScale, DefenseScale, 1f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.raycastTarget = false;
            var panelSprite = PackAssets.TitleSprite(PackAssets.UiDefensePanel);
            if (panelSprite != null)
                panelImage.sprite = panelSprite;
            else
                panelImage.color = new Color(0f, 0f, 0f, 0f);

            // 결과 문구 자리(구분선 아래 ~ 확인 버튼 위)
            var lines = MakeRect("Lines", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -334f), new Vector2(714f, 210f));
            _defenseLines = lines.gameObject.AddComponent<Text>();
            ConfigureText(_defenseLines, 21, TextAnchor.UpperCenter, DefenseCream);
            _defenseLines.horizontalOverflow = HorizontalWrapMode.Overflow;
            // 배경 없이 게임 화면 위에 바로 쓰므로 글자 테두리로 읽기 쉽게
            var outline = lines.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.07f, 0.05f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            // 확인 버튼(아트) 위 클릭 영역
            var confirm = MakeRect("Confirm", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(213f, -556f), new Vector2(288f, 62f));
            var hit = confirm.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var button = confirm.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 0.12f);   // 살짝 밝아지는 정도
            colors.pressedColor = new Color(0f, 0f, 0f, 0.2f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(() => _director.ConfirmResult());

            _defense = screen.gameObject;
            _defense.SetActive(false);
        }

        /// <summary>방어 실패: 배경 없이 원래 게임 화면 위에 해골 · "방어 실패" · 문구 · 확인 버튼만.</summary>
        void BuildDefenseFail(Transform root)
        {
            var sprite = PackAssets.TitleSprite(PackAssets.UiDefenseFailPanel);
            if (sprite == null)
                return;

            var screen = MakeRect("DefenseFail", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            // 투명한 막: 뒤 화면이 눌리지 않게만
            var blocker = screen.gameObject.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0f);

            var panel = MakeRect("Panel", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 528f));
            panel.localScale = new Vector3(DefenseScale, DefenseScale, 1f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = sprite;
            panelImage.raycastTarget = false;

            // 확인 버튼(아트) 위 클릭 영역 → 결과 확인(코인이 0이면 게임 오버로)
            var confirm = MakeRect("Confirm", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -474f), new Vector2(286f, 50f));
            var hit = confirm.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var button = confirm.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 0.12f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.2f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(() => _director.ConfirmResult());

            _defenseFail = screen.gameObject;
            _defenseFail.SetActive(false);
        }

        void BuildGameOver(Transform root)
        {
            var screen = MakeRect("GameOver", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = screen.gameObject.AddComponent<Image>();
            var dimSprite = PackAssets.TitleSprite(PackAssets.UiGameOverDim);
            if (dimSprite != null)
                dim.sprite = dimSprite;
            else
                dim.color = new Color(0.08f, 0.06f, 0.05f, 0.8f);

            AddDefenseStrip(screen, "Top", PackAssets.UiGameOverTop, true);
            AddDefenseStrip(screen, "Bottom", PackAssets.UiGameOverBottom, false);

            // 가운데 패널(해골 · 게임 오버 · 잃은 코인 · 메인메뉴 버튼). 아트 픽셀 좌표 그대로, 통째로 축소.
            var panel = MakeRect("Panel", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 616f));
            panel.localScale = new Vector3(DefenseScale, DefenseScale, 1f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.raycastTarget = false;
            var panelSprite = PackAssets.TitleSprite(PackAssets.UiGameOverPanel);
            if (panelSprite != null)
                panelImage.sprite = panelSprite;
            else
                panelImage.color = new Color(0f, 0f, 0f, 0f);

            // 사유(아트 y 385~403) · DAY N 생존(아트 y 430~448). 패널보다 넓게 잡아 글자가 잘리지 않게.
            var reason = MakeRect("Reason", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -394f), new Vector2(600f, 30f));
            _gameOverReason = reason.gameObject.AddComponent<Text>();
            ConfigureText(_gameOverReason, 20, TextAnchor.MiddleCenter, DefenseCream);
            _gameOverReason.horizontalOverflow = HorizontalWrapMode.Overflow;

            var days = MakeRect("Days", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -439f), new Vector2(600f, 30f));
            _gameOverDays = days.gameObject.AddComponent<Text>();
            ConfigureText(_gameOverDays, 20, TextAnchor.MiddleCenter, DefenseCream);
            _gameOverDays.font = PackAssets.BoldFont();
            _gameOverDays.horizontalOverflow = HorizontalWrapMode.Overflow;

            // 메인메뉴 버튼(아트) 위 클릭 영역
            var menu = MakeRect("MainMenu", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -566f), new Vector2(286f, 48f));
            var hit = menu.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var button = menu.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 0.12f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.2f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(() => _director.ReturnToMenu());

            _gameOver = screen.gameObject;
            _gameOver.SetActive(false);
        }

        /// <summary>Unlock 아트 안 한 줄(가운데 정렬). y0~y1은 아트 좌상단 기준 픽셀.</summary>
        Text UnlockLine(RectTransform art, string name, float y0, float y1, int size, Font font, Color color)
        {
            var rt = MakeRect(name, art, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -(y0 + y1) * 0.5f), new Vector2(900f, y1 - y0));
            var text = rt.gameObject.AddComponent<Text>();
            ConfigureText(text, size, TextAnchor.MiddleCenter, color);
            text.font = font != null ? font : _font;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        static void AddDefenseStrip(RectTransform parent, string name, string spritePath, bool top)
        {
            float y = top ? 1f : 0f;
            var rt = MakeRect(name, parent, new Vector2(0f, y), new Vector2(1f, y), new Vector2(0.5f, y), Vector2.zero, new Vector2(0f, 246f * DefenseScale));
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            var sprite = PackAssets.TitleSprite(spritePath);
            if (sprite != null)
                image.sprite = sprite;
            else
                image.color = new Color(0f, 0f, 0f, 0.6f);

            // 화면 폭에 맞춰 높이를 비율대로
            var fitter = rt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
            fitter.aspectRatio = DefenseArtWidth / 246f;
        }

        void MakeButton(Transform parent, string label, UnityAction action)
        {
            var go = new GameObject(label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = ButtonColor;
            AddOutline(go, 1.5f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            if (action != null)
                button.onClick.AddListener(action);

            var text = FillText((RectTransform)go.transform, 20, TextAnchor.MiddleCenter, TextDark);
            text.text = label;
        }

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        Text FillText(RectTransform parent, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 6f);
            rt.offsetMax = new Vector2(-12f, -6f);
            var text = go.AddComponent<Text>();
            ConfigureText(text, size, anchor, color);
            return text;
        }

        void ConfigureText(Text text, int size, TextAnchor anchor, Color color)
        {
            text.font = _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        static void AddOutline(GameObject go, float distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = LineColor;
            outline.effectDistance = new Vector2(distance, -distance);
        }
    }
}
