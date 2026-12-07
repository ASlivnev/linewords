using System;
using System.Collections.Generic;

namespace WordsBlocks.Core
{
    /// <summary>
    /// Подсказывает «полезный» следующий кубик: такой, который в каком-то столбце сразу даст совпадение —
    /// допишет слово (цель — в приоритете), станет третьим кубиком того же цвета или третьей одинаковой буквой.
    /// Игроку всё равно нужно найти правильный столбец.
    /// </summary>
    public static class BlockAdvisor
    {
        public readonly struct Suggestion
        {
            /// <summary>Нужная буква или null (любая).</summary>
            public readonly char? Letter;

            /// <summary>Нужный цвет или null (любой).</summary>
            public readonly int? Color;

            public readonly float Weight;

            public Suggestion(char? letter, int? color, float weight)
            {
                Letter = letter;
                Color = color;
                Weight = weight;
            }
        }

        // Веса: собрать цель > слово > цвет > одинаковые буквы.
        private const float TargetWeight = 8f;
        private const float WordWeight = 3f;
        private const float ColorWeight = 2f;
        private const float SameLetterWeight = 1.5f;

        public static List<Suggestion> Suggest(GridModel grid, IWordLookup words, MatchRules rules, string target,
            IEnumerable<char> alphabet, int colorCount)
        {
            var result = new List<Suggestion>();
            var letters = new List<char>(alphabet);

            for (var col = 0; col < grid.Columns; col++)
            {
                var row = grid.LandingRow(col);
                if (row < 0) continue;

                // Слова: какие буквы в этой клетке допишут слово по горизонтали или вертикали.
                foreach (var letter in letters)
                {
                    var hit = WordAt(grid, words, rules, target, col, row, letter);
                    if (hit == WordHit.Target) result.Add(new Suggestion(letter, null, TargetWeight));
                    else if (hit == WordHit.Word) result.Add(new Suggestion(letter, null, WordWeight));
                }

                // Цвета: станет ли кубик этого цвета N-м подряд.
                for (var color = 0; color < colorCount; color++)
                    if (RunLength(grid, col, row, b => b.Color == color) >= rules.SameColorToClear)
                        result.Add(new Suggestion(null, color, ColorWeight));

                // Одинаковые буквы: соседние буквы, которые станут N-й подряд.
                foreach (var letter in NeighborLetters(grid, col, row))
                    if (RunLength(grid, col, row, b => b.Letter == letter) >= rules.SameLetterToClear)
                        result.Add(new Suggestion(letter, null, SameLetterWeight));
            }

            return result;
        }

        /// <summary>Случайная подсказка с учётом весов, или null, если подсказок нет.</summary>
        public static Suggestion? Pick(List<Suggestion> suggestions, Random random)
        {
            if (suggestions.Count == 0) return null;
            var total = 0f;
            foreach (var s in suggestions) total += s.Weight;
            var x = (float)random.NextDouble() * total;
            foreach (var s in suggestions)
            {
                x -= s.Weight;
                if (x <= 0f) return s;
            }
            return suggestions[suggestions.Count - 1];
        }

        private enum WordHit
        {
            None,
            Word,
            Target,
        }

        private static WordHit WordAt(GridModel grid, IWordLookup words, MatchRules rules, string target,
            int col, int row, char letter)
        {
            var best = WordHit.None;

            // Горизонталь: непрерывный отрезок строки вокруг новой клетки.
            var left = col;
            while (left - 1 >= 0 && grid[left - 1, row] != null) left--;
            var right = col;
            while (right + 1 < grid.Columns && grid[right + 1, row] != null) right++;
            if (right > left)
            {
                var chars = new char[right - left + 1];
                for (var c = left; c <= right; c++) chars[c - left] = c == col ? letter : grid[c, row].Letter;
                best = Max(best, CheckLine(new string(chars), col - left, words, rules, target, rules.ReadRightToLeft));
            }

            // Вертикаль: кубики сверху (столбец заполнен от потолка) + новая клетка снизу.
            if (row > 0)
            {
                var chars = new char[row + 1];
                for (var r = 0; r < row; r++) chars[r] = grid[col, r].Letter;
                chars[row] = letter;
                best = Max(best, CheckLine(new string(chars), row, words, rules, target, rules.ReadBottomToTop));
            }

            return best;
        }

        /// <summary>Есть ли слово длины [min, max], проходящее через позицию pos.</summary>
        private static WordHit CheckLine(string text, int pos, IWordLookup words, MatchRules rules, string target,
            bool reversible)
        {
            var best = WordHit.None;
            var maxLen = Math.Min(rules.MaxWordLength, text.Length);
            for (var len = rules.MinWordLength; len <= maxLen; len++)
            for (var start = Math.Max(0, pos - len + 1); start <= pos && start + len <= text.Length; start++)
            {
                var w = text.Substring(start, len);
                best = Max(best, Classify(w, words, target));
                if (reversible)
                {
                    var arr = w.ToCharArray();
                    Array.Reverse(arr);
                    best = Max(best, Classify(new string(arr), words, target));
                }
                if (best == WordHit.Target) return best;
            }
            return best;
        }

        private static WordHit Classify(string w, IWordLookup words, string target)
        {
            if (target != null && w == target) return WordHit.Target;
            return words.Contains(w) ? WordHit.Word : WordHit.None;
        }

        private static WordHit Max(WordHit a, WordHit b) => (WordHit)Math.Max((int)a, (int)b);

        /// <summary>Длина самой длинной линии (по горизонтали или вертикали), если поставить подходящий кубик в (col,row).</summary>
        private static int RunLength(GridModel grid, int col, int row, Func<Block, bool> same)
        {
            var horizontal = 1;
            for (var c = col - 1; c >= 0 && grid[c, row] != null && same(grid[c, row]); c--) horizontal++;
            for (var c = col + 1; c < grid.Columns && grid[c, row] != null && same(grid[c, row]); c++) horizontal++;

            var vertical = 1;
            for (var r = row - 1; r >= 0 && grid[col, r] != null && same(grid[col, r]); r--) vertical++;

            return Math.Max(horizontal, vertical);
        }

        private static IEnumerable<char> NeighborLetters(GridModel grid, int col, int row)
        {
            var seen = new HashSet<char>();
            if (col > 0 && grid[col - 1, row] != null) seen.Add(grid[col - 1, row].Letter);
            if (col + 1 < grid.Columns && grid[col + 1, row] != null) seen.Add(grid[col + 1, row].Letter);
            if (row > 0 && grid[col, row - 1] != null) seen.Add(grid[col, row - 1].Letter);
            return seen;
        }
    }
}
