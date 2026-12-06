using System;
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
}
