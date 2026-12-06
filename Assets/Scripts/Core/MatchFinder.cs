using System.Collections.Generic;
using System.Text;

namespace WordsBlocks.Core
{
    public interface IWordLookup
    {
        bool Contains(string word);
    }

    public enum MatchKind
    {
        Word,
        Color,
        Letter,
    }

    public sealed class Match
    {
        public MatchKind Kind { get; }
        public IReadOnlyList<CellPos> Cells { get; }

        /// <summary>Для MatchKind.Word — собранное слово.</summary>
        public string Word { get; }

        public Match(MatchKind kind, List<CellPos> cells, string word = null)
        {
            Kind = kind;
            Cells = cells;
            Word = word;
        }

        public override string ToString() => Kind == MatchKind.Word ? $"Word {Word}" : $"{Kind} x{Cells.Count}";
    }

    public sealed class MatchRules
    {
        public int MinWordLength = 3;
        public int MaxWordLength = 6;
        public int SameColorToClear = 3;
        public int SameLetterToClear = 3;

        /// <summary>По горизонтали слова читаются ещё и справа налево.</summary>
        public bool ReadRightToLeft;

        /// <summary>По вертикали слова читаются ещё и снизу вверх.</summary>
        public bool ReadBottomToTop = true;
    }

    /// <summary>
    /// Ищет совпадения по горизонтали (слева направо, опционально справа налево)
    /// и вертикали (сверху вниз, опционально снизу вверх):
    /// слова из словаря, N одинаковых цветов подряд, M одинаковых букв подряд (цепочка исчезает целиком).
    /// </summary>
    public static class MatchFinder
    {
        public static List<Match> Find(GridModel grid, IWordLookup words, MatchRules rules, string target = null)
        {
            var result = new List<Match>();
            var line = new List<CellPos>();

            for (var r = 0; r < grid.Rows; r++)
            {
                line.Clear();
                for (var c = 0; c < grid.Columns; c++) line.Add(new CellPos(c, r));
                ScanLine(grid, line, words, rules, target, rules.ReadRightToLeft, result);
            }

            for (var c = 0; c < grid.Columns; c++)
            {
                line.Clear();
                for (var r = 0; r < grid.Rows; r++) line.Add(new CellPos(c, r));
                ScanLine(grid, line, words, rules, target, rules.ReadBottomToTop, result);
            }

            return result;
        }

        private static void ScanLine(GridModel grid, List<CellPos> line, IWordLookup words, MatchRules rules,
            string target, bool reversible, List<Match> result)
        {
            // Делим линию на непрерывные отрезки из кубиков.
            var start = 0;
            while (start < line.Count)
            {
                if (grid[line[start]] == null)
                {
                    start++;
                    continue;
                }

                var end = start;
                while (end < line.Count && grid[line[end]] != null) end++;
                var segment = line.GetRange(start, end - start);
                FindRuns(grid, segment, rules, MatchKind.Color, result);
                FindRuns(grid, segment, rules, MatchKind.Letter, result);
                FindWords(grid, segment, words, rules, target, reversible, result);
                start = end;
            }
        }

        private static void FindRuns(GridModel grid, List<CellPos> segment, MatchRules rules, MatchKind kind,
            List<Match> result)
        {
            var i = 0;
            while (i < segment.Count)
            {
                var j = i + 1;
                while (j < segment.Count && SameKey(grid[segment[i]], grid[segment[j]], kind)) j++;
                var need = kind == MatchKind.Color ? rules.SameColorToClear : rules.SameLetterToClear;
                if (j - i >= need)
                    result.Add(new Match(kind, segment.GetRange(i, j - i)));
                i = j;
            }
        }

        private static bool SameKey(Block a, Block b, MatchKind kind) =>
            kind == MatchKind.Color ? a.Color == b.Color : a.Letter == b.Letter;

        private struct Candidate
        {
            public int Start;
            public int Length;
            public bool IsTarget;
            public bool Reversed;
            public string Word;
        }

        private static void FindWords(GridModel grid, List<CellPos> segment, IWordLookup words, MatchRules rules,
            string target, bool reversible, List<Match> result)
        {
            if (segment.Count < rules.MinWordLength) return;

            var sb = new StringBuilder(segment.Count);
            foreach (var p in segment) sb.Append(grid[p].Letter);
            var text = sb.ToString();
            var n = text.Length;

            var candidates = new List<Candidate>();
            var maxLen = System.Math.Min(rules.MaxWordLength, n);
            for (var len = rules.MinWordLength; len <= maxLen; len++)
            for (var s = 0; s + len <= n; s++)
            {
                TryAdd(text.Substring(s, len), s, len, false);
                if (reversible) TryAdd(Reverse(text.Substring(s, len)), s, len, true);
            }

            void TryAdd(string w, int start, int len, bool reversed)
            {
                var isTarget = target != null && w == target;
                if (isTarget || words.Contains(w))
                    candidates.Add(new Candidate { Start = start, Length = len, IsTarget = isTarget, Reversed = reversed, Word = w });
            }

            if (candidates.Count == 0) return;

            // Приоритет: целевое слово, длинное, прямое направление, левее/выше. Слова не перекрываются.
            candidates.Sort((a, b) =>
            {
                if (a.IsTarget != b.IsTarget) return a.IsTarget ? -1 : 1;
                if (a.Length != b.Length) return b.Length - a.Length;
                if (a.Reversed != b.Reversed) return a.Reversed ? 1 : -1;
                return a.Start - b.Start;
            });

            var used = new bool[n];
            foreach (var cand in candidates)
            {
                var free = true;
                for (var k = cand.Start; k < cand.Start + cand.Length; k++)
                    if (used[k]) { free = false; break; }
                if (!free) continue;

                for (var k = cand.Start; k < cand.Start + cand.Length; k++) used[k] = true;
                var cells = segment.GetRange(cand.Start, cand.Length);
                if (cand.Reversed) cells.Reverse(); // клетки в порядке чтения слова
                result.Add(new Match(MatchKind.Word, cells, cand.Word));
            }
        }

        private static string Reverse(string s)
        {
            var arr = s.ToCharArray();
            System.Array.Reverse(arr);
            return new string(arr);
        }
    }
}
