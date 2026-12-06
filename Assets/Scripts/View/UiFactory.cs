using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace WordsBlocks.View
{
    /// <summary>Создание uGUI-элементов из кода (прототип без префабов).</summary>
    public static class UiFactory
    {
        private static Font _font;
        private static Sprite _rounded;
        private static Sprite _outline;

        // Встроенный динамический шрифт: кириллицу берёт из системных шрифтов.
        // Для релиза заменить на свой шрифт / TextMeshPro с кириллическим атласом.
        public static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>Скруглённый квадрат 64x64 с 9-slice бордером.</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int size = 64;
                const float radius = 18f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    var a = Mathf.Clamp01(radius - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                return _rounded;
            }
        }

        /// <summary>Скруглённая рамка (только контур) 64x64 с 9-slice — для подсветки элементов.</summary>
        public static Sprite OutlineSprite
        {
            get
            {
                if (_outline != null) return _outline;
                const int size = 64;
                const float radius = 18f;
                const float thickness = 6f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    var outer = Mathf.Clamp01(radius - d + 0.5f);
                    var inner = Mathf.Clamp01(radius - thickness - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)((outer - inner) * 255));
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                _outline = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                return _outline;
            }
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, bool rounded = true)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = RoundedSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(string name, Transform parent, string value, int fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = value;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color color, int fontSize,
            UnityAction onClick, out Text labelText)
        {
            var img = Image(name, parent, color);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            labelText = Text("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            labelText.rectTransform.Stretch();
            return btn;
        }

        public static Button Button(string name, Transform parent, string label, Color color, int fontSize,
            UnityAction onClick) => Button(name, parent, label, color, fontSize, onClick, out _);

        /// <summary>Кнопка-иконка: скруглённый фон + картинка поверх.</summary>
        public static Button IconButton(string name, Transform parent, Sprite icon, Color color, UnityAction onClick,
            out Image iconImage)
        {
            var btn = Button(name, parent, "", color, 10, onClick);
            iconImage = Image("Icon", btn.transform, Color.white, false);
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.rectTransform.Stretch();
            iconImage.rectTransform.offsetMin = new Vector2(16f, 16f);
            iconImage.rectTransform.offsetMax = new Vector2(-16f, -16f);
            return btn;
        }

        /// <summary>Растягивает элемент за пределы родителя (затемнение под «чёлкой» и т.п.).</summary>
        public static RectTransform Bleed(this RectTransform rt, float amount = 600f)
        {
            rt.Stretch();
            rt.offsetMin = new Vector2(-amount, -amount);
            rt.offsetMax = new Vector2(amount, amount);
            return rt;
        }

        /// <summary>Вертикальный градиент фона.</summary>
        public static Image GradientBackground(string name, Transform parent)
        {
            const int h = 256;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            for (var y = 0; y < h; y++)
                tex.SetPixel(0, y, Color.Lerp(Palette.BackgroundBottom, Palette.BackgroundTop, y / (h - 1f)));
            tex.Apply();
            var img = Image(name, parent, Color.white, false);
            img.sprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f));
            return img;
        }

        public static void DestroyChildren(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    public static class Palette
    {
        public static readonly Color Background = Hex(0x1E2233);
        public static readonly Color BackgroundTop = Hex(0x2B2F4A);
        public static readonly Color BackgroundBottom = Hex(0x15182A);
        public static readonly Color Board = Hex(0x2A3047);
        public static readonly Color Cell = Hex(0x343B57);
        public static readonly Color Text = Hex(0xF4F1E8);
        public static readonly Color TextDim = Hex(0xA8AEC6);
        public static readonly Color Accent = Hex(0xF2B134);
        public static readonly Color Button = Hex(0x4C6EF5);
        public static readonly Color ButtonAlt = Hex(0x5C637F);
        public static readonly Color Overlay = new Color(0f, 0f, 0f, 0.65f);
        public static readonly Color Panel = Hex(0x2F3652);

        /// <summary>Цвета кубиков. Сложность может использовать до BlockColors.Length цветов.</summary>
        public static readonly Color[] BlockColors =
        {
            Hex(0xE5484D), // красный
            Hex(0x3E8EF7), // синий
            Hex(0x30A46C), // зелёный
            Hex(0xF5A524), // жёлтый
            Hex(0x8E4EC6), // фиолетовый
            Hex(0x12A594), // бирюзовый
        };

        public static Color BlockColor(int index) => BlockColors[Math.Abs(index) % BlockColors.Length];

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
