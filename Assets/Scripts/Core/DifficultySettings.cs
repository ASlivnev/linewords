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

        /// <summary>Сколько «лишних» частотных букв кладётся в мешок вместе с буквами цели (больше — сложнее).</summary>
        public int FillerPerBag;

        /// <summary>Вероятность, что придёт буква, продолжающая уже начатую на поле цель.</summary>
        public float TargetAssistChance;

        /// <summary>Вероятность, что «лишняя» буква получит цвет, которым её можно сразу убрать тройкой.</summary>
        public float ColorAssistChance;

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
            FillerPerBag = 2,
            TargetAssistChance = 0.6f,
            ColorAssistChance = 0.5f,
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
            FillerPerBag = 3,
            TargetAssistChance = 0.45f,
            ColorAssistChance = 0.4f,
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
            FillerPerBag = 4,
            TargetAssistChance = 0.3f,
            ColorAssistChance = 0.35f,
        };

        public static IReadOnlyList<DifficultySettings> All { get; } = new[] { Easy, Medium, Hard };
    }
}
