/*
 * Word Builder — мини-движок на Canvas 2D: экран (как CanvasScaler «Expand» 1080×1920 / 1920×1080),
 * цикл кадров, твины на промисах (с отменой), ввод с упругими кнопками, частицы и фон.
 */
(function (root) {
  "use strict";
  const WB = root.WB || (root.WB = {});
  const { Palette, css, drawText, drawButtonBg, icon, tinted, softCircle, star } = WB;

  const E = {
    canvas: null, ctx: null, dpr: 1, cssW: 1, cssH: 1, rootW: 1080, rootH: 1920, rootScale: 1,
    time: 0, dt: 0, draw: null, resized: null,
  };

  // ---------- Плавности ----------

  const Ease = {
    linear: (x) => x,
    outCubic: (x) => 1 - Math.pow(1 - x, 3),
    inCubic: (x) => x * x * x,
    outBack: (x) => { const c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.pow(x - 1, 3) + c1 * Math.pow(x - 1, 2); },
  };
  const lerp = (a, b, t) => a + (b - a) * t;
  const clamp = (x, a, b) => (x < a ? a : x > b ? b : x);
  const rand = (a, b) => a + Math.random() * (b - a);

  // ---------- Твины и ожидания (отменяются сменой экрана) ----------

  const CANCEL = { cancelled: true };
  let gen = 0;
  let tasks = [];

  /** Каждый кадр fn(ease(k)), в конце fn(1). Promise; при смене экрана (cancelAll) — отклоняется CANCEL. */
  function tween(duration, fn, ease) {
    return new Promise((resolve, reject) => {
      tasks.push({ kind: "tween", t: 0, duration, fn, ease: ease || Ease.outCubic, resolve, reject, gen });
    });
  }
  const wait = (sec) => tween(sec, () => {}, Ease.linear);
  /** Ждать, пока cond() не станет true (проверяется каждый кадр). */
  function until(cond) {
    return new Promise((resolve, reject) => tasks.push({ kind: "until", cond, resolve, reject, gen }));
  }
  /** Promise → отменяемый: при смене экрана отклоняется CANCEL. */
  function guard(promise) {
    const g = gen;
    return promise.then((v) => { if (g !== gen) throw CANCEL; return v; });
  }
  function cancelAll() {
    gen++;
    const old = tasks;
    tasks = [];
    for (const t of old) t.reject(CANCEL);
  }
  const isCancel = (e) => e === CANCEL;
  /** Запустить асинхронный поток «в фоне» (как StartCoroutine): отмена не считается ошибкой. */
  function run(promise) {
    promise.catch((e) => { if (!isCancel(e)) console.error(e); });
  }

  function updateTasks(dt) {
    const list = tasks;
    tasks = [];
    const keep = [];
    for (const t of list) {
      if (t.gen !== gen) { t.reject(CANCEL); continue; }
      if (t.kind === "until") {
        if (t.cond()) t.resolve(); else keep.push(t);
        continue;
      }
      // Как Tween.Run в Unity: шаг на текущем t, затем t += dt; на последнем — fn(1).
      if (t.t < t.duration) {
        t.fn(t.ease(t.t / t.duration));
        t.t += dt;
        keep.push(t);
      } else {
        t.fn(1);
        t.resolve();
      }
    }
    tasks = keep.concat(tasks); // tasks, добавленные во время обновления, — в конец
  }

  // ---------- Экран ----------

  function resize() {
    E.dpr = Math.min(root.devicePixelRatio || 1, 2);
    E.cssW = Math.max(1, root.innerWidth);
    E.cssH = Math.max(1, root.innerHeight);
    E.canvas.width = Math.round(E.cssW * E.dpr);
    E.canvas.height = Math.round(E.cssH * E.dpr);
    E.canvas.style.width = E.cssW + "px";
    E.canvas.style.height = E.cssH + "px";
    const landscape = E.cssW > E.cssH;
    const refW = landscape ? 1920 : 1080, refH = landscape ? 1080 : 1920;
    E.rootScale = Math.min(E.cssW / refW, E.cssH / refH);
    E.rootW = E.cssW / E.rootScale;
    E.rootH = E.cssH / E.rootScale;
    WB.clearScaledCaches();
    bokeh.reset = true;
    if (E.resized) E.resized();
  }

  /** Пикселей устройства на единицу текущей системы координат (для кеша чётких плиток). */
  function pixelScale() {
    const m = E.ctx.getTransform();
    return Math.hypot(m.a, m.b);
  }

  // ---------- Ввод: области нажатия текущего кадра ----------

  let hits = [], frameHits = [];
  let press = null; // {id, x, y} — нажатие в пикселях устройства
  let pointer = { x: -1, y: -1, down: false };
  const springs = new Map();

  /**
   * Область нажатия в текущих координатах: onClick(lx, ly) — по отпусканию над той же областью,
   * onDown(lx, ly) — сразу при нажатии. Без обработчиков — просто перехватывает нажатия (модальный фон).
   */
  function hit(id, x, y, w, h, handlers) {
    const inv = E.ctx.getTransform().invertSelf();
    frameHits.push(Object.assign({ id, x, y, w, h, inv }, handlers || {}));
  }

  function localPoint(h, px, py) {
    const p = h.inv.transformPoint(new DOMPoint(px, py));
    return { x: p.x, y: p.y };
  }

  function topHit(px, py) {
    for (let i = hits.length - 1; i >= 0; i--) {
      const h = hits[i];
      const p = localPoint(h, px, py);
      if (p.x >= h.x && p.x <= h.x + h.w && p.y >= h.y && p.y <= h.y + h.h) return { h, p };
    }
    return null;
  }

  function devicePoint(e) {
    const r = E.canvas.getBoundingClientRect();
    return { x: (e.clientX - r.left) * E.dpr, y: (e.clientY - r.top) * E.dpr };
  }

  function onPointerDown(e) {
    if (E.onFirstInput) E.onFirstInput();
    const d = devicePoint(e);
    pointer = { x: d.x, y: d.y, down: true };
    const t = topHit(d.x, d.y);
    press = t ? { id: t.h.id } : null;
    if (t && t.h.onDown && t.h.enabled !== false) t.h.onDown(t.p.x, t.p.y);
    e.preventDefault();
  }

  function onPointerMove(e) {
    const d = devicePoint(e);
    pointer.x = d.x; pointer.y = d.y;
  }

  function onPointerUp(e) {
    const d = devicePoint(e);
    pointer = { x: d.x, y: d.y, down: false };
    const t = topHit(d.x, d.y);
    const p = press;
    press = null;
    if (p && t && t.h.id === p.id && t.h.onClick && t.h.enabled !== false) t.h.onClick(t.p.x, t.p.y);
  }

  /** Нажата ли сейчас область id (палец над ней). */
  function isPressed(id) {
    if (!press || press.id !== id || !pointer.down) return false;
    const t = topHit(pointer.x, pointer.y);
    return !!t && t.h.id === id;
  }

  /** Упругое нажатие (PressBounce): пружина к 0.92 при нажатии, к 1 — иначе. */
  function bounce(id) {
    let s = springs.get(id);
    if (!s) springs.set(id, (s = { v: 1, vel: 0, seen: 0 }));
    s.seen = E.frame;
    const target = isPressed(id) ? 0.92 : 1;
    const dt = Math.min(E.dt, 0.05);
    s.vel += (target - s.v) * 600 * dt;
    s.vel *= Math.exp(-22 * dt);
    s.v += s.vel * dt;
    return s.v;
  }

  // ---------- Виджеты ----------

  /**
   * Объёмная кнопка (UiFactory.Button) с центром (cx, cy). opts: enabled, icon (имя иконки), iconColor,
   * fontMin. Подпись — с контуром, над «губой» кнопки.
   */
  function button(id, cx, cy, w, h, color, label, fontSize, onClick, opts) {
    const o = opts || {};
    const ctx = E.ctx;
    const enabled = o.enabled !== false;
    const s = enabled ? bounce(id) : 1;
    ctx.save();
    ctx.translate(cx, cy);
    ctx.scale(s, s);
    const x = -w / 2, y = -h / 2;
    if (!enabled) ctx.globalAlpha = 0.8;
    drawButtonBg(ctx, color, x, y, w, h);
    if (o.icon) {
      // Иконка: отступы 18/14 сверху/22 снизу, по центру с сохранением пропорций, с тенью.
      const iw = w - 36, ih = h - 36;
      const sz = Math.min(iw, ih);
      const ix = x + 18 + (iw - sz) / 2, iy = y + 14 + (ih - sz) / 2;
      const img = icon(o.icon);
      ctx.globalAlpha = 0.35;
      ctx.drawImage(tinted(img, [0, 0, 0, 1]), ix, iy + 3, sz, sz);
      ctx.globalAlpha = enabled ? 1 : 0.8;
      ctx.drawImage(o.iconColor ? tinted(img, o.iconColor) : img, ix, iy, sz, sz);
    }
    if (label) {
      drawText(ctx, label, x + 12, y, w - 24, h - 8, {
        size: fontSize, fit: o.fontMin || Math.max(14, Math.floor(fontSize / 2)), bold: true, color: o.labelColor,
      });
    }
    ctx.globalAlpha = 1;
    if (o.badge) o.badge(x, y, w, h);
    ctx.restore();
    hit(id, cx - w / 2, cy - h / 2, w, h, { onClick: () => { if (onClick) onClick(); }, enabled });
  }

  /** Модальный фон: затемнение на весь экран, перехватывает нажатия под окном. Рисовать в корневых координатах. */
  function modalBackdrop(id, color) {
    const ctx = E.ctx;
    ctx.fillStyle = css(color || Palette.Overlay);
    ctx.fillRect(-10, -10, E.rootW + 20, E.rootH + 20);
    hit(id, -10, -10, E.rootW + 20, E.rootH + 20);
  }

  /**
   * FitToParent: блок дизайн-размера w×h, вписанный в корень (отступ 30), не крупнее maxScale.
   * Возвращает масштаб; система координат после вызова — левый верхний угол блока.
   */
  function fitBox(w, h, maxScale) {
    const s = Math.min(maxScale || 1, (E.rootW - 60) / w, (E.rootH - 60) / h);
    E.ctx.translate(E.rootW / 2, E.rootH / 2);
    E.ctx.scale(s, s);
    E.ctx.translate(-w / 2, -h / 2);
    return s;
  }

  // ---------- Частицы ----------

  /** Слой эффектов: элементы {update(dt) → жив ли, draw(ctx, layerScale)}. */
  class FxLayer {
    constructor() { this.items = []; }
    add(item) { this.items.push(item); return item; }
    clear() { this.items = []; }
    update(dt) { this.items = this.items.filter((it) => it.update(dt)); }
    draw(ctx, k) { for (const it of this.items) it.draw(ctx, k); }
  }

  /**
   * Разлёт искр (Fx.Burst). Координаты в «единицах слоя» u (для поля — клетки): pos, скорость и размеры
   * заданы в пикселях Unity и делятся на unit (сколько пикселей в единице).
   */
  function burst(layer, x, y, color, scale, count, unit) {
    const light = WB.lerpC(color, WB.WHITE, 0.5);
    const sparks = [];
    count = count || 10;
    for (let i = 0; i < count; i++) {
      const isStar = i % 3 === 0;
      const size = (isStar ? rand(26, 40) : rand(14, 26)) * scale;
      const angle = (i / count + rand(-0.05, 0.05)) * Math.PI * 2;
      const speed = rand(260, 520) * scale;
      sparks.push({
        x: 0, y: 0, vx: Math.cos(angle) * speed, vy: -Math.sin(angle) * speed, rot: 0, spin: rand(-360, 360),
        size, img: isStar ? star() : tinted(softCircle(), i % 2 === 0 ? color : light),
      });
    }
    let t = 0;
    const life = 0.55;
    layer.add({
      update(dt) {
        t += dt;
        for (const s of sparks) {
          s.vx *= 1 - 4 * dt; s.vy *= 1 - 4 * dt;
          s.vy += 300 * dt;
          s.x += s.vx * dt; s.y += s.vy * dt;
          s.rot += s.spin * dt;
        }
        return t < life;
      },
      draw(ctx) {
        const k = Math.min(1, t / life);
        ctx.globalAlpha = 1 - k;
        for (const s of sparks) {
          const sz = (s.size * (1 - k * 0.6)) / unit;
          ctx.save();
          ctx.translate(x + s.x / unit, y + s.y / unit);
          ctx.rotate((s.rot * Math.PI) / 180);
          ctx.drawImage(s.img, -sz / 2, -sz / 2, sz, sz);
          ctx.restore();
        }
        ctx.globalAlpha = 1;
      },
    });
  }

  /** Всплывающий текст (Fx.FloatingText): выпрыгивает, уплывает вверх на rise и тает. */
  function floatingText(layer, x, y, text, color, size, rise, duration) {
    let t = 0;
    duration = duration || 0.9;
    layer.add({
      update(dt) { t += dt; return t < duration; },
      draw(ctx) {
        const k = Math.min(1, t / duration);
        const pop = Math.min(1, t / 0.18);
        const s = pop < 1 ? Ease.outBack(pop) : 1;
        const yy = y - rise * Ease.outCubic(k);
        ctx.save();
        ctx.translate(x, yy);
        ctx.scale(s, s);
        drawText(ctx, text, -size * 10, -size * 0.75, size * 20, size * 1.5, {
          size, color, bold: true, wrap: false, alpha: k < 0.6 ? 1 : 1 - (k - 0.6) / 0.4,
          outlineWidth: Math.max(1.5, size * 0.06),
        });
        ctx.restore();
      },
    });
  }

  /** Конфетти (View/Confetti.cs): два залпа снизу по бокам + надпись. Координаты — корневые. */
  function confetti(layer, banner, count) {
    const W = E.rootW, H = E.rootH;
    const colors = Palette.BlockColors.concat([Palette.Accent, WB.WHITE]);
    const pieces = [];
    for (let i = 0; i < (count || 140); i++) {
      const left = i % 2 === 0;
      const angle = (rand(58, 82) * Math.PI) / 180;
      const speed = rand(0.75, 1.2) * Math.max(H, 1200) * 1.15;
      pieces.push({
        x: (left ? 0 : W) + rand(-30, 30), y: H * 0.85 + rand(-30, 30),
        vx: Math.cos(angle) * (left ? 1 : -1) * speed, vy: -Math.sin(angle) * speed,
        w: rand(18, 30), h: rand(10, 16), rot: rand(0, 360), spin: rand(-720, 720),
        flutter: rand(6, 14), phase: rand(0, Math.PI * 2), color: colors[Math.floor(Math.random() * colors.length)],
      });
    }
    let t = 0;
    const life = 2.6;
    layer.add({
      update(dt) {
        t += dt;
        for (const p of pieces) {
          p.vy += 2600 * dt;
          p.vx *= 1 - 1.6 * dt; p.vy *= 1 - 1.6 * dt;
          p.x += p.vx * dt; p.y += p.vy * dt;
          p.rot += p.spin * dt;
        }
        return t < life;
      },
      draw(ctx) {
        const fade = clamp((life - t) / 0.6, 0, 1);
        for (const p of pieces) {
          ctx.save();
          ctx.translate(p.x, p.y);
          ctx.rotate((-p.rot * Math.PI) / 180);
          ctx.scale(Math.max(0.15, Math.abs(Math.cos(t * p.flutter + p.phase))), 1);
          ctx.fillStyle = css(p.color, fade);
          ctx.fillRect(-p.w / 2, -p.h / 2, p.w, p.h);
          ctx.restore();
        }
        if (banner) {
          const appear = clamp(t / 0.25, 0, 1);
          const s = appear < 1 ? Ease.outBack(appear) : 1;
          const bw = Math.min(W, 1000);
          ctx.save();
          ctx.translate(W / 2, H / 2 - H * 0.12);
          ctx.scale(s, s);
          drawText(ctx, banner, -bw / 2, -80, bw, 160, {
            size: 96, fit: 40, color: Palette.Accent, bold: true, outline: [0, 0, 0, 0.6], outlineWidth: 4,
            alpha: clamp((life - 0.4 - t) / 0.5, 0, 1),
          });
          ctx.restore();
        }
      },
    });
  }

  // ---------- Фон: градиент и «боке» ----------

  const bokeh = { bubbles: [], tiles: [], reset: true };
  const DRIFT_LETTERS = "ABCDEFGHIKLMNOPRSTUWАБВГДЕЖЗИКЛМНОПРСТУЯ";
  const TINTS = [[1, 1, 1, 0.09], [1, 0.6, 0.9, 0.1], [0.5, 0.9, 1, 0.09], [1, 0.9, 0.5, 0.07]];

  function drawBackground() {
    const ctx = E.ctx;
    const g = ctx.createLinearGradient(0, 0, 0, E.rootH);
    g.addColorStop(0, css(Palette.BackgroundTop));
    g.addColorStop(1, css(Palette.BackgroundBottom));
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, E.rootW, E.rootH);

    const W = E.rootW, H = E.rootH;
    if (bokeh.reset) {
      bokeh.reset = false;
      if (!bokeh.bubbles.length)
        for (let i = 0; i < 16; i++) {
          const d = rand(140, 460);
          bokeh.bubbles.push({
            d, x: rand(0, 1), y: rand(-0.5, 0.5) * H, speed: rand(14, 40), sway: rand(20, 60), phase: rand(0, 6.28),
            img: tinted(softCircle(), TINTS[i % 4]), alpha: TINTS[i % 4][3],
          });
        }
    }
    // Плитки-буквы, медленно всплывающие и вращающиеся на фоне (едва заметные).
    if (!bokeh.tiles.length)
      for (let i = 0; i < 12; i++)
        bokeh.tiles.push({
          x: Math.random(), y: rand(-0.5, 0.5) * H, size: rand(70, 150), speed: rand(10, 26), rot: rand(0, 6.28),
          spin: rand(-0.25, 0.25), color: i % 6, letter: DRIFT_LETTERS[Math.floor(Math.random() * DRIFT_LETTERS.length)],
        });
    const px = pixelScale();
    for (const t of bokeh.tiles) {
      t.y -= t.speed * E.dt;
      t.rot += t.spin * E.dt;
      if (t.y + t.size < -H / 2) {
        t.y = H / 2 + t.size; t.x = Math.random();
        t.letter = DRIFT_LETTERS[Math.floor(Math.random() * DRIFT_LETTERS.length)];
      }
      ctx.save();
      ctx.translate(t.x * W, H / 2 + t.y);
      ctx.rotate(t.rot);
      WB.drawLetterTile(ctx, WB.blockStyles[t.color], t.letter, 0, 0, t.size, Math.min(px, 1), 1, 1, 0.13);
      ctx.restore();
    }

    for (const b of bokeh.bubbles) {
      b.y -= b.speed * E.dt;
      const r = b.d / 2;
      if (b.y + r < -H / 2) { b.y = H / 2 + r; b.x = Math.random(); }
      const x = b.x * W + Math.sin(E.time * 0.3 + b.phase) * b.sway;
      ctx.globalAlpha = b.alpha;
      ctx.drawImage(b.img, x - r, H / 2 + b.y - r, b.d, b.d);
    }
    ctx.globalAlpha = 1;
    // Виньетка: края темнее — взгляд собирается в центре.
    if (!bokeh.vignette || bokeh.vw !== W || bokeh.vh !== H) {
      const v = ctx.createRadialGradient(W / 2, H / 2, Math.min(W, H) * 0.35, W / 2, H / 2, Math.hypot(W, H) * 0.6);
      v.addColorStop(0, "rgba(20,4,60,0)");
      v.addColorStop(1, "rgba(20,4,60,0.38)");
      bokeh.vignette = v; bokeh.vw = W; bokeh.vh = H;
    }
    ctx.fillStyle = bokeh.vignette;
    ctx.fillRect(0, 0, W, H);
  }

  // ---------- Цикл ----------

  let last = 0;
  E.frame = 0;
  function frame(now) {
    const dt = last ? Math.min(0.05, (now - last) / 1000) : 1 / 60;
    last = now;
    E.dt = dt;
    E.time += dt;
    E.frame++;
    try {
      updateTasks(dt);
      frameHits = [];
      const ctx = E.ctx;
      ctx.setTransform(1, 0, 0, 1, 0, 0);
      const k = E.dpr * E.rootScale;
      ctx.setTransform(k, 0, 0, k, 0, 0);
      drawBackground();
      if (E.draw) E.draw(dt);
      hits = frameHits;
      if (E.frame % 300 === 0) for (const [id, s] of springs) if (E.frame - s.seen > 120) springs.delete(id);
    } catch (e) {
      console.error(e);
    }
    root.requestAnimationFrame(frame);
  }

  function init(canvas) {
    E.canvas = canvas;
    E.ctx = canvas.getContext("2d", { alpha: false });
    resize();
    root.addEventListener("resize", resize);
    if (root.visualViewport) root.visualViewport.addEventListener("resize", resize);
    canvas.addEventListener("pointerdown", onPointerDown);
    root.addEventListener("pointermove", onPointerMove);
    root.addEventListener("pointerup", onPointerUp);
    root.addEventListener("pointercancel", () => { press = null; pointer.down = false; });
    canvas.addEventListener("contextmenu", (e) => e.preventDefault());
    root.requestAnimationFrame(frame);
  }

  Object.assign(E, {
    Ease, lerp, clamp, rand, tween, wait, until, guard, run, cancelAll, isCancel, init, hit, button, modalBackdrop,
    fitBox, FxLayer, burst, floatingText, confetti, pixelScale, bounce,
  });
  WB.E = E;
})(typeof window !== "undefined" ? window : globalThis);
