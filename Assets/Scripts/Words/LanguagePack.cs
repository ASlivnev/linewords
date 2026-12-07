using System;
using System.Collections.Generic;
using UnityEngine;
using WordsBlocks.Platform;

namespace WordsBlocks.Words
{
    /// <summary>Всё, что зависит от языка: алфавит с частотами, словарь, тексты интерфейса.</summary>
    public sealed class LanguagePack
    {
        private readonly Dictionary<string, string> _ui = new Dictionary<string, string>();

        public string Code { get; }
        public string DisplayName { get; }
        public IReadOnlyDictionary<char, float> LetterWeights { get; }
        public WordDictionary Words { get; }
        /// <summary>Данные обучения (null, если для языка их нет).</summary>
        public TutorialJson Tutorial { get; }
        public string TutorialTarget => Tutorial?.target;

        private LanguagePack(LanguageJson lang, WordsJson words)
        {
            Code = lang.code;
            DisplayName = lang.name;

            var weights = new Dictionary<char, float>();
            foreach (var lw in lang.letters)
                if (!string.IsNullOrEmpty(lw.l) && lw.w > 0f)
                    weights[WordDictionary.Normalize(lw.l)[0]] = lw.w;
            LetterWeights = weights;

            if (lang.ui != null)
                foreach (var s in lang.ui)
                    _ui[s.k] = s.v;

            Words = new WordDictionary(words);
            if (lang.tutorial != null && !string.IsNullOrEmpty(lang.tutorial.target))
            {
                Tutorial = new TutorialJson
                {
                    target = WordDictionary.Normalize(lang.tutorial.target),
                    rowWord = WordDictionary.Normalize(lang.tutorial.rowWord ?? ""),
                    colorLetters = WordDictionary.Normalize(lang.tutorial.colorLetters ?? ""),
                    sameLetter = WordDictionary.Normalize(lang.tutorial.sameLetter ?? ""),
                };
            }
        }

        /// <summary>Перевод строки интерфейса по ключу; поддерживает string.Format-аргументы.</summary>
        public string Tr(string key, params object[] args)
        {
            var text = _ui.TryGetValue(key, out var v) ? v : key;
            return args.Length == 0 ? text : string.Format(text, args);
        }

        public static LanguagePack Load(string code)
        {
            var langAsset = Resources.Load<TextAsset>($"{LanguageRegistry.Root}/{code}/language");
            var wordsAsset = Resources.Load<TextAsset>($"{LanguageRegistry.Root}/{code}/words");
            if (langAsset == null || wordsAsset == null)
                throw new InvalidOperationException($"Language '{code}' not found in Resources/{LanguageRegistry.Root}/{code}");

            var lang = JsonUtility.FromJson<LanguageJson>(langAsset.text);
            var words = JsonUtility.FromJson<WordsJson>(wordsAsset.text);
            Resources.UnloadAsset(wordsAsset);
            return new LanguagePack(lang, words);
        }
    }

    public static class LanguageRegistry
    {
        public const string Root = "Languages";
        private const string PrefKey = "WordsBlocks.Language";

        private static LanguageManifestJson _manifest;

        private static LanguageManifestJson Manifest
        {
            get
            {
                if (_manifest != null) return _manifest;
                var asset = Resources.Load<TextAsset>($"{Root}/languages");
                _manifest = asset != null
                    ? JsonUtility.FromJson<LanguageManifestJson>(asset.text)
                    : new LanguageManifestJson { languages = new[] { "en" }, defaultLanguage = "en" };
                return _manifest;
            }
        }

        public static IReadOnlyList<string> Available => Manifest.languages;

        /// <summary>Название языка из его language.json (для меню и отладки).</summary>
        public static string DisplayName(string code)
        {
            var asset = Resources.Load<TextAsset>($"{Root}/{code}/language");
            return asset != null ? JsonUtility.FromJson<LanguageJson>(asset.text).name : code;
        }

        /// <summary>
        /// Язык игры: определяется по языку игрока от площадки (CrazyGames SDK → SystemInfo.locale),
        /// иначе по языку системы. По умолчанию — английский. В редакторе и Development-сборках
        /// язык можно принудительно выбрать в дебаг-панели.
        /// </summary>
        public static string Current
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                var forced = GamePlatform.Current.GetString(PrefKey, "");
                if (Array.IndexOf(Manifest.languages, forced) >= 0) return forced;
#endif
                return Detect();
            }
            set => GamePlatform.Current.SetString(PrefKey, value);
        }

        private static string Detect()
        {
            var code = FromLocale(GamePlatform.Current.Locale) ?? FromSystemLanguage(Application.systemLanguage);
            return Array.IndexOf(Manifest.languages, code) >= 0 ? code : Manifest.defaultLanguage;
        }

        /// <summary>"ru-RU", "uk", "kk-KZ"… → "ru"; любой другой — "en"; пусто — null.</summary>
        public static string FromLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return null;
            var lang = locale.Split('-', '_')[0].Trim().ToLowerInvariant();
            // Русскоязычная аудитория: Россия, Украина, Беларусь, Казахстан.
            return lang == "ru" || lang == "uk" || lang == "be" || lang == "kk" ? "ru" : "en";
        }

        private static string FromSystemLanguage(SystemLanguage language)
        {
            switch (language)
            {
                case SystemLanguage.Russian:
                case SystemLanguage.Ukrainian:
                case SystemLanguage.Belarusian:
                    return "ru";
                default:
                    return "en";
            }
        }
    }
}
