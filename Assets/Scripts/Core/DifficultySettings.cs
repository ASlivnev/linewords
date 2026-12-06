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

        /// <summary>Сколько одинаковых цветов / букв подряд нужно, чтобы кубики исчезли.</summary>
        public int SameInRowToClear;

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
            SameInRowToClear = 4,
            ColorCount = 4,
            TargetMinLength = 4,
            TargetMaxLength = 4,
            TargetLetterBoost = 3f,
            TargetLetterChance = 0.45f,
        };

        public static readonly DifficultySettings Medium = new DifficultySettings
        {
            Id = "difficulty_medium",
            Columns = 5,
            Rows = 6,
            MinWordLength = 3,
            SameInRowToClear = 4,
            ColorCount = 4,
            TargetMinLength = 4,
            TargetMaxLength = 5,
            TargetLetterBoost = 2.5f,
            TargetLetterChance = 0.35f,
        };

        public static readonly DifficultySettings Hard = new DifficultySettings
        {
            Id = "difficulty_hard",
            Columns = 6,
            Rows = 6,
            MinWordLength = 3,
            SameInRowToClear = 4,
            ColorCount = 4,
            TargetMinLength = 5,
            TargetMaxLength = 6,
            TargetLetterBoost = 2f,
            TargetLetterChance = 0.25f,
        };

        public static IReadOnlyList<DifficultySettings> All { get; } = new[] { Easy, Medium, Hard };
    }
}
