using System;
using System.Collections.Generic;

namespace WordsBlocks.Core
{
    /// <summary>Параметры уровня сложности. Размер сетки и правила совпадений задаются здесь.</summary>
    [Serializable]
    public sealed class DifficultySettings
    {
        /// <summary>Ключ для локализации названия (см. ui в language.json).</summary>
        public string Id;
        public int Columns;
        public int Rows;

        /// <summary>Минимальная длина слова, которое засчитывается на поле.</summary>
        public int MinWordLength;

        /// <summary>Сколько кубиков одного цвета подряд нужно, чтобы они исчезли.</summary>
        public int SameColorToClear;

        /// <summary>Сколько одинаковых букв подряд нужно, чтобы они исчезли.</summary>
        public int SameLetterToClear;

        /// <summary>Читать слова по вертикали ещё и снизу вверх.</summary>
        public bool ReadBottomToTop = true;

        /// <summary>Читать слова по горизонтали ещё и справа налево.</summary>
        public bool ReadRightToLeft;

        public int ColorCount;

        /// <summary>Длина целевого слова раунда.</summary>
        public int TargetMinLength;
        public int TargetMaxLength;

        /// <summary>Во сколько раз чаще выпадают буквы целевого слова.</summary>
        public float TargetLetterBoost;

        /// <summary>Вероятность, что следующая буква будет взята прямо из целевого слова.</summary>
        public float TargetLetterChance;

        /// <summary>
        /// Вероятность, что следующий кубик подобран «полезным»: допишет слово, станет третьим цветом
        /// или третьей одинаковой буквой в каком-то столбце (см. BlockAdvisor).
        /// </summary>
        public float MatchAssistChance;

        public DifficultySettings Clone() => (DifficultySettings)MemberwiseClone();
    }

    public static class DifficultyPresets
    {
        public static readonly DifficultySettings Easy = new DifficultySettings
        {
            Id = "difficulty_easy",
            Columns = 4,
            Rows = 6,
            MinWordLength = 3,
            SameColorToClear = 3,
            SameLetterToClear = 3,
            ColorCount = 4,
            TargetMinLength = 4,
            TargetMaxLength = 4,
            TargetLetterBoost = 3f,
            TargetLetterChance = 0.45f,
            MatchAssistChance = 0.5f,
        };

        public static readonly DifficultySettings Medium = new DifficultySettings
        {
            Id = "difficulty_medium",
            Columns = 5,
            Rows = 6,
            MinWordLength = 3,
            SameColorToClear = 3,
            SameLetterToClear = 3,
            ColorCount = 4,
            TargetMinLength = 5,
            TargetMaxLength = 5,
            TargetLetterBoost = 2.5f,
            TargetLetterChance = 0.35f,
            MatchAssistChance = 0.4f,
        };

        public static readonly DifficultySettings Hard = new DifficultySettings
        {
            Id = "difficulty_hard",
            Columns = 6,
            Rows = 6,
            MinWordLength = 3,
            SameColorToClear = 3,
            SameLetterToClear = 3,
            ColorCount = 4,
            TargetMinLength = 6,
            TargetMaxLength = 6,
            TargetLetterBoost = 2f,
            TargetLetterChance = 0.25f,
            MatchAssistChance = 0.3f,
        };

        public static IReadOnlyList<DifficultySettings> All { get; } = new[] { Easy, Medium, Hard };
    }
}
