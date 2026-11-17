using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 하루가 시작될 때 잠깐 띄우는 "DAY N · 새로운 하루가 시작되었습니다." 화면 (InternalAssets/NewDay).
    /// "DAY" 글자는 아트에서 잘라 쓰고, 숫자는 아트와 같은 7×11 픽셀 글꼴로 코드가 그린다.
    /// </summary>
    public sealed class NewDayOverlay
    {
        // 2191 폭 디자인을 1920 화면에 맞춘 배율(다른 결과 화면과 동일)
        const float Scale = 1920f / 2191f;

        const float FadeIn = 0.35f;
        const float Hold = 1.8f;
        const float FadeOut = 0.45f;

        // 카드 아트(284×291) 안에서 "DAY 4"가 있던 자리
        const float CardWidth = 284f;
        const float CardHeight = 291f;
        const float TextTop = 164f;
        const float LabelWidth = 141f;      // "DAY"
        const float LabelHeight = 65f;
        const float LabelToNumber = 35f;    // "DAY"와 숫자 사이
        const float Unit = 41f / 7f;        // 픽셀 글꼴 한 칸 크기

        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);

        // 7×11 픽셀 숫자 (4는 아트 원본을 그대로 옮김, 나머지는 같은 굵기 2칸으로 맞춤)
        static readonly string[][] Digits =
        {
            new[] { ".#####.", "#######", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "#######", ".#####." },
            new[] { "...##..", "..###..", ".####..", "...##..", "...##..", "...##..", "...##..", "...##..", "...##..", ".######", ".######" },
            new[] { ".#####.", "#######", "##...##", ".....##", "....###", "..####.", ".###...", "###....", "##.....", "#######", "#######" },
            new[] { "######.", "#######", ".....##", ".....##", "..#####", "..#####", ".....##", ".....##", ".....##", "#######", "######." },
            new[] { "...###.", "..####.", "..####.", ".##.##.", ".##.##.", "##..##.", "##..##.", "#######", "#######", "....##.", "....##." },
            new[] { "#######", "#######", "##.....", "##.....", "######.", "#######", ".....##", ".....##", "##...##", "#######", ".#####." },
            new[] { ".#####.", "#######", "##.....", "##.....", "######.", "#######", "##...##", "##...##", "##...##", "#######", ".#####." },
            new[] { "#######", "#######", ".....##", "....##.", "....##.", "...##..", "...##..", "..##...", "..##...", "..##...", "..##..." },
            new[] { ".#####.", "#######", "##...##", "##...##", ".#####.", "#######", "##...##", "##...##", "##...##", "#######", ".#####." },
            new[] { ".#####.", "#######", "##...##", "##...##", "##...##", "#######", ".######", ".....##", ".....##", "#######", ".#####." },
        };

        GameObject _root;
        CanvasGroup _group;
        RectTransform _card;
        RectTransform _label;
        Image _number;
        Texture2D _numberTexture;
        bool _skip;

        public bool IsShowing => _root != null && _root.activeSelf;

        public void Build(Transform canvasRoot)
        {
            var root = Rect("NewDay", canvasRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var back = root.gameObject.AddComponent<Image>();
            back.color = Color.black;
            var skip = root.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.targetGraphic = back;
            skip.onClick.AddListener(() => _skip = true);
            _group = root.gameObject.AddComponent<CanvasGroup>();

            // 배경(가장자리가 찢어진 형태라 검은 바탕 위에)
            var bg = Rect("Background", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1738f, 1158f) * Scale);
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.raycastTarget = false;
            bgImage.preserveAspect = true;
            SetSprite(bgImage, PackAssets.UiNewDayBackground);

            // 카드(모래시계 · DAY N · 안내 문구). 아트 픽셀 좌표 그대로 쓰고 통째로 축소.
            _card = Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, CardHeight));
            _card.localScale = Vector3.one * Scale;
            var cardImage = _card.gameObject.AddComponent<Image>();
            cardImage.raycastTarget = false;
            SetSprite(cardImage, PackAssets.UiNewDayCard);

            _label = Rect("Day", _card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(LabelWidth, LabelHeight));
            var labelImage = _label.gameObject.AddComponent<Image>();
            labelImage.raycastTarget = false;
            SetSprite(labelImage, PackAssets.UiNewDayLabel);

            var number = Rect("Number", _card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            _number = number.gameObject.AddComponent<Image>();
            _number.raycastTarget = false;

            _root = root.gameObject;
            _root.SetActive(false);
        }

        /// <summary>DAY N 화면을 잠깐 보여 준다(실시간 기준, 클릭하면 바로 사라짐). 끝나면 onDone.</summary>
        public IEnumerator Play(int day, System.Action onDone)
        {
            if (_root == null)
            {
                onDone?.Invoke();
                yield break;
            }

            SetNumber(day);
            _skip = false;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();

            // 들어오기: 페이드 + 카드가 살짝 커지며 자리 잡음
            float t = 0f;
            while (t < FadeIn && !_skip)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / FadeIn);
                _group.alpha = k;
                _card.localScale = Vector3.one * Scale * Mathf.Lerp(0.92f, 1f, Ease(k));
                yield return null;
            }

            _group.alpha = 1f;
            _card.localScale = Vector3.one * Scale;

            t = 0f;
            while (t < Hold && !_skip)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < FadeOut)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = 1f - Mathf.Clamp01(t / FadeOut);
                yield return null;
            }

            _root.SetActive(false);
            onDone?.Invoke();
        }

        static float Ease(float k) => 1f - (1f - k) * (1f - k);

        void SetNumber(int day)
        {
            string text = Mathf.Max(0, day).ToString();
            if (_numberTexture != null)
                Object.Destroy(_numberTexture);
            _numberTexture = BuildNumberTexture(text);

            var sprite = Sprite.Create(_numberTexture, new Rect(0f, 0f, _numberTexture.width, _numberTexture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "Day" + text;
            _number.sprite = sprite;
            _number.color = Color.white;

            // "DAY"와 숫자를 한 덩어리로 가운데 정렬
            float numberWidth = _numberTexture.width * Unit;
            float numberHeight = _numberTexture.height * Unit;
            float total = LabelWidth + LabelToNumber + numberWidth;
            float left = (CardWidth - total) * 0.5f;

            _label.anchoredPosition = new Vector2(left, -TextTop);
            var rt = _number.rectTransform;
            rt.anchoredPosition = new Vector2(left + LabelWidth + LabelToNumber, -TextTop);
            rt.sizeDelta = new Vector2(numberWidth, numberHeight);
        }

        static Texture2D BuildNumberTexture(string text)
        {
            const int glyphW = 7;
            const int glyphH = 11;
            int width = text.Length * glyphW + (text.Length - 1); // 글자 사이 1칸
            var tex = new Texture2D(width, glyphH, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;

            var pixels = new Color[width * glyphH];
            for (int i = 0; i < text.Length; i++)
            {
                int d = text[i] - '0';
                if (d < 0 || d > 9)
                    continue;

                var rows = Digits[d];
                int ox = i * (glyphW + 1);
                for (int row = 0; row < glyphH; row++)
                {
                    int y = glyphH - 1 - row; // 텍스처는 아래쪽이 0
                    for (int col = 0; col < glyphW; col++)
                    {
                        if (rows[row][col] == '#')
                            pixels[y * width + ox + col] = Cream;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        static void SetSprite(Image image, string path)
        {
            var sprite = PackAssets.TitleSprite(path);
            if (sprite != null)
                image.sprite = sprite;
            else
                image.color = new Color(0f, 0f, 0f, 0f);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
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
    }
}
