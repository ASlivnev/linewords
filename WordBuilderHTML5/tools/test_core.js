// Автотесты ядра (порт CoreTests.cs) + проверка обучения на настоящих данных + симуляция баланса.
// Запуск: node WordBuilderHTML5/tools/test_core.js
"use strict";
const path = require("path");
const fs = require("fs");
const WB = require("../src/js/core.js");

let passed = 0, failed = 0;
function test(name, fn) {
  try { fn(); passed++; } catch (e) { failed++; console.log("FAIL " + name + ": " + e.message); }
}
function eq(a, b, msg) { if (a !== b) throw new Error((msg || "") + " expected " + JSON.stringify(b) + " got " + JSON.stringify(a)); }
function ok(v, msg) { if (!v) throw new Error(msg || "expected true"); }

let id = 1000;
const B = (letter, color) => ({ id: id++, letter, color });
const RULES = { minWordLength: 3, maxWordLength: 6, sameColorToClear: 3, sameLetterToClear: 3, readBottomToTop: true, readRightToLeft: false };
const set = (...w) => new Set(w);
function fillRow(g, row, letters) { [...letters].forEach((ch, c) => { if (ch !== ".") g.set(c, row, B(ch, c % 3)); }); }
const easy = () => Object.assign({}, WB.difficultyById("difficulty_easy"));

test("place stacks from top", () => {
  const g = new WB.Grid(4, 6);
  eq(g.place(1, B("А", 0)), 0); eq(g.place(1, B("Б", 0)), 1); eq(g.landingRow(1), 2);
});
test("gravity compacts toward top", () => {
  const g = new WB.Grid(1, 4);
  g.set(0, 0, B("А", 0)); g.set(0, 2, B("Б", 0)); g.set(0, 3, B("В", 0));
  eq(g.applyGravity().length, 2); eq(g.get(0, 1).letter, "Б"); eq(g.get(0, 3), null);
});
test("horizontal word", () => {
  const g = new WB.Grid(4, 6); fillRow(g, 0, "ХКОТ");
  const m = WB.findMatches(g, set("КОТ"), RULES); eq(m.length, 1); eq(m[0].word, "КОТ");
});
test("vertical bottom-to-top", () => {
  const g = new WB.Grid(4, 6); g.set(0, 0, B("Ф", 0)); g.set(0, 1, B("Е", 1)); g.set(0, 2, B("Ш", 2));
  const m = WB.findMatches(g, set("ШЕФ"), RULES); eq(m.length, 1); eq(m[0].word, "ШЕФ"); eq(m[0].cells[0].row, 2);
});
test("forward wins over reversed", () => {
  const g = new WB.Grid(4, 6); g.set(1, 0, B("Д", 0)); g.set(1, 1, B("О", 1)); g.set(1, 2, B("М", 2));
  eq(WB.findMatches(g, set("ДОМ", "МОД"), RULES)[0].word, "ДОМ");
});
test("longest word preferred", () => {
  const g = new WB.Grid(4, 6); fillRow(g, 0, "КОРА");
  const m = WB.findMatches(g, set("КОР", "КОРА", "ОРА"), RULES); eq(m.length, 1); eq(m[0].word, "КОРА");
});
test("target counts without dictionary", () => {
  const g = new WB.Grid(4, 6); fillRow(g, 0, "ЖУКИ"); eq(WB.findMatches(g, set(), RULES, "ЖУК")[0].word, "ЖУК");
});
test("three same colors / letters", () => {
  const g = new WB.Grid(4, 6); g.set(3, 0, B("Л", 0)); g.set(3, 1, B("К", 3)); g.set(3, 2, B("А", 3)); g.set(3, 3, B("О", 3));
  const m = WB.findMatches(g, set(), RULES); eq(m.length, 1); eq(m[0].kind, "color");
  const h = new WB.Grid(4, 6); h.set(0, 0, B("У", 3)); h.set(1, 0, B("У", 1)); h.set(2, 0, B("У", 0)); h.set(3, 0, B("Н", 1));
  eq(WB.findMatches(h, set(), RULES)[0].kind, "letter");
});
test("session: solving target continues the game", () => {
  const d = easy(); d.colorCount = 1; d.sameColorToClear = 99; d.sameLetterToClear = 99;
  const s = new WB.GameSession(d, set(), { "К": 1 }, 6, "КККК", WB.Rng(1));
  s.shoot(0); s.shoot(1); s.shoot(2); const r = s.shoot(3);
  ok(r.won); eq(s.solved, 1); ok(!s.isOver);
});
test("session: loses when grid full", () => {
  const d = easy(); d.columns = 2; d.rows = 2; d.colorCount = 6;
  const s = new WB.GameSession(d, set(), { "Ф": 1, "Щ": 1 }, 6, "ЖУК", WB.Rng(3));
  s.shoot(0); s.shoot(0); s.shoot(1); ok(!s.isOver); s.shoot(1); ok(s.isLost);
});
test("boosters: hammer/row/column", () => {
  const d = easy(); d.sameColorToClear = 99; d.sameLetterToClear = 99;
  const mk = () => {
    const s = new WB.GameSession(d, set(), { "Ж": 1 }, 6, "ЖУКИ", WB.Rng(1));
    for (let c = 0; c < 4; c++) for (let r = 0; r < 3; r++) s.addPreset(c, r, "АБВГДЕЗИКЛМН"[c * 3 + r], c);
    return s;
  };
  let s = mk(); s.useBooster("hammer", { col: 1, row: 0 }); eq(s.grid.get(1, 0).letter, "Д");
  s = mk(); eq(s.useBooster("row", { col: 2, row: 0 }).steps[0].removed.length, 4);
  s = mk(); eq(s.useBooster("column", { col: 3, row: -1 }).steps[0].removed.length, 3);
});
test("first block of game and after new target is from target", () => {
  for (let seed = 0; seed < 50; seed++) {
    const s = new WB.GameSession(WB.difficultyById("difficulty_hard"), set(), { "Ы": 5, "Ь": 5 }, 6, "ЛУНА", WB.Rng(seed));
    ok("ЛУНА".includes(s.next.letter)); s.setTarget("КОТ"); ok("КОТ".includes(s.next.letter));
  }
});
test("generator: target letter never gets self-clearing color", () => {
  for (let seed = 0; seed < 30; seed++) {
    const d = easy(); d.targetAssistChance = 1;
    const gen = new WB.BlockGenerator(d, { "Ы": 1 }, WB.Rng(seed)); gen.setTarget("ЛУНА");
    const g = new WB.Grid(4, 6); g.set(0, 0, B("Л", 2)); g.set(0, 1, B("У", 2));
    const n = gen.next(g, RULES); eq(n.letter, "Н"); ok(n.color !== 2);
  }
});
test("wallet persists", () => {
  const mem = {}; const store = { getInt: (k, d) => (k in mem ? mem[k] : d), setInt: (k, v) => { mem[k] = v; } };
  const w = new WB.Wallet(store); w.startRound(); ok(w.tryUse("hammer")); ok(!w.tryUse("hammer"));
  w.addPoints(310); ok(w.tryBuy("hammer")); eq(w.points, 10);
  const w2 = new WB.Wallet(store); eq(w2.points, 10); eq(w2.owned.hammer, 1);
});
test("target deck: no repeats until exhausted", () => {
  const deck = new WB.TargetDeck(["А", "Б", "В"], [], WB.Rng(4));
  eq(new Set([deck.next(), deck.next(), deck.next()]).size, 3);
});
test("save/restore roundtrip", () => {
  const mem = {}; const store = { getInt: (k, d) => (k in mem ? mem[k] : d), setInt: (k, v) => { mem[k] = v; } };
  const w = new WB.Wallet(store); w.startRound(); w.tryUse("row");
  const lang = JSON.parse(fs.readFileSync(path.join(__dirname, "../src/data/ru.json"), "utf8"));
  const words = new Set(lang.board);
  const s = new WB.GameSession(WB.difficultyById("difficulty_medium"), words, lang.letters, 6, "КОРОВА", WB.Rng(7));
  const rng = WB.Rng(3);
  for (let i = 0; i < 12 && !s.isOver; i++) { const cols = [...Array(5).keys()].filter((c) => s.canShoot(c)); s.shoot(cols[rng.next(cols.length)]); }
  const saved = JSON.parse(JSON.stringify(WB.captureGame(s, w, "ru", 5)));
  ok(WB.isValidSave(saved, "ru")); ok(!WB.isValidSave(saved, "en")); eq(saved.freeBoosters[1], 0);
  const r = WB.restoreGame(saved, words, lang.letters, 6, WB.Rng(1));
  eq(r.target, s.target); eq(r.score, s.score); eq(r.next.letter, s.next.letter);
  for (let c = 0; c < 5; c++) for (let rr = 0; rr < 6; rr++) eq((r.grid.get(c, rr) || {}).letter, (s.grid.get(c, rr) || {}).letter);
});

// Обучение: каждый этап срабатывает ровно как задумано, на настоящих данных.
for (const code of ["ru", "en"]) {
  test("tutorial data is clean: " + code, () => {
    const lang = JSON.parse(fs.readFileSync(path.join(__dirname, "../src/data/" + code + ".json"), "utf8"));
    const t = lang.tutorial, words = new Set(lang.board), d = WB.difficultyById("difficulty_easy");
    ok(words.has(t.rowWord), "row word on board");
    const s = new WB.GameSession(d, words, lang.letters, 6, t.target, WB.Rng(1), [...t.target].map((ch, i) => ({ letter: ch, color: i % 4 })));
    for (let i = 0; i < t.target.length; i++) {
      const r = s.shoot(0), last = i === t.target.length - 1;
      eq(r.won, last, "target shot " + i); if (!last) eq(r.steps.length, 0, "no match before last");
    }
    const stage = (a, ca, b, cb, z, cz, kind) => {
      const st = new WB.GameSession(d, words, lang.letters, 6, t.target, WB.Rng(1), [{ letter: z, color: cz }]);
      st.addPreset(0, 0, a, ca); st.addPreset(1, 0, b, cb);
      const m = st.shoot(2).steps.flatMap((x) => x.matches); eq(m.length, 1); eq(m[0].kind, kind);
    };
    stage(t.rowWord[0], 0, t.rowWord[1], 1, t.rowWord[2], 2, "word");
    stage(t.colorLetters[0], 0, t.colorLetters[1], 0, t.colorLetters[2], 0, "color");
    stage(t.sameLetter, 0, t.sameLetter, 1, t.sameLetter, 2, "letter");
  });
}

console.log(passed + " passed, " + failed + " failed");

// Симуляция баланса (тот же простой бот, что и для Unity-версии) — для сверки цифр.
if (process.argv.includes("--sim")) {
  for (const code of ["ru", "en"]) {
    const lang = JSON.parse(fs.readFileSync(path.join(__dirname, "../src/data/" + code + ".json"), "utf8"));
    const words = new Set(lang.board);
    for (const d of WB.DIFFICULTIES) {
      const rng = WB.Rng(42), pool = lang.targets.filter((w) => w.length >= d.targetMinLength && w.length <= d.targetMaxLength);
      let solved = 0, shots = 0;
      const games = 1000;
      for (let gi = 0; gi < games; gi++) {
        const s = new WB.GameSession(d, words, lang.letters, 6, pool[rng.next(pool.length)], rng);
        while (!s.isOver && s.shots < 2000) {
          const g = s.grid, t = s.target, L = s.next.letter;
          let col = -1;
          for (let c = 0; c < g.columns && col < 0; c++) {
            if (!s.canShoot(c)) continue; const n = g.landingRow(c); if (n >= t.length) continue;
            let okp = true; for (let r = 0; r < n; r++) if (g.get(c, r).letter !== t[r]) okp = false;
            if (okp && t[n] === L) col = c;
          }
          if (col < 0) { let best = -1, free = -1; for (let c = 0; c < g.columns; c++) if (s.canShoot(c)) { const f = g.rows - g.landingRow(c); if (f > free) { free = f; best = c; } } col = best; }
          const r = s.shoot(col);
          if (r.won) s.setTarget(pool[rng.next(pool.length)]);
        }
        solved += s.solved; shots += s.shots;
      }
      console.log(code + " " + d.id + ": targets/game " + (solved / games).toFixed(2) + ", shots/game " + (shots / games).toFixed(1));
    }
  }
}
process.exitCode = failed ? 1 : 0;
