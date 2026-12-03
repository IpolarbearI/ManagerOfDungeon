using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 웨어울프 그림 (ExternalAssets/Werewolf_Berserker_FULL_v1.0, 2026-12-01 풀 버전).
    /// 한 프레임 = 72×72 캔버스, 발바닥 y=60(위에서) · 가운데 x=36, 8방향 × 9프레임, 10fps.
    /// 동작: Idle · Walk(반복) / Bite · Bash(공격) · Hurt(피격) · Death(죽음, 마지막 프레임에서 멈춤).
    /// 프레임마다 자동으로 잘린 스프라이트는 크기가 달라 흔들리므로, 텍스처에서 같은 틀로 다시 만든다.
    /// </summary>
    public static class WerewolfArt
    {
        public const int FrameCount = 9;
        public const float Fps = 10f;
        const int Canvas = 72;
        const int GroundFromTop = 60;
        /// <summary>캐릭터 키(px). 정면 서기 기준 약 28px.</summary>
        public const float BodyPixels = 28f;

        /// <summary>방향 순서: 동쪽부터 반시계 45°씩 (DirIndex와 같은 순서).</summary>
        static readonly string[] Dirs = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        public const int South = 6;

        // 교감 화면 정면 그림: Idle/south 9프레임을 모두 담는 틀(왼쪽 아래 기준 x21 y10, 32×30)
        static readonly Rect PortraitRect = new Rect(21f, 10f, 32f, 30f);

        /// <summary>동작 종류 (폴더 이름과 같은 순서).</summary>
        public enum Anim { Idle, Walk, Bite, Bash, Hurt, Death }
        static readonly string[] AnimFolders = { "Idle", "Walk", "Bite", "Bash", "Hurt", "Death" };

        static readonly Sprite[][][] _sets = new Sprite[AnimFolders.Length][][];
        static readonly bool[] _setTried = new bool[AnimFolders.Length];
        static Sprite[][] _idle;
        static Sprite[][] _walk;
        static Sprite[] _portrait;
        static bool _tried;
        static bool _portraitTried;

        public static bool Available
        {
            get
            {
                Ensure();
                return _idle != null;
            }
        }

        /// <summary>바라보는 방향 → 8방향 번호 (0 = 동, 2 = 북, 4 = 서, 6 = 남).</summary>
        public static int DirIndex(Vector3 facing)
        {
            if (facing.sqrMagnitude < 0.0001f)
                return South;
            float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            int index = Mathf.RoundToInt(angle / 45f);
            return ((index % 8) + 8) % 8;
        }

        /// <summary>그 동작의 그림이 있는가 (풀 버전이 아니면 공격 · 피격 · 죽음이 없을 수 있다).</summary>
        public static bool Has(Anim anim) => Set(anim) != null;

        /// <summary>동작 · 방향 · 프레임(0~8). 반복하지 않는 동작은 호출하는 쪽이 프레임을 끝에서 멈춘다.</summary>
        public static Sprite Frame(Anim anim, int dir, int frame)
        {
            var set = Set(anim);
            if (set == null)
                return null;
            var frames = set[Mathf.Clamp(dir, 0, Dirs.Length - 1)];
            if (frames == null || frames.Length == 0)
                return null;
            var sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
            return sprite != null ? sprite : frames[0];
        }

        static Sprite[][] Set(Anim anim)
        {
            Ensure();
            if (anim == Anim.Idle) return _idle;
            if (anim == Anim.Walk) return _walk;
            int i = (int)anim;
            if (!_setTried[i])
            {
                _setTried[i] = true;
                _sets[i] = LoadSet(AnimFolders[i]);
            }
            return _sets[i];
        }

        public static Sprite Frame(bool walking, int dir, int frame)
        {
            Ensure();
            var set = walking ? _walk : _idle;
            if (set == null)
                return null;
            var frames = set[Mathf.Clamp(dir, 0, Dirs.Length - 1)];
            if (frames == null || frames.Length == 0)
                return null;
            var sprite = frames[((frame % frames.Length) + frames.Length) % frames.Length];
            return sprite != null ? sprite : frames[0];
        }

        /// <summary>교감 화면용 정면 숨쉬기 9프레임 (그림자 없음, 캐릭터만 잘라 냄).</summary>
        public static Sprite[] PortraitFrames()
        {
            if (_portraitTried)
                return _portrait;
            _portraitTried = true;

            var list = new Sprite[FrameCount];
            int found = 0;
            for (int i = 0; i < FrameCount; i++)
            {
                var tex = Load($"Idle/south/frame_{i:00}.png");
                if (tex == null)
                    continue;
                var sprite = Sprite.Create(tex, PortraitRect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sprite.name = "werewolf_portrait_" + i;
                sprite.hideFlags = HideFlags.DontSave;
                list[i] = sprite;
                found++;
            }

            if (found == 0)
                return null;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null)
                    list[i] = list[0] != null ? list[0] : FirstNonNull(list);
            }

            _portrait = list;
            return _portrait;
        }

        static Sprite FirstNonNull(Sprite[] list)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null)
                    return list[i];
            }
            return null;
        }

        static void Ensure()
        {
            if (_tried)
                return;
            _tried = true;
            _idle = LoadSet("Idle");
            _walk = LoadSet("Walk");
            if (_walk == null)
                _walk = _idle;
        }

        /// <summary>그림자 포함판(WithShadow)을 먼저, 없으면 그림자 없는 판.</summary>
        static Sprite[][] LoadSet(string state)
        {
            var set = new Sprite[Dirs.Length][];
            int found = 0;
            var pivot = new Vector2(Canvas * 0.5f / Canvas, (Canvas - GroundFromTop) / (float)Canvas);   // 발바닥 = 위치
            for (int d = 0; d < Dirs.Length; d++)
            {
                var frames = new Sprite[FrameCount];
                for (int i = 0; i < FrameCount; i++)
                {
                    string file = $"{state}/{Dirs[d]}/frame_{i:00}.png";
                    var tex = Load("WithShadow/" + file);
                    if (tex == null)
                        tex = Load(file);
                    if (tex == null)
                        continue;
                    var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, 100f, 0, SpriteMeshType.Tight);
                    sprite.name = $"werewolf_{state}_{Dirs[d]}_{i}";
                    sprite.hideFlags = HideFlags.DontSave;
                    frames[i] = sprite;
                    found++;
                }

                set[d] = frames;
            }

            if (found == 0)
                return null;

            // 빠진 방향은 가장 가까운 방향(없으면 남쪽)으로 채운다
            for (int d = 0; d < set.Length; d++)
            {
                if (FirstNonNull(set[d]) != null)
                {
                    for (int i = 0; i < set[d].Length; i++)
                        if (set[d][i] == null) set[d][i] = FirstNonNull(set[d]);
                    continue;
                }
                set[d] = FirstNonNull(set[South]) != null ? set[South] : FindAny(set);
            }

            return set;
        }

        static Sprite[] FindAny(Sprite[][] set)
        {
            for (int d = 0; d < set.Length; d++)
            {
                if (set[d] != null && FirstNonNull(set[d]) != null)
                    return set[d];
            }
            return set[0];
        }

        static Texture2D Load(string relative)
        {
            var tex = PackAssets.LoadTexture(PackAssets.WerewolfArtFolder + "/" + relative);
            if (tex != null)
                tex.filterMode = FilterMode.Point;   // 픽셀 그림이 번지지 않게
            return tex;
        }
    }
}
