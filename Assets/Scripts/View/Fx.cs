using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WordsBlocks.View
{
    /// <summary>Эффекты «сочности»: искры при исчезновении плиток и всплывающий текст (+очки, комбо).</summary>
    public static class Fx
    {
        /// <summary>Разлёт искр цвета color из точки pos (координаты parent). scale ~ размер клетки / 100.</summary>
        public static void Burst(RectTransform parent, Vector2 pos, Color color, float scale, int count = 10)
        {
            var root = UiFactory.Rect("Burst", parent);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = pos;
            root.gameObject.AddComponent<BurstView>().Init(color, scale, count);
        }

        /// <summary>Текст, который выпрыгивает и уплывает вверх (например, «+30» или «Комбо ×2»).</summary>
        public static void FloatingText(RectTransform parent, Vector2 pos, string text, Color color, int fontSize,
            float rise = 140f, float duration = 0.9f)
        {
            var t = UiFactory.Text("Float", parent, text, fontSize, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.Place(new Vector2(0.5f, 0.5f), pos, new Vector2(600f, fontSize * 1.5f));
            t.gameObject.AddComponent<FloatingTextView>().Init(pos, rise, duration);
        }

        private sealed class BurstView : MonoBehaviour
        {
            private struct Spark
            {
                public RectTransform Rect;
                public Image Image;
                public Vector2 Velocity;
                public float Spin;
                public Color Color;
                public float Size;
            }

            private const float Lifetime = 0.55f;
            private readonly List<Spark> _sparks = new List<Spark>();
            private float _time;

            public void Init(Color color, float scale, int count)
            {
                var light = Color.Lerp(color, Color.white, 0.5f);
                for (var i = 0; i < count; i++)
                {
                    var star = i % 3 == 0;
                    var img = UiFactory.Image("Spark", transform, star ? Color.white : (i % 2 == 0 ? color : light), false);
                    img.sprite = star ? CandyArt.Star : CandyArt.SoftCircle;
                    var size = (star ? Random.Range(26f, 40f) : Random.Range(14f, 26f)) * scale;
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    img.rectTransform.sizeDelta = Vector2.one * size;
                    var angle = (i / (float)count + Random.Range(-0.05f, 0.05f)) * Mathf.PI * 2f;
                    var speed = Random.Range(260f, 520f) * scale;
                    _sparks.Add(new Spark
                    {
                        Rect = img.rectTransform,
                        Image = img,
                        Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                        Spin = Random.Range(-360f, 360f),
                        Color = img.color,
                        Size = size,
                    });
                }
            }

            private void Update()
            {
                var dt = Time.unscaledDeltaTime;
                _time += dt;
                var k = Mathf.Clamp01(_time / Lifetime);
                for (var i = 0; i < _sparks.Count; i++)
                {
                    var s = _sparks[i];
                    s.Velocity *= 1f - 4f * dt;
                    s.Velocity.y -= 300f * dt;
                    s.Rect.anchoredPosition += s.Velocity * dt;
                    s.Rect.localEulerAngles = new Vector3(0f, 0f, s.Rect.localEulerAngles.z + s.Spin * dt);
                    s.Rect.sizeDelta = Vector2.one * s.Size * (1f - k * 0.6f);
                    s.Image.color = new Color(s.Color.r, s.Color.g, s.Color.b, s.Color.a * (1f - k));
                    _sparks[i] = s;
                }
                if (_time >= Lifetime) Destroy(gameObject);
            }
        }

        private sealed class FloatingTextView : MonoBehaviour
        {
            private Vector2 _from;
            private float _rise;
            private float _duration;
            private float _time;
            private Text _text;
            private Color _color;

            public void Init(Vector2 from, float rise, float duration)
            {
                _from = from;
                _rise = rise;
                _duration = duration;
                _text = GetComponent<Text>();
                _color = _text.color;
                transform.localScale = Vector3.zero;
            }

            private void Update()
            {
                _time += Time.unscaledDeltaTime;
                var k = Mathf.Clamp01(_time / _duration);
                var pop = Mathf.Clamp01(_time / 0.18f);
                transform.localScale = Vector3.one * (pop < 1f ? Tween.EaseOutBack(pop) : 1f);
                ((RectTransform)transform).anchoredPosition = _from + new Vector2(0f, _rise * Tween.EaseOutCubic(k));
                _text.color = new Color(_color.r, _color.g, _color.b, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
                if (_time >= _duration) Destroy(gameObject);
            }
        }
    }
}
