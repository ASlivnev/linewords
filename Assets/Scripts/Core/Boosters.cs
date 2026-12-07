using System;

namespace WordsBlocks.Core
{
    public enum BoosterType
    {
        /// <summary>Убирает любую одну плитку.</summary>
        Hammer,

        /// <summary>Стрела: убирает строку.</summary>
        Row,

        /// <summary>Пушка: убирает столбец.</summary>
        Column,
    }

    /// <summary>Баланс бустеров и наград. Всё в одном месте, чтобы легко крутить.</summary>
    public static class BoosterConfig
    {
        public static readonly BoosterType[] All = { BoosterType.Hammer, BoosterType.Row, BoosterType.Column };

        /// <summary>Бесплатных бустеров каждого вида в начале каждого раунда.</summary>
        public const int FreePerRound = 1;

        /// <summary>Бонус за победу: очков за каждую букву целевого слова.</summary>
        public const int WinBonusPerLetter = 50;

        public static int Price(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Hammer: return 300;
                case BoosterType.Row: return 600;
                case BoosterType.Column: return 600;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }
    }

    /// <summary>Хранилище ключ-значение (PlayerPrefs, облако площадки и т.п.).</summary>
    public interface IKeyValueStore
    {
        int GetInt(string key, int defaultValue);
        void SetInt(string key, int value);
    }

    /// <summary>
    /// Банк очков и бустеры игрока. Бесплатные бустеры выдаются на раунд и не копятся;
    /// купленные (за очки или рекламу) сохраняются между раундами и запусками.
    /// </summary>
    public sealed class Wallet
    {
        private const string PointsKey = "WordsBlocks.Points";
        private const string OwnedKeyPrefix = "WordsBlocks.Booster.";

        private readonly IKeyValueStore _store;
        private readonly int[] _free = new int[BoosterConfig.All.Length];
        private readonly int[] _owned = new int[BoosterConfig.All.Length];

        public int Points { get; private set; }

        public event Action Changed;

        public Wallet(IKeyValueStore store)
        {
            _store = store;
            Points = store.GetInt(PointsKey, 0);
            foreach (var t in BoosterConfig.All) _owned[(int)t] = store.GetInt(OwnedKeyPrefix + t, 0);
        }

        public int Free(BoosterType type) => _free[(int)type];
        public int Owned(BoosterType type) => _owned[(int)type];
        public int Available(BoosterType type) => Free(type) + Owned(type);
        public bool CanAfford(BoosterType type) => Points >= BoosterConfig.Price(type);

        public void StartRound()
        {
            foreach (var t in BoosterConfig.All) _free[(int)t] = BoosterConfig.FreePerRound;
            Changed?.Invoke();
        }

        /// <summary>Восстановить оставшиеся бесплатные бустеры раунда (продолжение сохранённой игры).</summary>
        public void RestoreFree(BoosterType type, int count)
        {
            _free[(int)type] = Math.Max(0, count);
            Changed?.Invoke();
        }

        /// <summary>Списать один бустер: сначала бесплатный, потом купленный.</summary>
        public bool TryUse(BoosterType type)
        {
            var i = (int)type;
            if (_free[i] > 0) _free[i]--;
            else if (_owned[i] > 0) SetOwned(type, _owned[i] - 1);
            else return false;
            Changed?.Invoke();
            return true;
        }

        public bool TryBuy(BoosterType type)
        {
            if (!CanAfford(type)) return false;
            SetPoints(Points - BoosterConfig.Price(type));
            SetOwned(type, Owned(type) + 1);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Подарить бустер (например, за просмотр рекламы).</summary>
        public void Grant(BoosterType type)
        {
            SetOwned(type, Owned(type) + 1);
            Changed?.Invoke();
        }

        public void AddPoints(int amount)
        {
            if (amount <= 0) return;
            SetPoints(Points + amount);
            Changed?.Invoke();
        }

        private void SetPoints(int value)
        {
            Points = value;
            _store.SetInt(PointsKey, value);
        }

        private void SetOwned(BoosterType type, int value)
        {
            _owned[(int)type] = value;
            _store.SetInt(OwnedKeyPrefix + type, value);
        }
    }
}
