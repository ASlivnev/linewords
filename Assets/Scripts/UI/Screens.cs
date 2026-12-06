using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.Audio;
using WordsBlocks.Core;
using WordsBlocks.View;
using WordsBlocks.Words;

namespace WordsBlocks.UI
{
    /// <summary>Кнопка звука, которая сама следит за состоянием AudioManager.</summary>
    public sealed class MuteButton : MonoBehaviour
    {
        private Image _icon;

        public static RectTransform Create(Transform parent)
        {
            var btn = UiFactory.IconButton("Mute", parent, Icons.SoundOn, Palette.ButtonAlt,
                () => AudioManager.Instance?.ToggleMute(), out var icon);
            var mute = btn.gameObject.AddComponent<MuteButton>();
            mute._icon = icon;
            mute.Refresh(AudioManager.Instance != null && AudioManager.Instance.Muted);
            if (AudioManager.Instance != null) AudioManager.Instance.MutedChanged += mute.Refresh;
            return (RectTransform)btn.transform;
        }

        private void Refresh(bool muted)
        {
            _icon.sprite = muted ? Icons.SoundOff : Icons.SoundOn;
            _icon.color = muted ? Palette.TextDim : Color.white;
        }

        private void OnDestroy()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.MutedChanged -= Refresh;
        }
    }

    /// <summary>Панель игры: меню / заново / звук, очки и цель. Раскладка — портрет (сверху) или альбом (слева).</summary>
    public sealed class HudView : MonoBehaviour
    {
        private const float ButtonSize = 110f;
        private const float Gap = 20f;

        private RectTransform _menu;
        private RectTransform _restart;
        private RectTransform _mute;
        private Text _menuLabel;
        private Text _score;
        private RectTransform _targetPanel;
        private Text _targetLabel;
        private Text _targetWord;
        private Text _words;
        private LanguagePack _lang;

        /// <param name="onRestart">Кнопка «Заново»: новая игра с новым словом.</param>
        public static HudView Create(Transform parent, Action onMenu, Action onRestart)
        {
            var rt = UiFactory.Rect("Hud", parent).Stretch();
            var hud = rt.gameObject.AddComponent<HudView>();

            hud._menu = (RectTransform)UiFactory.Button("Menu", rt, "", Palette.ButtonAlt, 36, () => onMenu(),
                out hud._menuLabel).transform;
            hud._restart = (RectTransform)UiFactory.IconButton("Restart", rt, Icons.Restart, Palette.ButtonAlt,
                () => onRestart(), out _).transform;
            hud._mute = MuteButton.Create(rt);

            hud._score = UiFactory.Text("Score", rt, "", 42, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);

            hud._targetPanel = UiFactory.Image("Target", rt, Palette.Panel).rectTransform;
            hud._targetLabel = UiFactory.Text("Label", hud._targetPanel, "", 34, Palette.TextDim);
            hud._targetLabel.rectTransform.anchorMin = new Vector2(0f, 0.74f);
            hud._targetLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            hud._targetLabel.rectTransform.offsetMin = hud._targetLabel.rectTransform.offsetMax = Vector2.zero;
            hud._targetWord = UiFactory.Text("Word", hud._targetPanel, "", 76, Palette.Accent, TextAnchor.MiddleCenter,
                FontStyle.Bold);
            hud._targetWord.rectTransform.anchorMin = new Vector2(0f, 0.26f);
            hud._targetWord.rectTransform.anchorMax = new Vector2(1f, 0.8f);
            hud._targetWord.rectTransform.offsetMin = hud._targetWord.rectTransform.offsetMax = Vector2.zero;
            hud._targetWord.resizeTextForBestFit = true;
            hud._targetWord.resizeTextMinSize = 36;
            hud._targetWord.resizeTextMaxSize = 76;

            // Счёт собранных слов и рекорд — видны всегда.
            hud._words = UiFactory.Text("Words", hud._targetPanel, "", 32, Palette.TextDim, TextAnchor.MiddleCenter,
                FontStyle.Bold);
            hud._words.rectTransform.anchorMin = Vector2.zero;
            hud._words.rectTransform.anchorMax = new Vector2(1f, 0.3f);
            hud._words.rectTransform.offsetMin = new Vector2(10f, 6f);
            hud._words.rectTransform.offsetMax = new Vector2(-10f, 0f);
            hud._words.resizeTextForBestFit = true;
            hud._words.resizeTextMinSize = 20;
            hud._words.resizeTextMaxSize = 32;
            return hud;
        }

        public void Bind(LanguagePack lang, string target)
        {
            _lang = lang;
            _menuLabel.text = lang.Tr("menu");
            _targetLabel.text = lang.Tr("target_label");
            _targetWord.text = target;
            SetScore(0);
        }

        public void SetScore(int score) => _score.text = _lang.Tr("score", score);

        /// <summary>Собрано слов за игру и рекорд. newRecord — рекорд побит в этой игре (подсветка).</summary>
        public void SetWords(int solved, int best, bool newRecord, bool animate = false)
        {
            _words.text = _lang.Tr("hud_words", solved, best);
            _words.color = newRecord ? Palette.Accent : Palette.TextDim;
            if (animate) StartCoroutine(Tween.Scale(_words.transform, 1.35f, 1f, 0.35f, Tween.EaseOutBack));
        }

        /// <summary>Новая цель после собранной — с небольшой анимацией.</summary>
        public void SetTarget(string target)
        {
            _targetWord.text = target;
            StartCoroutine(Tween.Scale(_targetPanel, 1.15f, 1f, 0.3f, Tween.EaseOutBack));
        }

        /// <summary>Панель цели — для подсветки в обучении.</summary>
        public RectTransform TargetPanel => _targetPanel;

        /// <summary>Портрет: полоса сверху. area — прямоугольник в координатах родителя (от центра).</summary>
        public void LayoutPortrait(Rect area)
        {
            var rowY = area.yMax - ButtonSize * 0.5f;
            Place(_menu, new Vector2(area.xMin + 120f, rowY), new Vector2(240f, ButtonSize));
            Place(_mute, new Vector2(area.xMax - ButtonSize * 0.5f, rowY), Vector2.one * ButtonSize);
            Place(_restart, new Vector2(area.xMax - ButtonSize * 1.5f - Gap, rowY), Vector2.one * ButtonSize);

            var scoreLeft = area.xMin + 240f + Gap;
            var scoreRight = area.xMax - ButtonSize * 2f - Gap * 2f;
            Place(_score.rectTransform, new Vector2((scoreLeft + scoreRight) * 0.5f, rowY),
                new Vector2(Mathf.Max(100f, scoreRight - scoreLeft), ButtonSize));

            var panelTop = area.yMax - ButtonSize - Gap;
            var panelH = Mathf.Max(120f, panelTop - area.yMin);
            Place(_targetPanel, new Vector2(area.center.x, panelTop - panelH * 0.5f), new Vector2(area.width, panelH));
        }

        /// <summary>Альбом: колонка слева.</summary>
        public void LayoutLandscape(Rect area)
        {
            var rowY = area.yMax - ButtonSize * 0.5f;
            Place(_menu, new Vector2(area.center.x, rowY), new Vector2(area.width, ButtonSize));

            var iconsY = rowY - ButtonSize - Gap;
            var half = (ButtonSize + Gap) * 0.5f;
            Place(_restart, new Vector2(area.center.x - half, iconsY), Vector2.one * ButtonSize);
            Place(_mute, new Vector2(area.center.x + half, iconsY), Vector2.one * ButtonSize);

            var scoreY = iconsY - ButtonSize - Gap;
            Place(_score.rectTransform, new Vector2(area.center.x, scoreY), new Vector2(area.width, ButtonSize));

            var panelH = Mathf.Min(260f, scoreY - ButtonSize * 0.5f - Gap - area.yMin);
            Place(_targetPanel, new Vector2(area.center.x, scoreY - ButtonSize * 0.5f - Gap - panelH * 0.5f),
                new Vector2(area.width, panelH));
        }

        private static void Place(RectTransform rt, Vector2 pos, Vector2 size) =>
            rt.Place(new Vector2(0.5f, 0.5f), pos, size);
    }

    /// <summary>Модальное окно со словом и его толкованием.</summary>
    public sealed class WordPopup : MonoBehaviour
    {
        private Text _word;
        private Text _tag;
        private Text _definition;
        private Text _stats;
        private Text _continue;
        private RectTransform _panel;
        private bool _closed;

        public static WordPopup Create(Transform parent)
        {
            var overlay = UiFactory.Image("WordPopup", parent, Palette.Overlay, false);
            overlay.rectTransform.Bleed();
            overlay.raycastTarget = true;
            var popup = overlay.gameObject.AddComponent<WordPopup>();

            // Fit-контейнер размером с safe area: Bleed у оверлея не должен влиять на вписывание.
            var area = UiFactory.Rect("Area", overlay.transform);
            area.Stretch();
            area.offsetMin = new Vector2(600f, 600f);
            area.offsetMax = new Vector2(-600f, -600f);
            var fit = UiFactory.Rect("Fit", area);
            FitToParent.Attach(fit, new Vector2(900f, 760f));

            popup._panel = UiFactory.Image("Panel", fit, Palette.Panel).rectTransform;
            popup._panel.Stretch();

            popup._tag = UiFactory.Text("Tag", popup._panel, "", 40, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            popup._tag.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(820f, 60f));

            popup._word = UiFactory.Text("Word", popup._panel, "", 96, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            popup._word.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(820f, 120f));

            popup._definition = UiFactory.Text("Definition", popup._panel, "", 40, Palette.TextDim, TextAnchor.UpperCenter);
            popup._definition.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(800f, 280f));
            popup._definition.verticalOverflow = VerticalWrapMode.Truncate;
            popup._definition.resizeTextForBestFit = true;
            popup._definition.resizeTextMinSize = 26;
            popup._definition.resizeTextMaxSize = 40;

            popup._stats = UiFactory.Text("Stats", popup._panel, "", 36, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            popup._stats.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(820f, 56f));

            UiFactory.Button("Continue", popup._panel, "", Palette.Button, 44, () => popup._closed = true, out popup._continue)
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(420f, 110f));

            overlay.gameObject.SetActive(false);
            return popup;
        }

        /// <param name="stats">Строка под толкованием (счёт собранных слов и рекорд) или null.</param>
        public IEnumerator Show(LanguagePack lang, string word, bool isTarget, string stats = null)
        {
            _stats.text = stats ?? "";
            _word.text = word;
            _tag.text = isTarget ? lang.Tr("target_word") : "";
            _definition.text = lang.Words.TryGetDefinition(word, out var d) && !string.IsNullOrEmpty(d)
                ? d
                : lang.Tr("no_definition");
            _continue.text = lang.Tr("ok");
            _closed = false;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            yield return Tween.Scale(_panel, 0.7f, 1f, 0.22f, Tween.EaseOutBack);
            while (!_closed) yield return null;
            AudioManager.Instance?.Play(Sfx.Click);
            gameObject.SetActive(false);
        }
    }

    /// <summary>Главное меню: выбор сложности и языка.</summary>
    public sealed class MenuScreen : MonoBehaviour
    {
        public static MenuScreen Create(Transform parent, LanguagePack lang, Action<DifficultySettings> onPlay,
            Action onSwitchLanguage, Action onHowToPlay)
        {
            var root = UiFactory.Rect("Menu", parent).Stretch();
            var menu = root.gameObject.AddComponent<MenuScreen>();

            var mute = MuteButton.Create(root);
            mute.Place(new Vector2(1f, 1f), new Vector2(-85f, -85f), new Vector2(110f, 110f));

            // Содержимое меню в «дизайн-коробке», которая вписывается в любой экран.
            var box = UiFactory.Rect("Content", root);
            FitToParent.Attach(box, new Vector2(1000f, 1500f), 1.25f);

            UiFactory.Text("Title", box, lang.Tr("title"), 120, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1000f, 170f));
            UiFactory.Text("Subtitle", box, lang.Tr("choose_difficulty"), 48, Palette.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(900f, 80f));

            var y = -520f;
            foreach (var d in DifficultyPresets.All)
            {
                var settings = d;
                var label = $"{lang.Tr(d.Id)}   {lang.Tr("grid_size", d.Columns, d.Rows)}";
                UiFactory.Button(d.Id, box, label, Palette.Button, 52, () =>
                    {
                        AudioManager.Instance?.Play(Sfx.Click);
                        onPlay(settings);
                    })
                    .GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 150f));
                y -= 190f;
            }

            UiFactory.Button("HowToPlay", box, lang.Tr("how_to_play"), Palette.ButtonAlt, 40, () =>
                {
                    AudioManager.Instance?.Play(Sfx.Click);
                    onHowToPlay();
                })
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0f, y - 20f), new Vector2(560f, 100f));

            if (LanguageRegistry.Available.Count > 1)
                UiFactory.Button("Language", box, lang.Tr("language", lang.DisplayName), Palette.ButtonAlt, 40,
                        () => onSwitchLanguage())
                    .GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0f, y - 140f), new Vector2(560f, 100f));

            UiFactory.Text("Credits", box, lang.Tr("credits"), 26, Palette.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1000f, 60f));
            return menu;
        }
    }

    /// <summary>Экран победы / поражения.</summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        public static ResultScreen Create(Transform parent, string title, string text, Color titleColor,
            LanguagePack lang, Action onAgain, Action onMenu)
        {
            var overlay = UiFactory.Image("Result", parent, Palette.Overlay, false);
            overlay.rectTransform.Bleed();
            overlay.raycastTarget = true;
            var screen = overlay.gameObject.AddComponent<ResultScreen>();

            var area = UiFactory.Rect("Area", overlay.transform);
            area.Stretch();
            area.offsetMin = new Vector2(600f, 600f);
            area.offsetMax = new Vector2(-600f, -600f);
            var fit = UiFactory.Rect("Fit", area);
            FitToParent.Attach(fit, new Vector2(900f, 700f));

            var panel = UiFactory.Image("Panel", fit, Palette.Panel).rectTransform;
            panel.Stretch();

            UiFactory.Text("Title", panel, title, 90, titleColor, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(820f, 130f));
            UiFactory.Text("Text", panel, text, 44, Palette.Text)
                .rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(800f, 220f));

            UiFactory.Button("Again", panel, lang.Tr("play_again"), Palette.Button, 46, () => onAgain())
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(-200f, 100f), new Vector2(360f, 120f));
            UiFactory.Button("Menu", panel, lang.Tr("menu"), Palette.ButtonAlt, 46, () => onMenu())
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(200f, 100f), new Vector2(360f, 120f));

            screen.StartCoroutine(Tween.Scale(panel, 0.7f, 1f, 0.25f, Tween.EaseOutBack));
            return screen;
        }
    }
}
