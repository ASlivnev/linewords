/*
 * Word Builder — игровая логика без DOM (порт Assets/Scripts/Core из Unity-версии).
 * Поле, поиск совпадений, каскад, генератор кубиков, кошелёк/бустеры, колода целей, сохранение.
 * Работает и в браузере (window.WB), и в Node (module.exports) — для автотестов.
 */
(function (root) {
  "use strict";
  const WB = root.WB || (root.WB = {});

  // ---------- Случайные числа ----------

  /** Генератор случайных чисел: next(n) → целое [0, n), nextDouble() → [0, 1). seed — для тестов. */
  function Rng(seed) {
    if (seed === undefined) {
      return { nextDouble: Math.random, next: (n) => Math.floor(Math.random() * n) };
    }
    let a = seed >>> 0; // mulberry32
    const nextDouble = () => {
      a = (a + 0x6d2b79f5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
    return { nextDouble, next: (n) => Math.floor(nextDouble() * n) };
  }

  // ---------- Сложности ----------

  const DIFFICULTIES = [
    {
      id: "difficulty_easy", columns: 4, rows: 6, minWordLength: 3, sameColorToClear: 3, sameLetterToClear: 3,
      readBottomToTop: true, readRightToLeft: false, colorCount: 4, targetMinLength: 4, targetMaxLength: 4,
      fillerPerBag: 2, targetAssistChance: 0.6, colorAssistChance: 0.5,
    },
    {
      id: "difficulty_medium", columns: 5, rows: 6, minWordLength: 3, sameColorToClear: 3, sameLetterToClear: 3,
      readBottomToTop: true, readRightToLeft: false, colorCount: 4, targetMinLength: 5, targetMaxLength: 5,
      fillerPerBag: 3, targetAssistChance: 0.45, colorAssistChance: 0.4,
    },
    {
      id: "difficulty_hard", columns: 6, rows: 6, minWordLength: 3, sameColorToClear: 3, sameLetterToClear: 3,
      readBottomToTop: true, readRightToLeft: false, colorCount: 4, targetMinLength: 6, targetMaxLength: 6,
      fillerPerBag: 4, targetAssistChance: 0.3, colorAssistChance: 0.35,
    },
  ];
  const difficultyById = (id) => DIFFICULTIES.find((d) => d.id === id) || null;

  // ---------- Поле ----------

  /** Поле columns×rows, строка 0 — верхняя. Кубики прилипают к потолку: столбец заполнен сверху без дыр. */
  class Grid {
    constructor(columns, rows) {
      this.columns = columns;
      this.rows = rows;
      this.cells = new Array(columns * rows).fill(null);
    }
    get(c, r) { return this.cells[r * this.columns + c]; }
    set(c, r, b) { this.cells[r * this.columns + c] = b; }
    isColumnFull(c) { return this.get(c, this.rows - 1) !== null; }
    get isFull() {
      for (let c = 0; c < this.columns; c++) if (!this.isColumnFull(c)) return false;
      return true;
    }
    /** Строка, куда встанет выстреленный кубик, или -1. */
    landingRow(c) {
      for (let r = 0; r < this.rows; r++) if (this.get(c, r) === null) return r;
      return -1;
    }
    place(c, block) {
      const r = this.landingRow(c);
      if (r < 0) throw new Error("Column " + c + " is full");
      this.set(c, r, block);
      return r;
    }
    remove(cells) { for (const p of cells) this.set(p.col, p.row, null); }
    /** Сдвигает кубики к потолку; возвращает перемещения {block, from, to}. */
    applyGravity() {
      const moves = [];
      for (let c = 0; c < this.columns; c++) {
        let write = 0;
        for (let r = 0; r < this.rows; r++) {
          const b = this.get(c, r);
          if (!b) continue;
          if (r !== write) {
            this.set(c, write, b);
            this.set(c, r, null);
            moves.push({ block: b, from: { col: c, row: r }, to: { col: c, row: write } });
          }
          write++;
        }
      }
      return moves;
    }
  }

  // ---------- Поиск совпадений ----------

  const reverse = (s) => s.split("").reverse().join("");

  /**
   * Совпадения по горизонтали (слева направо, опц. справа налево) и вертикали (сверху вниз, опц. снизу вверх):
   * слова (words.has), N одинаковых цветов подряд, M одинаковых букв подряд (цепочка исчезает целиком).
   * Результат: [{kind: "word"|"color"|"letter", cells: [{col,row}], word}].
   */
  function findMatches(grid, words, rules, target) {
    const result = [];
    for (let r = 0; r < grid.rows; r++) {
      const line = [];
      for (let c = 0; c < grid.columns; c++) line.push({ col: c, row: r });
      scanLine(grid, line, words, rules, target, rules.readRightToLeft, result);
    }
    for (let c = 0; c < grid.columns; c++) {
      const line = [];
      for (let r = 0; r < grid.rows; r++) line.push({ col: c, row: r });
      scanLine(grid, line, words, rules, target, rules.readBottomToTop, result);
    }
    return result;
  }

  function scanLine(grid, line, words, rules, target, reversible, result) {
    let start = 0;
    while (start < line.length) {
      if (!grid.get(line[start].col, line[start].row)) { start++; continue; }
      let end = start;
      while (end < line.length && grid.get(line[end].col, line[end].row)) end++;
      const segment = line.slice(start, end);
      findRuns(grid, segment, rules, "color", result);
      findRuns(grid, segment, rules, "letter", result);
      findWords(grid, segment, words, rules, target, reversible, result);
      start = end;
    }
  }

  function findRuns(grid, segment, rules, kind, result) {
    const key = (p) => { const b = grid.get(p.col, p.row); return kind === "color" ? b.color : b.letter; };
    const need = kind === "color" ? rules.sameColorToClear : rules.sameLetterToClear;
    let i = 0;
    while (i < segment.length) {
      let j = i + 1;
      while (j < segment.length && key(segment[j]) === key(segment[i])) j++;
      if (j - i >= need) result.push({ kind, cells: segment.slice(i, j) });
      i = j;
    }
  }

  function findWords(grid, segment, words, rules, target, reversible, result) {
    if (segment.length < rules.minWordLength) return;
    const text = segment.map((p) => grid.get(p.col, p.row).letter).join("");
    const n = text.length;
    const candidates = [];
    const tryAdd = (w, start, len, reversed) => {
      const isTarget = !!target && w === target;
      if (isTarget || words.has(w)) candidates.push({ start, len, isTarget, reversed, word: w });
    };
    const maxLen = Math.min(rules.maxWordLength, n);
    for (let len = rules.minWordLength; len <= maxLen; len++) {
      for (let s = 0; s + len <= n; s++) {
        const sub = text.substr(s, len);
        tryAdd(sub, s, len, false);
        if (reversible) tryAdd(reverse(sub), s, len, true);
      }
    }
    if (!candidates.length) return;
    // Приоритет: цель, длинное, прямое направление, левее/выше. Слова не перекрываются.
    candidates.sort((a, b) =>
      a.isTarget !== b.isTarget ? (a.isTarget ? -1 : 1)
        : a.len !== b.len ? b.len - a.len
          : a.reversed !== b.reversed ? (a.reversed ? 1 : -1)
            : a.start - b.start);
    const used = new Array(n).fill(false);
    for (const c of candidates) {
      let free = true;
      for (let k = c.start; k < c.start + c.len; k++) if (used[k]) { free = false; break; }
      if (!free) continue;
      for (let k = c.start; k < c.start + c.len; k++) used[k] = true;
      const cells = segment.slice(c.start, c.start + c.len);
      if (c.reversed) cells.reverse(); // клетки в порядке чтения
      result.push({ kind: "word", cells, word: c.word });
    }
  }

  // ---------- Генератор букв по частотам ----------

  class LetterGenerator {
    constructor(weights, rng) {
      this.rng = rng;
      this.letters = [];
      this.cumulative = [];
      this.total = 0;
      for (const [ch, w] of Object.entries(weights)) {
        if (w <= 0) continue;
        this.total += w;
        this.letters.push(ch);
        this.cumulative.push(this.total);
      }
    }
    next() {
      const x = this.rng.nextDouble() * this.total;
      for (let i = 0; i < this.cumulative.length; i++) if (x < this.cumulative[i]) return this.letters[i];
      return this.letters[this.letters.length - 1];
    }
  }

  // ---------- Генератор кубиков ----------

  /**
   * Не «чистый рандом»: мешок (все буквы цели + несколько частотных «лишних»), помощь продолжить начатую цель,
   * умные цвета (буква цели не получает цвет, который сотрёт слово; «лишняя» — часто цвет для тройки).
   */
  class BlockGenerator {
    constructor(settings, letterWeights, rng) {
      this.settings = settings;
      this.rng = rng;
      this.filler = new LetterGenerator(letterWeights, rng);
      this.bag = [];
      this.target = "";
      this.firstForTarget = false;
    }

    setTarget(target) {
      this.target = target || "";
      this.bag = [];
      this.firstForTarget = this.target.length > 0;
    }

    next(grid, rules) {
      const letter = this.drawLetter(grid);
      const isTargetLetter = this.target.indexOf(letter) >= 0;
      return { letter, color: this.pickColor(grid, rules, letter, isTargetLetter) };
    }

    drawLetter(grid) {
      if (!this.bag.length) this.refillBag();
      const removeOne = (ch) => { const i = this.bag.indexOf(ch); if (i >= 0) this.bag.splice(i, 1); };

      // Помощь цели: буква, продолжающая начатое на поле слово.
      if (this.target.length && this.rng.nextDouble() < this.settings.targetAssistChance) {
        const best = this.bestTargetLetter(grid);
        if (best.progress >= 2) {
          removeOne(best.letter);
          this.firstForTarget = false;
          return best.letter;
        }
      }

      // Первый кубик под новую цель — всегда одна из её букв.
      if (this.firstForTarget) {
        this.firstForTarget = false;
        const fromTarget = this.bag.filter((ch) => this.target.indexOf(ch) >= 0);
        if (fromTarget.length) {
          const pick = fromTarget[this.rng.next(fromTarget.length)];
          removeOne(pick);
          return pick;
        }
      }

      const i = this.rng.next(this.bag.length);
      return this.bag.splice(i, 1)[0];
    }

    refillBag() {
      for (const ch of this.target) this.bag.push(ch);
      for (let i = 0; i < Math.max(0, this.settings.fillerPerBag); i++) {
        let ch = this.filler.next();
        for (let a = 0; a < 5 && this.target.indexOf(ch) >= 0; a++) ch = this.filler.next();
        this.bag.push(ch);
      }
    }

    bestTargetLetter(grid) {
      let letter = "", progress = 0;
      if (!this.target.length) return { letter, progress };
      for (let c = 0; c < grid.columns; c++) {
        const r = grid.landingRow(c);
        if (r < 0) continue;
        for (const ch of this.target) {
          const p = targetProgressAt(grid, c, r, ch, this.target);
          if (p > progress) { progress = p; letter = ch; }
        }
      }
      return { letter, progress };
    }

    pickColor(grid, rules, letter, isTargetLetter) {
      const colors = this.settings.colorCount;
      if (isTargetLetter) {
        const cell = this.bestCellFor(grid, letter);
        if (cell) {
          const safe = [];
          for (let k = 0; k < colors; k++) if (colorRunAt(grid, cell.col, cell.row, k) < rules.sameColorToClear) safe.push(k);
          if (safe.length) return safe[this.rng.next(safe.length)];
        }
        return this.rng.next(colors);
      }
      if (this.rng.nextDouble() < this.settings.colorAssistChance) {
        const useful = [];
        for (let c = 0; c < grid.columns; c++) {
          const r = grid.landingRow(c);
          if (r < 0) continue;
          for (let k = 0; k < colors; k++)
            if (colorRunAt(grid, c, r, k) >= rules.sameColorToClear && useful.indexOf(k) < 0) useful.push(k);
        }
        if (useful.length) return useful[this.rng.next(useful.length)];
      }
      return this.rng.next(colors);
    }

    bestCellFor(grid, letter) {
      let best = null, bestProgress = 1;
      for (let c = 0; c < grid.columns; c++) {
        const r = grid.landingRow(c);
        if (r < 0) continue;
        const p = targetProgressAt(grid, c, r, letter, this.target);
        if (p > bestProgress) { bestProgress = p; best = { col: c, row: r }; }
      }
      return best;
    }
  }

  /** Длина самого длинного куска цели через новую клетку (горизонталь, вертикаль сверху вниз и снизу вверх). */
  function targetProgressAt(grid, col, row, letter, target) {
    let left = col;
    while (left - 1 >= 0 && grid.get(left - 1, row)) left--;
    let right = col;
    while (right + 1 < grid.columns && grid.get(right + 1, row)) right++;
    let h = "";
    for (let c = left; c <= right; c++) h += c === col ? letter : grid.get(c, row).letter;
    let best = longestTargetPiece(h, col - left, target);
    let v = "";
    for (let r = 0; r < row; r++) v += grid.get(col, r).letter;
    v += letter;
    best = Math.max(best, longestTargetPiece(v, row, target));
    best = Math.max(best, longestTargetPiece(reverse(v), 0, target));
    return best;
  }

  function longestTargetPiece(text, pos, target) {
    let best = 0;
    for (let k = 0; k < target.length; k++) {
      if (text[pos] !== target[k]) continue;
      let len = 1;
      for (let a = pos - 1, b = k - 1; a >= 0 && b >= 0 && text[a] === target[b]; a--, b--) len++;
      for (let a = pos + 1, b = k + 1; a < text.length && b < target.length && text[a] === target[b]; a++, b++) len++;
      best = Math.max(best, len);
    }
    return best;
  }

  function colorRunAt(grid, col, row, color) {
    let h = 1;
    for (let c = col - 1; c >= 0 && grid.get(c, row) && grid.get(c, row).color === color; c--) h++;
    for (let c = col + 1; c < grid.columns && grid.get(c, row) && grid.get(c, row).color === color; c++) h++;
    let v = 1;
    for (let r = row - 1; r >= 0 && grid.get(col, r) && grid.get(col, r).color === color; r--) v++;
    return Math.max(h, v);
  }

  // ---------- Бустеры и кошелёк ----------

  const BOOSTERS = ["hammer", "row", "column"];
  const BOOSTER_PRICE = { hammer: 300, row: 600, column: 600 };
  const FREE_PER_ROUND = 1;
  const WIN_BONUS_PER_LETTER = 50;

  /** Банк очков и бустеры. store: {getInt(key, def), setInt(key, value)}. */
  class Wallet {
    constructor(store) {
      this.store = store;
      this.points = store.getInt("WordsBlocks.Points", 0);
      this.owned = {};
      this.free = {};
      for (const t of BOOSTERS) {
        this.owned[t] = store.getInt("WordsBlocks.Booster." + t, 0);
        this.free[t] = 0;
      }
      this.onChange = null;
    }
    available(t) { return this.free[t] + this.owned[t]; }
    canAfford(t) { return this.points >= BOOSTER_PRICE[t]; }
    changed() { if (this.onChange) this.onChange(); }
    startRound() { for (const t of BOOSTERS) this.free[t] = FREE_PER_ROUND; this.changed(); }
    restoreFree(t, n) { this.free[t] = Math.max(0, n | 0); this.changed(); }
    tryUse(t) {
      if (this.free[t] > 0) this.free[t]--;
      else if (this.owned[t] > 0) this.setOwned(t, this.owned[t] - 1);
      else return false;
      this.changed();
      return true;
    }
    tryBuy(t) {
      if (!this.canAfford(t)) return false;
      this.setPoints(this.points - BOOSTER_PRICE[t]);
      this.setOwned(t, this.owned[t] + 1);
      this.changed();
      return true;
    }
    grant(t) { this.setOwned(t, this.owned[t] + 1); this.changed(); }
    addPoints(n) { if (n <= 0) return; this.setPoints(this.points + n); this.changed(); }
    setPoints(v) { this.points = v; this.store.setInt("WordsBlocks.Points", v); }
    setOwned(t, v) { this.owned[t] = v; this.store.setInt("WordsBlocks.Booster." + t, v); }
  }

  // ---------- Сессия игры ----------

  let nextBlockId = 1;

  /**
   * Игра: выстрел → совпадения → каскад → новая цель / проигрыш. Игра заканчивается только заполнением поля.
   * words — Set слов, которые засчитываются на поле; scripted — заданные первые кубики (обучение).
   */
  class GameSession {
    constructor(settings, words, letterWeights, maxWordLength, target, rng, scripted) {
      this.settings = settings;
      this.words = words;
      this.rng = rng;
      this.target = target;
      this.grid = new Grid(settings.columns, settings.rows);
      this.rules = {
        minWordLength: settings.minWordLength,
        maxWordLength: Math.min(maxWordLength, Math.max(settings.columns, settings.rows)),
        sameColorToClear: settings.sameColorToClear,
        sameLetterToClear: settings.sameLetterToClear,
        readBottomToTop: settings.readBottomToTop,
        readRightToLeft: settings.readRightToLeft,
      };
      this.scripted = (scripted || []).slice();
      this.generator = new BlockGenerator(settings, letterWeights, rng);
      this.generator.setTarget(target);
      this.score = 0;
      this.shots = 0;
      this.solved = 0;
      this.isLost = false;
      this.next = this.createBlock();
    }

    get isOver() { return this.isLost; }

    restoreProgress(solved, score, shots) { this.solved = solved; this.score = score; this.shots = shots; }

    addPreset(col, row, letter, color) {
      const b = { id: nextBlockId++, letter, color };
      this.grid.set(col, row, b);
      return b;
    }

    canShoot(c) { return !this.isOver && c >= 0 && c < this.grid.columns && !this.grid.isColumnFull(c); }

    shoot(c) {
      if (!this.canShoot(c)) return null;
      const result = this.newResult();
      result.block = this.next;
      const row = this.grid.place(c, this.next);
      result.landed = { col: c, row };
      this.shots++;
      this.resolve(result);
      this.next = this.createBlock(); // по полю после каскада
      return result;
    }

    setTarget(target) {
      this.target = target;
      this.generator.setTarget(target);
      if (!this.scripted.length && !this.isOver) this.next = this.createBlock();
    }

    canUseBooster(type, target) { return !this.isOver && this.boosterCells(type, target).length > 0; }

    useBooster(type, target) {
      if (this.isOver) return null;
      const cells = this.boosterCells(type, target);
      if (!cells.length) return null;
      const result = this.newResult();
      result.booster = type;
      result.landed = target;
      const step = { isBooster: true, matches: [], removed: cells.map((p) => this.grid.get(p.col, p.row)), moves: [], score: 0, chain: 0 };
      this.grid.remove(cells);
      step.moves = this.grid.applyGravity();
      result.steps.push(step);
      this.resolve(result);
      return result;
    }

    boosterCells(type, t) {
      const g = this.grid, cells = [];
      if (type === "hammer") {
        if (t.col >= 0 && t.col < g.columns && t.row >= 0 && t.row < g.rows && g.get(t.col, t.row)) cells.push(t);
      } else if (type === "row") {
        if (t.row >= 0 && t.row < g.rows) for (let c = 0; c < g.columns; c++) if (g.get(c, t.row)) cells.push({ col: c, row: t.row });
      } else if (type === "column") {
        if (t.col >= 0 && t.col < g.columns) for (let r = 0; r < g.rows; r++) if (g.get(t.col, r)) cells.push({ col: t.col, row: r });
      }
      return cells;
    }

    newResult() {
      return { block: null, landed: null, booster: null, winBonus: 0, steps: [], scoreGained: 0, won: false, lost: false };
    }

    resolve(result) {
      let chain = 0;
      for (;;) {
        const matches = findMatches(this.grid, this.words, this.rules, this.target);
        if (!matches.length) break;
        chain++;
        const step = { isBooster: false, chain, score: scoreFor(matches) * chain, matches, removed: [], moves: [] };
        const seen = new Set();
        const cells = [];
        for (const m of matches) for (const p of m.cells) {
          const k = p.col + "," + p.row;
          if (!seen.has(k)) { seen.add(k); cells.push(p); }
        }
        for (const p of cells) step.removed.push(this.grid.get(p.col, p.row));
        this.grid.remove(cells);
        step.moves = this.grid.applyGravity();
        result.steps.push(step);
        result.scoreGained += step.score;
        if (matches.some((m) => m.kind === "word" && m.word === this.target)) result.won = true;
      }
      if (result.won) {
        result.winBonus = this.target.length * WIN_BONUS_PER_LETTER;
        result.scoreGained += result.winBonus;
        this.solved++;
      } else if (this.grid.isFull) {
        this.isLost = true;
      }
      this.score += result.scoreGained;
      result.lost = this.isLost;
    }

    createBlock() {
      if (this.scripted.length) {
        const s = this.scripted.shift();
        return { id: nextBlockId++, letter: s.letter, color: s.color };
      }
      const n = this.generator.next(this.grid, this.rules);
      return { id: nextBlockId++, letter: n.letter, color: n.color };
    }
  }

  function scoreFor(matches) {
    let s = 0;
    for (const m of matches) s += m.kind === "word" ? m.cells.length * m.cells.length * 10 : m.cells.length * 5;
    return s;
  }

  // ---------- Колода целей ----------

  /** Слово не повторяется, пока не выпадут все остальные. used — сохранённая история. */
  class TargetDeck {
    constructor(pool, used, rng) {
      this.pool = Array.from(new Set(pool));
      this.rng = rng;
      const poolSet = new Set(this.pool);
      this.used = new Set((used || []).filter((w) => poolSet.has(w)));
    }
    next(last) {
      if (!this.pool.length) return null;
      let fresh = this.pool.filter((w) => !this.used.has(w));
      if (!fresh.length) {
        this.used.clear();
        fresh = this.pool.filter((w) => w !== last || this.pool.length === 1);
      }
      const w = fresh[this.rng.next(fresh.length)];
      this.used.add(w);
      return w;
    }
  }

  // ---------- Сохранение игры ----------

  const SAVE_VERSION = 1;

  function captureGame(session, wallet, language, bestAtStart) {
    const blocks = [];
    for (let c = 0; c < session.grid.columns; c++)
      for (let r = 0; r < session.grid.rows; r++) {
        const b = session.grid.get(c, r);
        if (b) blocks.push({ c, r, l: b.letter, k: b.color });
      }
    return {
      version: SAVE_VERSION, language, difficulty: session.settings.id, target: session.target,
      solved: session.solved, score: session.score, shots: session.shots, bestAtStart,
      freeBoosters: BOOSTERS.map((t) => wallet.free[t]),
      next: { l: session.next.letter, k: session.next.color }, blocks,
    };
  }

  function isValidSave(s, language) {
    const d = s && difficultyById(s.difficulty);
    if (!d || s.version !== SAVE_VERSION || s.language !== language || !s.target || !s.next || !Array.isArray(s.blocks)) return false;
    return s.blocks.every((b) => b && b.l && b.c >= 0 && b.c < d.columns && b.r >= 0 && b.r < d.rows);
  }

  function restoreGame(s, words, letterWeights, maxWordLength, rng) {
    const d = difficultyById(s.difficulty);
    const session = new GameSession(d, words, letterWeights, maxWordLength, s.target, rng, [{ letter: s.next.l, color: s.next.k }]);
    s.blocks.slice().sort((a, b) => a.r - b.r).forEach((b) => session.addPreset(b.c, b.r, b.l, b.k));
    session.restoreProgress(s.solved, s.score, s.shots);
    return session;
  }

  Object.assign(WB, {
    Rng, DIFFICULTIES, difficultyById, Grid, findMatches, LetterGenerator, BlockGenerator, targetProgressAt,
    colorRunAt, BOOSTERS, BOOSTER_PRICE, FREE_PER_ROUND, WIN_BONUS_PER_LETTER, Wallet, GameSession, TargetDeck,
    captureGame, isValidSave, restoreGame,
  });
  if (typeof module !== "undefined" && module.exports) module.exports = WB;
})(typeof window !== "undefined" ? window : globalThis);
