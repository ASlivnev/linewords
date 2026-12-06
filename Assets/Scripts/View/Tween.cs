using System;
using System.Collections;
using UnityEngine;

namespace WordsBlocks.View
{
    /// <summary>Минимальные твины на корутинах (без внешних пакетов).</summary>
    public static class Tween
    {
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            ease ??= EaseOutCubic;
            for (var t = 0f; t < duration; t += Time.deltaTime)
            {
                step(ease(t / duration));
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator Move(RectTransform rt, Vector2 to, float duration, Func<float, float> ease = null)
        {
            var from = rt.anchoredPosition;
            return Run(duration, k => { if (rt) rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k); }, ease);
        }

        public static IEnumerator Scale(Transform tr, float from, float to, float duration, Func<float, float> ease = null) =>
            Run(duration, k => { if (tr) tr.localScale = Vector3.one * Mathf.LerpUnclamped(from, to, k); }, ease);

        public static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);
        public static float EaseInCubic(float x) => x * x * x;

        public static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
