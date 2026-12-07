using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.View;
using WordsBlocks.Words;

namespace WordsBlocks.UI
{
    /// <summary>
    /// Плашка для обычного (не целевого) слова: слово плитками и короткое значение. Не останавливает игру
    /// и не перехватывает нажатия — исчезает сама. Окно с кнопкой «ОК» остаётся только для цели.
    /// </summary>
    public sealed class WordToast : MonoBehaviour
    {
        private const float ShowTime = 2.8f;
        private const float FadeTime = 0.35f;
        private const int MaxDefinitionLength = 90;

        private CanvasGroup _group;
        private RectTransform _panel;
        private TileWord _word;
        private Text _definition;
        private float _time = -1f;

        public static WordToast Create(Transform parent)
        {
            var rt = UiFactory.Rect("WordToast", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var toast = rt.gameObject.AddComponent<WordToast>();
            toast._group = rt.gameObject.AddComponent<CanvasGroup>();
            toast._group.blocksRaycasts = false;
            toast._group.interactable = false;
            toast._group.alpha = 0f;

            toast._panel = UiFactory.Panel("Panel", rt, new Color(0.12f, 0.05f, 0.35f, 0.92f)).rectTransform;
            toast._panel.Stretch();

            toast._word = TileWord.Create(toast._panel, "Word");
            var wordRt = (RectTransform)toast._word.transform;
            wordRt.anchorMin = new Vector2(0.05f, 0.5f);
            wordRt.anchorMax = new Vector2(0.95f, 0.94f);
            wordRt.offsetMin = wordRt.offsetMax = Vector2.zero;
            toast._word.MaxTileSize = 80f;

            toast._definition = UiFactory.Text("Definition", toast._panel, "", 30, Palette.TextDim, TextAnchor.MiddleCenter);
            toast._definition.rectTransform.anchorMin = new Vector2(0.04f, 0.06f);
            toast._definition.rectTransform.anchorMax = new Vector2(0.96f, 0.5f);
            toast._definition.rectTransform.offsetMin = toast._definition.rectTransform.offsetMax = Vector2.zero;
            toast._definition.resizeTextForBestFit = true;
            toast._definition.resizeTextMinSize = 18;
            toast._definition.resizeTextMaxSize = 30;
            toast._definition.verticalOverflow = VerticalWrapMode.Truncate;
            return toast;
        }

        /// <summary>Положение и размер плашки (координаты родителя).</summary>
        public void Layout(Vector2 center, Vector2 size)
        {
            var rt = (RectTransform)transform;
            rt.anchoredPosition = center;
            rt.sizeDelta = size;
        }

        public void Show(LanguagePack lang, string word)
        {
            var definition = lang.Words.TryGetDefinition(word, out var d) && !string.IsNullOrEmpty(d) ? d : "";
            if (definition.Length > MaxDefinitionLength)
            {
                var cut = definition.LastIndexOf(' ', MaxDefinitionLength);
                definition = definition.Substring(0, cut > 40 ? cut : MaxDefinitionLength) + "…";
            }
            _definition.text = definition;
            _word.Set(word);
            transform.SetAsLastSibling();
            _time = 0f;
            _word.PopIn();
        }

        private void Update()
        {
            if (_time < 0f) return;
            _time += Time.unscaledDeltaTime;
            var appear = Mathf.Clamp01(_time / 0.15f);
            var fade = Mathf.Clamp01((ShowTime - _time) / FadeTime);
            _group.alpha = Mathf.Min(appear, fade);
            _panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, Tween.EaseOutBack(appear));
            if (_time >= ShowTime)
            {
                _time = -1f;
                _group.alpha = 0f;
            }
        }
    }
}
