using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.View;

namespace WordsBlocks.UI
{
    /// <summary>
    /// Экран загрузки после старта движка: прыгающие плитки и полоса прогресса (продолжает HTML-загрузчик
    /// WebGL-шаблона с 70%). Без текста — язык ещё не определён. Лежит поверх всего канваса.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private const float BarWidth = 560f;
        private const float BarHeight = 30f;

        private RectTransform _fill;
        private readonly RectTransform[] _tiles = new RectTransform[4];
        private CanvasGroup _group;
        private float _target;
        private float _shown;
        private float _hideTime = -1f;

        public static LoadingScreen Create(Transform canvas, float startProgress)
        {
            var root = UiFactory.Rect("Loading", canvas).Stretch();
            var screen = root.gameObject.AddComponent<LoadingScreen>();
            screen._group = root.gameObject.AddComponent<CanvasGroup>();

            UiFactory.GradientBackground("Background", root).rectTransform.Stretch();
            var center = UiFactory.Rect("Center", root);
            FitToParent.Attach(center, new Vector2(700f, 300f));

            for (var i = 0; i < screen._tiles.Length; i++)
            {
                var tile = UiFactory.Image($"Tile_{i}", center, Color.white, false);
                tile.sprite = CandyArt.Tile(i);
                tile.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2((i - 1.5f) * 88f, 60f), new Vector2(80f, 80f));
                screen._tiles[i] = tile.rectTransform;
            }

            var bar = UiFactory.Panel("Bar", center, new Color(0.08f, 0.03f, 0.25f, 0.6f)).rectTransform;
            bar.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(BarWidth, BarHeight));
            var fill = UiFactory.Image("Fill", bar, Palette.Accent);
            fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = new Vector2(3f, 0f);
            screen._fill = fill.rectTransform;

            screen._target = screen._shown = Mathf.Clamp01(startProgress);
            screen.ApplyFill();
            root.SetAsLastSibling();
            return screen;
        }

        /// <summary>Целевой прогресс 0..1 — полоса плавно догоняет его.</summary>
        public void SetProgress(float value) => _target = Mathf.Max(_target, Mathf.Clamp01(value));

        /// <summary>Заполнить до конца и плавно исчезнуть.</summary>
        public void Hide()
        {
            _target = 1f;
            _hideTime = 0f;
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _shown = Mathf.MoveTowards(_shown, _target, dt * 1.5f);
            ApplyFill();

            var t = Time.unscaledTime;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var p = _tiles[i].anchoredPosition;
                p.y = 60f + Mathf.Max(0f, Mathf.Sin(t * 6f - i * 0.75f)) * 22f;
                _tiles[i].anchoredPosition = p;
            }

            if (_hideTime < 0f) return;
            _hideTime += dt;
            _group.alpha = 1f - Mathf.Clamp01((_hideTime - 0.15f) / 0.3f);
            _group.blocksRaycasts = _group.alpha > 0.5f;
            if (_hideTime > 0.5f) Destroy(gameObject);
        }

        private void ApplyFill() => _fill.sizeDelta = new Vector2((BarWidth - 6f) * _shown, BarHeight - 6f);
    }
}
