using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>상단 바에 그릴 값.</summary>
    public struct DungeonHudInfo
    {
        public int Day;
        public string Clock;
        public int Sol;
        public int Asset;
        public int Coins;
        public int CoinSlots;
        public string Room;
    }

    /// <summary>하단 유닛 카드에 그릴 값. null이면 카드를 숨긴다.</summary>
    public sealed class UnitCardView
    {
        public string Title = string.Empty;
        public bool ShowHp = true;
        public float Hp;
        public float MaxHp = 1f;
        public string PrimaryLabel = string.Empty;
        public bool PrimaryInteractable;
        public Sprite SlotSprite;
        public bool SlotFilled;
        public bool SlotInteractable;
        public bool ShowBond = true;
        public string Action = string.Empty;
        /// <summary>설계 씬: 몬스터를 다른 방으로 보내는 ◀ 방 N ▶ (방이 둘 이상일 때)</summary>
        public bool ShowRoom;
        public string RoomLabel = string.Empty;
        public bool RoomPrevEnabled;
        public bool RoomNextEnabled;
    }

    /// <summary>
    /// 던전 화면(DungeonRoomScreen)을 움직이는 쪽. 화면 구성은 하나이고,
    /// A1 쇼케이스(AlphaDemoDirector)와 A2 본 게임(GameDirector)이 각각 이 인터페이스를 구현한다.
    /// </summary>
    public interface IDungeonScreenHost
    {
        CombatDirector Combat { get; }
        void Bind(DungeonRoomScreen screen, CombatDirector combat);

        bool InBattle { get; }
        string Hint();
        string Status { get; }
        void SetStatus(string status);

        // 상단 바
        DungeonHudInfo HudInfo { get; }
        bool WorryPending { get; }
        /// <summary>상단 편지 아이콘: 편지함(이벤트 목록). 상인은 여기서 만난다.</summary>
        void OnAlertButton();
        void OnReportButton();
        void OnMenuButton();

        // 설계 메뉴
        bool CanOpenTrapPalette(out string reason);
        void BeginSpikePlacement();
        /// <summary>함정·지형 설치 시작 (Beta). 시연은 가시 바닥만.</summary>
        void BeginTrapPlacement(string trapId);
        void CancelSpikePlacement();
        /// <summary>함정 팔레트 '일괄 제거': 지금 보는 방의 함정(지형 제외)을 확인 후 모두 철거.</summary>
        void OnRemoveAllTraps();
        void ClearSelection();

        // 설계 씬 (일상 · 설계 분리)
        /// <summary>true면 '설계' 버튼이 메뉴를 펼치지 않고 OnDesignButton을 부른다(본 게임 생활 씬 → 설계 씬).</summary>
        bool DesignInSeparateScene { get; }
        /// <summary>지금 설계 씬인가. 설계 메뉴가 항상 펼쳐지고 '배치' 버튼이 보인다.</summary>
        bool InDesignScene { get; }
        void OnDesignButton();
        /// <summary>설계 씬의 '이전': 생활 씬으로 돌아간다(저장하지 않은 배치는 취소).</summary>
        void OnDesignExit();
        /// <summary>배치 모드인가 (몬스터를 끌어서 전투 시작 위치에 놓는 중).</summary>
        bool PlacingMonsters { get; }
        /// <summary>'배치' → 배치 모드 시작, '배치 완료' → 위치 저장.</summary>
        void OnPlaceButton();

        // 유닛 카드
        UnitCardView Card { get; }
        void OnCardPrimary();
        void OnCardSlot();
        void OnCardBond();

        // 하단 바
        bool StartBattleVisible { get; }
        bool StartBattleInteractable { get; }
        bool TryStartBattle();
    }
}
