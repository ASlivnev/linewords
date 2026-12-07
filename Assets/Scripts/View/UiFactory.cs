using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WordsBlocks.View
{
    /// <summary>Создание uGUI-элементов из кода (прототип без префабов).</summary>
    public static class UiFactory
    {
        private static Font _font;
        private static Sprite _rounded;
        private static Sprite _outline;

        // Nunito Black (OFL, Resources/Fonts) — круглый жирный шрифт с кириллицей, работает и в WebGL.
        public static Font Font => _font != null
            ? _font
            : _font = Resources.Load<Font>("Fonts/Nunito-Black") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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
            // Шрифт и так Black — синтетический жирный не нужен. Bold = «акцентный» текст с контуром.
            t.fontStyle = FontStyle.Normal;
            if (style == FontStyle.Bold) AddOutline(t);
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Тёмный контур + тень — «мультяшный» текст как в играх «три в ряд».</summary>
        public static void AddOutline(Graphic g, float width = 3f)
        {
            var outline = g.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.TextOutline;
            outline.effectDistance = new Vector2(width, -width);
            var shadow = g.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -width - 2f);
        }

        /// <summary>Объёмная «конфетная» кнопка цвета color с упругим нажатием.</summary>
        public static Button Button(string name, Transform parent, string label, Color color, int fontSize,
            UnityAction onClick, out Text labelText)
        {
            var img = Image(name, parent, Color.white, false);
            img.sprite = CandyArt.Button(color);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.65f, 0.65f, 0.7f, 0.8f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            img.gameObject.AddComponent<PressBounce>();
            labelText = Text("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            labelText.rectTransform.Stretch();
            // Подпись чуть выше центра — над «губой» кнопки.
            labelText.rectTransform.offsetMin = new Vector2(12f, 8f);
            labelText.rectTransform.offsetMax = new Vector2(-12f, 0f);
            labelText.resizeTextForBestFit = true;
            labelText.resizeTextMinSize = Mathf.Max(14, fontSize / 2);
            labelText.resizeTextMaxSize = fontSize;
            return btn;
        }

        /// <summary>Панель: полупрозрачная подложка цвета color со светлой каймой.</summary>
        public static Image Panel(string name, Transform parent, Color color)
        {
            var img = Image(name, parent, color, false);
            img.sprite = CandyArt.Panel;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            var border = Image("Border", img.transform, new Color(1f, 1f, 1f, 0.28f), false);
            border.sprite = OutlineSprite;
            border.type = UnityEngine.UI.Image.Type.Sliced;
            border.rectTransform.Stretch();
            return img;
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
            iconImage.rectTransform.offsetMin = new Vector2(18f, 22f);
            iconImage.rectTransform.offsetMax = new Vector2(-18f, -14f);
            var shadow = iconImage.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -3f);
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

    /// <summary>Упругое нажатие кнопки: сжимается при нажатии и отпрыгивает обратно.</summary>
    public sealed class PressBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private float _target = 1f;
        private float _scale = 1f;
        private float _velocity;

        public void OnPointerDown(PointerEventData eventData) => _target = 0.92f;
        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;

        private void Update()
        {
            // Пружина: даёт лёгкий «перелёт» при отпускании.
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _velocity += (_target - _scale) * 600f * dt;
            _velocity *= Mathf.Exp(-22f * dt);
            _scale += _velocity * dt;
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }
    }

    /// <summary>Сочная палитра в стиле игр «три в ряд».</summary>
    public static class Palette
    {
        public static readonly Color BackgroundTop = Hex(0x7B2FF7);
        public static readonly Color BackgroundBottom = Hex(0x1E6BFF);
        public static readonly Color Background = BackgroundBottom;
        public static readonly Color Board = new Color(0.08f, 0.03f, 0.25f, 0.55f);
        public static readonly Color Cell = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color Text = Color.white;
        public static readonly Color TextDim = Hex(0xE3D8FF);
        public static readonly Color TextOutline = Hex(0x2A0B5E);
        public static readonly Color Accent = Hex(0xFFD23F);
        public static readonly Color Button = Hex(0x2FCB66);
        public static readonly Color ButtonAlt = Hex(0x7B61FF);
        public static readonly Color ButtonWarm = Hex(0xFF8A2B);
        public static readonly Color Overlay = new Color(0.07f, 0.02f, 0.2f, 0.72f);
        public static readonly Color Panel = new Color(0.23f, 0.11f, 0.56f, 0.94f);
        public static readonly Color PanelLight = new Color(1f, 1f, 1f, 0.14f);

        /// <summary>Нейтральные плитки целевого слова: светлые с тёмной буквой.</summary>
        public static readonly Color WordTile = Hex(0xF3EEFF);
        public static readonly Color WordLetter = Hex(0x3A1C8C);

        /// <summary>Цвета плиток. Сложность может использовать до BlockColors.Length цветов.</summary>
        public static readonly Color[] BlockColors =
        {
            Hex(0xFF3B5C), // красный
            Hex(0x2D8CFF), // синий
            Hex(0x2FD16E), // зелёный
            Hex(0xFFC531), // жёлтый
            Hex(0xB65CFF), // фиолетовый
            Hex(0xFF8A2B), // оранжевый
        };

        public static Color BlockColor(int index) => BlockColors[Math.Abs(index) % BlockColors.Length];

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
