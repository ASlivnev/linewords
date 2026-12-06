using System;
using System.Collections.Generic;

namespace WordsBlocks.Core
{
    /// <summary>
    /// Выдаёт случайные буквы с весами (частотность языка). Буквы целевого слова
    /// выпадают чаще в <see cref="TargetBoost"/> раз, плюс с вероятностью
    /// <see cref="TargetLetterChance"/> буква берётся прямо из целевого слова.
    /// </summary>
    public sealed class LetterGenerator
    {
        private readonly IReadOnlyDictionary<char, float> _baseWeights;
        private readonly Random _random;
        private readonly List<char> _letters = new List<char>();
        private readonly List<float> _cumulative = new List<float>();
        private float _total;
        private string _target;

        public float TargetBoost { get; }
        public float TargetLetterChance { get; }

        public LetterGenerator(IReadOnlyDictionary<char, float> weights, Random random, float targetBoost = 1f,
            float targetLetterChance = 0f)
        {
            if (weights == null || weights.Count == 0) throw new ArgumentException("Empty alphabet", nameof(weights));
            _baseWeights = weights;
            _random = random;
            TargetBoost = targetBoost;
            TargetLetterChance = targetLetterChance;
            SetTarget(null);
        }

        public void SetTarget(string target)
        {
            _target = string.IsNullOrEmpty(target) ? null : target;
            _letters.Clear();
            _cumulative.Clear();
            _total = 0f;
            foreach (var pair in _baseWeights)
            {
                var w = pair.Value;
                if (w <= 0f) continue;
                if (target != null && target.IndexOf(pair.Key) >= 0) w *= TargetBoost;
                _total += w;
                _letters.Add(pair.Key);
                _cumulative.Add(_total);
            }
        }

        public char Next()
        {
            if (_target != null && _random.NextDouble() < TargetLetterChance)
                return _target[_random.Next(_target.Length)];

            var x = (float)_random.NextDouble() * _total;
            var i = _cumulative.BinarySearch(x);
            if (i < 0) i = ~i;
            return _letters[Math.Min(i, _letters.Count - 1)];
        }
    }
}
