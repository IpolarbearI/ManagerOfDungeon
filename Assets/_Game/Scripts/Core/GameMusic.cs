using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 배경 음악 (씬이 바뀌어도 살아 있는 오브젝트 하나).
    /// 곡마다 AudioSource를 따로 둔다 (2026-12-04):
    /// - 일상(dungeon) 곡은 다른 곡으로 바뀌거나 멈출 때 멈춘 자리(샘플 위치)를 기억한다 → 전투 · 교감 · 미니게임에서 돌아오면 그 자리부터 이어서 나온다.
    /// - 전투(battle) · 미니게임(minigame) 곡은 매번 처음부터.
    /// 곡 파일: Audio/Music/MainTheme.mp3(메인 = 생활 · 설계) · Battle.mp3 · MiniGame.mp3 (PackAssets)
    /// 같은 곡을 다시 틀라고 해도(씬 이동마다 호출) 이미 나오고 있으면 아무것도 하지 않는다.
    /// </summary>
    public sealed class GameMusic : MonoBehaviour
    {
        const string DungeonTrack = "dungeon";
        const string BattleTrack = "battle";
        const string MinigameTrack = "minigame";

        static GameMusic _instance;

        readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
        /// <summary>이어 듣는 곡이 멈춘 자리 (샘플 위치). 씬이 바뀌면서 AudioSource 위치가 0으로 돌아가도 여기서 되살린다.</summary>
        static readonly Dictionary<string, int> _resumeSamples = new Dictionary<string, int>();   // static: 음악 오브젝트가 다시 만들어져도 남는다
        string _track = string.Empty;

        public static void PlayDungeon()
        {
            Ensure().Play(DungeonTrack, PackAssets.DungeonBgm());
        }

        public static void PlayBattle()
        {
            Ensure().Play(BattleTrack, PackAssets.BattleBgm());
        }

        /// <summary>미니게임(선택 화면 · 코인 발굴) 곡. 매번 처음부터, 끝나면 PlayDungeon으로 메인 곡을 이어서.</summary>
        public static void PlayMinigame()
        {
            Ensure().Play(MinigameTrack, PackAssets.MinigameBgm());
        }

        /// <summary>음악을 멈춘다(교감 화면 등). 일상 곡은 일시정지라 나중에 이어서 나온다.</summary>
        public static void Stop()
        {
            if (_instance == null)
                return;

            _instance.Setup();
            _instance.HoldAllExcept(null);
            _instance._track = string.Empty;
        }

        static GameMusic Ensure()
        {
            if (_instance != null)
                return _instance;

            var existing = FindAnyObjectByType<GameMusic>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject("GameMusic");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameMusic>();
            _instance.Setup();
            return _instance;
        }

        void Setup()
        {
            AudioListener.volume = AudioPrefs.Master;
        }

        /// <summary>곡별 AudioSource (없으면 만든다).</summary>
        AudioSource Source(string track)
        {
            if (_sources.TryGetValue(track, out var source) && source != null)
                return source;

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = AudioPrefs.Music;
            _sources[track] = source;
            return source;
        }

        /// <summary>이어 듣는 곡인가 (멈출 때 처음으로 되돌리지 않는다).</summary>
        static bool Resumable(string track) => track == DungeonTrack;

        /// <summary>keep 말고 다른 곡은 모두 멈춘다: 이어 듣는 곡은 일시정지, 나머지는 정지.</summary>
        void HoldAllExcept(string keep)
        {
            foreach (var pair in _sources)
            {
                if (pair.Key == keep || pair.Value == null || !pair.Value.isPlaying)
                    continue;
                if (Resumable(pair.Key))
                    _resumeSamples[pair.Key] = pair.Value.timeSamples;   // 멈춘 자리를 직접 기억해 둔다
                pair.Value.Stop();
            }
        }

        /// <summary>AudioPrefs의 배경 음량을 재생 중인 음악에 반영.</summary>
        public static void ApplyVolume()
        {
            if (_instance == null)
                return;
            foreach (var source in _instance._sources.Values)
            {
                if (source != null)
                    source.volume = AudioPrefs.Music;
            }
        }

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            Setup();
        }

        void OnDestroy()
        {
            // 혹시 음악 오브젝트가 사라져도 일상 곡 자리는 남겨 둔다
            foreach (var pair in _sources)
            {
                if (pair.Value != null && pair.Value.isPlaying && Resumable(pair.Key))
                    _resumeSamples[pair.Key] = pair.Value.timeSamples;
            }
            if (_instance == this)
                _instance = null;
        }

        void Play(string track, AudioClip clip)
        {
            Setup();
            if (clip == null)
                return;

            var source = Source(track);
            if (_track == track && source.isPlaying && source.clip == clip)
                return;

            HoldAllExcept(track);
            _track = track;
            source.volume = AudioPrefs.Music;

            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();

            if (source.clip != clip)
            {
                // 처음 틀거나(또는 씬 이동 중 곡을 다시 읽어 와) 클립이 바뀌었다
                source.Stop();
                source.clip = clip;
            }
            else if (source.isPlaying)
            {
                return;
            }

            // 이어 듣는 곡: 기억해 둔 자리부터 (교감 화면 · 전투 · 미니게임에서 돌아올 때)
            if (Resumable(track) && _resumeSamples.TryGetValue(track, out int samples) && samples > 0 && samples < clip.samples)
            {
                source.timeSamples = samples;
                source.Play();
                source.timeSamples = samples;   // 오디오 데이터를 다시 읽는 중이어도 자리가 맞도록 한 번 더
                return;
            }

            source.time = 0f;
            source.Play();
        }
    }
}
