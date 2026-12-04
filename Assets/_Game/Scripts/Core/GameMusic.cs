using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 배경 음악 (씬이 바뀌어도 살아 있는 오브젝트 하나).
    /// 곡마다 AudioSource를 따로 둔다 (2026-12-04):
    /// - 일상(dungeon) 곡은 다른 곡으로 바뀌거나 멈출 때 '일시정지'만 한다 → 전투 · 교감에서 돌아오면 멈췄던 자리부터 이어서 나온다.
    /// - 전투(battle) 곡은 매번 처음부터.
    /// 같은 곡을 다시 틀라고 해도(씬 이동마다 호출) 이미 나오고 있으면 아무것도 하지 않는다.
    /// </summary>
    public sealed class GameMusic : MonoBehaviour
    {
        const string DungeonTrack = "dungeon";
        const string BattleTrack = "battle";

        static GameMusic _instance;

        readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
        string _track = string.Empty;

        public static void PlayDungeon()
        {
            Ensure().Play(DungeonTrack, PackAssets.DungeonBgm());
        }

        public static void PlayBattle()
        {
            Ensure().Play(BattleTrack, PackAssets.BattleBgm());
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
                    pair.Value.Pause();
                else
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
                // 처음 틀거나 곡 파일이 바뀌었다: 처음부터
                source.clip = clip;
                source.time = 0f;
                source.Play();
                return;
            }

            if (source.isPlaying)
                return;

            if (Resumable(track) && source.time > 0f)
                source.UnPause();   // 멈췄던 자리부터
            else
                source.Play();
        }
    }
}
