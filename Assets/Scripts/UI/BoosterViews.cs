using System;
using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.Core;
using WordsBlocks.View;
using WordsBlocks.Words;

namespace WordsBlocks.UI
{
    /// <summary>Панель бустеров: молоток, стрела, пушка. Значок показывает количество или «+» (купить).</summary>
    public sealed class BoosterBar : MonoBehaviour
    {
        private const float MaxButtonSize = 150f;
        private const float Gap = 36f;

        private readonly Image[] _backgrounds = new Image[BoosterConfig.All.Length];
        private readonly Image[] _badges = new Image[BoosterConfig.All.Length];
        private readonly Text[] _counts = new Text[BoosterConfig.All.Length];
        private readonly RectTransform[] _buttons = new RectTransform[BoosterConfig.All.Length];
        private RectTransform _bounds;

        /// <summary>Прямоугольник вокруг кнопок — для подсветки в обучении.</summary>
        public RectTransform Bounds => _bounds;

        public static BoosterBar Create(Transform parent, Action<BoosterType> onClick)
        {
            var rt = UiFactory.Rect("Boosters", parent).Stretch();
            var bar = rt.gameObject.AddComponent<BoosterBar>();
            bar._bounds = UiFactory.Rect("Bounds", rt);

            foreach (var type in BoosterConfig.All)
            {
                var t = type;
                var i = (int)type;
                var btn = UiFactory.IconButton($"Booster_{type}", rt, Icon(type), Palette.ButtonAlt, () => onClick(t), out _);
                bar._buttons[i] = (RectTransform)btn.transform;
                bar._backgrounds[i] = btn.GetComponent<Image>();

                bar._badges[i] = UiFactory.Image("Badge", btn.transform, Color.white, false);
                bar._badges[i].preserveAspect = true;
                var badgeRt = bar._badges[i].rectTransform;
                badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(1f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 0.5f);
                badgeRt.anchoredPosition = new Vector2(-12f, -12f);
                badgeRt.sizeDelta = new Vector2(56f, 56f);
                bar._counts[i] = UiFactory.Text("Count", badgeRt, "", 36, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                bar._counts[i].rectTransform.Stretch();
            }
            return bar;
        }

        public static Sprite Icon(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Hammer: return Icons.Hammer;
                case BoosterType.Row: return Icons.Arrow;
                default: return Icons.Cannon;
            }
        }

        public void Refresh(Wallet wallet, BoosterType? active)
        {
            foreach (var type in BoosterConfig.All)
            {
                var i = (int)type;
                var count = wallet.Available(type);
                _counts[i].text = count > 0 ? count.ToString() : "+";
                // Значок — маленькая плитка: красный кружок с числом (как уведомление) или зелёный «+».
                _badges[i].sprite = CandyArt.Tile(count > 0 ? 0 : 2);
                _backgrounds[i].sprite = CandyArt.Button(active == type ? Palette.Accent : Palette.ButtonAlt);
            }
        }

        /// <summary>Кнопки в ряд по центру прямоугольника area (координаты родителя, от центра).</summary>
        public void Layout(Rect area)
        {
            var n = _buttons.Length;
            var size = Mathf.Min(MaxButtonSize, area.height, (area.width - Gap * (n - 1)) / n);
            var total = size * n + Gap * (n - 1);
            for (var i = 0; i < n; i++)
            {
                var x = area.center.x - total * 0.5f + size * 0.5f + i * (size + Gap);
                _buttons[i].Place(new Vector2(0.5f, 0.5f), new Vector2(x, area.center.y), Vector2.one * size);
            }
            _bounds.Place(new Vector2(0.5f, 0.5f), area.center, new Vector2(total, size));
        }
    }

    /// <summary>Окно покупки бустера: за очки или за рекламу.</summary>
    public sealed class BoosterShop : MonoBehaviour
    {
        public static BoosterShop Create(Transform parent, LanguagePack lang, BoosterType type, Wallet wallet,
            bool rewardedAvailable, Action onBuy, Action<Action<bool>> onWatchAd, Action onClose)
        {
            var overlay = UiFactory.Image("BoosterShop", parent, Palette.Overlay, false);
            overlay.rectTransform.Bleed();
            overlay.raycastTarget = true;
            var shop = overlay.gameObject.AddComponent<BoosterShop>();

            var area = UiFactory.Rect("Area", overlay.transform);
            area.Stretch();
            area.offsetMin = new Vector2(600f, 600f);
            area.offsetMax = new Vector2(-600f, -600f);
            var fit = UiFactory.Rect("Fit", area);
            FitToParent.Attach(fit, new Vector2(860f, 900f));

            var panel = UiFactory.Panel("Panel", fit, Palette.Panel).rectTransform;
            panel.Stretch();

            var key = "booster_" + type.ToString().ToLowerInvariant();
            UiFactory.Text("Title", panel, lang.Tr(key), 70, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(780f, 100f));

            var icon = UiFactory.Image("Icon", panel, Color.white, false);
            icon.sprite = BoosterBar.Icon(type);
            icon.preserveAspect = true;
            icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(150f, 150f));

            UiFactory.Text("Desc", panel, lang.Tr(key + "_desc"), 40, Palette.Text)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(780f, 100f));

            var price = BoosterConfig.Price(type);
            var canAfford = wallet.CanAfford(type);
            var pointsLine = canAfford
                ? lang.Tr("your_points", wallet.Points)
                : lang.Tr("not_enough", price - wallet.Points);
            UiFactory.Text("Points", panel, pointsLine, 36, Palette.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(780f, 60f));

            var buy = UiFactory.Button("Buy", panel, lang.Tr("buy_for", price), canAfford ? Palette.Button : Palette.Hex(0x8C88AA),
                44, () => onBuy());
            buy.interactable = canAfford;
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 370f), new Vector2(620f, 110f));

            if (rewardedAvailable)
            {
                Button ad = null;
                ad = UiFactory.Button("Ad", panel, lang.Tr("watch_ad"), Palette.BlockColor(2), 44, () =>
                {
                    ad.interactable = false;
                    onWatchAd(ok =>
                    {
                        if (shop == null) return;
                        if (ok) return; // окно закроет вызывающий код после выдачи награды
                        ad.GetComponentInChildren<Text>().text = lang.Tr("ad_unavailable");
                    });
                }, out _);
                ad.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(620f, 110f));
            }

            UiFactory.Button("Cancel", panel, lang.Tr("cancel"), Palette.ButtonAlt, 40, () => onClose())
                .GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(400f, 100f));

            shop.StartCoroutine(Tween.Scale(panel, 0.7f, 1f, 0.22f, Tween.EaseOutBack));
            return shop;
        }
    }
}
