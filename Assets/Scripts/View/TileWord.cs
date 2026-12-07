using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WordsBlocks.View
{
    /// <summary>
    /// Слово из плиток-«конфет» (цель в HUD, слово в окне, логотип). Размер плиток подгоняется под свою область;
    /// по желанию плитки покачиваются волной.
    /// </summary>
    public sealed class TileWord : MonoBehaviour
    {
        private const float Spacing = 0.1f;
        private const float BuildSize = 100f; // плитки строятся в этом размере и масштабируются целиком

        // Держатель задаёт позицию и масштаб (раскладка), плитка внутри — анимации появления и покачивания.
        private readonly List<RectTransform> _holders = new List<RectTransform>();
        private readonly List<BlockView> _tiles = new List<BlockView>();
        private Vector2 _laidOutFor;
        private float _tileSize;

        public float MaxTileSize = 140f;
        public bool Bob;
        /// <summary>Все плитки слова одного цвета — чтобы не путать с цветными плитками поля.</summary>
        public Color TileColor = Palette.WordTile;
        public Color LetterColor = Palette.WordLetter;

        public static TileWord Create(Transform parent, string name)
        {
            var rt = UiFactory.Rect(name, parent);
            return rt.gameObject.AddComponent<TileWord>();
        }

        public void Set(string word)
        {
            word ??= "";
            foreach (var h in _holders) if (h) Destroy(h.gameObject);
            _holders.Clear();
            _tiles.Clear();
            for (var i = 0; i < word.Length; i++)
            {
                var holder = UiFactory.Rect($"Holder_{i}", transform);
                holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
                holder.sizeDelta = Vector2.one * BuildSize;
                _holders.Add(holder);
                _tiles.Add(BlockView.CreateStatic(holder, word[i], TileColor, LetterColor, BuildSize));
            }
            _laidOutFor = Vector2.zero;
            Layout();
        }

        /// <summary>Плитки по очереди «выпрыгивают» — для появления нового слова.</summary>
        public void PopIn()
        {
            // На неактивном объекте корутины не запускаются — тогда просто показываем плитки без анимации.
            if (!isActiveAndEnabled) return;
            for (var i = 0; i < _tiles.Count; i++) StartCoroutine(PopTile(_tiles[i], i * 0.06f));
        }

        private static IEnumerator PopTile(BlockView tile, float delay)
        {
            if (tile) tile.transform.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay);
            yield return Tween.Run(0.3f, k => { if (tile) tile.transform.localScale = Vector3.one * Tween.EaseOutBack(k); }, x => x);
        }

        private void LateUpdate()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size != _laidOutFor) Layout();
            if (!Bob) return;
            var t = Time.unscaledTime;
            for (var i = 0; i < _tiles.Count; i++)
                if (_tiles[i]) _tiles[i].Rect.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 3f + i * 0.7f) * BuildSize * 0.08f);
        }

        private void Layout()
        {
            var rect = ((RectTransform)transform).rect.size;
            _laidOutFor = rect;
            var n = _holders.Count;
            if (n == 0 || rect.x <= 0f) return;

            _tileSize = Mathf.Min(MaxTileSize, rect.y, rect.x / (n + (n - 1) * Spacing));
            var step = _tileSize * (1f + Spacing);
            var startX = -step * (n - 1) * 0.5f;
            var scale = _tileSize / BuildSize;
            for (var i = 0; i < n; i++)
            {
                _holders[i].anchoredPosition = new Vector2(startX + i * step, 0f);
                _holders[i].localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
