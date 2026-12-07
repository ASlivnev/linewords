using System;
using System.Collections.Generic;
using System.Linq;
using WordsBlocks.Core;
using WordsBlocks.Words;

namespace WordsBlocks.Game
{
    /// <summary>
    /// Снимок текущей игры для продолжения после перезапуска: поле, следующий кубик, цель, счётчики,
    /// бесплатные бустеры раунда. Хранится JSON-строкой в сохранениях площадки.
    /// </summary>
    [Serializable]
    public sealed class SavedGame
    {
        public const string Key = "WordsBlocks.SavedGame";
        private const int Version = 1;

        [Serializable]
        public sealed class SavedBlock
        {
            public int c;
            public int r;
            public string l;
            public int k; // цвет
        }

        public int version;
        public string language;
        public string difficulty;
        public string target;
        public int solved;
        public int score;
        public int shots;
        public int bestAtStart;
        public int[] freeBoosters;
        public SavedBlock next;
        public SavedBlock[] blocks;

        public static SavedGame Capture(GameSession session, Wallet wallet, string language, int bestAtStart)
        {
            var blocks = new List<SavedBlock>();
            for (var c = 0; c < session.Grid.Columns; c++)
            for (var r = 0; r < session.Grid.Rows; r++)
            {
                var b = session.Grid[c, r];
                if (b != null) blocks.Add(new SavedBlock { c = c, r = r, l = b.Letter.ToString(), k = b.Color });
            }

            return new SavedGame
            {
                version = Version,
                language = language,
                difficulty = session.Settings.Id,
                target = session.Target,
                solved = session.Solved,
                score = session.Score,
                shots = session.Shots,
                bestAtStart = bestAtStart,
                freeBoosters = BoosterConfig.All.Select(wallet.Free).ToArray(),
                next = new SavedBlock { l = session.Next.Letter.ToString(), k = session.Next.Color },
                blocks = blocks.ToArray(),
            };
        }

        public DifficultySettings Difficulty => DifficultyPresets.All.FirstOrDefault(d => d.Id == difficulty);

        /// <summary>Подходит ли сохранение для продолжения на этом языке.</summary>
        public bool IsValidFor(LanguagePack lang)
        {
            var d = Difficulty;
            if (version != Version || d == null || language != lang.Code || string.IsNullOrEmpty(target)) return false;
            if (next == null || string.IsNullOrEmpty(next.l) || blocks == null) return false;
            foreach (var b in blocks)
                if (b == null || string.IsNullOrEmpty(b.l) || b.c < 0 || b.c >= d.Columns || b.r < 0 || b.r >= d.Rows)
                    return false;
            return true;
        }

        public GameSession Restore(LanguagePack lang, Random random)
        {
            var d = Difficulty;
            var session = new GameSession(d, lang.Words.Board, lang.LetterWeights, lang.Words.MaxLength, target, random,
                new[] { (next.l[0], next.k) });
            // Столбцы заполнены сверху без дыр — ставим по строкам сверху вниз.
            foreach (var b in blocks.OrderBy(b => b.r)) session.AddPreset(b.c, b.r, b.l[0], b.k);
            session.RestoreProgress(solved, score, shots);
            return session;
        }
    }
}
