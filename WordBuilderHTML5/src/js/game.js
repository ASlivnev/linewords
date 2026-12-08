/*
 * Word Builder — экраны и ход игры (порт Game/GameController.cs, UI/*.cs, View/BoardView.cs).
 * Отрисовка — каждый кадр из состояния (immediate mode), анимации — промисы E.tween, которые
 * отменяются при смене экрана (как StopAllCoroutines в Unity).
 */
(function (root) {
  "use strict";
  const WB = root.WB;
  const { E, Palette, css, drawText, drawPanel, fillRounded, strokeRounded, drawLetterTile, blockStyles, wordStyle,
    icon, tinted, softCircle, tileSprite, platform, audio } = WB;
  const { Ease, lerp, clamp, tween, wait, until, guard, run } = E;

  const DEBUG = /[?&]debug\b/.test(location.search) || location.hostname === "localhost" || location.hostname === "127.0.0.1";

  const KEYS = {
    tutorialDone: "WordsBlocks.TutorialDone",
    muted: "WordsBlocks.Muted",
    saved: "WordsBlocks.SavedGame",
    best: (d) => "WordsBlocks.BestWords." + d.id,
    language: "WordsBlocks.Language",
    noAds: "WordsBlocks.Debug.NoAds",
  };

  const BOOSTER_ICON = { hammer: "hammer", row: "arrow", column: "cannon" };

  // ---------- Язык ----------

  /** ru/uk/be/kk → русский, всё остальное → английский (как LanguageRegistry.FromLocale). */
  function fromLocale(locale) {
    if (!locale) return null;
    const p = String(locale).toLowerCase().replace("_", "-").split("-")[0];
    if (!p) return null;
    return ["ru", "uk", "be", "kk"].indexOf(p) >= 0 ? "ru" : "en";
  }

  function makeLang(j) {
    return {
      code: j.code, name: j.name, ui: j.ui, letters: j.letters, tutorial: j.tutorial,
      board: new Set(j.board), targets: j.targets, maxWordLength: j.maxWordLength, defs: null, defsPromise: null,
      tr(key) {
        let s = Object.prototype.hasOwnProperty.call(this.ui, key) ? this.ui[key] : key;
        for (let i = 1; i < arguments.length; i++) s = s.split("{" + (i - 1) + "}").join(String(arguments[i]));
        return s;
      },
    };
  }

  const fetchJson = (url) => fetch(url).then((r) => { if (!r.ok) throw new Error(url + ": " + r.status); return r.json(); });

  async function fetchLang(code) {
    const pre = root.__WB_PRE;
    if (pre && pre.code === code && pre.data) {
      try { return makeLang(await pre.data); } catch (e) { /* загрузим заново */ }
    }
    return makeLang(await fetchJson("data/" + code + ".json"));
  }

  /** Толкования — отдельным файлом, в фоне после старта (нужны только окну слова). */
  function loadDefs(lang) {
    if (!lang.defsPromise)
      lang.defsPromise = fetchJson("data/" + lang.code + ".defs.json")
        .then((d) => { lang.defs = d; })
        .catch((e) => { console.warn("[WordsBlocks] definitions:", e); lang.defsPromise = null; });
    return lang.defsPromise;
  }

  // ---------- Состояние ----------

  const A = {
    lang: null, wallet: null, session: null, difficulty: null, screen: null, rng: WB.Rng(),
    tutorialActive: false, tutorialColumn: 0, tutorialLastTurn: null,
    bestWords: 0, bestAtGameStart: 0, recordCelebrated: false,
    busy: false, pending: null, adInProgress: false, hasSaved: false,
  };
  let V = null; // вид игрового экрана
  let O = { popup: null, shop: null, result: null, tutorial: null, debug: null }; // окна поверх
  const screenFx = new E.FxLayer();

  const tr = function () { return A.lang.tr.apply(A.lang, arguments); };
  const sfx = (name) => audio.play(name);
  const noAds = () => DEBUG && WB.localStore.get(KEYS.noAds) === "1";

  // ---------- Геометрия игрового экрана ----------

  const SIDE = 480; // ширина боковых панелей в альбомной раскладке

  /**
   * Раскладка игрового экрана в «дизайн-координатах», целиком вписанная в окно.
   * Портрет (телефон): колонка 1080×(1620…2340) — сверху панель, поле, снизу бустеры.
   * Альбом (окно 16:9 на десктопе, телефон боком): высота 1080, поле крупно по центру, слева панель цели
   * и очков, справа бустеры — иначе в окне 907×510 колонка сжимается в нечитаемую полоску.
   */
  function layout() {
    const W = E.rootW, H = E.rootH;
    const cols = A.difficulty.columns, rows = A.difficulty.rows;
    const fitBoard = (area) => Math.floor(Math.min((area.w - 28) / cols, (area.h - 28) / (rows + 1.6)));
    let L;
    if (W / Math.max(1, H) >= 1.2) {
      const designH = 1080, designW = clamp((1080 * W) / Math.max(1, H), 1700, 2400);
      const hud = { x: 30, y: 30, w: SIDE, h: 110 + 20 + 88 + 20 + 400 };
      const bar = { x: designW - 30 - SIDE, y: 30, w: SIDE, h: designH - 60 };
      const area = { x: 30 + SIDE + 30, y: 30, w: designW - 2 * (60 + SIDE), h: designH - 60 };
      L = { landscape: true, designW, designH, hud, bar, area };
    } else {
      const designW = 1080, designH = clamp((1080 * H) / Math.max(1, W), 1620, 2340);
      const full = { x: 30, y: 30, w: 1020, h: designH - 60 };
      const hudH = Math.min(360, full.h * 0.25), barH = Math.min(150, full.h * 0.1);
      const hud = { x: full.x, y: full.y, w: full.w, h: hudH };
      const bar = { x: full.x, y: full.y + full.h - barH, w: full.w, h: barH };
      const top = full.y + hudH + 30, bottom = bar.y - 30;
      const area = { x: full.x, y: top, w: full.w, h: bottom - top };
      L = { landscape: false, designW, designH, hud, bar, area };
    }
    L.gs = Math.min(W / L.designW, H / L.designH);
    L.cols = cols; L.rows = rows;
    L.cell = fitBoard(L.area);
    L.cx = L.area.x + L.area.w / 2;
    L.cy = L.area.y + L.area.h / 2 - L.cell * 0.8;
    L.shooterY = rows / 2 + 1;
    return L;
  }

  /** Перевод прямоугольника из координат игрового экрана в корневые (для оверлея обучения). */
  function designToRoot(L, r) {
    const ox = E.rootW / 2 - (L.designW / 2) * L.gs, oy = E.rootH / 2 - (L.designH / 2) * L.gs;
    return { x: ox + r.x * L.gs, y: oy + r.y * L.gs, w: r.w * L.gs, h: r.h * L.gs };
  }

  const cellPos = (c, r) => ({ x: c - (A.difficulty.columns - 1) / 2, y: r - (A.difficulty.rows - 1) / 2 });

  // ---------- Вид поля ----------

  function newView() {
    return {
      views: new Set(), byId: new Map(), next: null, nextHidden: false, hint: null, highlightCol: -1, interactable: true,
      sprites: [], shake: { x: 0, y: 0 }, pulse: 1, fx: new E.FxLayer(), L: null,
      hud: { word: "", scales: [], wordsScale: 1, panelScale: 1 }, boostersBounds: null,
    };
  }

  function makeBlockView(b, x, y) {
    const v = { b, x, y, sx: 1, sy: 1, glow: false, ox: 0, oy: 0 };
    V.views.add(v);
    return v;
  }

  function removeView(v) { V.views.delete(v); }

  /** Расставить кубики по текущему полю (BoardView.Restore). */
  function restoreViews() {
    V.views.clear();
    V.byId.clear();
    V.next = null;
    const g = A.session.grid;
    for (let c = 0; c < g.columns; c++)
      for (let r = 0; r < g.rows; r++) {
        const b = g.get(c, r);
        if (!b) continue;
        const p = cellPos(c, r);
        V.byId.set(b.id, makeBlockView(b, p.x, p.y));
      }
    setNext(A.session.isOver ? null : A.session.next);
  }

  function setNext(block) {
    if (V.next) removeView(V.next);
    V.next = null;
    if (!block) return;
    const L = V.L || layout();
    const v = makeBlockView(block, 0, L.shooterY);
    v.sx = v.sy = 0.3;
    V.next = v;
    run(tween(0.18, (k) => { v.sx = v.sy = lerp(0.3, 1, k); }, Ease.outBack));
  }

  function moveView(v, to, duration, ease) {
    const fx = v.x, fy = v.y;
    return tween(duration, (k) => { v.x = lerp(fx, to.x, k); v.y = lerp(fy, to.y, k); }, ease);
  }

  async function shake(target, amplitude, duration) {
    await tween(duration, (k) => {
      const d = 1 - k, a = Math.random() * Math.PI * 2, r = Math.random() * amplitude * d;
      target.x = Math.cos(a) * r; target.y = Math.sin(a) * r;
    }, Ease.linear);
    target.x = target.y = 0;
  }

  async function animateShot(block, landed) {
    const L = V.L;
    let v;
    if (V.next && V.next.b === block) { v = V.next; V.next = null; }
    else v = makeBlockView(block, 0, L.shooterY);
    V.byId.set(block.id, v);
    const target = cellPos(landed.col, landed.row);
    v.x = target.x; v.y = L.shooterY; v.sx = v.sy = 1;
    await moveView(v, target, clamp(Math.abs(L.shooterY - target.y) / 22, 0.08, 0.25), Ease.inCubic);
    // Приземление: сплющивается о потолок и упруго возвращается.
    await tween(0.22, (k) => { const e = Ease.outBack(k); v.sx = lerp(1.18, 1, e); v.sy = lerp(0.8, 1, e); }, Ease.linear);
  }

  async function animateHighlight(blocks) {
    const list = blocks.map((b) => V.byId.get(b.id)).filter(Boolean);
    for (const v of list) v.glow = true;
    await tween(0.3, (k) => { const s = 1 + Math.sin(k * Math.PI) * 0.12; for (const v of list) v.sx = v.sy = s; }, Ease.linear);
  }

  async function animateRemove(blocks) {
    const cell = V.L.cell;
    const list = [];
    for (const b of blocks) { const v = V.byId.get(b.id); if (v) { list.push(v); V.byId.delete(b.id); } }
    for (const v of list) E.burst(V.fx, v.x * cell, v.y * cell, Palette.blockColor(v.b.color), cell / 110, 10, 1);
    await tween(0.2, (k) => {
      const s = k < 0.3 ? lerp(1, 1.2, k / 0.3) : lerp(1.2, 0, (k - 0.3) / 0.7);
      for (const v of list) v.sx = v.sy = s;
    }, Ease.linear);
    for (const v of list) removeView(v);
  }

  async function animateMoves(moves) {
    if (!moves.length) return;
    const jobs = [];
    for (const m of moves) {
      const v = V.byId.get(m.block.id);
      if (v) jobs.push(moveView(v, cellPos(m.to.col, m.to.row), 0.15));
    }
    await Promise.all(jobs.concat([wait(0.15)]));
  }

  function showFloatingText(blocks, text, color) {
    let sx = 0, sy = 0, n = 0;
    for (const b of blocks) { const v = V.byId.get(b.id); if (v) { sx += v.x; sy += v.y; n++; } }
    if (!n) return;
    const cell = V.L.cell;
    E.floatingText(V.fx, (sx / n) * cell, (sy / n) * cell, text, color, Math.round(cell * 0.45), cell * 1.1, 0.9);
  }

  function showCenterText(text, color) {
    const cell = V.L.cell;
    E.floatingText(V.fx, 0, -cell * 0.5, text, color, Math.round(cell * 0.7), cell * 1.4, 1.1);
  }

  /** Временная картинка на поле (молоток, стрела, пушка, ядро, вспышка). Координаты — клетки. */
  function addSprite(name, color, x, y, size, opts) {
    const s = Object.assign({ name, img: tinted(icon(name), color), color, x, y, size, rot: 0, scale: 1, alpha: color[3],
      px: 0.5, py: 0.5, shadow: true, grow: 1 }, opts || {});
    V.sprites.push(s);
    return s;
  }
  const removeSprite = (s) => { V.sprites = V.sprites.filter((x) => x !== s); };

  async function fadeOutSprite(s, duration, grow) {
    const a = s.alpha;
    await tween(duration, (k) => { s.alpha = a * (1 - k); s.grow = lerp(1, grow, k); }, Ease.linear);
    removeSprite(s);
  }

  /** Плитка «лопается»: вспышка, рост и исчезновение; при burst — ещё и встряска. */
  async function pop(block, withShake) {
    const v = V.byId.get(block.id);
    if (!v) return;
    V.byId.delete(block.id);
    v.glow = true;
    const cell = V.L.cell;
    E.burst(V.fx, v.x * cell, v.y * cell, Palette.blockColor(v.b.color), cell / 100, 12, 1);
    if (withShake) {
      const off = { x: 0, y: 0 };
      v.shakeRef = off;
      await shake(off, 0.08, 0.08);
    }
    await tween(0.16, (k) => {
      v.sx = v.sy = k < 0.4 ? lerp(1, 1.3, k / 0.4) : lerp(1.3, 0, (k - 0.4) / 0.6);
    }, Ease.linear);
    removeView(v);
  }

  async function animateHammer(target, removed, onImpact) {
    const p = cellPos(target.col, target.row);
    const size = 1.3, reach = size * 0.76;
    // Пивот у конца рукояти; в конце удара (поворот 90°) бойок приходится точно в плитку.
    const h = addSprite("hammer", [0.92, 0.9, 0.86, 1], p.x + 0.7071 * reach, p.y + 0.7071 * reach, size,
      { px: 0.15, py: 0.85, scale: 0, rot: 20 });
    await tween(0.12, (k) => { h.scale = k; }, Ease.outBack);
    await tween(0.14, (k) => { h.rot = lerp(20, -10, k); });
    await tween(0.09, (k) => { h.rot = lerp(-10, 90, k); }, Ease.inCubic);
    onImpact();
    run(shake(V.shake, 0.06, 0.18));
    for (const b of removed) run(pop(b, true));
    await tween(0.08, (k) => { h.rot = lerp(90, 75, k); });
    await tween(0.18, (k) => { h.alpha = 1 - k; });
    removeSprite(h);
    await wait(0.05);
  }

  async function animateArrow(row, removed) {
    const y = cellPos(0, row).y, size = 1.1, cols = A.difficulty.columns;
    const a = addSprite("arrow", Palette.Accent, 0, y, size);
    const from = -(cols / 2 + 1), to = cols / 2 + 1;
    let pending = removed.slice();
    await tween(0.45, (k) => {
      const x = lerp(from, to, k);
      a.x = x;
      a.y = y - Math.sin(k * Math.PI * 3) * 0.03;
      const tip = x + size * 0.45;
      pending = pending.filter((b) => {
        const v = V.byId.get(b.id);
        if (!v || v.x > tip) return true;
        run(pop(b, false));
        return false;
      });
    }, Ease.linear);
    for (const b of pending) run(pop(b, false));
    removeSprite(a);
    await wait(0.15);
  }

  async function animateCannon(col, removed, onFire) {
    const L = V.L, x = cellPos(col, 0).x, baseY = L.shooterY;
    const c = addSprite("cannon", [0.75, 0.78, 0.86, 1], x, baseY, 1.1, { scale: 0 });
    V.nextHidden = true;
    await tween(0.15, (k) => { c.scale = k; }, Ease.outBack);
    await wait(0.08);
    onFire();
    const muzzleY = baseY - 0.5;
    const flash = addSprite("ball", [1, 0.85, 0.4, 0.9], x, muzzleY, 0.7, { shadow: false });
    run(fadeOutSprite(flash, 0.2, 1.6));
    run(tween(0.25, (k) => { c.y = baseY + 0.2 * Math.sin(k * Math.PI); }));
    run(shake(V.shake, 0.05, 0.2));
    const ball = addSprite("ball", [0.18, 0.18, 0.22, 1], x, muzzleY, 0.42);
    const toY = -(L.rows / 2 + 0.8);
    let pending = removed.slice();
    await tween(0.4, (k) => {
      const y = lerp(muzzleY, toY, k);
      ball.y = y;
      pending = pending.filter((b) => {
        const v = V.byId.get(b.id);
        if (!v || v.y < y) return true;
        run(pop(b, true));
        return false;
      });
    }, Ease.inCubic);
    for (const b of pending) run(pop(b, true));
    run(fadeOutSprite(ball, 0.15, 1.5));
    await tween(0.15, (k) => { c.scale = 1 - k; }, Ease.inCubic);
    removeSprite(c);
    V.nextHidden = false;
    await wait(0.1);
  }

  // ---------- Отрисовка игрового экрана ----------

  function drawTileWord(ctx, word, x, y, w, h, maxTile, scales, px) {
    const n = word.length;
    if (!n || w <= 0) return;
    const tile = Math.min(maxTile, h, w / (n + (n - 1) * 0.1));
    const step = tile * 1.1;
    const start = x + w / 2 - (step * (n - 1)) / 2;
    for (let i = 0; i < n; i++) {
      const s = scales && scales[i] !== undefined ? scales[i] : 1;
      if (s <= 0.001) continue;
      drawLetterTile(ctx, wordStyle, word[i], start + i * step, y + h / 2, tile, px, s, s);
    }
  }

  /** Плитки слова по очереди «выпрыгивают» (TileWord.PopIn). */
  function popIn(holder, word) {
    holder.scales = word.split("").map(() => 0);
    holder.scales.forEach((_, i) => run((async () => {
      await wait(i * 0.06);
      await tween(0.3, (k) => { holder.scales[i] = Ease.outBack(k); }, Ease.linear);
    })()));
  }

  function drawGame() {
    const ctx = E.ctx;
    const L = (V.L = layout());
    ctx.save();
    ctx.translate(E.rootW / 2, E.rootH / 2);
    ctx.scale(L.gs, L.gs);
    ctx.translate(-L.designW / 2, -L.designH / 2);
    drawBoard(ctx, L);
    drawHud(ctx, L);
    drawBoosters(ctx, L);
    ctx.restore();
  }

  function drawBoard(ctx, L) {
    const { cell, cols, rows } = L;
    const px = E.pixelScale();
    ctx.save();
    ctx.translate(L.cx, L.cy);
    if (V.pulse !== 1) ctx.scale(V.pulse, V.pulse);
    const bw = cols * cell + 28, bh = rows * cell + 28;
    // Мягкая тень под полем: несколько полупрозрачных слоёв (дешевле, чем shadowBlur каждый кадр).
    for (let i = 4; i >= 1; i--)
      fillRounded(ctx, [0.06, 0.01, 0.2, 0.07], -bw / 2 - i * 6, -bh / 2 + 10 - i * 4, bw + i * 12, bh + i * 14, 30 + i * 6);
    drawPanel(ctx, Palette.Board, -bw / 2, -bh / 2, bw, bh);
    const s = cell - 8;
    for (let c = 0; c < cols; c++)
      for (let r = 0; r < rows; r++) {
        const p = cellPos(c, r);
        fillRounded(ctx, Palette.Cell, p.x * cell - s / 2, p.y * cell - s / 2, s, s);
      }
    // Подсветка столбцов: пульс (обучение) или красный — столбец заполнен.
    const grid = A.session.grid;
    for (let c = 0; c < cols; c++) {
      let color = null;
      if (c === V.highlightCol) color = WB.withAlpha(Palette.Accent, 0.18 + 0.14 * Math.sin(E.time * 5));
      else if (grid.isColumnFull(c)) color = [0.9, 0.2, 0.2, 0.12];
      if (color) fillRounded(ctx, color, cellPos(c, 0).x * cell - (cell - 4) / 2, -rows * cell / 2, cell - 4, rows * cell);
    }

    // Слой кубиков (трясётся при ударах).
    ctx.translate(V.shake.x * cell, V.shake.y * cell);
    const sy = L.shooterY * cell;
    drawPanel(ctx, [0.08, 0.03, 0.25, 0.45], -cols * cell / 2, sy - cell * 0.45, cols * cell, cell * 0.9);
    if (V.hint)
      drawText(ctx, V.hint, -cols * cell / 2, sy - cell * 0.45, cols * cell, cell * 0.9,
        { size: Math.round(clamp(cell * 0.3, 28, 48)), color: Palette.Accent, bold: true });

    // Одна зона ввода на всё поле + зону пушки; клетку вычисляем по точке нажатия.
    const top = -(rows / 2) * cell - 14, bottom = sy + cell * 0.6;
    E.hit("board", -cols * cell / 2, top, cols * cell, bottom - top, {
      onClick: (lx, ly) => {
        if (!V.interactable) return;
        const col = Math.floor(lx / cell + cols / 2);
        if (col < 0 || col >= cols) return;
        const fromTop = ly + (rows / 2) * cell;
        const row = fromTop >= 0 && fromTop < rows * cell ? Math.floor(fromTop / cell) : -1;
        onCellClicked(col, row);
      },
    });

    const glowImg = tinted(softCircle(), Palette.Accent);
    for (const v of V.views) {
      if (v === V.next && (V.hint || V.nextHidden)) continue;
      const ox = v.shakeRef ? v.shakeRef.x : 0, oy = v.shakeRef ? v.shakeRef.y : 0;
      const x = (v.x + ox) * cell, y = (v.y + oy) * cell;
      if (v.glow) {
        const g = s * 1.6;
        ctx.globalAlpha = 0.9;
        ctx.drawImage(glowImg, x - (g * v.sx) / 2, y - (g * v.sy) / 2, g * v.sx, g * v.sy);
        ctx.globalAlpha = 1;
      }
      if (v.sx > 0.001) drawLetterTile(ctx, blockStyles[v.b.color % blockStyles.length], v.b.letter, x, y, s, px, v.sx, v.sy);
    }

    if (A.tutorialActive && V.highlightCol >= 0 && !A.busy && !(O.tutorial && O.tutorial.blocking)) {
      const r = grid.landingRow(V.highlightCol);
      if (r >= 0) { const p = cellPos(V.highlightCol, r); drawHand(ctx, p.x * cell, p.y * cell, cell * 1.25); }
    }

    for (const sp of V.sprites) {
      const size = sp.size * cell * sp.scale * sp.grow;
      if (size <= 0.5) continue;
      ctx.save();
      ctx.translate(sp.x * cell, sp.y * cell);
      ctx.rotate((-sp.rot * Math.PI) / 180);
      const x0 = -sp.px * size, y0 = -sp.py * size;
      if (sp.shadow) {
        ctx.globalAlpha = 0.4 * sp.alpha;
        ctx.drawImage(tinted(icon(sp.name), [0, 0, 0, 1]), x0 + 4, y0 + 6, size, size);
      }
      ctx.globalAlpha = sp.alpha;
      ctx.drawImage(sp.img, x0, y0, size, size);
      ctx.restore();
    }
    ctx.globalAlpha = 1;

    V.fx.update(E.dt);
    V.fx.draw(ctx);
    ctx.restore();
  }

  /**
   * Рука-подсказка в обучении: подлетает к клетке, «нажимает» её (с кругом-волной) и повторяет.
   * (x, y) — кончик пальца, s — размер (клетка).
   */
  function drawHand(ctx, x, y, s) {
    const t = (E.time % 1.5) / 1.5;
    const approach = t < 0.35 ? Ease.outCubic(t / 0.35) : 1;
    const press = t > 0.35 && t < 0.55 ? Math.sin(((t - 0.35) / 0.2) * Math.PI) : 0;
    const fade = t > 0.85 ? 1 - (t - 0.85) / 0.15 : t < 0.1 ? t / 0.1 : 1;
    if (t > 0.4) {
      const k = (t - 0.4) / 0.6;
      ctx.beginPath();
      ctx.arc(x, y, s * (0.12 + 0.4 * k), 0, Math.PI * 2);
      ctx.lineWidth = s * 0.06 * (1 - k);
      ctx.strokeStyle = css(WB.WHITE, 0.9 * (1 - k));
      ctx.stroke();
    }
    const sc = s * (1 - 0.1 * press);
    ctx.save();
    ctx.globalAlpha = fade;
    ctx.translate(x + s * 0.35 * (1 - approach), y + s * (0.08 + 0.45 * (1 - approach)));
    ctx.rotate(-0.25);
    ctx.scale(sc, sc);
    // Кисть из скруглённых частей: сначала толстый контур всех частей, затем белая заливка поверх — остаётся
    // только внешний контур.
    const parts = [
      [-0.1, 0, 0.2, 0.62, 0.1], // указательный палец
      [-0.12, 0.36, 0.48, 0.46, 0.16], // ладонь
      [0.08, 0.3, 0.14, 0.3, 0.07], [0.2, 0.33, 0.14, 0.28, 0.07], // согнутые пальцы
      [-0.32, 0.46, 0.28, 0.14, 0.07], // большой палец
    ];
    ctx.fillStyle = css(Palette.TextOutline, 0.35);
    for (const [px, py, pw, ph, pr] of parts) { WB.roundRectPath(ctx, px + 0.03, py + 0.06, pw, ph, pr); ctx.fill(); }
    ctx.fillStyle = css(Palette.TextOutline);
    for (const [px, py, pw, ph, pr] of parts) { WB.roundRectPath(ctx, px - 0.035, py - 0.035, pw + 0.07, ph + 0.07, pr + 0.035); ctx.fill(); }
    ctx.fillStyle = "#ffffff";
    for (const [px, py, pw, ph, pr] of parts) { WB.roundRectPath(ctx, px, py, pw, ph, pr); ctx.fill(); }
    ctx.fillStyle = css(Palette.Accent);
    WB.roundRectPath(ctx, -0.12, 0.78, 0.48, 0.14, 0.05);
    ctx.fill();
    ctx.restore();
  }

  function drawHud(ctx, L) {
    const a = L.hud, B = 110, gap = 20, h = V.hud;
    const rowY = a.y + B / 2;
    // Узкая колонка — кнопка «Меню» уже, чтобы очкам хватило места.
    const menuW = L.landscape ? 240 : clamp(a.w * 0.26, 170, 240);
    E.button("hud.menu", a.x + menuW / 2, rowY, menuW, B, Palette.ButtonAlt, tr("menu"), 36, showMenu);
    muteButton("hud.mute", a.x + a.w - B / 2, rowY);
    E.button("hud.restart", a.x + a.w - B * 1.5 - gap, rowY, B, B, Palette.ButtonAlt, "", 10, restart, { icon: "restart" });

    // Очки: в портрете — между кнопками, в альбоме — отдельной строкой во всю ширину панели.
    const ph = 88;
    const pill = L.landscape
      ? { x: a.x, y: a.y + B + gap, w: a.w, h: ph }
      : (() => {
        const sl = a.x + menuW + gap, sr = a.x + a.w - B * 2 - gap * 2, pw = Math.max(100, sr - sl);
        return { x: (sl + sr) / 2 - pw / 2, y: rowY - ph / 2, w: pw, h: ph };
      })();
    drawPanel(ctx, Palette.Panel, pill.x, pill.y, pill.w, pill.h);
    drawText(ctx, tr("score", A.wallet.points), pill.x + 16, pill.y, pill.w - 32, pill.h,
      { size: L.landscape ? 46 : 40, fit: 20, color: Palette.Accent, bold: true });

    const panelTop = L.landscape ? pill.y + ph + gap : a.y + B + gap;
    const panelH = Math.max(120, a.y + a.h - panelTop);
    const panel = { x: a.x, y: panelTop, w: a.w, h: panelH };
    V.targetPanel = panel;
    ctx.save();
    ctx.translate(panel.x + panel.w / 2, panel.y + panel.h / 2);
    ctx.scale(h.panelScale, h.panelScale);
    ctx.translate(-panel.w / 2, -panel.h / 2);
    drawPanel(ctx, Palette.Panel, 0, 0, panel.w, panel.h);
    drawText(ctx, tr("target_label"), 0, 0, panel.w, panel.h * 0.26, { size: L.landscape ? 40 : 34, color: Palette.TextDim });
    drawTileWord(ctx, h.word, panel.w * 0.03, panel.h * 0.24, panel.w * 0.94, panel.h * 0.47, 110, h.scales, E.pixelScale());
    const wy = panel.h * 0.7, wh = panel.h * 0.3 - 6;
    ctx.save();
    ctx.translate(panel.w / 2, wy + wh / 2);
    ctx.scale(h.wordsScale, h.wordsScale);
    drawText(ctx, h.wordsText, -panel.w / 2 + 10, -wh / 2, panel.w - 20, wh,
      { size: L.landscape ? 38 : 32, fit: 20, color: h.wordsColor, bold: true });
    ctx.restore();
    ctx.restore();
  }

  function muteButton(id, cx, cy) {
    E.button(id, cx, cy, 110, 110, Palette.ButtonAlt, "", 10, () => {
      audio.toggleMute();
      platform.setInt(KEYS.muted, audio.muted ? 1 : 0);
    }, { icon: audio.muted ? "soundOff" : "soundOn", iconColor: audio.muted ? Palette.TextDim : null });
  }

  function drawBoosters(ctx, L) {
    // Портрет — в ряд под полем, альбом — столбиком справа.
    const a = L.bar, n = WB.BOOSTERS.length, gap = L.landscape ? 48 : 36;
    const size = L.landscape ? Math.min(170, a.w, (a.h - gap * (n - 1)) / n) : Math.min(150, a.h, (a.w - gap * (n - 1)) / n);
    const total = size * n + gap * (n - 1);
    const cx = a.x + a.w / 2, cy = a.y + a.h / 2;
    V.boostersBounds = L.landscape
      ? { x: cx - size / 2, y: cy - total / 2, w: size, h: total }
      : { x: cx - total / 2, y: cy - size / 2, w: total, h: size };
    WB.BOOSTERS.forEach((t, i) => {
      const off = -total / 2 + size / 2 + i * (size + gap);
      const x = L.landscape ? cx : cx + off, y = L.landscape ? cy + off : cy;
      const count = A.wallet.available(t);
      E.button("boost." + t, x, y, size, size, A.pending === t ? Palette.Accent : Palette.ButtonAlt, "", 10,
        () => onBoosterClicked(t), {
          icon: BOOSTER_ICON[t],
          // Значок: красная плитка с числом (как уведомление) или зелёная с «+».
          badge: (bx, by, bw) => {
            const cx = bx + bw - 12, cy = by + 12;
            ctx.drawImage(tileSprite(Palette.blockColor(count > 0 ? 0 : 2)), cx - 28, cy - 28, 56, 56);
            drawText(ctx, count > 0 ? String(count) : "+", cx - 28, cy - 28, 56, 56, { size: 36, bold: true });
          },
        });
    });
  }

  // ---------- Окна ----------

  /** Анимация появления окна: масштаб from → 1. */
  function popScale(holder, from, duration) {
    holder.scale = from;
    run(tween(duration, (k) => { holder.scale = lerp(from, 1, k); }, Ease.outBack));
  }

  function withPanelScale(ctx, w, h, s, fn) {
    ctx.save();
    ctx.translate(w / 2, h / 2);
    ctx.scale(s, s);
    ctx.translate(-w / 2, -h / 2);
    fn();
    ctx.restore();
  }

  /** Окно слова: тег, плитки, толкование, счёт; ждёт «ОК». */
  async function showPopup(word, isTarget, stats) {
    const p = { word, isTarget, stats, scale: 0.7, closed: false, scales: [] };
    O.popup = p;
    popIn(p, word);
    popScale(p, 0.7, 0.22);
    if (!A.lang.defs) loadDefs(A.lang);
    await until(() => p.closed);
    sfx("click");
    O.popup = null;
  }

  function drawPopup(ctx, p) {
    E.modalBackdrop("popup.bg");
    ctx.save();
    E.fitBox(900, 760);
    withPanelScale(ctx, 900, 760, p.scale, () => {
      drawPanel(ctx, Palette.Panel, 0, 0, 900, 760);
      if (p.isTarget) drawText(ctx, tr("target_word"), 40, 40, 820, 60, { size: 40, color: Palette.Accent, bold: true });
      drawTileWord(ctx, p.word, 50, 115, 800, 130, 125, p.scales, E.pixelScale());
      const defs = A.lang.defs;
      const def = defs ? defs[p.word] || tr("no_definition") : "…";
      drawText(ctx, def, 50, 240, 800, 280, { size: 40, fit: 26, color: Palette.TextDim, valign: "top" });
      if (p.stats) drawText(ctx, p.stats, 40, 532, 820, 56, { size: 36, color: Palette.Accent, bold: true });
      E.button("popup.ok", 450, 670, 420, 110, Palette.Button, tr("ok"), 44, () => { p.closed = true; });
    });
    ctx.restore();
  }

  function drawResult(ctx, r) {
    E.modalBackdrop("result.bg");
    ctx.save();
    E.fitBox(900, 700);
    withPanelScale(ctx, 900, 700, r.scale, () => {
      drawPanel(ctx, Palette.Panel, 0, 0, 900, 700);
      drawText(ctx, r.title, 40, 45, 820, 130, { size: 90, fit: 40, color: r.color, bold: true });
      drawText(ctx, r.text, 50, 210, 800, 220, { size: 44, fit: 24, bold: true });
      E.button("result.again", 250, 600, 360, 120, Palette.Button, tr("play_again"), 46,
        () => afterBreak(() => startRound(A.difficulty)));
      E.button("result.menu", 650, 600, 360, 120, Palette.ButtonAlt, tr("menu"), 46, () => afterBreak(showMenu));
    });
    ctx.restore();
  }

  function drawShop(ctx, s) {
    E.modalBackdrop("shop.bg");
    ctx.save();
    E.fitBox(860, 900);
    withPanelScale(ctx, 860, 900, s.scale, () => {
      drawPanel(ctx, Palette.Panel, 0, 0, 860, 900);
      const key = "booster_" + s.type;
      drawText(ctx, tr(key), 40, 30, 780, 100, { size: 70, fit: 35, color: Palette.Accent, bold: true });
      ctx.drawImage(icon(BOOSTER_ICON[s.type]), 355, 145, 150, 150);
      drawText(ctx, tr(key + "_desc"), 40, 310, 780, 100, { size: 40, fit: 24 });
      const price = WB.BOOSTER_PRICE[s.type], can = A.wallet.canAfford(s.type);
      drawText(ctx, can ? tr("your_points", A.wallet.points) : tr("not_enough", price - A.wallet.points), 40, 410, 780, 60,
        { size: 36, fit: 20, color: Palette.TextDim });
      E.button("shop.buy", 430, 530, 620, 110, can ? Palette.Button : Palette.Disabled, tr("buy_for", price), 44, () => {
        if (!A.wallet.tryBuy(s.type)) return;
        sfx("clear");
        closeShop();
        setPending(s.type); // сразу предлагаем применить купленное
      }, { enabled: can });
      if (platform.rewardedAvailable)
        E.button("shop.ad", 430, 660, 620, 110, Palette.blockColor(2), s.adFailed ? tr("ad_unavailable") : tr("watch_ad"), 44,
          () => watchAdForBooster(s), { enabled: !s.adBusy });
      E.button("shop.cancel", 430, 800, 400, 100, Palette.ButtonAlt, tr("cancel"), 40, closeShop);
    });
    ctx.restore();
  }

  async function watchAdForBooster(s) {
    s.adBusy = true;
    const ok = await showRewarded();
    if (O.shop !== s) return;
    if (ok) {
      A.wallet.grant(s.type);
      closeShop();
      setPending(s.type);
    } else {
      s.adFailed = true;
    }
  }

  function closeShop() { O.shop = null; }

  // ---------- Обучение: оверлей ----------

  function tutorialOverlay() {
    return { visible: false, blocking: false, text: "", button: "", highlight: null, hintArea: null, pressed: false, scale: 1 };
  }

  /** Блокирующая карточка: затемнение, рамка вокруг highlight (функция → прямоугольник), ждёт кнопку. */
  async function showCard(text, highlight, buttonLabel) {
    const t = O.tutorial;
    Object.assign(t, { visible: true, blocking: true, text, button: buttonLabel, highlight, hintArea: null, pressed: false });
    popScale(t, 0.85, 0.18);
    await until(() => t.pressed);
    sfx("click");
  }

  /** Неблокирующая подсказка в области HUD, без кнопки «Далее». */
  function showHint(text, area) {
    Object.assign(O.tutorial, { visible: true, blocking: false, text, highlight: null, hintArea: area, scale: 1 });
  }

  function drawTutorial(ctx, t) {
    const W = E.rootW, H = E.rootH;
    if (t.blocking) {
      ctx.fillStyle = "rgba(0,0,0,0.55)";
      ctx.fillRect(-10, -10, W + 20, H + 20);
      E.hit("tut.dim", -10, -10, W + 20, H + 20);
    }
    let hl = null;
    if (t.highlight) {
      hl = t.highlight();
      if (hl) {
        const a = 0.65 + 0.35 * Math.sin(E.time * 5);
        strokeRounded(ctx, WB.withAlpha(Palette.Accent, a), hl.x - 14, hl.y - 14, hl.w + 28, hl.h + 28);
      }
    }
    let cx, cy, w, h, textBottom;
    if (!t.blocking && t.hintArea) {
      const a = t.hintArea();
      w = a.w; h = Math.max(a.h, 200); cx = a.x + a.w / 2; cy = a.y + a.h / 2; textBottom = 100;
    } else {
      w = Math.min(900, W - 60); h = Math.min(380, H * 0.45); cx = W / 2; textBottom = 120;
      if (!hl) cy = H / 2;
      else if (hl.y + hl.h / 2 < H / 2) cy = H - h / 2 - 30; // подсветка сверху — карточка снизу
      else cy = h / 2 + 30;
    }
    ctx.save();
    ctx.translate(cx, cy);
    ctx.scale(t.scale, t.scale);
    ctx.translate(-w / 2, -h / 2);
    drawPanel(ctx, Palette.Panel, 0, 0, w, h);
    E.hit("tut.card", 0, 0, w, h);
    drawText(ctx, t.text, 36, 28, w - 72, h - 28 - textBottom, { size: 40, fit: 22 });
    if (t.blocking)
      E.button("tut.next", w - 28 - 140, h - 24 - 43, 280, 86, Palette.Button, t.button, 40, () => { t.pressed = true; });
    E.button("tut.skip", 28 + 120, h - 24 - 36, 240, 72, Palette.ButtonAlt, tr("tut_skip"), 30, () => {
      sfx("click");
      skipTutorial();
    });
    ctx.restore();
  }

  // ---------- Меню ----------

  /** Логотип: название из цветных плиток (по строке на слово), плитки покачиваются волной. */
  function drawLogo(ctx, title, x, y, w, h) {
    const lines = title.toUpperCase().split(" ").filter(Boolean);
    const longest = Math.max(...lines.map((l) => l.length));
    const tile = Math.min(h / (lines.length * 1.18), w / (longest * 1.1));
    const step = tile * 1.1, lineH = tile * 1.18;
    const px = E.pixelScale();
    let k = 0;
    lines.forEach((line, li) => {
      const cy = y + h / 2 - (lineH * (lines.length - 1)) / 2 + li * lineH;
      const start = x + w / 2 - (step * (line.length - 1)) / 2;
      for (let i = 0; i < line.length; i++, k++) {
        const t = E.time * 2.6 - k * 0.45;
        ctx.save();
        ctx.translate(start + i * step, cy + Math.sin(t) * tile * 0.06);
        ctx.rotate((k % 2 ? 1 : -1) * 0.05 + Math.sin(t * 0.5) * 0.03);
        drawLetterTile(ctx, blockStyles[k % blockStyles.length], line[i], 0, 0, tile, px, 1, 1);
        ctx.restore();
      }
    });
  }

  function drawMenu(ctx) {
    muteButton("menu.mute", E.rootW - 85, 85);
    ctx.save();
    // В альбомной ориентации коробка ниже — меню крупнее.
    const boxH = E.rootW / E.rootH >= 1.2 ? (A.hasSaved ? 1360 : 1260) : 1560;
    E.fitBox(1000, boxH, 1.25);
    drawLogo(ctx, tr("title"), 0, 20, 1000, 260);
    const D = 60; // всё, что ниже логотипа
    const cont = A.hasSaved;
    if (cont)
      E.button("menu.continue", 500, 330 + D, 720, 140, Palette.Button, tr("continue_game"), 56, () => {
        sfx("click");
        tryContinueSavedGame();
      });
    const subY = (cont ? 455 : 340) + D;
    drawText(ctx, tr("choose_difficulty"), 50, subY - 35, 900, 70, { size: 46, fit: 24, color: Palette.TextDim, bold: true });
    const colors = [Palette.Button, Palette.ButtonWarm, Palette.blockColor(0)];
    let y = (cont ? 580 : 480) + D;
    WB.DIFFICULTIES.forEach((d, i) => {
      const label = tr(d.id) + "   " + tr("grid_size", d.columns, d.rows);
      E.button("menu." + d.id, 500, y, 720, 140, colors[i % colors.length], label, 52, () => {
        sfx("click");
        startRound(d);
      });
      y += 165;
    });
    E.button("menu.howto", 500, y - 10, 560, 100, Palette.ButtonAlt, tr("how_to_play"), 40, () => {
      sfx("click");
      startTutorial();
    });
    drawText(ctx, tr("credits"), 0, boxH - 70, 1000, 60, { size: 26, fit: 16, color: Palette.TextDim });
    ctx.restore();
  }

  // ---------- Отладочная панель (P; только localhost или ?debug) ----------

  function drawDebug(ctx) {
    E.modalBackdrop("debug.bg", [0, 0, 0, 0.6]);
    ctx.save();
    E.fitBox(800, 1100);
    drawPanel(ctx, Palette.Panel, 0, 0, 800, 1100);
    drawText(ctx, "Debug", 0, 20, 800, 80, { size: 56, color: Palette.Accent, bold: true });
    const info = "Platform: " + platform.name + "\nLanguage: " + A.lang.code + ", board words: " + A.lang.board.size +
      "\nPoints: " + A.wallet.points + ", owned: " + WB.BOOSTERS.map((t) => t + " " + A.wallet.owned[t]).join(" / ");
    drawText(ctx, info, 40, 110, 720, 170, { size: 30, fit: 18, color: Palette.TextDim });
    const close = () => { O.debug = null; };
    E.button("debug.clear", 400, 350, 600, 100, Palette.blockColor(0), "Clear all saves", 38, () => {
      close();
      clearScreen();
      platform.deleteAllSaves();
      loadSaves();
      startupRoute(); // как у нового игрока — с обучения
    });
    let x = 400 - 155;
    for (const code of ["ru", "en"]) {
      E.button("debug.lang." + code, x, 480, 290, 100, A.lang.code === code ? Palette.Accent : Palette.ButtonAlt,
        code === "ru" ? "Русский" : "English", 38, async () => {
          WB.localStore.set(KEYS.language, code);
          close();
          A.lang = await fetchLang(code);
          showMenu();
        });
      x += 310;
    }
    E.button("debug.points", 400, 610, 600, 100, Palette.Button, "+1000 points", 38, () => A.wallet.addPoints(1000));
    E.button("debug.ads", 400, 740, 600, 100, noAds() ? Palette.ButtonWarm : Palette.ButtonAlt,
      noAds() ? "Ads: OFF" : "Ads: ON", 38, () => WB.localStore.set(KEYS.noAds, noAds() ? "0" : "1"));
    E.button("debug.close", 400, 1000, 400, 100, Palette.ButtonAlt, "Close", 38, close);
    ctx.restore();
  }

  // ---------- Кадр ----------

  function draw() {
    const ctx = E.ctx;
    if (A.screen === "menu") drawMenu(ctx);
    else if (A.screen === "game" && V) drawGame();
    if (O.tutorial && O.tutorial.visible) drawTutorial(ctx, O.tutorial);
    if (O.shop) drawShop(ctx, O.shop);
    if (O.result) drawResult(ctx, O.result);
    if (O.popup) drawPopup(ctx, O.popup);
    screenFx.update(E.dt);
    screenFx.draw(ctx);
    if (O.debug) drawDebug(ctx);
  }

  // ---------- Ход игры (порт GameController) ----------

  function clearScreen() {
    E.cancelAll();
    A.busy = false;
    A.session = null;
    A.pending = null;
    A.screen = null;
    V = null;
    O.popup = O.shop = O.result = null;
    // Ушли из обучения любым путём (меню, пропуск, конец) — больше автоматически не показываем.
    if (A.tutorialActive) markTutorialDone();
    A.tutorialActive = false;
    O.tutorial = null;
  }

  function showMenu() {
    clearScreen();
    platform.gameplayStop();
    A.hasSaved = !!loadSavedGame();
    A.screen = "menu";
  }

  /** target — null: новое слово; scripted — заданные первые кубики (обучение); persist — сохранять ли игру. */
  function startRound(difficulty, target, scripted, persist) {
    clearScreen();
    A.difficulty = difficulty;
    if (!target) target = pickTarget(difficulty, null);
    A.session = new WB.GameSession(difficulty, A.lang.board, A.lang.letters, A.lang.maxWordLength, target, A.rng, scripted);
    A.wallet.startRound();
    A.bestWords = platform.getInt(KEYS.best(difficulty), 0);
    A.bestAtGameStart = A.bestWords;
    buildGameScreen();
    if (persist !== false) saveGame();
  }

  function buildGameScreen() {
    A.recordCelebrated = A.session.solved > A.bestAtGameStart; // при продолжении — салют уже был
    V = newView();
    V.L = layout();
    A.screen = "game";
    setHudTarget(A.session.target, false);
    setHudWords(false);
    restoreViews();
    V.hint = boosterHint();
    platform.gameplayStart();
  }

  function setHudTarget(word, animate) {
    V.hud.word = word;
    V.hud.scales = [];
    if (!animate) return;
    popIn(V.hud, word);
    popScale({ set scale(v) { V && (V.hud.panelScale = v); } }, 1.08, 0.3);
  }

  function setHudWords(animate) {
    const s = A.session;
    V.hud.wordsText = tr("hud_words", s.solved, A.bestWords);
    V.hud.wordsColor = s.solved > A.bestAtGameStart ? Palette.Accent : Palette.TextDim;
    if (animate) popScale({ set scale(v) { V && (V.hud.wordsScale = v); } }, 1.35, 0.35);
  }

  // ----- Сохранение игры для продолжения -----

  function saveGame() {
    const s = A.session;
    if (!s || A.tutorialActive || s.isOver) return;
    platform.setString(KEYS.saved, JSON.stringify(WB.captureGame(s, A.wallet, A.lang.code, A.bestAtGameStart)));
  }

  const clearSavedGame = () => platform.setString(KEYS.saved, "");

  function loadSavedGame() {
    const json = platform.getString(KEYS.saved, "");
    if (!json) return null;
    try {
      const s = JSON.parse(json);
      return WB.isValidSave(s, A.lang.code) ? s : null;
    } catch (e) {
      console.warn("[WordsBlocks] Saved game is corrupted, ignoring");
      return null;
    }
  }

  function tryContinueSavedGame() {
    const saved = loadSavedGame();
    if (!saved) return false;
    clearScreen();
    A.difficulty = WB.difficultyById(saved.difficulty);
    A.session = WB.restoreGame(saved, A.lang.board, A.lang.letters, A.lang.maxWordLength, A.rng);
    A.wallet.startRound();
    (saved.freeBoosters || []).forEach((n, i) => { if (i < WB.BOOSTERS.length) A.wallet.restoreFree(WB.BOOSTERS[i], n); });
    A.bestWords = platform.getInt(KEYS.best(A.difficulty), 0);
    A.bestAtGameStart = saved.bestAtStart || 0;
    buildGameScreen();
    return true;
  }

  /** Следующее слово из «колоды»: без повторов, пока не выпадут все слова этой длины. */
  function pickTarget(d, avoid) {
    const maxT = Math.min(d.targetMaxLength, Math.max(d.columns, d.rows));
    const key = "WordsBlocks.UsedTargets." + A.lang.code + "." + d.targetMinLength + "-" + maxT;
    const used = platform.getString(key, "").split(",").filter(Boolean);
    const pool = A.lang.targets.filter((w) => w.length >= d.targetMinLength && w.length <= maxT);
    const deck = new WB.TargetDeck(pool, used, A.rng);
    const t = deck.next(avoid);
    platform.setString(key, Array.from(deck.used).join(","));
    return t;
  }

  /** «Заново»: новая игра на чистом поле и с новым словом. */
  function restart() {
    if (!A.session || A.tutorialActive || A.busy) return;
    sfx("click");
    startRound(A.difficulty, pickTarget(A.difficulty, A.session.target));
  }

  function onCellClicked(col, row) {
    const s = A.session;
    if (A.busy || !s || s.isOver || O.popup || O.shop) return;
    if (A.tutorialActive && col !== A.tutorialColumn) return; // в обучении стреляем только в подсвеченный столбец
    if (A.pending) { tryUseBooster(A.pending, { col, row }); return; }
    if (!s.canShoot(col)) return;
    run(playTurn(s.shoot(col)));
  }

  // ----- Бустеры -----

  function onBoosterClicked(type) {
    const s = A.session;
    if (A.busy || !s || s.isOver || A.tutorialActive) return;
    sfx("click");
    if (A.pending === type) setPending(null); // повторное нажатие — отмена
    else if (A.wallet.available(type) > 0) setPending(type);
    else openShop(type);
  }

  function setPending(type) {
    A.pending = type;
    if (V) V.hint = boosterHint();
  }

  const boosterHint = () => (A.pending ? tr("pick_" + A.pending) : null);

  function tryUseBooster(type, target) {
    if (!A.session.canUseBooster(type, target)) return; // пустая клетка/строка/столбец — ждём другой выбор
    if (!A.wallet.tryUse(type)) { setPending(null); return; }
    setPending(null);
    run(playTurn(A.session.useBooster(type, target)));
  }

  function openShop(type) {
    setPending(null);
    O.shop = { type, scale: 0.7, adBusy: false, adFailed: false };
    popScale(O.shop, 0.7, 0.22);
  }

  // ----- Проигрывание хода -----

  async function playTurn(result) {
    if (!result) return;
    const s = A.session;
    A.busy = true;
    V.interactable = false;

    // Итог хода фиксируем сразу (до анимаций), чтобы закрытие игры посреди анимации ничего не потеряло.
    const turnTarget = s.target;
    A.wallet.addPoints(result.scoreGained);
    if (result.won && !A.tutorialActive) {
      saveRecord();
      s.setTarget(pickTarget(A.difficulty, turnTarget));
    }
    if (s.isOver) clearSavedGame(); else saveGame();

    if (result.block) {
      sfx("shot");
      await animateShot(result.block, result.landed);
    }

    for (const step of result.steps) {
      if (step.isBooster) {
        if (result.booster === "hammer") await animateHammer(result.landed, step.removed, () => sfx("hammer"));
        else if (result.booster === "row") { sfx("arrow"); await animateArrow(result.landed.row, step.removed); }
        else await animateCannon(result.landed.col, step.removed, () => sfx("cannon"));
        await animateMoves(step.moves);
        continue;
      }
      sfx(step.matches.some((m) => m.kind === "word") ? "word" : "clear");
      showFloatingText(step.removed, "+" + step.score, Palette.Accent);
      if (step.chain >= 2) showCenterText(tr("combo", step.chain), Palette.blockColor(5));
      await animateHighlight(step.removed);
      for (const m of step.matches) {
        if (m.kind !== "word") continue;
        // Окно со значением и «ОК»; у цели — ещё счёт слов и рекорд (в обучении без счёта).
        const isTarget = m.word === turnTarget;
        const stats = isTarget && !A.tutorialActive ? tr("words_solved", s.solved, Math.max(A.bestWords, s.solved)) : null;
        await showPopup(m.word, isTarget, stats);
        // После «ОК» — межстраничная реклама (частоту ограничивает площадка; в обучении не показываем).
        if (!A.tutorialActive) await showMidgame();
      }
      await animateRemove(step.removed);
      await animateMoves(step.moves);
    }

    if (A.tutorialActive) {
      // Обучением управляет tutorialFlow: сообщаем итог хода и ждём следующего шага.
      A.busy = false;
      A.tutorialLastTurn = result;
      if (!s.isOver) {
        setNext(s.next);
        V.interactable = true;
      }
      return;
    }

    if (result.won) {
      // Цель собрана — игра продолжается на том же поле с новой целью.
      sfx("win");
      celebrateTarget();
      celebrateRecordIfBeaten();
      setHudWords(true);
      setHudTarget(s.target, true);
    }

    if (s.isOver) {
      sfx("lose");
      await wait(0.3);
      A.busy = false;
      showResult();
      return;
    }

    A.busy = false;
    if (result.block) setNext(s.next);
    V.interactable = true;
  }

  // ----- Обучение -----

  function startTutorial() {
    const t = A.lang.tutorial;
    if (!t) { markTutorialDone(); showMenu(); return; }
    const easy = WB.difficultyById("difficulty_easy");
    startRound(easy, t.target, t.target.split("").map((ch, i) => ({ letter: ch, color: i % easy.colorCount })), false);
    A.tutorialActive = true;
    O.tutorial = tutorialOverlay();
    run(tutorialFlow(t));
  }

  async function tutorialFlow(t) {
    const stages = [
      { column: 0, hint: tr("tut_shoot", t.target), done: "tut_word_done", untilWin: true },
      {
        presets: [[0, t.rowWord[0], 0], [1, t.rowWord[1], 1]], next: [[t.rowWord[2], 2]],
        column: 2, hint: tr("tut_row_hint", t.rowWord), done: "tut_row_done",
      },
      {
        presets: [[0, t.colorLetters[0], 0], [1, t.colorLetters[1], 0]], next: [[t.colorLetters[2], 0]],
        column: 2, hint: tr("tut_color_hint"), done: "tut_color_done",
      },
      {
        presets: [[0, t.sameLetter[0], 0], [1, t.sameLetter[0], 1]], next: [[t.sameLetter[0], 2]],
        column: 2, hint: tr("tut_letter_hint", t.sameLetter), done: "tut_letter_done",
      },
    ];
    for (let i = 0; i < stages.length; i++) {
      const st = stages[i];
      if (i > 0) setupTutorialStage(t.target, st);
      A.tutorialColumn = st.column;
      V.highlightCol = st.column;
      showHint(st.hint, () => designToRoot(V.L, V.L.hud));
      // Ждём ходов игрока, пока этап не выполнен.
      for (;;) {
        A.tutorialLastTurn = null;
        await until(() => A.tutorialLastTurn);
        const r = A.tutorialLastTurn;
        if (st.untilWin ? r.won : r.steps.length > 0) break;
      }
      V.highlightCol = -1;
      await showCard(tr(st.done), null, tr("tut_next"));
    }
    await showCard(tr("tut_boosters"), () => V && V.boostersBounds && designToRoot(V.L, V.boostersBounds), tr("tut_next"));
    await showCard(tr("tut_lose"), null, tr("tut_play"));
    finishTutorial();
  }

  /** Новое поле для этапа: свежая сессия с расставленными кубиками, интерфейс тот же. */
  function setupTutorialStage(target, st) {
    const easy = WB.difficultyById("difficulty_easy");
    A.session = new WB.GameSession(easy, A.lang.board, A.lang.letters, A.lang.maxWordLength, target, A.rng,
      st.next.map(([letter, color]) => ({ letter, color })));
    for (const [col, letter, color] of st.presets) A.session.addPreset(col, 0, letter, color);
    restoreViews();
    V.interactable = true;
  }

  function finishTutorial() {
    markTutorialDone();
    A.tutorialActive = false;
    startRound(WB.difficultyById("difficulty_easy"));
  }

  function skipTutorial() {
    markTutorialDone();
    A.tutorialActive = false;
    showMenu();
  }

  const markTutorialDone = () => platform.setInt(KEYS.tutorialDone, 1);

  // ----- Рекорд и конец игры -----

  function saveRecord() {
    if (A.session.solved <= A.bestWords) return;
    A.bestWords = A.session.solved;
    platform.setInt(KEYS.best(A.difficulty), A.bestWords);
  }

  /** Цель собрана: залп конфетти, искры вокруг панели цели и «вздох» поля. */
  function celebrateTarget() {
    E.confetti(screenFx, null, 50);
    if (V && V.targetPanel) {
      const r = designToRoot(V.L, V.targetPanel);
      for (let i = 0; i < 5; i++)
        E.burst(screenFx, r.x + (r.w * (i + 0.5)) / 5, r.y + r.h * 0.47, Palette.blockColor(i), 1.6, 12, 1);
    }
    const v = V;
    run(tween(0.45, (k) => { if (v) v.pulse = 1 + 0.05 * Math.sin(k * Math.PI); }, Ease.linear).then(() => { if (v) v.pulse = 1; }));
  }

  function celebrateRecordIfBeaten() {
    if (A.recordCelebrated || A.session.solved <= A.bestAtGameStart) return;
    A.recordCelebrated = true;
    E.confetti(screenFx, tr("new_record"));
    sfx("word");
    // Праздник на стороне площадки — только если был настоящий прежний рекорд.
    if (A.bestAtGameStart > 0) platform.happyTime();
  }

  function showResult() {
    const s = A.session;
    const newRecord = s.solved > A.bestAtGameStart;
    let text = tr("lose_text", s.solved, A.bestWords, s.score);
    if (newRecord) text += "\n" + tr("new_record");
    platform.gameplayStop();
    clearSavedGame();
    O.result = { title: tr("lose_title"), text, color: newRecord ? Palette.Accent : Palette.blockColor(0), scale: 0.7 };
    popScale(O.result, 0.7, 0.25);
  }

  // ----- Реклама -----

  async function showMidgame() {
    if (noAds()) return;
    await guard(platform.showAd("midgame"));
  }

  async function showRewarded() {
    if (noAds()) return true; // для тестов — награда сразу
    return platform.showAd("rewarded");
  }

  async function afterBreak(next) {
    if (A.adInProgress) return;
    A.adInProgress = true;
    try { if (!noAds()) await platform.showAd("midgame"); } finally { A.adInProgress = false; }
    next();
  }

  // ---------- Загрузка ----------

  function startupRoute() {
    if (platform.getInt(KEYS.tutorialDone, 0) === 0) startTutorial();
    else if (!tryContinueSavedGame()) showMenu();
  }

  function loadSaves() {
    audio.setMuted(platform.getInt(KEYS.muted, 0) === 1);
    A.wallet = new WB.Wallet(platform);
  }

  function setProgress(p) {
    const fill = document.getElementById("loader-fill");
    if (fill) fill.style.width = Math.round(p * 100) + "%";
  }

  function hideLoader() {
    const el = document.getElementById("loader");
    if (!el) return;
    el.classList.add("hidden");
    setTimeout(() => el.remove(), 400);
  }

  /** Язык: принудительный (отладка) → язык игрока из CrazyGames SDK → язык браузера. По умолчанию английский. */
  function detectLanguage() {
    if (DEBUG) {
      const forced = WB.localStore.get(KEYS.language);
      if (forced === "ru" || forced === "en") return forced;
    }
    return fromLocale(platform.locale) || fromLocale(navigator.language) || "en";
  }

  async function boot() {
    setProgress(0.3);
    E.init(document.getElementById("game"));
    E.onFirstInput = () => audio.unlock();
    root.addEventListener("keydown", (e) => {
      audio.unlock();
      if (DEBUG && (e.key === "p" || e.key === "P" || e.key === "з" || e.key === "З") && A.wallet) O.debug = O.debug ? null : {};
    });
    document.addEventListener("visibilitychange", () => audio.silence("hidden", document.hidden));

    const font = document.fonts && document.fonts.load ? document.fonts.load("40px Nunito").catch(() => null) : Promise.resolve();
    await platform.init();
    platform.loadingStart();
    setProgress(0.55);
    const applySettings = (s) => audio.silence("platform", !!(s && s.muteAudio));
    platform.onSettings = applySettings;
    applySettings(platform.settings);

    const code = detectLanguage();
    A.lang = await fetchLang(code);
    setProgress(0.85);
    await Promise.race([font, new Promise((r) => setTimeout(r, 3000))]);
    setProgress(1);
    loadSaves();
    console.log("[WordsBlocks] Platform: " + platform.name + ", locale: " + platform.locale + ", language: " + A.lang.code);

    E.draw = draw;
    startupRoute();
    hideLoader();
    platform.loadingStop();
    audio.startMusic(); // заиграет после первого касания (так требует браузер)
    setTimeout(() => loadDefs(A.lang), 1500); // толкования — в фоне, когда игра уже на экране
  }

  WB.boot = () => boot().catch((e) => {
    console.error(e);
    const el = document.getElementById("loader-error");
    if (el) el.textContent = "Loading error. Please reload the page.";
  });
  WB.fromLocale = fromLocale;
  if (DEBUG) WB.debug = { A, get V() { return V; }, O, confetti: () => E.confetti(screenFx, tr("new_record")), celebrate: () => celebrateTarget() };
})(typeof window !== "undefined" ? window : globalThis);
