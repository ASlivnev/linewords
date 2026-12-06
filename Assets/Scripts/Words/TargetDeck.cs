using System;
using System.Collections.Generic;
using System.Linq;

namespace WordsBlocks.Words
{
    /// <summary>
    /// «Колода» целевых слов: слово не повторяется, пока не выпадут все остальные.
    /// Использованные слова передаются извне, чтобы их можно было сохранять между запусками.
    /// </summary>
    public sealed class TargetDeck
    {
        private readonly List<string> _pool;
        private readonly HashSet<string> _used;
        private readonly Random _random;

        public IReadOnlyCollection<string> Used => _used;
        public int Remaining => _pool.Count(w => !_used.Contains(w));

        public TargetDeck(IEnumerable<string> pool, IEnumerable<string> used, Random random)
        {
            _pool = pool.Distinct().ToList();
            _random = random;
            // Слова, которых больше нет в словаре, из истории выбрасываем.
            var poolSet = new HashSet<string>(_pool);
            _used = new HashSet<string>(used?.Where(poolSet.Contains) ?? Enumerable.Empty<string>());
        }

        /// <param name="last">Последнее загаданное слово — не выдаётся сразу после перетасовки.</param>
        public string Next(string last = null)
        {
            if (_pool.Count == 0) return null;

            var fresh = _pool.Where(w => !_used.Contains(w)).ToList();
            if (fresh.Count == 0)
            {
                _used.Clear();
                fresh = _pool.Where(w => w != last || _pool.Count == 1).ToList();
            }

            var word = fresh[_random.Next(fresh.Count)];
            _used.Add(word);
            return word;
        }
    }
}
