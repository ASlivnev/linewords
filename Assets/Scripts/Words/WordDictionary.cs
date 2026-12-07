using System;
using System.Collections.Generic;
using WordsBlocks.Core;

namespace WordsBlocks.Words
{
    public sealed class WordDictionary : IWordLookup
    {
        private readonly Dictionary<string, string> _definitions;
        private readonly List<string> _targets;
        private readonly HashSet<string> _common = new HashSet<string>(StringComparer.Ordinal);

        public int Count => _definitions.Count;
        public int MinLength { get; } = int.MaxValue;
        public int MaxLength { get; }
        public IReadOnlyList<string> Targets => _targets;

        /// <summary>
        /// Слова, которые засчитываются на поле: только распространённые (ДОМ, КОТ, ВОДА…). Редкие слова
        /// остаются в словаре ради толкований, но не срабатывают случайно. Цель засчитывается всегда (MatchFinder).
        /// </summary>
        public IWordLookup Board { get; }

        private sealed class CommonLookup : IWordLookup
        {
            private readonly HashSet<string> _set;
            public CommonLookup(HashSet<string> set) => _set = set;
            public bool Contains(string word) => _set.Contains(word);
        }

        public WordDictionary(WordsJson data)
        {
            _definitions = new Dictionary<string, string>(data.words?.Length ?? 0, StringComparer.Ordinal);
            if (data.words != null)
            {
                foreach (var e in data.words)
                {
                    if (string.IsNullOrEmpty(e.w)) continue;
                    var w = Normalize(e.w);
                    _definitions[w] = e.d ?? string.Empty;
                    MaxLength = Math.Max(MaxLength, w.Length);
                    MinLength = Math.Min(MinLength, w.Length);
                }
            }

            if (data.common != null)
                foreach (var w in data.common)
                    if (!string.IsNullOrEmpty(w)) _common.Add(Normalize(w));
            // Старый формат без списка — засчитываем весь словарь.
            Board = _common.Count > 0 ? new CommonLookup(_common) : (IWordLookup)this;

            _targets = new List<string>();
            if (data.targets != null)
                foreach (var t in data.targets)
                    if (!string.IsNullOrEmpty(t)) _targets.Add(Normalize(t));
        }

        public static string Normalize(string word) => word.Trim().ToUpperInvariant().Replace('Ё', 'Е');

        public bool Contains(string word) => _definitions.ContainsKey(word);

        public bool TryGetDefinition(string word, out string definition) =>
            _definitions.TryGetValue(word, out definition);

        /// <summary>Все возможные целевые слова длины [minLength, maxLength].</summary>
        public List<string> TargetPool(int minLength, int maxLength)
        {
            var pool = new List<string>();
            foreach (var t in _targets)
                if (t.Length >= minLength && t.Length <= maxLength) pool.Add(t);

            if (pool.Count == 0)
                foreach (var w in _definitions.Keys)
                    if (w.Length >= minLength && w.Length <= maxLength) pool.Add(w);

            return pool;
        }

        /// <summary>Случайное целевое слово длины [minLength, maxLength] (без учёта повторов).</summary>
        public string PickTarget(int minLength, int maxLength, Random random)
        {
            var pool = TargetPool(minLength, maxLength);
            return pool.Count == 0 ? null : pool[random.Next(pool.Count)];
        }
    }
}
