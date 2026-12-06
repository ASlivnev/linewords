using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WordsBlocks.View
{
    /// <summary>
    /// Конфетти на uGUI: два залпа снизу по бокам, бумажки кувыркаются, падают и тают.
    /// Не перехватывает нажатия и удаляет себя сам. Опционально — надпись по центру.
    /// </summary>
    public sealed class Confetti : MonoBehaviour
    {
        private const int Count = 140;
        private const float Gravity = -2600f;
        private const float Lifetime = 2.6f;

        private struct Piece
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Spin;
            public float Flutter;
            public float Phase;
            public Color Color;
        }

        private readonly List<Piece> _pieces = new List<Piece>();
        private Text _banner;
        private float _time;

        public static Confetti Burst(Transform parent, string banner = null)
        {
            var root = UiFactory.Rect("Confetti", parent);
            root.Bleed(0f);
            root.SetAsLastSibling();
            var confetti = root.gameObject.AddComponent<Confetti>();
            confetti.Spawn(root, banner);
            return confetti;
        }

        private void Spawn(RectTransform root, string banner)
        {
            var size = root.rect.size;
            if (size.x <= 0f) size = new Vector2(1080f, 1920f);
            var colors = new List<Color>(Palette.BlockColors) { Palette.Accent, Color.white };

            for (var i = 0; i < Count; i++)
            {
                var fromLeft = i % 2 == 0;
                var origin = new Vector2((fromLeft ? -0.5f : 0.5f) * size.x, -0.35f * size.y);
                // Залп вверх и внутрь экрана.
                var angle = Random.Range(58f, 82f) * Mathf.Deg2Rad;
                var speed = Random.Range(0.75f, 1.2f) * Mathf.Max(size.y, 1200f) * 1.15f;
                var vel = new Vector2(Mathf.Cos(angle) * (fromLeft ? 1f : -1f), Mathf.Sin(angle)) * speed;

                var img = UiFactory.Image("Piece", root, colors[Random.Range(0, colors.Count)], false);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(Random.Range(18f, 30f), Random.Range(10f, 16f));
                rt.anchoredPosition = origin + Random.insideUnitCircle * 30f;
                rt.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));

                _pieces.Add(new Piece
                {
                    Rect = rt,
                    Image = img,
                    Velocity = vel,
                    Spin = Random.Range(-720f, 720f),
                    Flutter = Random.Range(6f, 14f),
                    Phase = Random.Range(0f, Mathf.PI * 2f),
                    Color = img.color,
                });
            }

            if (!string.IsNullOrEmpty(banner))
            {
                _banner = UiFactory.Text("Banner", root, banner, 96, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
                _banner.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, size.y * 0.12f),
                    new Vector2(Mathf.Min(size.x, 1000f), 160f));
                _banner.resizeTextForBestFit = true;
                _banner.resizeTextMinSize = 40;
                _banner.resizeTextMaxSize = 96;
                var outline = _banner.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
                outline.effectDistance = new Vector2(4f, -4f);
            }
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _time += dt;
            var fade = Mathf.Clamp01((Lifetime - _time) / 0.6f);

            for (var i = 0; i < _pieces.Count; i++)
            {
                var p = _pieces[i];
                p.Velocity.y += Gravity * dt;
                p.Velocity *= 1f - 1.6f * dt; // сопротивление воздуха — бумажки «парят»
                p.Rect.anchoredPosition += p.Velocity * dt;
                var z = p.Rect.localEulerAngles.z + p.Spin * dt;
                p.Rect.localEulerAngles = new Vector3(0f, 0f, z);
                // «Кувыркание»: сжатие по ширине, будто бумажка поворачивается ребром.
                var flip = Mathf.Abs(Mathf.Cos(_time * p.Flutter + p.Phase));
                p.Rect.localScale = new Vector3(Mathf.Max(0.15f, flip), 1f, 1f);
                p.Image.color = new Color(p.Color.r, p.Color.g, p.Color.b, fade);
                _pieces[i] = p;
            }

            if (_banner != null)
            {
                var appear = Mathf.Clamp01(_time / 0.25f);
                var scale = appear < 1f ? Tween.EaseOutBack(appear) : 1f;
                _banner.transform.localScale = Vector3.one * scale;
                var c = _banner.color;
                _banner.color = new Color(c.r, c.g, c.b, Mathf.Clamp01((Lifetime - 0.4f - _time) / 0.5f));
            }

            if (_time >= Lifetime) Destroy(gameObject);
        }
    }
}
