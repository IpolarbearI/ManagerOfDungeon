using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 사운드 설정(전체 · 배경 · 효과음). PlayerPrefs에 저장되며 0~1 범위.
    /// 전체 음량은 AudioListener.volume, 배경 음량은 GameMusic에 바로 반영된다.
    /// 효과음은 아직 SFX가 없어서 값만 저장한다(SFX 추가 시 Sfx 값을 곱해 쓰면 된다).
    /// </summary>
    public static class AudioPrefs
    {
        public const float Default = 0.6f;

        const string MasterKey = "audio.master";
        const string MusicKey = "audio.music";
        const string SfxKey = "audio.sfx";

        public static float Master
        {
            get => PlayerPrefs.GetFloat(MasterKey, Default);
            set { PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value)); Apply(); }
        }

        public static float Music
        {
            get => PlayerPrefs.GetFloat(MusicKey, Default);
            set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); Apply(); }
        }

        public static float Sfx
        {
            get => PlayerPrefs.GetFloat(SfxKey, Default);
            set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); Apply(); }
        }

        public static void ResetAll()
        {
            PlayerPrefs.SetFloat(MasterKey, Default);
            PlayerPrefs.SetFloat(MusicKey, Default);
            PlayerPrefs.SetFloat(SfxKey, Default);
            Apply();
        }

        /// <summary>세 음량을 한 번에 바꾼다. 0보다 작은 값은 기본값(0.6).</summary>
        public static void SetAll(float master, float music, float sfx)
        {
            PlayerPrefs.SetFloat(MasterKey, master < 0f ? Default : Mathf.Clamp01(master));
            PlayerPrefs.SetFloat(MusicKey, music < 0f ? Default : Mathf.Clamp01(music));
            PlayerPrefs.SetFloat(SfxKey, sfx < 0f ? Default : Mathf.Clamp01(sfx));
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            AudioListener.volume = Master;
            GameMusic.ApplyVolume();
        }
    }
}
