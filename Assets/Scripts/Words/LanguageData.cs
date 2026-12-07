using System;

namespace WordsBlocks.Words
{
    // DTO для JsonUtility. Формат файлов описан в Assets/Resources/Languages/README.md.

    [Serializable]
    public sealed class LanguageManifestJson
    {
        public string[] languages;
        public string defaultLanguage;
    }

    [Serializable]
    public sealed class LetterWeightJson
    {
        public string l;
        public float w;
    }

    [Serializable]
    public sealed class UiStringJson
    {
        public string k;
        public string v;
    }

    [Serializable]
    public sealed class LanguageJson
    {
        public string code;
        public string name;
        public LetterWeightJson[] letters;
        public UiStringJson[] ui;

        public TutorialJson tutorial;
    }

    /// <summary>
    /// Данные обучения. Подбираются так, чтобы по пути не складывалось случайных слов
    /// (проверяет тест TutorialData_IsClean).
    /// </summary>
    [Serializable]
    public sealed class TutorialJson
    {
        /// <summary>Цель учебного раунда (4 буквы), собирается по вертикали сверху вниз.</summary>
        public string target;

        /// <summary>Слово из 3 букв для показа горизонтали: первые две уже стоят, третью стреляет игрок.</summary>
        public string rowWord;

        /// <summary>3 буквы одного цвета подряд, которые не образуют слова.</summary>
        public string colorLetters;

        /// <summary>Буква, три одинаковых подряд которой исчезают.</summary>
        public string sameLetter;
    }

    [Serializable]
    public sealed class WordEntryJson
    {
        public string w;
        public string d;
    }

    [Serializable]
    public sealed class WordsJson
    {
        public string source;
        public WordEntryJson[] words;
        public string[] targets;

        /// <summary>Распространённые слова — только они (и цель) засчитываются на поле.</summary>
        public string[] common;
    }
}
