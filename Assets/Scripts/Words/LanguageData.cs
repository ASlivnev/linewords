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

        /// <summary>Слово для обучения: по пути к нему не должно случайно складываться других слов.</summary>
        public string tutorialTarget;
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
    }
}
