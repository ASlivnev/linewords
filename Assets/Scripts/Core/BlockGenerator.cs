using System;
using System.Collections.Generic;

namespace WordsBlocks.Core
{
    /// <summary>
    /// Выдаёт следующий кубик. Не «чистый рандом», а:
    /// <list type="bullet">
    /// <item>Мешок букв: в каждом мешке все буквы цели по разу + несколько частотных «лишних» букв, перемешано.
    /// Буквы цели гарантированно приходят, без длинных пустых серий.</item>
    /// <item>Помощь цели: если на поле начата цель, с вероятностью TargetAssistChance приходит буква, которая её продолжит.</item>
    /// <item>Цвета: буква цели не получает цвет, который в её месте собрал бы тройку и уничтожил бы слово;
    /// «лишняя» буква с вероятностью ColorAssistChance получает цвет, которым её можно убрать тройкой.</item>
    /// </list>
    /// </summary>
    public sealed class BlockGenerator
    {
        private readonly DifficultySettings _settings;
        private readonly LetterGenerator _filler;
        private readonly Random _random;
        private readonly List<char> _bag = new List<char>();
        private string _target = "";
        private bool _firstForTarget;

        public BlockGenerator(DifficultySettings settings, IReadOnlyDictionary<char, float> letterWeights, Random random)
        {
            _settings = settings;
            _random = random;
            _filler = new LetterGenerator(letterWeights, random);
        }

        /// <summary>Новая цель — мешок собирается заново под её буквы.</summary>
        public void SetTarget(string target)
        {
            _target = target ?? "";
            _bag.Clear();
            _firstForTarget = _target.Length > 0;
        }

        public (char letter, int color) Next(GridModel grid, MatchRules rules)
        {
            var letter = DrawLetter(grid);
            var isTargetLetter = _target.IndexOf(letter) >= 0;
            return (letter, PickColor(grid, rules, letter, isTargetLetter));
        }

        // ---------- Буквы ----------

        private char DrawLetter(GridModel grid)
        {
            if (_bag.Count == 0) RefillBag();

            // Помощь цели: буква, которая продолжит начатое на поле слово (из мешка, если она там есть).
            if (_target.Length > 0 && _random.NextDouble() < _settings.TargetAssistChance)
            {
                var (needed, progress) = BestTargetLetter(grid);
                if (progress >= 2)
                {
                    _bag.Remove(needed);
                    _firstForTarget = false;
                    return needed;
                }
            }

            // Первый кубик под новую цель — всегда одна из её букв (из мешка, чтобы не нарушать баланс).
            if (_firstForTarget)
            {
                _firstForTarget = false;
                var fromTarget = _bag.FindAll(ch => _target.IndexOf(ch) >= 0);
                if (fromTarget.Count > 0)
                {
                    var pick = fromTarget[_random.Next(fromTarget.Count)];
                    _bag.Remove(pick);
                    return pick;
                }
            }

            var i = _random.Next(_bag.Count);
            var letter = _bag[i];
            _bag.RemoveAt(i);
            return letter;
        }

        private void RefillBag()
        {
            foreach (var ch in _target) _bag.Add(ch);
            for (var i = 0; i < Math.Max(0, _settings.FillerPerBag); i++)
            {
                // «Лишние» буквы — по частотности языка, но не из цели (иначе это не мусор, а помощь).
                var ch = _filler.Next();
                for (var attempt = 0; attempt < 5 && _target.IndexOf(ch) >= 0; attempt++) ch = _filler.Next();
                _bag.Add(ch);
            }
        }

        /// <summary>
        /// Какая буква цели больше всего продвинет уже начатое слово: в какой-то клетке приземления
        /// образует непрерывный кусок цели длиной progress (по горизонтали или вертикали, с учётом чтения снизу вверх).
        /// </summary>
        public (char letter, int progress) BestTargetLetter(GridModel grid)
        {
            var bestLetter = '\0';
            var bestProgress = 0;
            if (_target.Length == 0) return (bestLetter, 0);

            for (var col = 0; col < grid.Columns; col++)
            {
                var row = grid.LandingRow(col);
                if (row < 0) continue;
                foreach (var letter in _target)
                {
                    var p = TargetProgressAt(grid, col, row, letter, _target);
                    if (p > bestProgress)
                    {
                        bestProgress = p;
                        bestLetter = letter;
                    }
                }
            }
            return (bestLetter, bestProgress);
        }

        /// <summary>Длина самого длинного куска цели, проходящего через новую клетку (col,row) с буквой letter.</summary>
        public static int TargetProgressAt(GridModel grid, int col, int row, char letter, string target)
        {
            // Горизонталь: непрерывный отрезок строки вокруг клетки.
            var left = col;
            while (left - 1 >= 0 && grid[left - 1, row] != null) left--;
            var right = col;
            while (right + 1 < grid.Columns && grid[right + 1, row] != null) right++;
            var h = new char[right - left + 1];
            for (var c = left; c <= right; c++) h[c - left] = c == col ? letter : grid[c, row].Letter;
            var best = LongestTargetPiece(new string(h), col - left, target);

            // Вертикаль: кубики сверху + новая клетка; читается сверху вниз и снизу вверх.
            var v = new char[row + 1];
            for (var r = 0; r < row; r++) v[r] = grid[col, r].Letter;
            v[row] = letter;
            var vs = new string(v);
            best = Math.Max(best, LongestTargetPiece(vs, row, target));
            var rev = vs.ToCharArray();
            Array.Reverse(rev);
            best = Math.Max(best, LongestTargetPiece(new string(rev), 0, target));
            return best;
        }

        /// <summary>Самый длинный отрезок text, содержащий позицию pos и совпадающий с отрезком цели на том же смещении.</summary>
        private static int LongestTargetPiece(string text, int pos, string target)
        {
            var best = 0;
            // Сдвиг: позиция pos в тексте соответствует позиции k в цели.
            for (var k = 0; k < target.Length; k++)
            {
                if (text[pos] != target[k]) continue;
                var len = 1;
                for (int a = pos - 1, b = k - 1; a >= 0 && b >= 0 && text[a] == target[b]; a--, b--) len++;
                for (int a = pos + 1, b = k + 1; a < text.Length && b < target.Length && text[a] == target[b]; a++, b++) len++;
                best = Math.Max(best, len);
            }
            return best;
        }

        // ---------- Цвета ----------

        private int PickColor(GridModel grid, MatchRules rules, char letter, bool isTargetLetter)
        {
            var colors = _settings.ColorCount;
            if (isTargetLetter)
            {
                // Не даём букве цели цвет, который в «её» клетке соберёт тройку и сотрёт начатое слово.
                var cell = BestCellFor(grid, letter);
                if (cell.HasValue)
                {
                    var safe = new List<int>();
                    for (var k = 0; k < colors; k++)
                        if (ColorRunAt(grid, cell.Value.col, cell.Value.row, k) < rules.SameColorToClear) safe.Add(k);
                    if (safe.Count > 0) return safe[_random.Next(safe.Count)];
                }
                return _random.Next(colors);
            }

            // «Лишняя» буква: часто — цвет, которым её можно сразу убрать тройкой.
            if (_random.NextDouble() < _settings.ColorAssistChance)
            {
                var useful = new List<int>();
                for (var col = 0; col < grid.Columns; col++)
                {
                    var row = grid.LandingRow(col);
                    if (row < 0) continue;
                    for (var k = 0; k < colors; k++)
                        if (ColorRunAt(grid, col, row, k) >= rules.SameColorToClear && !useful.Contains(k)) useful.Add(k);
                }
                if (useful.Count > 0) return useful[_random.Next(useful.Count)];
            }
            return _random.Next(colors);
        }

        /// <summary>Клетка, где буква цели даёт наибольший прогресс (null — прогресса нет нигде).</summary>
        private (int col, int row)? BestCellFor(GridModel grid, char letter)
        {
            (int, int)? best = null;
            var bestProgress = 1;
            for (var col = 0; col < grid.Columns; col++)
            {
                var row = grid.LandingRow(col);
                if (row < 0) continue;
                var p = TargetProgressAt(grid, col, row, letter, _target);
                if (p > bestProgress)
                {
                    bestProgress = p;
                    best = (col, row);
                }
            }
            return best;
        }

        /// <summary>Длина линии одного цвета через (col,row), если поставить туда кубик цвета color.</summary>
        public static int ColorRunAt(GridModel grid, int col, int row, int color)
        {
            var horizontal = 1;
            for (var c = col - 1; c >= 0 && grid[c, row] != null && grid[c, row].Color == color; c--) horizontal++;
            for (var c = col + 1; c < grid.Columns && grid[c, row] != null && grid[c, row].Color == color; c++) horizontal++;
            var vertical = 1;
            for (var r = row - 1; r >= 0 && grid[col, r] != null && grid[col, r].Color == color; r--) vertical++;
            return Math.Max(horizontal, vertical);
        }
    }
}
