using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    [ExecuteAlways]
    public sealed class MonsterScreen : MonoBehaviour
    {
        const string CanvasName = "MonsterCanvas";
        const int UiVersion = 10;

        static readonly Color FieldColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        static readonly Color PanelColor = new Color(0.95f, 0.95f, 0.95f, 1f);
        static readonly Color LineColor = new Color(0.2f, 0.2f, 0.2f, 1f);
        static readonly Color TextDark = new Color(0.15f, 0.15f, 0.15f, 1f);
        static readonly Color PortraitColor = new Color(0.52f, 0.56f, 0.48f, 1f);
        static readonly Color DeskColor = new Color(0.47f, 0.38f, 0.30f, 1f);
        static readonly Color BarColor = new Color(0.16f, 0.16f, 0.18f, 1f);

        [SerializeField] int builtVersion;

        Font _font;
        Sprite _squareSprite;
        Sprite _circleSprite;
        readonly IDialogueProvider _dialogue = new ScriptedDialogueProvider();
        int _dialogueIndex;
        bool _dialogueOpen;

        // 본 게임(A2) 교감: GameSession.InteractionMonsterId의 몬스터와 CommunionService로 대화
        CommunionService _communion;
        MonsterState _gameMonster;
        IReadOnlyList<DialogueLine> _gameLines;
        int _gameExp;
        // LLM 응답 대기 중(대사 넘기기 잠금)
        bool _gameLoading;
        System.Threading.CancellationTokenSource _llmCts;

        // 본 게임: interact 아트 기반 몬스터 정보 창(장비 교체 포함). 기존 StatPanel 대신 표시.
        MonsterInfoPanel _infoPanel;

        // 본 게임 교감 화면 스킨 (InternalAssets/interact 아트, 2191 기준 디자인)
        const float SkinScale = 1920f / 2191f;
        static readonly Color SkinCream = new Color(1f, 0.878f, 0.588f, 1f);
        bool _skinned;
        Text _topTitle;
        Text _topTime;

        bool IsGameMode => GameSession.IsGame && _gameMonster != null;

        // 교감 화면에서도 게임 시계가 흐른다. 침입 시각이 되면 전투(Dungeon)로, 22:00이 되면 Living으로.
        bool _leavingInteraction;
        int _shownClockMinute = -1;
        // 교감에서 전략이 열리면 이 화면에서 바로 해금 팝업 (2026-12-02). 떠 있는 동안 게임 시계는 멈춘다.
        readonly StrategyUnlockPopup _unlockPopup = new StrategyUnlockPopup();

        // 관찰(눈) 버튼 (2026-12-04): 누르면 눈 버튼만 남기고 다른 UI를 숨기고, 다시 누르면 보인다
        bool _observing;
        // 선물 버튼 = 음식 선물 (음식시스템 2026-12-02 §5)
        FoodGiftView _foodGift;
        string _giftFoodId;

        void Update()
        {
            if (!Application.isPlaying || !IsGameMode || _leavingInteraction)
                return;

            var state = GameSession.Current;
            if (state == null || state.gameOver)
                return;
            RefreshFace();
            if (_unlockPopup.IsOpen)
                return;   // 전략 해금 팝업을 보는 동안은 시간이 흐르지 않는다
            if (GameSession.Tutorial)
                return;   // 튜토리얼: 게임 시계 · 침입 판정이 멈춰 있다

            var tick = GameClock.Advance(state, Time.deltaTime);
            if (tick.HoursPassed > 0)
            {
                var communion = _communion ?? CommunionService.ForGame(state);
                for (int i = 0; i < tick.HoursPassed; i++)
                    DailyRules.RollHourlyWorries(state, communion);
            }

            // 고민 대사가 준비된 몬스터의 고민을 띄운다 (2026-12-08, WorryPrefetch)
            var ready = WorryPrefetch.Poll(state);
            for (int i = 0; i < ready.Count; i++)
            {
                if (ready[i] != _gameMonster)
                    GameSession.PendingStatus = $"{ready[i].name}에게 고민이 생겼습니다";
            }

            int minute = Mathf.FloorToInt(state.clockMinutes);
            if (minute != _shownClockMinute && _topTime != null)
            {
                _shownClockMinute = minute;
                _topTime.text = GameClock.Format(state.clockMinutes);
            }

            if (InvasionScheduler.IsDue(state))
            {
                StartCoroutine(LeaveForInvasion());
                return;
            }

            if (tick.ReachedDayEnd)
            {
                // 하루 마감(다음 날 · 엔딩)은 Living이 처리한다
                _leavingInteraction = true;
                CancelLlmRequest();
                SceneManager.LoadScene(GameSession.LivingScene);
            }
        }

        /// <summary>교감 중 용사 침입: 알림을 잠깐 보여 주고 전투 씬으로. 진행 중이던 대화는 반영하지 않는다.</summary>
        System.Collections.IEnumerator LeaveForInvasion()
        {
            _leavingInteraction = true;
            CancelLlmRequest();
            _dialogueOpen = false;
            if (_topTitle != null)
                _topTitle.text = "용사 파티가 침입했습니다!";
            var panel = FindUi("Dialogue");
            if (panel != null)
                panel.gameObject.SetActive(false);

            yield return new WaitForSecondsRealtime(1.2f);

            GameSession.PendingInvasion = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.BattleScene);
        }

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall -= EnsureUi;
                UnityEditor.EditorApplication.delayCall += EnsureUi;
                return;
            }
#endif
            EnsureUi();
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= EnsureUi;
#endif
            CancelLlmRequest();
        }

        void EnsureUi()
        {
            if (this == null || !isActiveAndEnabled)
                return;

            _font = ResolveFont();
            EnsureSprites();
            EnsureCamera();
            EnsureEventSystem();

            if (builtVersion != UiVersion || transform.Find(CanvasName) == null)
                RebuildUi();

            ApplyFonts();
            ApplyMonsterArt();
            BindButtons();
            if (Application.isPlaying)
            {
                GameMusic.Stop();
                if (GameSession.IsGame)
                    BeginGameInteraction();
                else
                    BeginWorryIfNeeded();
            }
        }

        void RebuildUi()
        {
            var existing = transform.Find(CanvasName);
            if (existing != null)
            {
                existing.name = CanvasName + "_Old";
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            BuildUi();
            builtVersion = UiVersion;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        void BuildUi()
        {
            var goblin = new Goblin(DemoSession.Current.WorryMonsterName);

            var canvasGo = new GameObject(CanvasName);
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<GraphicRaycaster>();
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            CreateFill(canvasGo.transform, "Field", FieldColor);
            CreatePortrait(canvasGo.transform);
            CreateDesk(canvasGo.transform);
            CreateTimeBar(canvasGo.transform);
            CreateCircleButton(canvasGo.transform, "Back", "<", new Vector2(48f, -48f), new Vector2(0f, 1f), true);
            CreateCircleButton(canvasGo.transform, "Extra", "", new Vector2(-48f, -48f), new Vector2(1f, 1f), false);
            CreateWorryFive(canvasGo.transform);
            CreateStatPanel(canvasGo.transform, goblin);
            CreateCornerButton(canvasGo.transform, "Box", new Vector2(-70f, 150f));
            CreateCornerButton(canvasGo.transform, "Gift", new Vector2(-70f, 70f));
            CreateDialoguePanel(canvasGo.transform);
            CreateUnlockButton(canvasGo.transform);
        }

        void CreateDesk(Transform parent)
        {
            var desk = CreateImage(parent, "Desk", Color.white, _squareSprite);
            var rect = desk.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, -20f);
            rect.sizeDelta = new Vector2(1920f, 520f);
            var image = desk.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        void CreateWorryFive(Transform parent)
        {
            var go = CreateImage(parent, "WorryFive", Color.white, _squareSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(120f, -24f);
            rect.sizeDelta = new Vector2(320f, 56f);
            AddOutline(go);
            CreateLabel(go.transform, $"{DemoSession.Current.WorryMonsterName}의 고민", 22, TextDark);
            go.SetActive(false);
        }

        void CreateTimeBar(Transform parent)
        {
            var bar = CreateImage(parent, "TimeBar", BarColor, _squareSprite);
            var rect = bar.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -18f);
            rect.sizeDelta = new Vector2(220f, 48f);
            CreateLabel(bar.transform, "06:00", 26, Color.white);
        }

        void CreateStatPanel(Transform parent, Monster monster)
        {
            var panel = CreateImage(parent, "StatPanel", PanelColor, _squareSprite);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(80f, -90f);
            rect.sizeDelta = new Vector2(520f, 620f);
            AddOutline(panel);

            CreateHeader(panel.transform, monster.Name);
            CreateRow(panel.transform, "종족", "고블린", -70f);
            CreateRow(panel.transform, "HP", monster.MaxHealth.ToString(), -130f);
            CreateRow(panel.transform, "공격력", monster.AttackPower.ToString(), -190f);
            CreateRow(panel.transform, "공격속도", monster.AttackSpeed.ToString("0.##"), -250f);
            CreateRow(panel.transform, "이동속도", monster.MoveSpeed.ToString("0.##"), -310f);
            CreateBond(panel.transform, -390f);
            CreateRow(panel.transform, "전략", "기본 공격", -500f);
            SetChildName(panel.transform, "전략", "StrategyValue", "기본 공격");
        }

        void CreateHeader(Transform parent, string title)
        {
            var header = CreateImage(parent, "Header", Color.clear, _squareSprite);
            var rect = header.GetComponent<RectTransform>();
            StretchTop(rect, 58f);
            CreateLabel(header.transform, title, 28, TextDark);

            var badge = CreateImage(header.transform, "Badge", Color.white, _squareSprite);
            var badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(1f, 0.5f);
            badgeRect.anchorMax = new Vector2(1f, 0.5f);
            badgeRect.pivot = new Vector2(1f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-16f, 0f);
            badgeRect.sizeDelta = new Vector2(90f, 28f);
            AddOutline(badge);
            CreateLabel(badge.transform, "Easy IV", 16, TextDark);
        }

        void CreateRow(Transform parent, string key, string value, float y)
        {
            var row = CreateImage(parent, key, Color.white, _squareSprite);
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(-24f, 52f);
            AddOutline(row);

            CreateSideLabel(row.transform, key, TextAnchor.MiddleLeft, new Vector2(16f, 0f), new Vector2(0f, 0.5f));
            CreateSideLabel(row.transform, value, TextAnchor.MiddleRight, new Vector2(-16f, 0f), new Vector2(1f, 0.5f));
        }

        void CreateBond(Transform parent, float y)
        {
            var row = CreateImage(parent, "Bond", Color.white, _squareSprite);
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(-24f, 84f);
            AddOutline(row);

            CreateSideLabel(row.transform, "유대감", TextAnchor.MiddleLeft, new Vector2(16f, 16f), new Vector2(0f, 0.5f));
            CreateSideLabel(row.transform, "Lv.1 EXP 80", TextAnchor.MiddleRight, new Vector2(-16f, 16f), new Vector2(1f, 0.5f), "BondValue");

            var track = CreateImage(row.transform, "Track", new Color(0.82f, 0.82f, 0.82f, 1f), _squareSprite);
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 0f);
            trackRect.anchoredPosition = new Vector2(0f, 12f);
            trackRect.sizeDelta = new Vector2(-32f, 14f);

            var fill = CreateImage(track.transform, "Fill", new Color(0.35f, 0.78f, 0.42f, 1f), _squareSprite);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0.8f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }

        void CreatePortrait(Transform parent)
        {
            var body = CreateImage(parent, "Portrait", Color.white, _squareSprite);
            var bodyRect = body.GetComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0.5f, 0f);
            bodyRect.anchorMax = new Vector2(0.5f, 0f);
            bodyRect.pivot = new Vector2(0.5f, 0f);
            bodyRect.anchoredPosition = new Vector2(0f, 170f);
            bodyRect.sizeDelta = new Vector2(820f, 1020f);
            var image = body.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        void ApplyMonsterArt()
        {
            ApplyUiArt("Field", PackAssets.InteractionBackground(), false);
            ApplyUiArt("Portrait", PackAssets.GoblinFront(), true);
            ApplyUiArt("Desk", PackAssets.Desk(), true);
        }

        // 교감 화면 그림 위치 (1920×1080 기준). 책상 윗면은 y≈338.
        static readonly Vector2 GoblinPortraitPos = new Vector2(0f, 170f);
        static readonly Vector2 GoblinPortraitSize = new Vector2(820f, 1020f);
        // 오크는 흉상 그림(748×548)이라 더 크게, 아래 끝이 책상 뒤로 살짝 들어가게 둔다.
        static readonly Vector2 OrcPortraitPos = new Vector2(0f, 300f);
        static readonly Vector2 OrcPortraitSize = new Vector2(1000f, 733f);
        // 웨어울프: 픽셀 전신(32×30 틀)을 크게. 발은 책상(윗면 y≈338) 뒤로 들어가고 머리는 상단 바 아래.
        static readonly Vector2 WerewolfPortraitPos = new Vector2(0f, 250f);
        static readonly Vector2 WerewolfPortraitSize = new Vector2(720f, 675f);
        // 웨어울프 표정 그림(1024×1536 전신): 머리가 상단 바 아래에 오도록
        static readonly Vector2 WerewolfFacePos = new Vector2(0f, 150f);
        static readonly Vector2 WerewolfFaceSize = new Vector2(600f, 900f);

        // ── 표정 (2026-12-05) ──
        // 기본: 고민이 있으면 고민 주제에 맞는 표정(01 선물 · 02 친해지고 싶다 · 04 아픔 = 슬픔, 03 다툼 · 05 이유 없는 화 = 화남), 없으면 보통.
        // 반응: 음식 선물은 대사가 나오는 동안 선물 표정(기쁨 · 보통 · 울상)을 유지하고 끝난 뒤 ReactionSeconds 동안 더 보여 준다.
        //       고민을 해결하면 ReactionSeconds 동안 기쁨. 그 뒤 기본 표정으로 돌아간다.
        const float ReactionSeconds = 4f;
        MonsterFace _reactionFace = MonsterFace.Normal;
        bool _reactionHold;
        float _reactionUntil = -1f;
        MonsterFace _appliedFace = MonsterFace.Normal;

        MonsterFace CurrentFace()
        {
            if (_gameMonster == null)
                return MonsterFace.Normal;
            if (_reactionHold || Time.unscaledTime < _reactionUntil)
                return _reactionFace;
            return _gameMonster.hasWorry ? WorryFace(_gameMonster.worryTopicId) : MonsterFace.Normal;
        }

        static MonsterFace WorryFace(string topicId)
        {
            switch (topicId)
            {
                case WorryCatalog.Worry03:
                case WorryCatalog.Worry05:
                    return MonsterFace.Angry;
                default:
                    return MonsterFace.Sad;
            }
        }

        static MonsterFace FoodFace(FoodMood mood)
        {
            return mood == FoodMood.Happy ? MonsterFace.Happy : mood == FoodMood.Sad ? MonsterFace.Sad : MonsterFace.Normal;
        }

        void HoldReaction(MonsterFace face)
        {
            _reactionFace = face;
            _reactionHold = true;
            _reactionUntil = -1f;
            RefreshFace();
        }

        void ReleaseReaction(MonsterFace face, float seconds)
        {
            _reactionFace = face;
            _reactionHold = false;
            _reactionUntil = seconds > 0f ? Time.unscaledTime + seconds : -1f;
            RefreshFace();
        }

        /// <summary>표정이 바뀌었으면 그림만 다시 건다 (매 프레임 확인).</summary>
        void RefreshFace()
        {
            if (_gameMonster == null)
                return;
            if (_reactionUntil > 0f && Time.unscaledTime >= _reactionUntil)
                _reactionUntil = -1f;
            if (CurrentFace() != _appliedFace)
                ApplySpeciesPortrait(_gameMonster.speciesId);
        }

        /// <summary>
        /// 종족별 교감 화면 그림. 고블린 = 전용 전신 그림, 오크 = 팩 초상화 흉상,
        /// 웨어울프 = Werewolf Berserker 정면 숨쉬기 프레임(10fps).
        /// 매번 위치까지 다시 잡으므로 다른 종족을 본 뒤에도 그림이 남지 않는다.
        /// </summary>
        void ApplySpeciesPortrait(string speciesId)
        {
            Sprite sprite;
            Vector2 pos = GoblinPortraitPos;
            Vector2 size = GoblinPortraitSize;
            Sprite[] frames = null;
            var face = CurrentFace();
            _appliedFace = face;
            var faceSprite = PackAssets.MonsterFaceSprite(speciesId, face);

            if (faceSprite != null)
            {
                // 표정 그림(MonsterInteraction): 고블린 · 오크는 같은 1199×1312 전신 틀, 웨어울프는 1024×1536 전신
                sprite = faceSprite;
                if (speciesId == GameDefs.Werewolf)
                {
                    pos = WerewolfFacePos;
                    size = WerewolfFaceSize;
                }
            }
            else if (string.IsNullOrEmpty(speciesId) || GameDefs.IsGoblin(speciesId))
            {
                sprite = PackAssets.GoblinFront();
            }
            else if (speciesId == GameDefs.Orc && PackAssets.OrcFront() != null)
            {
                sprite = PackAssets.OrcFront();
                pos = OrcPortraitPos;
                size = OrcPortraitSize;
            }
            else if (speciesId == GameDefs.Werewolf && (frames = WerewolfArt.PortraitFrames()) != null)
            {
                sprite = frames[0];
                pos = WerewolfPortraitPos;
                size = WerewolfPortraitSize;
            }
            else
            {
                PackAssets.MonsterArt(speciesId, out _, out var idle);
                sprite = PackAssets.LoadSprite(idle);
            }

            ApplyUiArt("Portrait", sprite, true);

            var node = FindUi("Portrait");
            if (node != null)
            {
                var anim = node.GetComponent<PortraitFrames>();
                if (frames != null)
                {
                    if (anim == null)
                        anim = node.gameObject.AddComponent<PortraitFrames>();
                    anim.Play(frames, WerewolfArt.Fps);
                }
                else if (anim != null)
                {
                    anim.Stop();
                }
            }
            var rect = node != null ? node.GetComponent<RectTransform>() : null;
            if (rect != null)
            {
                rect.anchoredPosition = pos;
                rect.sizeDelta = size;
            }
        }

        void ApplyUiArt(string path, Sprite sprite, bool preserveAspect)
        {
            if (sprite == null)
                return;

            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image == null)
                return;

            image.sprite = sprite;
            image.color = Color.white;
            image.preserveAspect = preserveAspect;
            image.type = Image.Type.Simple;
        }

        void CreateDialoguePanel(Transform parent)
        {
            var go = CreateImage(parent, "Dialogue", new Color(0.97f, 0.97f, 0.94f, 0.98f), _squareSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 36f);
            rect.sizeDelta = new Vector2(980f, 220f);
            AddOutline(go);
            CreateBarText(go.transform, "Speaker", "고블린", 22, new Vector2(24f, -24f));
            CreateBarText(go.transform, "Body", "", 22, new Vector2(24f, -70f));
            CreateActionButton(go.transform, "NextLine", "다음", new Vector2(-24f, 28f));
        }

        void CreateUnlockButton(Transform parent)
        {
            var go = CreateImage(parent, "UnlockFocus", Color.white, _squareSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 48f);
            rect.sizeDelta = new Vector2(280f, 64f);
            AddOutline(go);
            CreateLabel(go.transform, "점사 해금", 26, TextDark);
            go.AddComponent<Button>();
        }

        void CreateActionButton(Transform parent, string objectName, string label, Vector2 anchoredPosition)
        {
            var go = CreateImage(parent, objectName, Color.white, _squareSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(140f, 48f);
            AddOutline(go);
            CreateLabel(go.transform, label, 20, TextDark);
            go.AddComponent<Button>();
        }

        void CreateBarText(Transform parent, string objectName, string content, int fontSize, Vector2 anchoredPosition)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(-48f, objectName == "Body" ? 90f : 36f);
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, objectName == "Body" ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, TextDark);
        }

        void CreateCircleButton(Transform parent, string objectName, string label, Vector2 anchoredPosition, Vector2 anchor, bool goBack)
        {
            var go = CreateImage(parent, objectName, Color.white, _circleSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(56f, 56f);
            AddOutline(go);
            if (!string.IsNullOrEmpty(label))
                CreateLabel(go.transform, label, 24, TextDark);
            if (goBack)
                go.AddComponent<Button>();
        }

        void CreateCornerButton(Transform parent, string objectName, Vector2 anchoredPosition)
        {
            var go = CreateImage(parent, objectName, Color.white, _squareSprite);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(64f, 64f);
            AddOutline(go);
        }

        void BindButtons()
        {
            BindButton("Back", LoadDungeon);
            BindButton("Dialogue/NextLine", () => { if (IsGameMode) AdvanceGameDialogue(); else AdvanceDialogue(); });
            BindButton("UnlockFocus", () => { if (IsGameMode) ToggleGameFocus(); else UnlockFocus(); });
        }

        void BindButton(string path, UnityEngine.Events.UnityAction action)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var button = node.GetComponent<Button>();
            if (button == null)
                return;

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        void BeginWorryIfNeeded()
        {
            var session = DemoSession.Current;
            _dialogueOpen = session.Phase == DemoPhase.Worry && !session.WorryComplete;
            _dialogueIndex = 0;
            RefreshSessionUi();
        }

        void AdvanceDialogue()
        {
            if (!_dialogueOpen)
                return;

            var lines = _dialogue.GetLines(ResourceIds.WorryFive);
            if (_dialogueIndex < lines.Count - 1)
            {
                _dialogueIndex++;
                RefreshSessionUi();
                return;
            }

            _dialogueOpen = false;
            DemoSession.Current.GrantWorryReward();
            DemoSession.Current.Phase = DemoPhase.Strategy;
            RefreshSessionUi();
        }

        void UnlockFocus()
        {
            var session = DemoSession.Current;
            if (!session.WorryComplete)
                session.GrantWorryReward();
            if (session.Phase == DemoPhase.Worry)
                session.Phase = DemoPhase.Strategy;
            session.TrySetFocusFire(true);
            LoadDungeon();
        }

        void RefreshSessionUi()
        {
            var session = DemoSession.Current;
            SetText("StatPanel/Header", session.WorryMonsterName);
            SetText("WorryFive", $"{session.WorryMonsterName}의 고민");
            SetText("StatPanel/Bond/BondValue", $"Lv.{session.BondLevel} EXP {session.BondExp}");
            SetText("StatPanel/전략/StrategyValue", session.FocusFire ? "점사" : "기본 공격");

            var fill = FindUi("StatPanel/Bond/Track/Fill");
            if (fill != null)
            {
                var rect = fill.GetComponent<RectTransform>();
                float t = session.BondLevel >= 2 ? 1f : Mathf.Clamp01(session.BondExp / (float)DemoSession.BondLevel2Threshold);
                rect.anchorMax = new Vector2(t, 1f);
            }

            var worryFive = FindUi("WorryFive");
            if (worryFive != null)
                worryFive.gameObject.SetActive(session.Phase == DemoPhase.Worry || _dialogueOpen);

            var unlock = FindUi("UnlockFocus");
            if (unlock != null)
            {
                bool show = session.WorryComplete && !session.FocusFire && !_dialogueOpen;
                unlock.gameObject.SetActive(show);
                SetText("UnlockFocus/Label", "점사 해금");
                var unlockButton = unlock.GetComponent<Button>();
                if (unlockButton != null)
                    unlockButton.interactable = true;
            }

            var panel = FindUi("Dialogue");
            if (panel != null)
            {
                panel.gameObject.SetActive(_dialogueOpen);
                if (_dialogueOpen)
                {
                    var lines = _dialogue.GetLines(ResourceIds.WorryFive);
                    int index = Mathf.Clamp(_dialogueIndex, 0, lines.Count - 1);
                    SetText("Dialogue/Speaker", lines[index].Speaker);
                    SetText("Dialogue/Body", lines[index].Text);
                    SetText("Dialogue/NextLine/Label", index >= lines.Count - 1 ? "유대감 +20" : "다음");
                }
            }
        }

        // ───────────── 본 게임(A2) 교감 ─────────────

        async void BeginGameInteraction()
        {
            if (_gameLoading)
                return;

            var state = GameSession.Current;
            if (state == null || state.monsters.Count == 0)
                return;

            _gameMonster = state.FindMonster(GameSession.InteractionMonsterId);
            if (_gameMonster == null)
                _gameMonster = state.monsters[0];

            _communion = CommunionService.ForGame(state);
            var def = GameDefs.GetMonster(_gameMonster.speciesId);
            var profile = new MonsterProfile(_gameMonster.id, def != null ? def.DisplayName : _gameMonster.speciesId, _gameMonster.name, _gameMonster.personalityId);

            System.Threading.Tasks.Task<CommunionResult> request = null;
            CancelLlmRequest();
            _llmCts = new System.Threading.CancellationTokenSource();
            var token = _llmCts.Token;
            if (_gameMonster.hasWorry
                && WorryPrefetch.TryGet(state, _gameMonster, out var prepared)
                && _communion.AdoptPrepared(WorryPrefetch.CreateRequest(state, _gameMonster, _gameMonster.worryTopicId), prepared))
            {
                // 고민이 뜰 때 미리 받아 둔 대사: 기다림 없이 바로 보여 준다 (2026-12-08)
                _gameLines = prepared.Lines;
                _gameExp = prepared.ExpGranted;
                _dialogueOpen = true;
                _dialogueIndex = 0;
                RefreshGameUi();
                return;
            }
            else if (_gameMonster.hasWorry)
            {
                // 저장에서 불러온 고민 등 미리 받은 대사가 없으면 예전처럼 지금 요청한다
                request = _communion.StartWorryAsync(new CommunionRequest(profile, _gameMonster.CreateBond(), CommunionKind.Worry,
                    _gameMonster.worryTopicId, string.Empty, state.day, state.monsters.Count - 1), token);
            }
            else if (_communion.CanTalk(_gameMonster.id, state.day))
            {
                var topics = TalkCatalog.All;
                string topicId = topics[state.rng.Range(0, topics.Count)].Id;
                // 던전 테스트 패널에서 주제를 골랐으면 그것으로 (한 번만)
                if (GameSession.TestMode && TalkCatalog.TryGet(GameSession.TestTalkTopicId, out _))
                    topicId = GameSession.TestTalkTopicId;
                GameSession.TestTalkTopicId = string.Empty;
                request = _communion.StartTalkAsync(new CommunionRequest(profile, _gameMonster.CreateBond(), CommunionKind.Talk,
                    topicId, string.Empty, state.day, state.monsters.Count - 1), token);
            }

            CommunionResult result = null;
            if (request != null)
            {
                // 응답 대기 중 표시. 대사 넘기기 버튼은 잠근다.
                _gameLoading = true;
                _gameLines = new[] { new DialogueLine(_gameMonster.name, "……") };
                _gameExp = 0;
                _dialogueOpen = true;
                _dialogueIndex = 0;
                RefreshGameUi();

                try
                {
                    result = await request;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[LLM] 교감 요청 오류: " + e.Message);
                    result = null;
                }
                finally
                {
                    _gameLoading = false;
                }

                // 기다리는 동안 화면이 닫혔으면 아무것도 하지 않는다.
                if (this == null || token.IsCancellationRequested)
                    return;
            }

            if (result != null && result.Ok)
            {
                _gameLines = result.Lines;
                _gameExp = result.ExpGranted;
            }
            else
            {
                _gameLines = new[] { new DialogueLine(_gameMonster.name, "오늘은 벌써 이야기를 많이 했어요. 내일 또 와 주세요.") };
                _gameExp = 0;
            }

            _dialogueOpen = true;
            _dialogueIndex = 0;
            RefreshGameUi();
        }

        // ───────────── 관찰(눈) · 음식 선물 (2026-12-04) ─────────────

        void EnsureButton(string path, UnityEngine.Events.UnityAction action)
        {
            var node = FindUi(path);
            if (node == null)
                return;
            var button = node.GetComponent<Button>();
            if (button == null)
                button = node.gameObject.AddComponent<Button>();
            var image = node.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
                button.targetGraphic = image;
            }
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        /// <summary>눈 버튼: 눈 버튼만 남기고 상단 바 · 대사 창 · 선물 버튼 · 정보 창을 숨긴다 / 다시 누르면 보인다.</summary>
        void ToggleObserve()
        {
            if (!IsGameMode)
                return;
            _observing = !_observing;
            if (_observing && _foodGift != null && _foodGift.IsOpen)
                _foodGift.Close();
            ApplyObserve();
        }

        void ApplyObserve()
        {
            if (!IsGameMode)
                return;
            SetUiActive("InteractTop", !_observing);
            SetUiActive("Gift", !_observing);
            SetUiActive("Dialogue", !_observing && _dialogueOpen);
            if (_infoPanel != null && _infoPanel.Built)
                _infoPanel.SetVisible(!_observing);
        }

        void SetUiActive(string path, bool active)
        {
            var node = FindUi(path);
            if (node != null && node.gameObject.activeSelf != active)
                node.gameObject.SetActive(active);
        }

        /// <summary>선물 버튼: 보유 음식 고르기 창.</summary>
        void OpenFoodGift()
        {
            if (!IsGameMode || _leavingInteraction || _observing)
                return;
            if (_foodGift != null && _foodGift.IsOpen)
                return;
            var canvas = FindUi(null);
            if (canvas == null)
                return;

            string blocked = _gameLoading ? "몬스터가 생각하는 중이에요"
                : _dialogueOpen ? "지금 하던 이야기를 끝낸 뒤 선물할 수 있어요"
                : _communion != null && _communion.HasPending ? "지금 하던 이야기를 끝낸 뒤 선물할 수 있어요"
                : null;
            _foodGift = FoodGiftView.Show(canvas, _font, GameSession.Current, _gameMonster, blocked, StartFoodGift, () => _foodGift = null);
        }

        /// <summary>
        /// 음식 선물 (음식시스템 §5): 선호도 계산 → 선물 대사(LLM / 준비 대사) → 끝까지 보면 EXP(10 + 취향 보너스) ·
        /// 음식 1개 소비 · 선호 음식 기록 · 오늘 선물 완료(AdvanceGameDialogue). 중간에 나가면 아무것도 쓰지 않는다.
        /// </summary>
        async void StartFoodGift(string foodId)
        {
            _foodGift = null;
            if (!IsGameMode || _gameLoading || _dialogueOpen)
                return;

            var state = GameSession.Current;
            var preview = FoodService.Evaluate(state, _gameMonster, foodId);
            var food = FoodCatalog.Get(foodId);
            if (!preview.Ok || food == null)
            {
                _gameLines = new[] { new DialogueLine(_gameMonster.name, preview.Ok ? "……" : preview.Error) };
                _gameExp = 0;
                _dialogueOpen = true;
                _dialogueIndex = 0;
                RefreshGameUi();
                return;
            }

            if (_communion == null)
                _communion = CommunionService.ForGame(state);
            var def = GameDefs.GetMonster(_gameMonster.speciesId);
            var profile = new MonsterProfile(_gameMonster.id, def != null ? def.DisplayName : _gameMonster.speciesId, _gameMonster.name, _gameMonster.personalityId);

            string topic = preview.Mood == FoodMood.Happy ? FakeLlmClient.FoodGiftHappy
                : preview.Mood == FoodMood.Sad ? FakeLlmClient.FoodGiftSad
                : FakeLlmClient.FoodGiftNormal;
            string reaction = preview.Mood == FoodMood.Happy ? "아주 좋아하는 맛이라 크게 기뻐한다"
                : preview.Mood == FoodMood.Sad ? "입에 안 맞아 울상이 되지만 마음은 고마워한다"
                : preview.Bonus > 0 ? "입에 맞는 편이라 고마워한다"
                : "그저 그런 맛이지만 예의 바르게 고마워한다";
            string title = $"음식 선물: {food.DisplayName} ({reaction})";

            CancelLlmRequest();
            _llmCts = new System.Threading.CancellationTokenSource();
            var token = _llmCts.Token;
            _giftFoodId = foodId;
            HoldReaction(FoodFace(preview.Mood));   // 선물 대사 동안 선물 표정
            var request = _communion.GiveFoodGiftAsync(new CommunionRequest(profile, _gameMonster.CreateBond(), CommunionKind.Gift,
                topic, string.Empty, state.day, state.monsters.Count - 1), title, preview.Exp, token);

            _gameLoading = true;
            _gameLines = new[] { new DialogueLine(_gameMonster.name, "……") };
            _gameExp = 0;
            _dialogueOpen = true;
            _dialogueIndex = 0;
            RefreshGameUi();

            CommunionResult result = null;
            try
            {
                result = await request;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[LLM] 음식 선물 요청 오류: " + e.Message);
            }
            finally
            {
                _gameLoading = false;
            }

            if (this == null || token.IsCancellationRequested)
                return;

            if (result != null && result.Ok)
            {
                _gameLines = result.Lines;
                _gameExp = result.ExpGranted;
            }
            else
            {
                _giftFoodId = null;
                ReleaseReaction(MonsterFace.Normal, 0f);
                _gameLines = new[] { new DialogueLine(_gameMonster.name, result != null && !string.IsNullOrEmpty(result.Error) ? result.Error : "지금은 선물을 받을 수 없어요.") };
                _gameExp = 0;
            }

            _dialogueOpen = true;
            _dialogueIndex = 0;
            RefreshGameUi();
        }

        /// <summary>선물 후 반응 글자 · EXP를 몬스터 위에 잠깐 띄운다. 표정 자체는 그림(MonsterInteraction)으로 바뀐다.</summary>
        void ShowMoodBubble(FoodGiftResult gift)
        {
            var canvas = FindUi(null);
            if (canvas == null || gift == null)
                return;
            string face = gift.Mood == FoodMood.Happy ? "기쁨! ♥" : gift.Mood == FoodMood.Sad ? "울상…" : "냠냠";
            var color = gift.Mood == FoodMood.Happy ? new Color(1f, 0.55f, 0.6f, 1f)
                : gift.Mood == FoodMood.Sad ? new Color(0.6f, 0.75f, 1f, 1f)
                : SkinCream;
            var bubble = MinigameUi.Label(canvas, "MoodBubble", _font, 44, color, TextAnchor.MiddleCenter, 560f, 230f, 800f, 130f);
            bubble.text = face + $"\n<size=30>유대감 +{gift.Exp}" + (gift.NewlyDiscovered ? " · 좋아하는 음식 발견!" : string.Empty) + "</size>";
            var outline = bubble.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.05f, 0.03f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);
            var floatUp = bubble.gameObject.AddComponent<MinigameFloatUp>();
            floatUp.Duration = 2.4f;
            floatUp.Rise = 60f;
        }

        void CancelLlmRequest()
        {
            if (_llmCts == null)
                return;
            _llmCts.Cancel();
            _llmCts.Dispose();
            _llmCts = null;
        }

        void AdvanceGameDialogue()
        {
            if (!_dialogueOpen || _gameLines == null || _gameLoading)
                return;

            if (_dialogueIndex < _gameLines.Count - 1)
            {
                _dialogueIndex++;
                RefreshGameUi();
                return;
            }

            _dialogueOpen = false;
            var pending = _communion != null ? _communion.Pending : null;
            if (pending != null)
            {
                int levelBefore = _gameMonster.bondLevel;
                bool wasWorry = pending.Kind == CommunionKind.Worry;
                // LLM이 실패해 준비 대사가 나왔어도 EXP · 기억 · 기회 · 고민 해결은 똑같이 반영한다 (2026-12-04).
                bool applied = _communion.Complete();
                if (applied)
                {
                    _gameMonster.StoreBond(pending.Bond);
                    // 이번 대화를 시작할 때의 레벨을 남긴다: 이 대화로 레벨이 올랐으면 다음 대화에서 "가까워졌다"를 말한다
                    _gameMonster.bondTalkLevel = levelBefore;
                    if (wasWorry)
                    {
                        _gameMonster.hasWorry = false;
                        _gameMonster.worryTopicId = string.Empty;
                        WorryPrefetch.Forget(_gameMonster.id);
                        TutorialRun.Notify(TutorialSignal.WorryResolved);
                        ReleaseReaction(MonsterFace.Happy, ReactionSeconds);   // 고민 해결: 잠깐 기쁨
                    }
                }

                string message = !applied
                    ? $"{Josa.Wa(_gameMonster.name)}의 대화가 잘 이어지지 않았어요. 다시 말을 걸어 보세요."
                    : _gameMonster.bondLevel > levelBefore
                        ? $"{_gameMonster.name} 유대감 Lv.{_gameMonster.bondLevel} 달성!"
                        : $"{_gameMonster.name} 유대감 EXP +{_gameExp}";
                if (_gameMonster.bondLevel > levelBefore)
                {
                    var up = new BondLevelUp();
                    up.MonsterId = _gameMonster.id;
                    up.MonsterName = _gameMonster.name;
                    up.FromLevel = levelBefore;
                    up.ToLevel = _gameMonster.bondLevel;
                    GameSession.PendingLevelUps.Add(up);   // 생활 화면: 머리 위 '♥ Lv.N ↑'만 (팝업은 여기서 띄운다)

                    var unlocked = StrategyCatalog.UnlockedBetween(levelBefore, _gameMonster.bondLevel, StrategyRules.IsRanged(_gameMonster));
                    var canvas = transform.Find(CanvasName);
                    if (unlocked.Count > 0 && canvas != null)
                        _unlockPopup.Show(canvas, _font, unlocked, _gameMonster.name, RefreshGameUi);
                }

                // 음식 선물: 정상 완료일 때만 음식 1개 소비 · 선호 음식 기록 · 오늘 선물 완료 (준비 대사로 나왔어도 똑같이)
                if (pending.Kind == CommunionKind.Gift)
                    ReleaseReaction(_reactionFace, applied ? ReactionSeconds : 0f);   // 선물 표정을 조금 더 보여 주고 기본으로
                if (pending.Kind == CommunionKind.Gift && !string.IsNullOrEmpty(_giftFoodId))
                {
                    if (applied)
                    {
                        var gift = FoodService.Commit(GameSession.Current, _gameMonster, _giftFoodId);
                        if (gift.Ok)
                        {
                            var food = FoodCatalog.Get(_giftFoodId);
                            message = $"{_gameMonster.name}에게 {(food != null ? food.DisplayName : "음식")} 선물 · 유대감 +{gift.Exp}"
                                + (gift.NewlyDiscovered ? " · 좋아하는 음식 발견!" : string.Empty)
                                + (_gameMonster.bondLevel > levelBefore ? $" · Lv.{_gameMonster.bondLevel} 달성!" : string.Empty);
                            ShowMoodBubble(gift);
                        }
                    }
                    _giftFoodId = null;
                }

                GameSession.PendingStatus = message;   // 운영 기록에는 남기지 않는다 (용사 침입 · 상인 방문만)
            }

            RefreshGameUi();
        }

        void ToggleGameFocus()
        {
            string message;
            if (_gameMonster.focusFire)
                StrategyRules.TrySetDefault(_gameMonster, true, out message);
            else
                StrategyRules.TrySetFocusFire(_gameMonster, true, out message);
            GameSession.PendingStatus = message;
            RefreshGameUi();
        }

        void RefreshGameUi()
        {
            var m = _gameMonster;
            if (m == null)
                return;

            EnsureInfoPanel();

            var state = GameSession.Current;
            var def = GameDefs.GetMonster(m.speciesId);
            var monster = def != null ? def.CreateMonster(m.name) : new Goblin(m.name);
            monster.SetBondLevel(m.bondLevel);
            var weaponDef = GameDefs.GetEquipment(m.weaponId);
            var weapon = weaponDef != null ? weaponDef.CreateWeapon() : null;
            if (weapon != null)
                monster.EquipWeapon(weapon);
            var armorDef = GameDefs.GetEquipment(m.armorId);
            var armor = armorDef != null ? armorDef.CreateArmor() : null;
            if (armor != null)
                monster.EquipArmor(armor);

            ApplySpeciesPortrait(m.speciesId);

            SetText("TimeBar", GameClock.Format(state.clockMinutes));
            SetText("StatPanel/Header", m.name);
            SetRowValue("StatPanel/종족", def != null ? def.DisplayName : m.speciesId);
            SetRowValue("StatPanel/HP", monster.MaxHealth.ToString());
            SetRowValue("StatPanel/공격력", monster.AttackPower.ToString());
            SetRowValue("StatPanel/공격속도", monster.AttackSpeed.ToString("0.##"));
            SetRowValue("StatPanel/이동속도", monster.MoveSpeed.ToString("0.##"));
            int need = BondRules.ExpToNextLevel(m.bondLevel);
            SetText("StatPanel/Bond/BondValue", need > 0 ? $"Lv.{m.bondLevel} EXP {m.bondExp}/{need}" : $"Lv.{m.bondLevel} (최대)");
            SetText("StatPanel/전략/StrategyValue", StrategyRules.Describe(m));

            var fill = FindUi("StatPanel/Bond/Track/Fill");
            if (fill != null)
            {
                var rect = fill.GetComponent<RectTransform>();
                float t = need > 0 ? Mathf.Clamp01(m.bondExp / (float)need) : 1f;
                rect.anchorMax = new Vector2(t, 1f);
            }

            bool worryTalk = _dialogueOpen && m.hasWorry;
            var worryFive = FindUi("WorryFive");
            if (worryFive != null)
            {
                worryFive.gameObject.SetActive(worryTalk);
                SetText("WorryFive", $"{m.name}의 고민");
            }

            var unlock = FindUi("UnlockFocus");
            if (unlock != null)
            {
                bool show = !_dialogueOpen && StrategyRules.FocusFireUnlocked(m);
                unlock.gameObject.SetActive(show);
                SetText("UnlockFocus/Label", m.focusFire ? "점사 끄기" : "점사 켜기");
            }

            var panel = FindUi("Dialogue");
            if (panel != null)
            {
                panel.gameObject.SetActive(_dialogueOpen);
                if (_dialogueOpen && _gameLines != null && _gameLines.Count > 0)
                {
                    int index = Mathf.Clamp(_dialogueIndex, 0, _gameLines.Count - 1);
                    bool last = index >= _gameLines.Count - 1;
                    SetText("Dialogue/Speaker", _gameLines[index].Speaker);
                    SetText("Dialogue/Body", _gameLines[index].Text);
                    SetText("Dialogue/NextLine/Label", _gameLoading ? "생각 중…" : last ? (_gameExp > 0 ? $"유대감 +{_gameExp}" : "닫기") : "다음");
                }
            }

            ApplyGameSkin(m, state);
            ApplyObserve();
        }

        /// <summary>
        /// 본 게임 교감 화면을 interact 아트로 꾸민다: 상단 바(뒤로 · 제목 · 시각), 대사 창, 다음 화살표, 관찰 · 선물 버튼.
        /// 기존 오브젝트(Dialogue · NextLine · Box · Gift)는 그대로 쓰고 모양만 바꾼다. 글자는 Galmuri.
        /// </summary>
        void ApplyGameSkin(MonsterState m, GameState state)
        {
            if (!Application.isPlaying)
                return;

            var canvas = FindUi(null);
            if (canvas == null)
                return;

            if (!_skinned)
            {
                _skinned = true;
                var bold = PackAssets.BoldFont();

                // 상단 바: 화살표(아트) + 제목 + 가운데 시각
                var top = SkinRect("InteractTop", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(2191f, 124f));
                top.localScale = new Vector3(SkinScale, SkinScale, 1f);
                var topImage = top.gameObject.AddComponent<Image>();
                topImage.raycastTarget = false;
                var topSprite = PackAssets.TitleSprite(PackAssets.UiInteractTopBar);
                if (topSprite != null)
                    topImage.sprite = topSprite;
                else
                    topImage.color = new Color(0f, 0f, 0f, 0f);
                _topTitle = SkinText(SkinPlace("Title", top, 119f, 36f, 900f, 88f), _font, 30, TextAnchor.MiddleLeft);
                _topTime = SkinText(SkinPlace("Time", top, 995f, 36f, 1195f, 88f), bold, 28, TextAnchor.MiddleCenter);
                var back = SkinPlace("Back", top, 22f, 24f, 96f, 98f);
                var backHit = back.gameObject.AddComponent<Image>();
                backHit.color = new Color(0f, 0f, 0f, 0f);
                var backButton = back.gameObject.AddComponent<Button>();
                backButton.targetGraphic = backHit;
                backButton.onClick.AddListener(LoadDungeon);

                // 대사 창 (image 32: 위 띠 = 이름, 아래 = 대사)
                var dialogue = FindUi("Dialogue") as RectTransform;
                if (dialogue != null)
                {
                    SkinImage(dialogue, PackAssets.UiInteractDialogue);
                    dialogue.anchorMin = new Vector2(0.5f, 0f);
                    dialogue.anchorMax = new Vector2(0.5f, 0f);
                    dialogue.pivot = new Vector2(0.5f, 0f);
                    dialogue.anchoredPosition = Vector2.zero;
                    dialogue.sizeDelta = new Vector2(660f, 260f);
                    dialogue.localScale = new Vector3(SkinScale, SkinScale, 1f);

                    // 이름 칸 = 위 테두리(~85)와 구분선(114) 사이, 대사 칸 = 구분선 아래
                    SkinChild(dialogue, "Speaker", bold, 20, TextAnchor.MiddleLeft, new Vector2(38f, -86f), new Vector2(560f, 28f), false);
                    SkinChild(dialogue, "Body", _font, 20, TextAnchor.UpperLeft, new Vector2(38f, -134f), new Vector2(540f, 100f), true);
                    FitBodyText(dialogue.Find("Body"));

                    var next = dialogue.Find("NextLine") as RectTransform;
                    if (next != null)
                    {
                        SkinImage(next, PackAssets.UiInteractNext);
                        next.anchorMin = new Vector2(1f, 0f);
                        next.anchorMax = new Vector2(1f, 0f);
                        next.pivot = new Vector2(1f, 0f);
                        next.anchoredPosition = new Vector2(-14f, 10f);
                        next.sizeDelta = new Vector2(55f, 55f);
                        var label = next.Find("Label") as RectTransform;
                        if (label != null)
                        {
                            label.anchorMin = new Vector2(0f, 0.5f);
                            label.anchorMax = new Vector2(0f, 0.5f);
                            label.pivot = new Vector2(1f, 0.5f);
                            label.anchoredPosition = new Vector2(-4f, 0f);
                            label.sizeDelta = new Vector2(320f, 40f);
                            var t = label.GetComponent<Text>();
                            if (t != null)
                            {
                                t.font = _font;
                                t.fontSize = 18;
                                t.color = SkinCream;
                                t.alignment = TextAnchor.MiddleRight;
                            }
                        }
                    }
                }

                // 오른쪽 아래 버튼: 관찰(눈) · 선물
                SkinButton("Box", PackAssets.UiInteractObserve);
                SkinButton("Gift", PackAssets.UiInteractGift);
                EnsureButton("Box", ToggleObserve);
                EnsureButton("Gift", OpenFoodGift);
            }

            // 매번: 제목 · 시각, 옛 상단 요소 숨김, "다음"일 때는 화살표만
            if (_topTitle != null)
            {
                _topTitle.text = m.hasWorry ? $"{m.name}의 고민" : $"{m.name} · 교감";
                RequestGlyphs(_topTitle.text, _topTitle.fontSize);
            }

            if (_topTime != null && state != null)
                _topTime.text = GameClock.Format(state.clockMinutes);

            HideUi("Back");
            HideUi("Extra");
            HideUi("TimeBar");
            HideUi("WorryFive");
            HideUi("UnlockFocus");   // 전략은 정보 창의 드롭다운에서 바꾼다

            // 대사 넘김은 화살표만 (마지막 줄의 "유대감 +N" · "닫기" 글자도 띄우지 않는다)
            var nextLabel = FindUi("Dialogue/NextLine/Label");
            var nextText = nextLabel != null ? nextLabel.GetComponent<Text>() : null;
            if (nextText != null)
                nextText.enabled = false;
        }

        void HideUi(string path)
        {
            var node = FindUi(path);
            if (node != null && node.gameObject.activeSelf)
                node.gameObject.SetActive(false);
        }

        void SkinButton(string path, string spritePath)
        {
            var node = FindUi(path) as RectTransform;
            if (node == null)
                return;
            SkinImage(node, spritePath);
            node.sizeDelta = new Vector2(90f, 90f);
            node.localScale = new Vector3(SkinScale, SkinScale, 1f);
        }

        static void SkinImage(RectTransform node, string spritePath)
        {
            var image = node.GetComponent<Image>();
            if (image == null)
                return;
            var sprite = PackAssets.TitleSprite(spritePath);
            if (sprite == null)
                return;
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            var outline = node.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;
        }

        /// <summary>
        /// 대사 칸: 3줄(20pt)을 넘는 긴 대사는 칸 밖으로 넘치지 않게 글자를 줄인다(최소 14pt).
        /// Best Fit은 세로 넘침이 Truncate일 때만 동작한다.
        /// </summary>
        static void FitBodyText(Transform body)
        {
            var text = body != null ? body.GetComponent<Text>() : null;
            if (text == null)
                return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 20;
        }

        void SkinChild(RectTransform parent, string name, Font font, int size, TextAnchor anchor, Vector2 position, Vector2 sizeDelta, bool wrap)
        {
            var child = parent.Find(name) as RectTransform;
            if (child == null)
                return;
            child.anchorMin = new Vector2(0f, 1f);
            child.anchorMax = new Vector2(0f, 1f);
            child.pivot = new Vector2(0f, 1f);
            child.anchoredPosition = position;
            child.sizeDelta = sizeDelta;
            var text = child.GetComponent<Text>();
            if (text == null)
                return;
            text.font = font != null ? font : _font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.color = SkinCream;
            text.alignment = anchor;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.lineSpacing = 1.2f;
        }

        static RectTransform SkinRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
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

        /// <summary>아트 좌상단 기준 픽셀 (x0,y0)-(x1,y1).</summary>
        static RectTransform SkinPlace(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            return SkinRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, -y0), new Vector2(x1 - x0, y1 - y0));
        }

        Text SkinText(RectTransform rt, Font font, int size, TextAnchor anchor)
        {
            var text = rt.gameObject.AddComponent<Text>();
            text.font = font != null ? font : _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = SkinCream;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        void EnsureInfoPanel()
        {
            if (!Application.isPlaying)
                return;

            if (_infoPanel == null || !_infoPanel.Built)
            {
                var canvas = FindUi(null);
                if (canvas == null)
                    return;

                _infoPanel = new MonsterInfoPanel();
                _infoPanel.Build(canvas, _font, () => _gameMonster, RefreshGameUi);

                // 기존 회색 정보 창 자리에 끼워 넣고 옛 창은 숨긴다
                var old = FindUi("StatPanel");
                if (old != null)
                {
                    _infoPanel.Root.SetSiblingIndex(old.GetSiblingIndex());
                    old.gameObject.SetActive(false);
                }

                return; // Build가 처음 값을 채운다
            }

            _infoPanel.Refresh();
        }

        /// <summary>행(키 | 값)의 오른쪽 값 글자만 바꾼다.</summary>
        void SetRowValue(string rowPath, string value)
        {
            var row = FindUi(rowPath);
            if (row == null)
                return;

            var texts = row.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].alignment == TextAnchor.MiddleRight)
                {
                    texts[i].font = _font;
                    texts[i].text = value;
                    RequestGlyphs(value, texts[i].fontSize);
                    return;
                }
            }
        }

        Transform FindUi(string path)
        {
            var canvas = FindNamedChild(transform, CanvasName);
            if (canvas == null || string.IsNullOrEmpty(path))
                return canvas;

            var current = canvas;
            var parts = path.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                current = FindNamedChild(current, parts[i]);
                if (current == null)
                    return null;
            }

            return current;
        }

        static Transform FindNamedChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == name)
                    return child;
            }

            return null;
        }

        void SetText(string path, string value)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var text = node.GetComponent<Text>();
            if (text == null)
                text = node.GetComponentInChildren<Text>();
            if (text != null)
            {
                if (text.font == null)
                    text.font = _font;
                text.text = value;
                RequestGlyphs(value, text.fontSize);
            }
        }

        static void SetChildName(Transform parent, string rowName, string childName, string expectedText)
        {
            var row = parent.Find(rowName);
            if (row == null)
                return;

            var child = row.Find(expectedText);
            if (child != null)
                child.name = childName;
        }

        static void LoadDungeon()
        {
            if (!Application.isPlaying)
                return;

            // 본 게임은 평소 생활 씬으로, 시연(쇼케이스)은 기존 Dungeon으로 돌아간다
            SceneManager.LoadScene(GameSession.IsGame ? GameSession.LivingScene : GameSession.BattleScene);
        }

        GameObject CreateImage(Transform parent, string objectName, Color color, Sprite sprite)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = Image.Type.Simple;
            return go;
        }

        void CreateFill(Transform parent, string objectName, Color color)
        {
            var go = CreateImage(parent, objectName, color, _squareSprite);
            Stretch(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().raycastTarget = false;
        }

        void CreateLabel(Transform parent, string content, int fontSize, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            Stretch(go.AddComponent<RectTransform>());
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, TextAnchor.MiddleCenter, color);
        }

        void CreateSideLabel(Transform parent, string content, TextAnchor alignment, Vector2 anchoredPosition, Vector2 anchor, string objectName = null)
        {
            var go = new GameObject(objectName ?? content);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = alignment == TextAnchor.MiddleLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(240f, 40f);
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, 22, alignment, TextDark);
        }

        void ConfigureText(Text text, string content, int fontSize, TextAnchor alignment, Color color)
        {
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            RequestGlyphs(content, fontSize);
        }

        void AddOutline(GameObject go)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = LineColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        void ApplyFonts()
        {
            var texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                texts[i].font = _font;
                RequestGlyphs(texts[i].text, texts[i].fontSize);
            }
        }

        void RequestGlyphs(string content, int fontSize)
        {
            if (_font == null || string.IsNullOrEmpty(content))
                return;
            _font.RequestCharactersInTexture(content, Mathf.Max(16, fontSize), FontStyle.Normal);
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static void StretchTop(RectTransform rect, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
        }

        void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FieldColor;
            cam.orthographic = true;
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        void EnsureSprites()
        {
            if (_squareSprite == null)
                _squareSprite = CreateFilledSprite(32, false);
            if (_circleSprite == null)
                _circleSprite = CreateFilledSprite(64, true);
        }

        static Sprite CreateFilledSprite(int size, bool circle)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float radius = size * 0.5f - 0.5f;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool filled = !circle || (x - center.x) * (x - center.x) + (y - center.y) * (y - center.y) <= radius * radius;
                    pixels[y * size + x] = filled ? Color.white : new Color32(0, 0, 0, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            tex.hideFlags = HideFlags.DontSave;
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static Font ResolveFont()
        {
            var font = PackAssets.KoreanFont();
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                font.RequestCharactersInTexture(
                    "고블린종족공격력속도이동유대감전략기본전투점사해금이유없이화가나요마왕갑자기무슨있었어머몰라그냥답답하고짜증그래도괜찮아같이있어줄게다음해결책상의고민ABCDEFGHIJKLMNOPQRSTUVWXYZDayEasyIVLvEXP HP<>0123456789.:+ ",
                    32,
                    FontStyle.Normal);
            }

            return font;
        }
    }
}
