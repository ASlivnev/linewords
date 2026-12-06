using System;
using UnityEngine;

namespace WordsBlocks.View
{
    /// <summary>Иконки, нарисованные кодом (белые, со сглаживанием), чтобы не зависеть от глифов шрифта.</summary>
    public static class Icons
    {
        private const int Size = 128;

        private static Sprite _soundOn;
        private static Sprite _soundOff;
        private static Sprite _restart;

        public static Sprite SoundOn => _soundOn != null ? _soundOn : _soundOn = Draw(p => Speaker(p) || Waves(p));
        public static Sprite SoundOff => _soundOff != null ? _soundOff : _soundOff = Draw(p => Speaker(p) || Cross(p));
        public static Sprite Restart => _restart != null ? _restart : _restart = Draw(RestartArrow);
        public static Sprite NewWord => _newWord != null ? _newWord : _newWord = Draw(SkipForward);

        private static Sprite _newWord;
        private static Sprite _hammer;
        private static Sprite _arrow;
        private static Sprite _cannon;

        public static Sprite Hammer => _hammer != null ? _hammer : _hammer = Draw(HammerShape);
        public static Sprite Arrow => _arrow != null ? _arrow : _arrow = Draw(ArrowShape);
        public static Sprite Cannon => _cannon != null ? _cannon : _cannon = Draw(CannonShape);

        // Молоток: рукоять по диагонали и бойок поперёк неё.
        private static bool HammerShape(Vector2 p)
        {
            var axis = new Vector2(0.7071f, 0.7071f);
            var normal = new Vector2(-0.7071f, 0.7071f);
            var handleCenter = new Vector2(52f, 52f);
            if (InBox(p, handleCenter, axis, 40f, 7f)) return true;
            var headCenter = handleCenter + axis * 36f;
            return InBox(p, headCenter, normal, 32f, 15f);
        }

        // Стрела: горизонтальное древко, наконечник справа, оперение слева.
        private static bool ArrowShape(Vector2 p)
        {
            if (p.x >= 22f && p.x <= 92f && Mathf.Abs(p.y - 64f) <= 6f) return true;
            if (InTriangle(p, new Vector2(84f, 38f), new Vector2(84f, 90f), new Vector2(118f, 64f))) return true;
            if (InTriangle(p, new Vector2(10f, 40f), new Vector2(34f, 64f), new Vector2(26f, 64f)) ||
                InTriangle(p, new Vector2(10f, 88f), new Vector2(34f, 64f), new Vector2(26f, 64f))) return true;
            return InTriangle(p, new Vector2(10f, 40f), new Vector2(22f, 40f), new Vector2(34f, 64f)) ||
                   InTriangle(p, new Vector2(10f, 88f), new Vector2(22f, 88f), new Vector2(34f, 64f));
        }

        // Пушка: ствол вверх, дульное кольцо, колесо и лафет снизу.
        private static bool CannonShape(Vector2 p)
        {
            if (Mathf.Abs(p.x - 64f) <= 14f && p.y >= 40f && p.y <= 104f) return true;
            if (Mathf.Abs(p.x - 64f) <= 19f && Mathf.Abs(p.y - 104f) <= 7f) return true;
            if (Vector2.Distance(p, new Vector2(64f, 34f)) <= 20f) return true;
            return Mathf.Abs(p.x - 64f) <= 38f && Mathf.Abs(p.y - 18f) <= 7f;
        }

        private static bool InBox(Vector2 p, Vector2 center, Vector2 axis, float halfLength, float halfWidth)
        {
            var d = p - center;
            var along = Vector2.Dot(d, axis);
            var across = Vector2.Dot(d, new Vector2(-axis.y, axis.x));
            return Mathf.Abs(along) <= halfLength && Mathf.Abs(across) <= halfWidth;
        }

        // «Следующий» ⏭: два треугольника и черта.
        private static bool SkipForward(Vector2 p)
        {
            if (InTriangle(p, new Vector2(20f, 30f), new Vector2(20f, 98f), new Vector2(58f, 64f))) return true;
            if (InTriangle(p, new Vector2(56f, 30f), new Vector2(56f, 98f), new Vector2(94f, 64f))) return true;
            return p.x >= 96f && p.x <= 108f && p.y >= 30f && p.y <= 98f;
        }

        private static bool Speaker(Vector2 p)
        {
            if (p.x >= 20f && p.x <= 42f && Mathf.Abs(p.y - 64f) <= 17f) return true;
            if (p.x < 42f || p.x > 70f) return false;
            var half = 17f + (p.x - 42f) / 28f * 23f;
            return Mathf.Abs(p.y - 64f) <= half;
        }

        private static bool Waves(Vector2 p)
        {
            var d = p - new Vector2(70f, 64f);
            if (d.x <= 0f || Mathf.Abs(Mathf.Atan2(d.y, d.x)) > 0.85f) return false;
            var r = d.magnitude;
            return Mathf.Abs(r - 22f) <= 5f || Mathf.Abs(r - 40f) <= 5f;
        }

        private static bool Cross(Vector2 p)
        {
            var d = p - new Vector2(96f, 64f);
            if (Mathf.Abs(d.x) > 17f || Mathf.Abs(d.y) > 17f) return false;
            return Mathf.Abs(d.x - d.y) <= 7f || Mathf.Abs(d.x + d.y) <= 7f;
        }

        private static bool RestartArrow(Vector2 p)
        {
            var c = new Vector2(64f, 64f);
            const float radius = 38f;
            var d = p - c;
            var angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;

            // Кольцо с разрывом в верхнем правом секторе.
            const float gapFrom = 15f;
            const float gapTo = 75f;
            if (Mathf.Abs(d.magnitude - radius) <= 7f && (angle < gapFrom || angle > gapTo)) return true;

            // Наконечник на конце дуги (75°), смотрит по часовой стрелке — в разрыв.
            var t = gapTo * Mathf.Deg2Rad;
            var n = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
            var tangent = new Vector2(Mathf.Sin(t), -Mathf.Cos(t));
            var tip = c + n * radius + tangent * 24f;
            var b1 = c + n * (radius + 20f) - tangent * 4f;
            var b2 = c + n * (radius - 20f) - tangent * 4f;
            return InTriangle(p, tip, b1, b2);
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float Side(Vector2 o, Vector2 u, Vector2 v) => (u.x - o.x) * (v.y - o.y) - (u.y - o.y) * (v.x - o.x);
            var d1 = Side(p, a, b);
            var d2 = Side(p, b, c);
            var d3 = Side(p, c, a);
            var neg = d1 < 0f || d2 < 0f || d3 < 0f;
            var pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        /// <summary>Растеризует фигуру с суперсэмплингом 4x4.</summary>
        private static Sprite Draw(Func<Vector2, bool> shape)
        {
            const int ss = 4;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var hits = 0;
                for (var sy = 0; sy < ss; sy++)
                for (var sx = 0; sx < ss; sx++)
                    if (shape(new Vector2(x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss))) hits++;
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
