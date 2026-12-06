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

        private static readonly MatchRules Rules = new MatchRules { MinWordLength = 3, MaxWordLength = 6, SameInRowToClear = 4 };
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
            var rules = new MatchRules { MinWordLength = 3, MaxWordLength = 6, SameInRowToClear = 4, ReadBottomToTop = false };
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
        public void FourSameColors_Match()
        {
            var g = new GridModel(4, 6);
            for (var c = 0; c < 4; c++) g[c, 0] = B("АБВГ"[c], 2);
            var m = MatchFinder.Find(g, new SetLookup(), Rules);
            Assert.AreEqual(MatchKind.Color, m.Single().Kind);
            Assert.AreEqual(4, m[0].Cells.Count);
        }

        [Test]
        public void FourSameLetters_Match()
        {
            var g = new GridModel(4, 6);
            for (var r = 0; r < 4; r++) g[0, r] = B('О', r);
            var m = MatchFinder.Find(g, new SetLookup(), Rules);
            Assert.AreEqual(MatchKind.Letter, m.Single().Kind);
        }

        [Test]
        public void ThreeSameColors_NoMatch()
        {
            var g = new GridModel(4, 6);
            for (var c = 0; c < 3; c++) g[c, 0] = B("АБВ"[c], 1);
            Assert.IsEmpty(MatchFinder.Find(g, new SetLookup(), Rules));
        }

        [Test]
        public void Session_WinsWhenTargetCollected()
        {
            var weights = new Dictionary<char, float> { { 'К', 1f } };
            var settings = DifficultyPresets.Easy.Clone();
            settings.ColorCount = 1;
            settings.SameInRowToClear = 99;
            var session = new GameSession(settings, new SetLookup(), weights, 6, "КККК", new System.Random(1));
            session.Shoot(0);
            session.Shoot(1);
            session.Shoot(2);
            var result = session.Shoot(3);
            Assert.IsTrue(result.Won);
            Assert.IsTrue(session.IsWon);
            Assert.IsNull(session.Grid[0, 0]);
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
    }
}
