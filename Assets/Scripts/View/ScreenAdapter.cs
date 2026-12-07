using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WordsBlocks.View
{
    /// <summary>
    /// Следит за размером экрана, ориентацией и safe area (вырезы/«чёлки»).
    /// Переключает эталонное разрешение канваса под портрет/альбом и сообщает об изменениях.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class ScreenAdapter : MonoBehaviour
    {
        private static readonly Vector2 PortraitReference = new Vector2(1080f, 1920f);
        private static readonly Vector2 LandscapeReference = new Vector2(1920f, 1080f);

        private CanvasScaler _scaler;
        private Vector2Int _screenSize;
        private Rect _safeArea;
        private int _notifyInFrames = -1;

        /// <summary>Контейнер внутри safe area — сюда кладётся весь интерфейс.</summary>
        public RectTransform SafeRoot { get; private set; }

        public bool IsLandscape { get; private set; }

        /// <summary>Вызывается после того, как канвас пересчитал размеры под новый экран.</summary>
        public event Action Changed;

        public static ScreenAdapter Create(Transform parent)
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var adapter = go.AddComponent<ScreenAdapter>();
            adapter._scaler = go.GetComponent<CanvasScaler>();
            adapter._scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            adapter._scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            UiFactory.GradientBackground("Background", go.transform).rectTransform.Stretch();
            var bokeh = UiFactory.Rect("Bokeh", go.transform).Stretch();
            bokeh.gameObject.AddComponent<BackgroundBokeh>();
            adapter.SafeRoot = UiFactory.Rect("SafeArea", go.transform);
            adapter.Apply();
            return adapter;
        }

        private void Update()
        {
            if (Screen.width != _screenSize.x || Screen.height != _screenSize.y || Screen.safeArea != _safeArea)
                Apply();

            // Канвас пересчитывает масштаб в своём Update — сообщаем подписчикам кадром позже.
            if (_notifyInFrames >= 0 && _notifyInFrames-- == 0)
            {
                Canvas.ForceUpdateCanvases();
                Changed?.Invoke();
            }
        }

        private void Apply()
        {
            _screenSize = new Vector2Int(Screen.width, Screen.height);
            _safeArea = Screen.safeArea;
            IsLandscape = Screen.width > Screen.height;
            _scaler.referenceResolution = IsLandscape ? LandscapeReference : PortraitReference;

            var w = Mathf.Max(1f, Screen.width);
            var h = Mathf.Max(1f, Screen.height);
            SafeRoot.anchorMin = new Vector2(_safeArea.xMin / w, _safeArea.yMin / h);
            SafeRoot.anchorMax = new Vector2(_safeArea.xMax / w, _safeArea.yMax / h);
            SafeRoot.offsetMin = Vector2.zero;
            SafeRoot.offsetMax = Vector2.zero;
            _notifyInFrames = 1;
        }
    }

    /// <summary>Равномерно масштабирует блок фиксированного «дизайн-размера», чтобы он влез в родителя.</summary>
    public sealed class FitToParent : MonoBehaviour
    {
        public Vector2 DesignSize;
        public float Padding = 30f;
        public float MaxScale = 1f;

        public static FitToParent Attach(RectTransform rt, Vector2 designSize, float maxScale = 1f)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = designSize;
            var fit = rt.gameObject.AddComponent<FitToParent>();
            fit.DesignSize = designSize;
            fit.MaxScale = maxScale;
            fit.LateUpdate();
            return fit;
        }

        private void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var size = parent.rect.size - Vector2.one * (Padding * 2f);
            if (size.x <= 0f || size.y <= 0f) return;
            var s = Mathf.Min(MaxScale, Mathf.Min(size.x / DesignSize.x, size.y / DesignSize.y));
            if (!Mathf.Approximately(transform.localScale.x, s)) transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Светящиеся круги, медленно плывущие вверх по фону.</summary>
    public sealed class BackgroundBokeh : MonoBehaviour
    {
        private const int Count = 16;

        private struct Bubble
        {
            public RectTransform Rect;
            public float Speed;
            public float Sway;
            public float Phase;
            public float BaseX;
        }

        private readonly List<Bubble> _bubbles = new List<Bubble>();
        private RectTransform _rt;

        private void Start()
        {
            _rt = (RectTransform)transform;
            var size = _rt.rect.size;
            Color[] tints =
            {
                new Color(1f, 1f, 1f, 0.09f), new Color(1f, 0.6f, 0.9f, 0.1f), new Color(0.5f, 0.9f, 1f, 0.09f),
                new Color(1f, 0.9f, 0.5f, 0.07f),
            };
            for (var i = 0; i < Count; i++)
            {
                var img = UiFactory.Image("Bubble", transform, tints[i % tints.Length], false);
                img.sprite = CandyArt.SoftCircle;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                var d = UnityEngine.Random.Range(140f, 460f);
                rt.sizeDelta = new Vector2(d, d);
                var x = UnityEngine.Random.Range(-0.5f, 0.5f) * size.x;
                rt.anchoredPosition = new Vector2(x, UnityEngine.Random.Range(-0.5f, 0.5f) * size.y);
                _bubbles.Add(new Bubble
                {
                    Rect = rt,
                    Speed = UnityEngine.Random.Range(14f, 40f),
                    Sway = UnityEngine.Random.Range(20f, 60f),
                    Phase = UnityEngine.Random.Range(0f, 6.28f),
                    BaseX = x,
                });
            }
        }

        private void Update()
        {
            var size = _rt.rect.size;
            var t = Time.unscaledTime;
            for (var i = 0; i < _bubbles.Count; i++)
            {
                var b = _bubbles[i];
                var p = b.Rect.anchoredPosition;
                p.y += b.Speed * Time.unscaledDeltaTime;
                var r = b.Rect.sizeDelta.y * 0.5f;
                if (p.y - r > size.y * 0.5f)
                {
                    p.y = -size.y * 0.5f - r;
                    b.BaseX = UnityEngine.Random.Range(-0.5f, 0.5f) * size.x;
                }
                p.x = b.BaseX + Mathf.Sin(t * 0.3f + b.Phase) * b.Sway;
                b.Rect.anchoredPosition = p;
                _bubbles[i] = b;
            }
        }
    }
}
