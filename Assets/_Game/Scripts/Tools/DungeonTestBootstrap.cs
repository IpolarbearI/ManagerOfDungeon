using UnityEngine;
using UnityEngine.SceneManagement;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 던전 테스트 씬 (Scenes/Test/DungeonTest): Play를 누르면 테스트 판을 만들고 생활(Living) 씬으로 넘어간다.
    /// 본 게임과 같은 흐름(생활 · 설계 · 교감 · 상인 · 침입 · 전투)을 그대로 쓰되
    ///  - 솔 무한 (GameSession.TestSol 아래로 내려가면 다시 채움)
    ///  - 코인(목숨) 무한: 방어에 실패해도 코인이 줄지 않고 게임 오버가 없다
    ///  - 저장하지 않는다: 자동저장 · 수동저장 모두 꺼짐 (진짜 저장 슬롯을 건드리지 않음)
    ///  - 상인이 매일 온다 (merchantEveryDay)
    ///  - (2026-12-09) 지금 게임의 4종족(고블린 · 원거리 고블린 · 오크 · 웨어울프)을 모두 데리고 시작할 수 있고,
    ///    시작 유대감 레벨을 정할 수 있다 (전략 해금 · 유대감 단계별 대사 확인용)
    ///  - 플레이 중 F2(또는 오른쪽 아래 '테스트'): 몬스터 유대감 조정 · 일상/고민 대화 장면 바로 보기 (DungeonTestPanel)
    /// Living · Design · Dungeon · Monster 씬이 Build Settings에 들어 있어야 한다.
    /// </summary>
    public sealed class DungeonTestBootstrap : MonoBehaviour
    {
        [Tooltip("0이면 매번 다른 판")]
        [SerializeField] int seed;
        [Tooltip("상인이 매일 찾아온다 (10:00~18:00 사이)")]
        [SerializeField] bool merchantEveryDay = true;
        [Tooltip("고블린 · 원거리 고블린(고목 활) · 오크 · 웨어울프를 한 마리씩 갖춰서 시작")]
        [SerializeField] bool allSpecies = true;
        [Tooltip("모든 몬스터의 시작 유대감 레벨 (1~10 권장). 지난 대화 레벨도 같게 맞춰서 '레벨업 후 첫 대화'는 생기지 않는다")]
        [SerializeField] int startBondLevel = 1;

        void Start()
        {
            int s = seed != 0 ? seed : System.Environment.TickCount;
            GameSession.StartTestGame(s, merchantEveryDay);
            PrepareRoster(GameSession.Current);
            DungeonTestPanel.Ensure();   // F2: 유대감 조정 · 대화 장면 보기 (2026-12-09)
            GameSession.PendingStatus = "던전 테스트 · 솔 무한 · 코인 무한 · 저장 안 됨";
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.LivingScene);
        }

        static readonly string[] Species = { GameDefs.Goblin, GameDefs.GoblinRanged, GameDefs.Orc, GameDefs.Werewolf };
        // 기본 방 오른쪽에서 겹치지 않는 자리 (시작 몬스터 자리 0.78,0.5 / 0.70,0.66 / 0.70,0.28 피함)
        static readonly Vector2[] Spots = { new Vector2(0.86f, 0.40f), new Vector2(0.86f, 0.62f), new Vector2(0.62f, 0.50f), new Vector2(0.80f, 0.80f) };

        void PrepareRoster(GameState state)
        {
            if (state == null)
                return;

            if (allSpecies)
            {
                int spot = 0;
                for (int i = 0; i < Species.Length; i++)
                {
                    if (HasSpecies(state, Species[i]))
                        continue;
                    var def = GameDefs.GetMonster(Species[i]);
                    var m = new MonsterState();
                    m.id = state.NewId("mon");
                    m.speciesId = Species[i];
                    m.name = (def != null ? def.DisplayName : Species[i]) + " A";
                    // 원거리 고블린은 상인에게서 데려올 때처럼 고목 활을 끼고 온다
                    m.weaponId = Species[i] == GameDefs.GoblinRanged ? GameDefs.OldWoodBow : string.Empty;
                    m.armorId = string.Empty;
                    var at = Spots[Mathf.Min(spot++, Spots.Length - 1)];
                    m.posX = at.x;
                    m.posY = at.y;
                    state.monsters.Add(m);
                }
            }

            int level = Mathf.Clamp(startBondLevel, BondRules.MinLevel, BondRules.MaxLevel);
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                m.bondLevel = level;
                m.bondExp = 0;
                m.bondTalkLevel = level;
                StrategyRules.EnsureDefaults(m);
            }
        }

        static bool HasSpecies(GameState state, string speciesId)
        {
            for (int i = 0; i < state.monsters.Count; i++)
            {
                if (state.monsters[i] != null && state.monsters[i].speciesId == speciesId)
                    return true;
            }
            return false;
        }
    }
}
