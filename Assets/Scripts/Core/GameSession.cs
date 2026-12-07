using System;
using System.Collections.Generic;
using System.Linq;

namespace WordsBlocks.Core
{
    /// <summary>Один шаг каскада: найденные совпадения, удалённые клетки и сдвиг кубиков.</summary>
    public sealed class CascadeStep
    {
        /// <summary>Шаг — это действие бустера (а не совпадение): совпадений нет, только удаление.</summary>
        public bool IsBooster;

        /// <summary>Очки за этот шаг и номер звена в цепочке (1 — первое совпадение, 2+ — комбо).</summary>
        public int Score;
        public int Chain;

        public List<Match> Matches { get; } = new List<Match>();
        public List<Block> Removed { get; } = new List<Block>();
        public List<BlockMove> Moves { get; } = new List<BlockMove>();
    }

    /// <summary>Итог хода: выстрела (Block != null) или применения бустера (Booster != null).</summary>
    public sealed class ShotResult
    {
        public Block Block;
        public CellPos Landed;
        public BoosterType? Booster;
        public int WinBonus;
        public List<CascadeStep> Steps { get; } = new List<CascadeStep>();
        public int ScoreGained;
        /// <summary>Ход собрал целевое слово (игра при этом продолжается — нужно выдать новую цель).</summary>
        public bool Won;
        public bool Lost;
    }

    /// <summary>Логика раунда без зависимости от Unity: выстрел → совпадения → каскад → победа/поражение.</summary>
    public sealed class GameSession
    {
        private readonly IWordLookup _words;
        private readonly LetterGenerator _letters;
        private readonly Random _random;
        private readonly MatchRules _rules;
        private readonly Queue<(char letter, int color)> _scripted = new Queue<(char, int)>();
        private readonly List<char> _alphabet = new List<char>();
        private int _nextId;

        public DifficultySettings Settings { get; }
        public GridModel Grid { get; }
        public string Target { get; private set; }
        public Block Next { get; private set; }
        public int Score { get; private set; }
        public int Shots { get; private set; }
        public bool IsLost { get; private set; }

        /// <summary>Игра заканчивается только проигрышем (поле заполнено). Собранная цель сменяется новой.</summary>
        public bool IsOver => IsLost;

        /// <summary>Сколько целевых слов собрано за эту игру.</summary>
        public int Solved { get; private set; }

        /// <param name="scripted">Заранее заданные первые кубики (обучение); дальше — случайные.</param>
        public GameSession(DifficultySettings settings, IWordLookup words, IReadOnlyDictionary<char, float> letterWeights,
            int maxWordLength, string target, Random random, IEnumerable<(char letter, int color)> scripted = null)
        {
            if (scripted != null)
                foreach (var b in scripted) _scripted.Enqueue(b);

            Settings = settings;
            _words = words;
            _random = random;
            Target = target;
            Grid = new GridModel(settings.Columns, settings.Rows);
            _rules = new MatchRules
            {
                MinWordLength = settings.MinWordLength,
                MaxWordLength = Math.Min(maxWordLength, Math.Max(settings.Columns, settings.Rows)),
                SameColorToClear = settings.SameColorToClear,
                SameLetterToClear = settings.SameLetterToClear,
                ReadBottomToTop = settings.ReadBottomToTop,
                ReadRightToLeft = settings.ReadRightToLeft,
            };
            foreach (var pair in letterWeights)
                if (pair.Value > 0f) _alphabet.Add(pair.Key);
            _letters = new LetterGenerator(letterWeights, random, settings.TargetLetterBoost, settings.TargetLetterChance);
            _letters.SetTarget(target);
            Next = CreateBlock();
        }

        /// <summary>Восстановить счётчики игры из сохранения (поле — через AddPreset, следующий кубик — через scripted).</summary>
        public void RestoreProgress(int solved, int score, int shots)
        {
            Solved = solved;
            Score = score;
            Shots = shots;
        }

        /// <summary>Поставить кубик заранее (обучение). Столбец должен оставаться заполненным сверху без дыр.</summary>
        public Block AddPreset(int col, int row, char letter, int color)
        {
            var block = new Block(_nextId++, letter, color);
            Grid[col, row] = block;
            return block;
        }

        public bool CanShoot(int column) =>
            !IsOver && column >= 0 && column < Grid.Columns && !Grid.IsColumnFull(column);

        public ShotResult Shoot(int column)
        {
            if (!CanShoot(column)) return null;

            var result = new ShotResult { Block = Next };
            var row = Grid.Place(column, Next);
            result.Landed = new CellPos(column, row);
            Shots++;
            Resolve(result);
            // Следующий кубик — по полю ПОСЛЕ каскада, чтобы подсказка учитывала исчезнувшие плитки.
            Next = CreateBlock();
            return result;
        }

        /// <summary>Новая цель после того, как предыдущая собрана. Буквы новой цели начинают выпадать чаще.</summary>
        public void SetTarget(string target)
        {
            Target = target;
            _letters.SetTarget(target);
        }

        /// <summary>Есть ли что убирать бустером в выбранной клетке/строке/столбце.</summary>
        public bool CanUseBooster(BoosterType type, CellPos target) => !IsOver && BoosterCells(type, target).Count > 0;

        /// <summary>Применить бустер. target: клетка (молоток), строка target.Row (стрела) или столбец target.Col (пушка).</summary>
        public ShotResult UseBooster(BoosterType type, CellPos target)
        {
            if (IsOver) return null;
            var cells = BoosterCells(type, target);
            if (cells.Count == 0) return null;

            var result = new ShotResult { Booster = type, Landed = target };
            var step = new CascadeStep { IsBooster = true };
            foreach (var p in cells) step.Removed.Add(Grid[p]);
            Grid.Remove(cells);
            step.Moves.AddRange(Grid.ApplyGravity());
            result.Steps.Add(step);
            Resolve(result);
            return result;
        }

        private List<CellPos> BoosterCells(BoosterType type, CellPos target)
        {
            var cells = new List<CellPos>();
            switch (type)
            {
                case BoosterType.Hammer:
                    if (InGrid(target) && Grid[target] != null) cells.Add(target);
                    break;
                case BoosterType.Row:
                    if (target.Row >= 0 && target.Row < Grid.Rows)
                        for (var c = 0; c < Grid.Columns; c++)
                            if (Grid[c, target.Row] != null) cells.Add(new CellPos(c, target.Row));
                    break;
                case BoosterType.Column:
                    if (target.Col >= 0 && target.Col < Grid.Columns)
                        for (var r = 0; r < Grid.Rows; r++)
                            if (Grid[target.Col, r] != null) cells.Add(new CellPos(target.Col, r));
                    break;
            }
            return cells;
        }

        private bool InGrid(CellPos p) => p.Col >= 0 && p.Col < Grid.Columns && p.Row >= 0 && p.Row < Grid.Rows;

        /// <summary>Каскад совпадений после изменения поля, затем проверка победы/поражения.</summary>
        private void Resolve(ShotResult result)
        {
            var chain = 0;
            while (true)
            {
                var matches = MatchFinder.Find(Grid, _words, _rules, Target);
                if (matches.Count == 0) break;
                chain++;

                var step = new CascadeStep { Chain = chain, Score = ScoreFor(matches) * chain };
                step.Matches.AddRange(matches);
                var cells = new HashSet<CellPos>(matches.SelectMany(m => m.Cells));
                foreach (var p in cells) step.Removed.Add(Grid[p]);
                Grid.Remove(cells);
                step.Moves.AddRange(Grid.ApplyGravity());
                result.Steps.Add(step);

                result.ScoreGained += step.Score;
                if (matches.Any(m => m.Kind == MatchKind.Word && m.Word == Target)) result.Won = true;
            }

            if (result.Won)
            {
                result.WinBonus = Target.Length * BoosterConfig.WinBonusPerLetter;
                result.ScoreGained += result.WinBonus;
                Solved++;
            }
            else if (Grid.IsFull)
            {
                IsLost = true;
            }

            Score += result.ScoreGained;
            result.Lost = IsLost;
        }

        private static int ScoreFor(List<Match> matches)
        {
            var score = 0;
            foreach (var m in matches)
                score += m.Kind == MatchKind.Word ? m.Cells.Count * m.Cells.Count * 10 : m.Cells.Count * 5;
            return score;
        }

        private Block CreateBlock()
        {
            if (_scripted.Count > 0)
            {
                var (letter, color) = _scripted.Dequeue();
                return new Block(_nextId++, letter, color);
            }
            // Иногда — «полезный» кубик, с которым в каком-то столбце сразу будет совпадение.
            if (_random.NextDouble() < Settings.MatchAssistChance)
            {
                var hint = BlockAdvisor.Pick(
                    BlockAdvisor.Suggest(Grid, _words, _rules, Target, _alphabet, Settings.ColorCount), _random);
                if (hint is BlockAdvisor.Suggestion h)
                    return new Block(_nextId++, h.Letter ?? _letters.Next(), h.Color ?? _random.Next(Settings.ColorCount));
            }

            return new Block(_nextId++, _letters.Next(), _random.Next(Settings.ColorCount));
        }
    }
}
