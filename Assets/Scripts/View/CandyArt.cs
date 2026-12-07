using System;
using System.Collections.Generic;
using UnityEngine;

namespace WordsBlocks.View
{
    /// <summary>Форма плитки. У каждого цвета своя — как у конфет в играх «три в ряд».</summary>
    public enum TileShape
    {
        Circle,
        Square,
        Hexagon,
        Diamond,
        Octagon,
        Pentagon,
    }

    /// <summary>
    /// Процедурная «конфетная» графика: глянцевые плитки разных форм, объёмные кнопки, панели, мягкие круги.
    /// Всё рисуется через SDF (signed distance) со сглаживанием и кешируется.
    /// </summary>
    public static class CandyArt
    {
        private const int TileSize = 128;

        private static readonly Dictionary<int, Sprite> Tiles = new Dictionary<int, Sprite>();
        private static readonly Dictionary<Color, Sprite> Buttons = new Dictionary<Color, Sprite>();
        private static Sprite _panel;
        private static Sprite _softCircle;
        private static Sprite _star;

        public static TileShape ShapeFor(int colorIndex) =>
            (TileShape)(Math.Abs(colorIndex) % Enum.GetValues(typeof(TileShape)).Length);

        // ---------- Плитки ----------

        /// <summary>Глянцевая плитка цвета colorIndex (форма зависит от цвета). Квадрат 128x128 с тенью снизу.</summary>
        public static Sprite Tile(int colorIndex)
        {
            if (Tiles.TryGetValue(colorIndex, out var cached) && cached != null) return cached;
            var sprite = MakeSprite(RenderTile(colorIndex), TileSize, Vector4.zero, $"Tile_{colorIndex}");
            Tiles[colorIndex] = sprite;
            return sprite;
        }

        /// <summary>Пиксели плитки (без Unity-объектов — можно рендерить и проверять вне движка).</summary>
        public static Color32[] RenderTile(int colorIndex)
        {
            var color = Palette.BlockColor(colorIndex);
            var shape = ShapeFor(colorIndex);
            var light = Color.Lerp(color, Color.white, 0.42f);
            var dark = Color.Lerp(color, Color.black, 0.1f);
            var rim = Color.Lerp(color, Color.black, 0.45f);

            const float radius = 54f;
            var center = new Vector2(64f, 67f);
            var shadowOffset = new Vector2(0f, -6f);

            var pixels = new Color32[TileSize * TileSize];
            for (var y = 0; y < TileSize; y++)
            for (var x = 0; x < TileSize; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var d = ShapeSdf(shape, p - center, radius);
                var ds = ShapeSdf(shape, p - center - shadowOffset, radius);

                // Тень под плиткой.
                var shadowA = Mathf.Clamp01(0.5f - ds / 3f) * 0.35f;
                var result = new Color(0.05f, 0.02f, 0.15f, shadowA);

                var a = Mathf.Clamp01(0.5f - d);
                if (a > 0f)
                {
                    // Вертикальный градиент: светлее сверху.
                    var t = Mathf.Clamp01((p.y - (center.y - radius)) / (radius * 2f));
                    var c = t < 0.55f
                        ? Color.Lerp(dark, color, t / 0.55f)
                        : Color.Lerp(color, light, (t - 0.55f) / 0.45f);

                    // Тёмный контур по краю и светлая фаска чуть внутри.
                    var rimK = Mathf.Clamp01(1f - (-d - 1f) / 4f);
                    var bevel = Mathf.Clamp01(1f - Mathf.Abs(-d - 8f) / 4f) * Mathf.Clamp01((p.y - center.y) / radius);
                    c = Color.Lerp(c, Color.white, bevel * 0.35f);
                    c = Color.Lerp(c, rim, rimK * 0.9f);

                    // Глянцевый блик — эллипс в верхней части.
                    var g = new Vector2((p.x - center.x) / (radius * 0.6f), (p.y - (center.y + radius * 0.45f)) / (radius * 0.28f));
                    var gloss = Mathf.Clamp01((1f - g.sqrMagnitude) * 3f) * Mathf.Clamp01(-d / 6f);
                    c = Color.Lerp(c, Color.white, gloss * 0.55f);

                    // Маленький блик-«искорка» слева сверху.
                    var spark = Mathf.Clamp01((1f - Vector2.Distance(p, center + new Vector2(-radius * 0.45f, radius * 0.5f)) / 6f) * 2f);
                    c = Color.Lerp(c, Color.white, spark * 0.8f);

                    result = Over(new Color(c.r, c.g, c.b, a), result);
                }

                pixels[y * TileSize + x] = result;
            }

            return pixels;
        }

        private static float ShapeSdf(TileShape shape, Vector2 p, float r)
        {
            const float round = 9f; // скругление углов
            switch (shape)
            {
                case TileShape.Circle:
                    return p.magnitude - r;
                case TileShape.Square:
                    return RoundBox(p, new Vector2(r - 3f, r - 3f), 22f);
                case TileShape.Hexagon:
                    return Hexagon(new Vector2(p.y, p.x), r - round) - round;
                case TileShape.Diamond:
                {
                    var q = new Vector2((p.x + p.y) * 0.7071f, (p.y - p.x) * 0.7071f);
                    return RoundBox(q, new Vector2(r * 0.86f, r * 0.86f), 16f);
                }
                case TileShape.Octagon:
                    return Octagon(p, r - round * 0.6f) - round * 0.6f;
                default:
                    return Pentagon(new Vector2(p.x, -p.y + r * 0.1f), r * 0.86f - round) - round;
            }
        }

        private static float RoundBox(Vector2 p, Vector2 b, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b + new Vector2(r, r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        // SDF правильных многоугольников — по формулам Иниго Килеса (iquilezles.org).
        private static float Hexagon(Vector2 p, float r)
        {
            var k = new Vector3(-0.866025404f, 0.5f, 0.577350269f);
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            var kxy = new Vector2(k.x, k.y);
            p -= 2f * Mathf.Min(Vector2.Dot(kxy, p), 0f) * kxy;
            p -= new Vector2(Mathf.Clamp(p.x, -k.z * r, k.z * r), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        private static float Octagon(Vector2 p, float r)
        {
            var k = new Vector3(-0.9238795325f, 0.3826834323f, 0.4142135623f);
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            var a = new Vector2(k.x, k.y);
            var b = new Vector2(-k.x, k.y);
            p -= 2f * Mathf.Min(Vector2.Dot(a, p), 0f) * a;
            p -= 2f * Mathf.Min(Vector2.Dot(b, p), 0f) * b;
            p -= new Vector2(Mathf.Clamp(p.x, -k.z * r, k.z * r), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        private static float Pentagon(Vector2 p, float r)
        {
            var k = new Vector3(0.809016994f, 0.587785252f, 0.726542528f);
            p.x = Mathf.Abs(p.x);
            var a = new Vector2(-k.x, k.y);
            var b = new Vector2(k.x, k.y);
            p -= 2f * Mathf.Min(Vector2.Dot(a, p), 0f) * a;
            p -= 2f * Mathf.Min(Vector2.Dot(b, p), 0f) * b;
            p -= new Vector2(Mathf.Clamp(p.x, -r * k.z, r * k.z), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        // ---------- Кнопки и панели ----------

        /// <summary>Объёмная «конфетная» кнопка цвета color: градиент, блик, тёмная «губа» снизу. 9-slice.</summary>
        public static Sprite Button(Color color)
        {
            if (Buttons.TryGetValue(color, out var cached) && cached != null) return cached;
            const float border = ButtonRadius + ButtonLip;
            var sprite = MakeSprite(RenderButton(color), ButtonSize, new Vector4(border, border, border, border), "Button");
            Buttons[color] = sprite;
            return sprite;
        }

        private const int ButtonSize = 96;
        private const float ButtonRadius = 30f;
        private const float ButtonLip = 9f;

        public static Color32[] RenderButton(Color color)
        {
            const int size = ButtonSize;
            const float radius = ButtonRadius;
            const float lip = ButtonLip;
            var light = Color.Lerp(color, Color.white, 0.3f);
            var dark = Color.Lerp(color, Color.black, 0.15f);
            var lipColor = Color.Lerp(color, Color.black, 0.45f);
            var rim = Color.Lerp(color, Color.black, 0.55f);

            var pixels = new Color32[size * size];
            var half = new Vector2(size * 0.5f, size * 0.5f);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - half;
                var outer = RoundBox(p, half - Vector2.one, radius);
                var a = Mathf.Clamp01(0.5f - outer);
                if (a <= 0f)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // Лицевая часть — выше «губы».
                var face = RoundBox(p - new Vector2(0f, lip * 0.5f), half - Vector2.one - new Vector2(3f, lip * 0.5f + 3f), radius - 3f);
                Color c;
                if (face < 0f)
                {
                    var t = Mathf.Clamp01((p.y + half.y) / (half.y * 2f));
                    c = Color.Lerp(dark, light, t);
                    var gloss = Mathf.Clamp01((p.y - 4f) / (half.y - 10f)) * Mathf.Clamp01(-face / 6f);
                    c = Color.Lerp(c, Color.white, gloss * 0.3f);
                }
                else
                {
                    c = p.y < 0f ? lipColor : rim;
                }

                var rimK = Mathf.Clamp01(1f - (-outer - 0.5f) / 3f);
                c = Color.Lerp(c, rim, rimK);
                pixels[y * size + x] = new Color(c.r, c.g, c.b, a);
            }

            return pixels;
        }

        /// <summary>Панель: скруглённая подложка (тонируется цветом Image). Кайма — отдельным слоем (UiFactory.Panel).</summary>
        public static Sprite Panel
        {
            get
            {
                if (_panel != null) return _panel;
                const int size = 96;
                const float radius = 30f;
                var pixels = new Color32[size * size];
                var half = new Vector2(size * 0.5f, size * 0.5f);
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var d = RoundBox(new Vector2(x + 0.5f, y + 0.5f) - half, half - Vector2.one, radius);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
                }
                _panel = MakeSprite(pixels, size, new Vector4(radius, radius, radius, radius), "Panel");
                return _panel;
            }
        }

        /// <summary>Мягкий круг с размытым краем (фон, искры, свечение).</summary>
        public static Sprite SoftCircle
        {
            get
            {
                if (_softCircle != null) return _softCircle;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                    var a = Mathf.Clamp01(1f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
                _softCircle = MakeSprite(pixels, size, Vector4.zero, "SoftCircle");
                return _softCircle;
            }
        }

        /// <summary>Четырёхлучевая звёздочка-искра.</summary>
        public static Sprite Star
        {
            get
            {
                if (_star != null) return _star;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - 32f, y + 0.5f - 32f) / 32f;
                    // Астроида |x|^0.5 + |y|^0.5 = 1 — острые лучи.
                    var v = Mathf.Sqrt(Mathf.Abs(p.x)) + Mathf.Sqrt(Mathf.Abs(p.y));
                    var a = Mathf.Clamp01((1f - v) * 6f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                _star = MakeSprite(pixels, size, Vector4.zero, "Star");
                return _star;
            }
        }

        // ---------- Утилиты ----------

        private static Color Over(Color top, Color bottom)
        {
            var a = top.a + bottom.a * (1f - top.a);
            if (a <= 0f) return new Color(0f, 0f, 0f, 0f);
            var rgb = ((Vector4)top * top.a + (Vector4)bottom * bottom.a * (1f - top.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }

        private static Sprite MakeSprite(Color32[] pixels, int size, Vector4 border, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = name,
            };
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = name;
            return sprite;
        }
    }
}
