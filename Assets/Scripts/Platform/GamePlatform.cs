using System;
using UnityEngine;
using WordsBlocks.Core;

namespace WordsBlocks.Platform
{
    /// <summary>
    /// Связь игры с площадкой (CrazyGames, мобильные сторы и т.д.): события геймплея, реклама, сохранения.
    /// Реализации площадок живут вне сборки WordsBlocks и регистрируются через <see cref="GamePlatform.Current"/>.
    /// </summary>
    public interface IGamePlatform : IKeyValueStore
    {
        string Name { get; }

        /// <summary>Язык игрока от площадки, например "ru-RU" (после Init). null — площадка не знает.</summary>
        string Locale { get; }

        /// <summary>Инициализация SDK. Остальные методы можно вызывать только после onReady.</summary>
        void Init(Action onReady);

        /// <summary>Игрок начал/продолжил играть (старт раунда, рестарт).</summary>
        void GameplayStart();

        /// <summary>Перерыв в игре (меню, конец раунда).</summary>
        void GameplayStop();

        /// <summary>Праздник на стороне площадки (конфетти) — для особых достижений.</summary>
        void HappyTime();

        /// <summary>Межраундовая реклама. onDone вызывается всегда: после показа, при ошибке или если рекламы нет.</summary>
        void ShowMidgameAd(Action onDone);

        /// <summary>Можно ли предлагать рекламу за награду.</summary>
        bool RewardedAvailable { get; }

        /// <summary>Реклама за награду. onResult(true) — досмотрели, награду выдать; false — ошибка/нет рекламы.</summary>
        void ShowRewardedAd(Action<bool> onResult);

        string GetString(string key, string defaultValue);
        void SetString(string key, string value);

        /// <summary>Стереть все сохранения (для отладки).</summary>
        void DeleteAllSaves();
    }

    public static class GamePlatform
    {
        private static IGamePlatform _current;

        public static IGamePlatform Current
        {
            get => _current ??= new DefaultPlatform();
            set => _current = value;
        }
    }

    /// <summary>Без площадки: сохранения в PlayerPrefs, рекламы нет.</summary>
    public sealed class DefaultPlatform : IGamePlatform
    {
        public string Name => "Default";
        public string Locale => null;

        public void Init(Action onReady) => onReady();
        public void GameplayStart() { }
        public void GameplayStop() { }
        public void HappyTime() { }
        public void ShowMidgameAd(Action onDone) => onDone();
        public bool RewardedAvailable => false;
        public void ShowRewardedAd(Action<bool> onResult) => onResult(false);

        public string GetString(string key, string defaultValue) => PlayerPrefs.GetString(key, defaultValue);

        public void SetString(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public int GetInt(string key, int defaultValue) => PlayerPrefs.GetInt(key, defaultValue);

        public void DeleteAllSaves()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }

        public void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}
