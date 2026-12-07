using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using WordsBlocks.Core;
using WordsBlocks.Words;

namespace WordsBlocks.Tests
{
    public class CoreTests
    {
        private sealed class SetLookup : IWordLookup
        {
            private readonly HashSet<string> _set;
            public SetLookup(params string[] words) => _set = new HashSet<string>(words);
            public bool Contains(string word) => _set.Contains(word);
        }

        private static readonly MatchRules Rules = new MatchRules { MinWordLength = 3, MaxWordLength = 6, SameColorToClear = 3, SameLetterToClear = 3 };
        private int _id;

        private Block B(char letter, int color) => new Block(_id++, letter, color);

        /// <summary>Заполняет строку row буквами; цвета разные, чтобы не было цветовых совпадений.</summary>
        private void FillRow(GridModel g, int row, string letters)
        {
            for (var c = 0; c < letters.Length; c++)
                if (letters[c] != '.') g[c, row] = B(letters[c], c % 3);
        }

        [Test]
        public void Place_StacksFromTop()
        {
            var g = new GridModel(4, 6);
            Assert.AreEqual(0, g.Place(1, B('А', 0)));
            Assert.AreEqual(1, g.Place(1, B('Б', 0)));
            Assert.AreEqual(2, g.LandingRow(1));
            Assert.AreEqual(0, g.LandingRow(0));
        }

        [Test]
        public void ColumnFull_WhenAllRowsOccupied()
        {
            var g = new GridModel(4, 2);
            g.Place(0, B('А', 0));
            g.Place(0, B('Б', 0));
            Assert.IsTrue(g.IsColumnFull(0));
            Assert.AreEqual(-1, g.LandingRow(0));
            Assert.IsFalse(g.IsFull);
        }

        [Test]
        public void Gravity_CompactsTowardTop()
        {
            var g = new GridModel(1, 4);
            g[0, 0] = B('А', 0);
            g[0, 2] = B('Б', 0);
            g[0, 3] = B('В', 0);
            var moves = g.ApplyGravity();
            Assert.AreEqual(2, moves.Count);
            Assert.AreEqual('Б', g[0, 1].Letter);
            Assert.AreEqual('В', g[0, 2].Letter);
            Assert.IsNull(g[0, 3]);
        }

        [Test]
        public void FindsHorizontalWord()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "ХКОТ");
            var m = MatchFinder.Find(g, new SetLookup("КОТ"), Rules);
            Assert.AreEqual(1, m.Count);
            Assert.AreEqual("КОТ", m[0].Word);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, m[0].Cells.Select(c => c.Col));
        }

        [Test]
        public void FindsVerticalWord_TopToBottom()
        {
            var g = new GridModel(4, 6);
            g[2, 0] = B('Д', 0);
            g[2, 1] = B('О', 1);
            g[2, 2] = B('М', 2);
            var m = MatchFinder.Find(g, new SetLookup("ДОМ", "МОД"), Rules);
            Assert.AreEqual(1, m.Count);
            Assert.AreEqual("ДОМ", m[0].Word);
        }

        [Test]
        public void FindsVerticalWord_BottomToTop()
        {
            var g = new GridModel(4, 6);
            g[0, 0] = B('Ф', 0);
            g[0, 1] = B('Е', 1);
            g[0, 2] = B('Ш', 2);
            var m = MatchFinder.Find(g, new SetLookup("ШЕФ"), Rules);
            Assert.AreEqual("ШЕФ", m.Single().Word);
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, m[0].Cells.Select(c => c.Row));
        }

        [Test]
        public void BottomToTop_CanBeDisabled()
        {
            var g = new GridModel(4, 6);
            g[0, 0] = B('Ф', 0);
            g[0, 1] = B('Е', 1);
            g[0, 2] = B('Ш', 2);
            var rules = new MatchRules { MinWordLength = 3, MaxWordLength = 6, ReadBottomToTop = false };
            Assert.IsEmpty(MatchFinder.Find(g, new SetLookup("ШЕФ"), rules));
        }

        [Test]
        public void Horizontal_RightToLeftOffByDefault()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "ФЕШ");
            Assert.IsEmpty(MatchFinder.Find(g, new SetLookup("ШЕФ"), Rules));
        }

        [Test]
        public void ForwardWinsOverReversedOfSameLength()
        {
            var g = new GridModel(4, 6);
            g[1, 0] = B('Д', 0);
            g[1, 1] = B('О', 1);
            g[1, 2] = B('М', 2);
            var m = MatchFinder.Find(g, new SetLookup("ДОМ", "МОД"), Rules);
            Assert.AreEqual("ДОМ", m.Single().Word);
        }

        [Test]
        public void PrefersLongestWord()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "КОРА");
            var m = MatchFinder.Find(g, new SetLookup("КОР", "КОРА", "ОРА"), Rules);
            Assert.AreEqual(1, m.Count);
            Assert.AreEqual("КОРА", m[0].Word);
        }

        [Test]
        public void TargetCountsEvenIfNotInDictionary()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "ЖУКИ");
            var m = MatchFinder.Find(g, new SetLookup(), Rules, "ЖУК");
            Assert.AreEqual("ЖУК", m.Single().Word);
        }

        [Test]
        public void WordsDoNotCrossGaps()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "К.ОТ");
            Assert.IsEmpty(MatchFinder.Find(g, new SetLookup("КОТ"), Rules));
        }

        [Test]
        public void ThreeSameColors_Vertical_Match()
        {
            // Случай со скриншота: Л(красный), К, А, О (жёлтые) в одном столбце.
            var g = new GridModel(4, 6);
            g[3, 0] = B('Л', 0);
            g[3, 1] = B('К', 3);
            g[3, 2] = B('А', 3);
            g[3, 3] = B('О', 3);
            var m = MatchFinder.Find(g, new SetLookup(), Rules);
            Assert.AreEqual(MatchKind.Color, m.Single().Kind);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, m[0].Cells.Select(c => c.Row));
        }

        [Test]
        public void ThreeSameLetters_Horizontal_Match()
        {
            // Случай со скриншота: У У У в верхней строке, разные цвета.
            var g = new GridModel(4, 6);
            g[0, 0] = B('У', 3);
            g[1, 0] = B('У', 1);
            g[2, 0] = B('У', 0);
            g[3, 0] = B('Н', 1);
            var m = MatchFinder.Find(g, new SetLookup(), Rules);
            Assert.AreEqual(MatchKind.Letter, m.Single().Kind);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, m[0].Cells.Select(c => c.Col));
        }

        [Test]
        public void LongerRun_ClearsEntirely()
        {
            var g = new GridModel(5, 6);
            for (var c = 0; c < 5; c++) g[c, 0] = B("АБВГД"[c], 2);
            var m = MatchFinder.Find(g, new SetLookup(), Rules);
            Assert.AreEqual(5, m.Single().Cells.Count);
        }

        [Test]
        public void TwoSame_NoMatch()
        {
            var g = new GridModel(4, 6);
            g[0, 0] = B('О', 1);
            g[1, 0] = B('О', 1);
            g[2, 0] = B('Б', 2);
            Assert.IsEmpty(MatchFinder.Find(g, new SetLookup(), Rules));
        }

        [Test]
        public void Session_WinsWhenTargetCollected()
        {
            var weights = new Dictionary<char, float> { { 'К', 1f } };
            var settings = DifficultyPresets.Easy.Clone();
            settings.ColorCount = 1;
            settings.SameColorToClear = 99;
            settings.SameLetterToClear = 99;
            var session = new GameSession(settings, new SetLookup(), weights, 6, "КККК", new System.Random(1));
            session.Shoot(0);
            session.Shoot(1);
            session.Shoot(2);
            var result = session.Shoot(3);
            Assert.IsTrue(result.Won);
            Assert.AreEqual(1, session.Solved);
            Assert.IsFalse(session.IsOver, "сбор цели не заканчивает игру");
            Assert.IsNull(session.Grid[0, 0]);

            // Новая цель — игра продолжается на том же поле.
            session.SetTarget("ККК");
            Assert.AreEqual("ККК", session.Target);
            Assert.IsTrue(session.CanShoot(0));
            session.Shoot(0);
            session.Shoot(1);
            Assert.IsTrue(session.Shoot(2).Won);
            Assert.AreEqual(2, session.Solved);
        }

        [Test]
        public void Session_LosesWhenGridFull()
        {
            var weights = new Dictionary<char, float> { { 'Ф', 1f }, { 'Щ', 1f } };
            var settings = DifficultyPresets.Easy.Clone();
            settings.Columns = 2;
            settings.Rows = 2;
            settings.ColorCount = 6;
            var session = new GameSession(settings, new SetLookup(), weights, 6, "ЖУК", new System.Random(3));
            session.Shoot(0);
            session.Shoot(0);
            session.Shoot(1);
            Assert.IsFalse(session.IsOver);
            session.Shoot(1);
            Assert.IsTrue(session.IsLost);
            Assert.IsFalse(session.CanShoot(0));
        }

        [Test]
        public void LetterGenerator_RespectsWeights()
        {
            var gen = new LetterGenerator(new Dictionary<char, float> { { 'А', 1f }, { 'Б', 0f } }, new System.Random(1));
            for (var i = 0; i < 100; i++) Assert.AreEqual('А', gen.Next());
        }

        private sealed class MemoryStore : IKeyValueStore
        {
            public readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
            public int GetInt(string key, int defaultValue) => Ints.TryGetValue(key, out var v) ? v : defaultValue;
            public void SetInt(string key, int value) => Ints[key] = value;
        }

        private GameSession BoosterSession()
        {
            var settings = DifficultyPresets.Easy.Clone();
            settings.SameColorToClear = 99;
            settings.SameLetterToClear = 99;
            var session = new GameSession(settings, new SetLookup(), new Dictionary<char, float> { { 'Ж', 1f } }, 6,
                "ЖУКИ", new System.Random(1));
            // 4x6: столбцы 0..3 по 3 кубика.
            for (var c = 0; c < 4; c++)
            for (var r = 0; r < 3; r++)
                session.Grid[c, r] = B("АБВГДЕЗИКЛМН"[c * 3 + r], c);
            return session;
        }

        [Test]
        public void Hammer_RemovesOneTile_AndColumnCompacts()
        {
            var s = BoosterSession();
            var res = s.UseBooster(BoosterType.Hammer, new CellPos(1, 0));
            Assert.IsTrue(res.Steps[0].IsBooster);
            Assert.AreEqual(1, res.Steps[0].Removed.Count);
            Assert.AreEqual('Д', s.Grid[1, 0].Letter);
            Assert.IsNull(s.Grid[1, 2]);
        }

        [Test]
        public void Hammer_OnEmptyCell_DoesNothing()
        {
            var s = BoosterSession();
            Assert.IsFalse(s.CanUseBooster(BoosterType.Hammer, new CellPos(0, 5)));
            Assert.IsNull(s.UseBooster(BoosterType.Hammer, new CellPos(0, 5)));
        }

        [Test]
        public void Arrow_RemovesRow_AndBlocksBelowMoveUp()
        {
            var s = BoosterSession();
            var res = s.UseBooster(BoosterType.Row, new CellPos(2, 0));
            Assert.AreEqual(4, res.Steps[0].Removed.Count);
            for (var c = 0; c < 4; c++)
            {
                Assert.IsNotNull(s.Grid[c, 1]);
                Assert.IsNull(s.Grid[c, 2]);
            }
        }

        [Test]
        public void Cannon_RemovesWholeColumn()
        {
            var s = BoosterSession();
            var res = s.UseBooster(BoosterType.Column, new CellPos(3, -1));
            Assert.AreEqual(3, res.Steps[0].Removed.Count);
            Assert.IsNull(s.Grid[3, 0]);
            Assert.IsNotNull(s.Grid[2, 0]);
        }

        [Test]
        public void Booster_CanTriggerCascade_AndWin()
        {
            // Столбец сверху вниз: Ж У Х К И. Молоток убирает Х — складывается цель ЖУКИ.
            var settings = DifficultyPresets.Easy.Clone();
            settings.SameColorToClear = 99;
            settings.SameLetterToClear = 99;
            var s = new GameSession(settings, new SetLookup(), new Dictionary<char, float> { { 'Ж', 1f } }, 6, "ЖУКИ",
                new System.Random(1));
            var letters = "ЖУХКИ";
            for (var r = 0; r < letters.Length; r++) s.Grid[0, r] = B(letters[r], r % 2);
            var res = s.UseBooster(BoosterType.Hammer, new CellPos(0, 2));
            Assert.IsTrue(res.Won);
            Assert.AreEqual("ЖУКИ".Length * BoosterConfig.WinBonusPerLetter, res.WinBonus);
            Assert.GreaterOrEqual(res.ScoreGained, res.WinBonus);
        }

        [Test]
        public void Wallet_FreeFirst_ThenOwned_AndPersists()
        {
            var store = new MemoryStore();
            var w = new Wallet(store);
            w.StartRound();
            Assert.AreEqual(BoosterConfig.FreePerRound, w.Available(BoosterType.Hammer));
            Assert.IsTrue(w.TryUse(BoosterType.Hammer));
            Assert.IsFalse(w.TryUse(BoosterType.Hammer));

            Assert.IsFalse(w.TryBuy(BoosterType.Hammer));
            w.AddPoints(BoosterConfig.Price(BoosterType.Hammer) + 10);
            Assert.IsTrue(w.TryBuy(BoosterType.Hammer));
            Assert.AreEqual(10, w.Points);
            w.Grant(BoosterType.Row);

            var reloaded = new Wallet(store);
            Assert.AreEqual(10, reloaded.Points);
            Assert.AreEqual(1, reloaded.Owned(BoosterType.Hammer));
            Assert.AreEqual(1, reloaded.Owned(BoosterType.Row));
            Assert.AreEqual(0, reloaded.Free(BoosterType.Hammer)); // бесплатные — только после StartRound
        }

        [Test]
        public void Session_ScriptedBlocks_ComeFirst()
        {
            // Цель и алфавит из одной буквы — после заданных кубиков генератор может выдать только 'Ж'.
            var settings = DifficultyPresets.Easy.Clone();
            settings.TargetAssistChance = 0f;
            var s = new GameSession(settings, new SetLookup(), new Dictionary<char, float> { { 'Ж', 1f } }, 6,
                "ЖЖЖЖ", new System.Random(1), new[] { ('А', 0), ('Б', 1) });
            Assert.AreEqual('А', s.Next.Letter);
            s.Shoot(0);
            Assert.AreEqual('Б', s.Next.Letter);
            Assert.AreEqual(1, s.Next.Color);
            s.Shoot(0);
            Assert.AreEqual('Ж', s.Next.Letter); // дальше — обычный генератор
        }

        private static readonly Dictionary<char, float> Filler = new Dictionary<char, float> { { 'Ы', 1f } };

        private static DifficultySettings GenSettings(float targetAssist = 0f, float colorAssist = 0f, int filler = 2)
        {
            var d = DifficultyPresets.Easy.Clone();
            d.TargetAssistChance = targetAssist;
            d.ColorAssistChance = colorAssist;
            d.FillerPerBag = filler;
            return d;
        }

        [Test]
        public void Generator_BagContainsEveryTargetLetter()
        {
            var gen = new BlockGenerator(GenSettings(filler: 2), Filler, new System.Random(4));
            gen.SetTarget("КОТЛ");
            var g = new GridModel(4, 6);
            var drawn = Enumerable.Range(0, 6).Select(_ => gen.Next(g, Rules).letter).ToList();
            CollectionAssert.AreEquivalent(new[] { 'К', 'О', 'Т', 'Л', 'Ы', 'Ы' }, drawn);
        }

        [Test]
        public void FirstBlock_OfGame_AndAfterNewTarget_IsFromTargetWord()
        {
            var weights = new Dictionary<char, float> { { 'Ы', 5f }, { 'Ь', 5f }, { 'Ъ', 5f } };
            for (var seed = 0; seed < 50; seed++)
            {
                var s = new GameSession(DifficultyPresets.Hard, new SetLookup(), weights, 6, "ЛУНА", new System.Random(seed));
                StringAssert.Contains(s.Next.Letter.ToString(), "ЛУНА", $"seed {seed}: первый кубик игры");
                s.SetTarget("КОТ");
                StringAssert.Contains(s.Next.Letter.ToString(), "КОТ", $"seed {seed}: первый кубик после новой цели");
            }
        }

        [Test]
        public void Generator_TargetAssist_ContinuesStartedWord()
        {
            var gen = new BlockGenerator(GenSettings(targetAssist: 1f), Filler, new System.Random(2));
            gen.SetTarget("ЛУНА");
            var g = new GridModel(4, 6);
            g[0, 0] = B('Л', 0);
            g[0, 1] = B('У', 1);
            Assert.AreEqual('Н', gen.Next(g, Rules).letter, "столбец 0: ЛУ_ → Н");
        }

        [Test]
        public void Generator_TargetLetter_NeverGetsColorThatWouldClearTheWord()
        {
            for (var seed = 0; seed < 30; seed++)
            {
                var gen = new BlockGenerator(GenSettings(targetAssist: 1f), Filler, new System.Random(seed));
                gen.SetTarget("ЛУНА");
                var g = new GridModel(4, 6);
                g[0, 0] = B('Л', 2);
                g[0, 1] = B('У', 2); // ещё одна «2» под ними собрала бы тройку и стёрла бы ЛУ
                var (letter, color) = gen.Next(g, Rules);
                Assert.AreEqual('Н', letter);
                Assert.AreNotEqual(2, color, $"seed {seed}");
            }
        }

        [Test]
        public void Generator_FillerLetter_GetsColorThatClearsIt()
        {
            var gen = new BlockGenerator(GenSettings(colorAssist: 1f, filler: 5), Filler, new System.Random(1));
            gen.SetTarget("Ж");
            var g = new GridModel(4, 6);
            g[0, 0] = B('А', 3);
            g[1, 0] = B('Б', 3);
            for (var i = 0; i < 6; i++)
            {
                var (letter, color) = gen.Next(g, Rules);
                if (letter == 'Ы') Assert.AreEqual(3, color, "лишняя буква — цвет для тройки в столбце 2");
            }
        }

        [Test]
        public void Generator_TargetProgress_CountsHorizontalAndBottomUp()
        {
            var g = new GridModel(4, 6);
            FillRow(g, 0, "Л.НА");
            Assert.AreEqual(4, BlockGenerator.TargetProgressAt(g, 1, 0, 'У', "ЛУНА"));
            var v = new GridModel(4, 6);
            v[0, 0] = B('А', 0);
            v[0, 1] = B('Н', 1);
            v[0, 2] = B('У', 2);
            Assert.AreEqual(4, BlockGenerator.TargetProgressAt(v, 0, 3, 'Л', "ЛУНА"), "снизу вверх");
        }

        [Test]
        public void TargetDeck_NoRepeatsUntilExhausted()
        {
            var pool = new[] { "КОРА", "ВОДА", "РЕКА", "ЛИСА", "ОКНО" };
            var deck = new TargetDeck(pool, null, new System.Random(5));
            var drawn = Enumerable.Range(0, pool.Length).Select(_ => deck.Next()).ToList();
            CollectionAssert.AreEquivalent(pool, drawn);
            Assert.AreEqual(0, deck.Remaining);
        }

        [Test]
        public void TargetDeck_AfterReshuffle_DoesNotRepeatLast()
        {
            var pool = new[] { "КОРА", "ВОДА" };
            for (var seed = 0; seed < 20; seed++)
            {
                var deck = new TargetDeck(pool, pool, new System.Random(seed));
                Assert.AreNotEqual("ВОДА", deck.Next("ВОДА"));
            }
        }

        [Test]
        public void TargetDeck_RespectsSavedHistory()
        {
            var deck = new TargetDeck(new[] { "КОРА", "ВОДА", "РЕКА" }, new[] { "КОРА", "РЕКА", "УСТАРЕВШЕЕ" },
                new System.Random(1));
            Assert.AreEqual("ВОДА", deck.Next());
            Assert.IsFalse(deck.Used.Contains("УСТАРЕВШЕЕ"));
        }

        [Test]
        public void RussianLanguagePack_Loads()
        {
            var pack = LanguagePack.Load("ru");
            Assert.Greater(pack.Words.Count, 1000);
            Assert.Greater(pack.Words.Targets.Count, 100);
            Assert.IsTrue(pack.Words.Contains("КОТ"));
            Assert.IsTrue(pack.LetterWeights.ContainsKey('О'));
            foreach (var d in DifficultyPresets.All)
                Assert.IsNotNull(pack.Words.PickTarget(d.TargetMinLength, d.TargetMaxLength, new System.Random(1)), d.Id);
            Debug.Log($"ru: {pack.Words.Count} words, {pack.Words.Targets.Count} targets");
        }

        /// <summary>
        /// Все этапы обучения срабатывают ровно так, как задумано: цель — последним выстрелом,
        /// горизонтальное слово / цвета / буквы — первым же выстрелом, без посторонних совпадений.
        /// </summary>
        [TestCase("ru")]
        [TestCase("en")]
        public void TutorialData_IsClean(string code)
        {
            var pack = LanguagePack.Load(code);
            var t = pack.Tutorial;
            Assert.IsNotNull(t);
            Assert.IsTrue(pack.Words.Contains(t.target), "tutorial target must have a definition");
            Assert.IsTrue(pack.Words.Board.Contains(t.rowWord), "row word must count on the board (common word)");
            var easy = DifficultyPresets.Easy;

            // 1. Цель по вертикали в столбце 0.
            var s = new GameSession(easy, pack.Words.Board, pack.LetterWeights, pack.Words.MaxLength, t.target,
                new System.Random(1), t.target.Select((ch, i) => (ch, i % easy.ColorCount)).ToList());
            for (var i = 0; i < t.target.Length; i++)
            {
                var res = s.Shoot(0);
                var last = i == t.target.Length - 1;
                Assert.AreEqual(last, res.Won, $"target shot {i}");
                if (!last) Assert.IsEmpty(res.Steps, $"unexpected match after target shot {i}");
            }

            // 2–4. Одно поле с двумя кубиками в строке 0 и третьим выстрелом в столбец 2.
            void Stage(char a, int ca, char b, int cb, char shot, int cs, MatchKind expected, string word)
            {
                var st = new GameSession(easy, pack.Words.Board, pack.LetterWeights, pack.Words.MaxLength, t.target,
                    new System.Random(1), new[] { (shot, cs) });
                st.AddPreset(0, 0, a, ca);
                st.AddPreset(1, 0, b, cb);
                var res = st.Shoot(2);
                var matches = res.Steps.SelectMany(x => x.Matches).ToList();
                Assert.AreEqual(1, matches.Count, $"{expected}: {string.Join(", ", matches)}");
                Assert.AreEqual(expected, matches[0].Kind);
                if (word != null) Assert.AreEqual(word, matches[0].Word);
            }

            Stage(t.rowWord[0], 0, t.rowWord[1], 1, t.rowWord[2], 2, MatchKind.Word, t.rowWord);
            Stage(t.colorLetters[0], 0, t.colorLetters[1], 0, t.colorLetters[2], 0, MatchKind.Color, null);
            Stage(t.sameLetter[0], 0, t.sameLetter[0], 1, t.sameLetter[0], 2, MatchKind.Letter, null);
        }

        [Test]
        public void SavedGame_RoundTrip_RestoresBoardAndProgress()
        {
            var pack = LanguagePack.Load("ru");
            var store = new MemoryStore();
            var wallet = new Wallet(store);
            wallet.StartRound();
            wallet.TryUse(BoosterType.Row);

            var s = new GameSession(DifficultyPresets.Medium, pack.Words.Board, pack.LetterWeights, pack.Words.MaxLength,
                "КОРОВА", new System.Random(7));
            var rnd = new System.Random(3);
            for (var i = 0; i < 12 && !s.IsOver; i++)
            {
                var cols = Enumerable.Range(0, s.Grid.Columns).Where(s.CanShoot).ToList();
                s.Shoot(cols[rnd.Next(cols.Count)]);
            }

            var json = JsonUtility.ToJson(WordsBlocks.Game.SavedGame.Capture(s, wallet, "ru", 5));
            var saved = JsonUtility.FromJson<WordsBlocks.Game.SavedGame>(json);
            Assert.IsTrue(saved.IsValidFor(pack));
            Assert.AreEqual(0, saved.freeBoosters[(int)BoosterType.Row]);
            Assert.AreEqual(1, saved.freeBoosters[(int)BoosterType.Hammer]);
            Assert.AreEqual(5, saved.bestAtStart);

            var r = saved.Restore(pack, new System.Random(1));
            Assert.AreEqual(s.Target, r.Target);
            Assert.AreEqual(s.Score, r.Score);
            Assert.AreEqual(s.Shots, r.Shots);
            Assert.AreEqual(s.Solved, r.Solved);
            Assert.AreEqual(s.Next.Letter, r.Next.Letter);
            Assert.AreEqual(s.Next.Color, r.Next.Color);
            for (var c = 0; c < s.Grid.Columns; c++)
            for (var row = 0; row < s.Grid.Rows; row++)
            {
                Assert.AreEqual(s.Grid[c, row]?.Letter, r.Grid[c, row]?.Letter, $"cell {c},{row}");
                Assert.AreEqual(s.Grid[c, row]?.Color, r.Grid[c, row]?.Color, $"cell {c},{row}");
            }
            Assert.IsFalse(saved.IsValidFor(LanguagePack.Load("en")), "save from another language is ignored");
        }

        [TestCase("ru-RU", "ru")]
        [TestCase("uk", "ru")]
        [TestCase("kk-KZ", "ru")]
        [TestCase("be_BY", "ru")]
        [TestCase("en-US", "en")]
        [TestCase("de-DE", "en")]
        [TestCase("", null)]
        public void Language_FromLocale(string locale, string expected)
        {
            Assert.AreEqual(expected, LanguageRegistry.FromLocale(locale));
        }

        [Test]
        public void EnglishLanguagePack_Loads()
        {
            var pack = LanguagePack.Load("en");
            Assert.Greater(pack.Words.Count, 1000);
            Assert.Greater(pack.Words.Targets.Count, 100);
            Assert.IsTrue(pack.Words.Contains("CAT"));
            Assert.IsTrue(pack.LetterWeights.ContainsKey('E'));
            Assert.AreNotEqual("en", pack.Tr("title"));
            foreach (var d in DifficultyPresets.All)
                Assert.IsNotNull(pack.Words.PickTarget(d.TargetMinLength, d.TargetMaxLength, new System.Random(1)), d.Id);
        }
    }
}
