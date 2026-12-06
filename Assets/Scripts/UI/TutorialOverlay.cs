using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.Audio;
using WordsBlocks.View;
using WordsBlocks.Words;

namespace WordsBlocks.UI
{
    /// <summary>
    /// Оверлей обучения: карточка с текстом, кнопки «Далее»/«Пропустить» и пульсирующая рамка вокруг
    /// подсвеченного элемента. Блокирующие карточки затемняют экран и ждут нажатия; подсказка
    /// (ShowHint) не мешает играть и занимает отведённую область (панель HUD).
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        private const float CardMaxWidth = 900f;
        private const float CardHeight = 380f;
        private const float Edge = 30f;

        private RectTransform _root;
        private Image _dim;
        private RectTransform _card;
        private Text _text;
        private Button _next;
        private Text _nextLabel;
        private RectTransform _skip;
        private Image _frame;

        private RectTransform _highlight;
        private Func<Rect> _hintArea;
        private bool _blocking;
        private bool _pressed;

        public static TutorialOverlay Create(Transform parent, LanguagePack lang, Action onSkip)
        {
            var root = UiFactory.Rect("Tutorial", parent).Stretch();
            var overlay = root.gameObject.AddComponent<TutorialOverlay>();
            overlay._root = root;

            overlay._dim = UiFactory.Image("Dim", root, new Color(0f, 0f, 0f, 0.55f), false);
            overlay._dim.rectTransform.Bleed();

            overlay._frame = UiFactory.Image("Frame", root, Palette.Accent, false);
            overlay._frame.sprite = UiFactory.OutlineSprite;
            overlay._frame.type = Image.Type.Sliced;
            overlay._frame.rectTransform.anchorMin = overlay._frame.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var card = UiFactory.Image("Card", root, Palette.Panel);
            card.raycastTarget = true;
            overlay._card = card.rectTransform;
            overlay._card.anchorMin = overlay._card.anchorMax = new Vector2(0.5f, 0.5f);

            overlay._text = UiFactory.Text("Text", overlay._card, "", 40, Palette.Text);
            overlay._text.rectTransform.Stretch();
            overlay._text.rectTransform.offsetMin = new Vector2(36f, 120f);
            overlay._text.rectTransform.offsetMax = new Vector2(-36f, -28f);
            overlay._text.resizeTextForBestFit = true;
            overlay._text.resizeTextMinSize = 22;
            overlay._text.resizeTextMaxSize = 40;
            overlay._text.verticalOverflow = VerticalWrapMode.Truncate;

            overlay._next = UiFactory.Button("Next", overlay._card, "", Palette.Button, 40, () => overlay._pressed = true,
                out overlay._nextLabel);
            var nextRt = (RectTransform)overlay._next.transform;
            nextRt.anchorMin = nextRt.anchorMax = new Vector2(1f, 0f);
            nextRt.pivot = new Vector2(1f, 0f);
            nextRt.anchoredPosition = new Vector2(-28f, 24f);
            nextRt.sizeDelta = new Vector2(280f, 86f);

            overlay._skip = (RectTransform)UiFactory.Button("Skip", overlay._card, lang.Tr("tut_skip"), Palette.ButtonAlt, 30,
                () =>
                {
                    AudioManager.Instance?.Play(Sfx.Click);
                    onSkip();
                }).transform;
            overlay._skip.anchorMin = overlay._skip.anchorMax = new Vector2(0f, 0f);
            overlay._skip.pivot = new Vector2(0f, 0f);
            overlay._skip.anchoredPosition = new Vector2(28f, 24f);
            overlay._skip.sizeDelta = new Vector2(240f, 72f);

            root.gameObject.SetActive(false);
            return overlay;
        }

        /// <summary>Блокирующая карточка: затемнение, рамка вокруг highlight (может быть null), ждёт кнопку.</summary>
        public IEnumerator ShowCard(string text, RectTransform highlight, string buttonLabel)
        {
            _blocking = true;
            _highlight = highlight;
            _hintArea = null;
            _text.text = text;
            _nextLabel.text = buttonLabel;
            _next.gameObject.SetActive(true);
            _dim.color = new Color(0f, 0f, 0f, 0.55f);
            _dim.raycastTarget = true;
            Open();
            _pressed = false;
            yield return Tween.Scale(_card, 0.85f, 1f, 0.18f, Tween.EaseOutBack);
            while (!_pressed) yield return null;
            AudioManager.Instance?.Play(Sfx.Click);
        }

        /// <summary>Неблокирующая подсказка внутри области area (координаты родителя), без кнопки «Далее».</summary>
        public void ShowHint(string text, Func<Rect> area)
        {
            _blocking = false;
            _highlight = null;
            _hintArea = area;
            _text.text = text;
            _next.gameObject.SetActive(false);
            _dim.color = new Color(0f, 0f, 0f, 0f);
            _dim.raycastTarget = false;
            Open();
        }

        public void Hide() => gameObject.SetActive(false);

        private void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            LateUpdate();
        }

        private void LateUpdate()
        {
            var rootSize = _root.rect.size;
            if (rootSize.x <= 0f) return;

            // Рамка вокруг подсвеченного элемента (следует за ним при повороте экрана).
            var hasHighlight = _highlight != null && _highlight.gameObject.activeInHierarchy;
            _frame.gameObject.SetActive(hasHighlight);
            var highlightCenterY = 0f;
            if (hasHighlight)
            {
                var corners = new Vector3[4];
                _highlight.GetWorldCorners(corners);
                Vector2 min = _root.InverseTransformPoint(corners[0]);
                Vector2 max = _root.InverseTransformPoint(corners[2]);
                var pad = new Vector2(14f, 14f);
                _frame.rectTransform.anchoredPosition = (min + max) * 0.5f;
                _frame.rectTransform.sizeDelta = (max - min) + pad * 2f;
                var c = Palette.Accent;
                _frame.color = new Color(c.r, c.g, c.b, 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f));
                highlightCenterY = (min.y + max.y) * 0.5f;
            }

            if (!_blocking && _hintArea != null)
            {
                // Подсказка занимает отведённую область (панель HUD), чтобы не закрывать поле.
                var area = _hintArea();
                _card.anchoredPosition = area.center;
                _card.sizeDelta = new Vector2(area.width, Mathf.Max(area.height, 200f));
                _text.rectTransform.offsetMin = new Vector2(30f, 100f);
                return;
            }

            // Блокирующая карточка: по ширине экрана, с противоположной от подсветки стороны.
            var width = Mathf.Min(CardMaxWidth, rootSize.x - Edge * 2f);
            var height = Mathf.Min(CardHeight, rootSize.y * 0.45f);
            float y;
            if (!hasHighlight) y = 0f;
            else if (highlightCenterY > 0f) y = -rootSize.y * 0.5f + height * 0.5f + Edge;
            else y = rootSize.y * 0.5f - height * 0.5f - Edge;
            _card.anchoredPosition = new Vector2(0f, y);
            _card.sizeDelta = new Vector2(width, height);
            _text.rectTransform.offsetMin = new Vector2(36f, 120f);
        }
    }
}
