namespace ManagerOfDungeon
{
    /// <summary>
    /// 공용 팝업(GameHud · 일시정지 창)이 부르는 게임 흐름 기능.
    /// 전투 씬(GameDirector)과 생활 씬(LivingDirector)이 각각 구현한다.
    /// </summary>
    public interface IGameFlowHost
    {
        GameState State { get; }
        string Status { get; }

        void TogglePause();
        void SaveManual();
        void LoadManual();

        /// <summary>이 판의 저장 슬롯(1~3). 자동저장도 여기에 쓴다.</summary>
        int ActiveSlot { get; }
        bool CanSave { get; }
        void SaveToSlot(int slot);
        void LoadFromSlot(int slot);
        void ReturnToMenu();

        void ConfirmResult();
        void ChooseReturnToDemonRealm();
        void ChooseStay();
    }
}
