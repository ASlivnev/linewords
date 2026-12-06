using System;
using System.Collections.Generic;
using System.Linq;

namespace WordsBlocks.Core
{
    /// <summary>Один шаг каскада: найденные совпадения, удалённые клетки и сдвиг кубиков.</summary>
    public sealed class CascadeStep
    {
        public List<Match> Matches { get; } = new List<Match>();
        public List<Block> Removed { get; } = new List<Block>();
        public List<BlockMove> Moves { get; } = new List<BlockMove>();
    }

    public sealed class ShotResult
    {
        public Block Block;
        public CellPos Landed;
        public List<CascadeStep> Steps { get; } = new List<CascadeStep>();
        public int ScoreGained;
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
        private int _nextId;

        public DifficultySettings Settings { get; }
        public GridModel Grid { get; }
        public string Target { get; }
        public Block Next { get; private set; }
        public int Score { get; private set; }
        public int Shots { get; private set; }
        public bool IsWon { get; private set; }
        public bool IsLost { get; private set; }
        public bool IsOver => IsWon || IsLost;

        public GameSession(DifficultySettings settings, IWordLookup words, IReadOnlyDictionary<char, float> letterWeights,
            int maxWordLength, string target, Random random)
        {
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
            _letters = new LetterGenerator(letterWeights, random, settings.TargetLetterBoost, settings.TargetLetterChance);
            _letters.SetTarget(target);
            Next = CreateBlock();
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
            Next = CreateBlock();

            var chain = 0;
            while (true)
            {
                var matches = MatchFinder.Find(Grid, _words, _rules, Target);
                if (matches.Count == 0) break;
                chain++;

                var step = new CascadeStep();
                step.Matches.AddRange(matches);
                var cells = new HashSet<CellPos>(matches.SelectMany(m => m.Cells));
                foreach (var p in cells) step.Removed.Add(Grid[p]);
                Grid.Remove(cells);
                step.Moves.AddRange(Grid.ApplyGravity());
                result.Steps.Add(step);

                result.ScoreGained += ScoreFor(matches) * chain;
                if (matches.Any(m => m.Kind == MatchKind.Word && m.Word == Target)) result.Won = true;
            }

            Score += result.ScoreGained;
            if (result.Won) IsWon = true;
            else if (Grid.IsFull) IsLost = true;
            result.Lost = IsLost;
            return result;
        }

        private static int ScoreFor(List<Match> matches)
        {
            var score = 0;
            foreach (var m in matches)
                score += m.Kind == MatchKind.Word ? m.Cells.Count * m.Cells.Count * 10 : m.Cells.Count * 5;
            return score;
        }

        private Block CreateBlock() => new Block(_nextId++, _letters.Next(), _random.Next(Settings.ColorCount));
    }
}
