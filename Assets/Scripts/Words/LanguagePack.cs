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
                    : new LanguageManifestJson { languages = new[] { "ru" }, defaultLanguage = "ru" };
                return _manifest;
            }
        }

        public static IReadOnlyList<string> Available => Manifest.languages;

        public static string Current
        {
            get
            {
                var saved = GamePlatform.Current.GetString(PrefKey, Manifest.defaultLanguage);
                return Array.IndexOf(Manifest.languages, saved) >= 0 ? saved : Manifest.defaultLanguage;
            }
            set => GamePlatform.Current.SetString(PrefKey, value);
        }
    }
}
