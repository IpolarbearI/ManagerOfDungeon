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
    /// Living · Design · Dungeon · Monster 씬이 Build Settings에 들어 있어야 한다.
    /// </summary>
    public sealed class DungeonTestBootstrap : MonoBehaviour
    {
        [Tooltip("0이면 매번 다른 판")]
        [SerializeField] int seed;
        [Tooltip("상인이 매일 찾아온다 (10:00~18:00 사이)")]
        [SerializeField] bool merchantEveryDay = true;

        void Start()
        {
            int s = seed != 0 ? seed : System.Environment.TickCount;
            GameSession.StartTestGame(s, merchantEveryDay);
            GameSession.PendingStatus = "던전 테스트 · 솔 무한 · 코인 무한 · 저장 안 됨";
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.LivingScene);
        }
    }
}
