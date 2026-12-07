#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;
using WordsBlocks.View;

namespace WordsBlocks.UI
{
    /// <summary>
    /// Отладочная панель (клавиша P). Существует только в редакторе и Development-сборках:
    /// в релизе этот файл не компилируется.
    /// </summary>
    public sealed class DebugPanel : MonoBehaviour
    {
        public sealed class Actions
        {
            public Action ClearSaves;
            public Action AddPoints;
            public Action<string> SetLanguage;
            public IReadOnlyList<(string code, string name)> Languages;
            public Func<string> Info;
            public Func<bool> AdsDisabled;
            public Action ToggleAds;
        }

        private UnityEngine.UI.Text _info;
        private Func<string> _infoSource;
        private UnityEngine.UI.Text _adsLabel;
        private Func<bool> _adsDisabled;

        public static DebugPanel Create(Transform canvas, Actions actions)
        {
            var overlay = UiFactory.Image("DebugPanel", canvas, new Color(0f, 0f, 0f, 0.75f), false);
            overlay.rectTransform.Stretch();
            overlay.raycastTarget = true;
            var panel = overlay.gameObject.AddComponent<DebugPanel>();
            panel._infoSource = actions.Info;
            panel._adsDisabled = actions.AdsDisabled;

            var box = UiFactory.Rect("Fit", overlay.transform);
            FitToParent.Attach(box, new Vector2(760f, 1260f));
            var bg = UiFactory.Panel("Panel", box, new Color(0.12f, 0.08f, 0.25f, 0.97f));
            bg.rectTransform.Stretch();

            UiFactory.Text("Title", box, "DEBUG  (P — закрыть)", 44, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(700f, 70f));
            panel._info = UiFactory.Text("Info", box, "", 28, Palette.TextDim, TextAnchor.UpperLeft);
            panel._info.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(680f, 130f));

            var y = -300f;
            void AddButton(string label, Color color, Action onClick)
            {
                UiFactory.Button(label, box, label, color, 36, () => onClick())
                    .GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 100f));
                y -= 125f;
            }

            AddButton("Очистить PlayerPrefs / сохранения", Palette.BlockColor(0), actions.ClearSaves);
            foreach (var (code, name) in actions.Languages)
            {
                var c = code;
                AddButton($"Язык: {name} ({code})", Palette.Button, () => actions.SetLanguage(c));
            }
            AddButton("+1000 очков", Palette.BlockColor(2), actions.AddPoints);

            // Флажок: не показывать рекламу (межстраничная пропускается, за награду — награда сразу).
            UiFactory.Button("NoAds", box, "", Palette.ButtonAlt, 36, () => actions.ToggleAds(), out panel._adsLabel)
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 100f));
            y -= 125f;
            AddButton("Закрыть", Palette.ButtonAlt, panel.Close);

            panel.Refresh();
            return panel;
        }

        public void Refresh()
        {
            if (_info != null && _infoSource != null) _info.text = _infoSource();
            if (_adsLabel != null && _adsDisabled != null)
                _adsLabel.text = "Не показывать рекламу: " + (_adsDisabled() ? "ДА" : "НЕТ");
        }

        public void Close() => Destroy(gameObject);

        private void Update() => Refresh();
    }
}
#endif
