using System.IO;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>저장 슬롯 하나의 미리보기 (17.2 SaveMetadata).</summary>
    public sealed class SaveSlotInfo
    {
        public int Slot;
        public bool Exists;
        /// <summary>파일은 있지만 읽을 수 없거나 Beta 형식이 아님.</summary>
        public bool Broken;
        public int Day;
        public string Clock = string.Empty;
        public int Coins;
        public int Sol;
        public int Monsters;
        public bool Endless;
        public bool GameOver;
        public string SavedAt = string.Empty;
        public string GameVersion = string.Empty;
    }

    /// <summary>
    /// Beta 저장 (17장 + Beta 결정 2026-11-27).
    /// - 슬롯 1~3. 새 게임이 고른 슬롯을 그 판이 계속 쓰고, 매일 06:00 자동저장도 같은 슬롯에 쓴다.
    /// - 파일: Application.persistentDataPath/beta_slot_N.json (+ 직전 정상본 .bak)
    /// - A2 세이브(slot_0/slot_1.json, saveVersion 1)는 별개의 게임으로 보고 읽지 않는다.
    /// - 쓰기는 .tmp → 기존 파일을 .bak으로 → .tmp를 본 파일로. 도중에 실패해도 이전 정상본이 남는다.
    /// </summary>
    public static class SaveService
    {
        public const int FirstSlot = 1;
        public const int SlotCount = 3;
        const string FilePrefix = "beta_slot_";

        public static string PathFor(int slot)
        {
            return Path.Combine(Application.persistentDataPath, FilePrefix + slot + ".json");
        }

        static string BackupPathFor(int slot)
        {
            return PathFor(slot) + ".bak";
        }

        public static bool IsValidSlot(int slot)
        {
            return slot >= FirstSlot && slot < FirstSlot + SlotCount;
        }

        public static bool Exists(int slot)
        {
            return IsValidSlot(slot) && File.Exists(PathFor(slot));
        }

        public static bool HasAnySave()
        {
            for (int i = FirstSlot; i < FirstSlot + SlotCount; i++)
            {
                if (Exists(i))
                    return true;
            }

            return false;
        }

        public static bool Save(GameState state, int slot)
        {
            if (state == null || !IsValidSlot(slot))
                return false;
            if (GameSession.TestMode || GameSession.Tutorial)
                return false;   // 던전 테스트 · 튜토리얼 판은 저장하지 않는다 (진짜 슬롯을 덮어쓰지 않게)

            try
            {
                state.saveVersion = GameState.CurrentSaveVersion;
                state.schema = GameState.BetaSchema;
                state.gameVersion = BalanceConfig.GameVersion;
                state.slotId = slot;
                state.savedAtUtc = System.DateTime.UtcNow.ToString("o");
                // 사운드 설정도 이 저장 데이터에 함께 남긴다
                state.soundMaster = AudioPrefs.Master;
                state.soundMusic = AudioPrefs.Music;
                state.soundSfx = AudioPrefs.Sfx;

                string json = JsonUtility.ToJson(state, true);
                string path = PathFor(slot);
                string temp = path + ".tmp";
                string backup = BackupPathFor(slot);
                File.WriteAllText(temp, json);
                if (File.Exists(path))
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    File.Move(path, backup);
                }

                File.Move(temp, path);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Save] 저장 실패: " + e.Message);
                return false;
            }
        }

        /// <summary>슬롯을 불러온다. 본 파일이 깨졌으면 .bak을 시도한다. Beta 형식이 아니면 null.</summary>
        public static GameState Load(int slot)
        {
            if (!IsValidSlot(slot))
                return null;

            var state = Read(PathFor(slot));
            if (state == null)
                state = Read(BackupPathFor(slot));
            if (state == null)
                return null;

            state.slotId = slot;
            return Repair(state);
        }

        /// <summary>메뉴에 보여 줄 슬롯 요약. 파일 전체를 읽지만 상태를 바꾸지 않는다.</summary>
        public static SaveSlotInfo Peek(int slot)
        {
            var info = new SaveSlotInfo();
            info.Slot = slot;
            info.Exists = Exists(slot);
            if (!info.Exists)
                return info;

            var state = Read(PathFor(slot)) ?? Read(BackupPathFor(slot));
            if (state == null)
            {
                info.Broken = true;
                return info;
            }

            info.Day = state.day;
            info.Clock = GameClock.Format(state.clockMinutes);
            info.Coins = state.coins;
            info.Sol = state.sol;
            info.Monsters = state.monsters != null ? state.monsters.Count : 0;
            info.Endless = state.endless;
            info.GameOver = state.gameOver;
            info.GameVersion = state.gameVersion ?? string.Empty;
            if (System.DateTime.TryParse(state.savedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var when))
                info.SavedAt = when.ToLocalTime().ToString("MM/dd HH:mm");
            return info;
        }

        /// <summary>가장 최근에 쓴 슬롯 번호(이어하기). 없으면 0.</summary>
        public static int LatestSlot()
        {
            int best = 0;
            System.DateTime bestTime = System.DateTime.MinValue;
            for (int i = FirstSlot; i < FirstSlot + SlotCount; i++)
            {
                if (!Exists(i))
                    continue;
                var time = File.GetLastWriteTimeUtc(PathFor(i));
                if (time > bestTime)
                {
                    bestTime = time;
                    best = i;
                }
            }

            return best;
        }

        public static GameState LoadLatest()
        {
            int slot = LatestSlot();
            return slot > 0 ? Load(slot) : null;
        }

        public static void Delete(int slot)
        {
            if (!IsValidSlot(slot))
                return;
            if (File.Exists(PathFor(slot)))
                File.Delete(PathFor(slot));
            if (File.Exists(BackupPathFor(slot)))
                File.Delete(BackupPathFor(slot));
        }

        static GameState Read(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                var state = JsonUtility.FromJson<GameState>(File.ReadAllText(path));
                if (state == null)
                    return null;
                // A2 세이브(또는 다른 형식)는 받지 않는다
                if (state.saveVersion < GameState.CurrentSaveVersion || state.schema != GameState.BetaSchema)
                {
                    Debug.LogWarning("[Save] Beta 형식이 아닌 저장 파일은 불러오지 않습니다: " + path);
                    return null;
                }

                return state;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Save] 불러오기 실패: " + e.Message);
                return null;
            }
        }

        /// <summary>빠진 필드 보정(같은 Beta 스키마 안에서만). 스키마가 오르면 여기서 변환한다.</summary>
        static GameState Repair(GameState state)
        {
            if (state.rng == null)
                state.rng = new GameRng(System.Environment.TickCount);
            if (state.invasion == null)
                state.invasion = new InvasionState();
            if (state.invasion.party == null)
                state.invasion.party = new HeroPartyState();
            if (state.merchant == null)
                state.merchant = new MerchantState();
            if (state.merchant.stock == null)
                state.merchant.stock = new System.Collections.Generic.List<MerchantSlot>();
            // 2026-12-04: 음식 보유 · 몬스터 선호 음식 (예전 저장엔 없음)
            FoodService.Repair(state);
            MinigameService.Repair(state);
            FarmingService.Repair(state);
            OpsLog.Repair(state);

            // 2026-12-03: 근거리 · 원거리를 종족으로 정한다. 예전 저장에서 원거리 무기를 든 고블린은 원거리 고블린으로 옮긴다.
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m == null || m.speciesId != GameDefs.Goblin)
                    continue;
                var weapon = GameDefs.GetEquipment(m.weaponId);
                if (weapon != null && weapon.Ranged)
                    m.speciesId = GameDefs.GoblinRanged;
            }

            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (trap.originalPrice > 0)
                    continue;
                var def = GameDefs.GetTrap(trap.trapId);
                trap.originalPrice = def != null ? def.BuyPrice : 0;
                trap.lastPaidAmount = trap.originalPrice;
            }

            return state;
        }
    }
}
