/*
 * Word Builder — процедурная «конфетная» графика (порт View/CandyArt.cs, Icons.cs, UiFactory.Palette).
 * Плитки, кнопки и иконки рисуются по SDF/фигурам в offscreen-canvas один раз и кешируются.
 * Координаты внутри спрайтов — как в Unity (y вверх), при записи в ImageData строки переворачиваются.
 */
(function (root) {
  "use strict";
  const WB = root.WB || (root.WB = {});

  // ---------- Цвета ----------

  const hex = (rgb) => [((rgb >> 16) & 255) / 255, ((rgb >> 8) & 255) / 255, (rgb & 255) / 255, 1];
  const rgba = (r, g, b, a) => [r, g, b, a === undefined ? 1 : a];
  const lerpC = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t];
  const WHITE = [1, 1, 1, 1], BLACK = [0, 0, 0, 1];
  const css = (c, alpha) => {
    const a = alpha === undefined ? c[3] : c[3] * alpha;
    return "rgba(" + Math.round(c[0] * 255) + "," + Math.round(c[1] * 255) + "," + Math.round(c[2] * 255) + "," + a.toFixed(3) + ")";
  };
  const withAlpha = (c, a) => [c[0], c[1], c[2], a];

  const Palette = {
    BackgroundTop: hex(0x7b2ff7),
    BackgroundBottom: hex(0x1e6bff),
    Board: rgba(0.08, 0.03, 0.25, 0.55),
    Cell: rgba(1, 1, 1, 0.09),
    Text: WHITE,
    TextDim: hex(0xe3d8ff),
    TextOutline: hex(0x2a0b5e),
    Accent: hex(0xffd23f),
    Button: hex(0x2fcb66),
    ButtonAlt: hex(0x7b61ff),
    ButtonWarm: hex(0xff8a2b),
    Disabled: hex(0x8c88aa),
    Overlay: rgba(0.07, 0.02, 0.2, 0.72),
    Panel: rgba(0.23, 0.11, 0.56, 0.94),
    WordTile: hex(0xf3eeff),
    WordLetter: hex(0x3a1c8c),
    BlockColors: [hex(0xff3b5c), hex(0x2d8cff), hex(0x2fd16e), hex(0xffc531), hex(0xb65cff), hex(0xff8a2b)],
    blockColor(i) { return this.BlockColors[Math.abs(i) % this.BlockColors.length]; },
  };

  // ---------- Утилиты растеризации ----------

  const clamp01 = (x) => (x < 0 ? 0 : x > 1 ? 1 : x);
  const roundBox = (px, py, bx, by, r) => {
    const qx = Math.abs(px) - bx + r, qy = Math.abs(py) - by + r;
    return Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - r;
  };
  /** Смешивание «поверх» (непремультиплицированные цвета). */
  const over = (top, bottom) => {
    const a = top[3] + bottom[3] * (1 - top[3]);
    if (a <= 0) return [0, 0, 0, 0];
    const k = bottom[3] * (1 - top[3]);
    return [(top[0] * top[3] + bottom[0] * k) / a, (top[1] * top[3] + bottom[1] * k) / a, (top[2] * top[3] + bottom[2] * k) / a, a];
  };

  /**
   * Рисует спрайт size×size (в «единицах Unity») с суперразрешением res: pixel(x, y, px) → [r,g,b,a],
   * где (x, y) — точка в единицах спрайта (y вверх), px — размер пикселя в единицах (для сглаживания).
   */
  function raster(size, res, pixel) {
    const n = Math.round(size * res);
    const c = document.createElement("canvas");
    c.width = c.height = n;
    const ctx = c.getContext("2d");
    const img = ctx.createImageData(n, n);
    const d = img.data;
    const px = 1 / res;
    for (let iy = 0; iy < n; iy++) {
      const y = (n - 1 - iy + 0.5) * px; // строка 0 ImageData — верх спрайта
      for (let ix = 0; ix < n; ix++) {
        const col = pixel((ix + 0.5) * px, y, px);
        const o = (iy * n + ix) * 4;
        d[o] = col[0] * 255; d[o + 1] = col[1] * 255; d[o + 2] = col[2] * 255; d[o + 3] = col[3] * 255;
      }
    }
    ctx.putImageData(img, 0, 0);
    return c;
  }

  // ---------- Плитка ----------

  const TILE = 128;
  const tileCache = new Map();

  /** Квадратная глянцевая плитка цвета color (128 ед. с тенью снизу), как CandyArt.RenderTile. */
  function tileSprite(color) {
    const key = color.join(",");
    let c = tileCache.get(key);
    if (c) return c;
    const light = lerpC(color, WHITE, 0.42), dark = lerpC(color, BLACK, 0.1), rim = lerpC(color, BLACK, 0.45);
    const radius = 54, cx = 64, cy = 67, sdy = -6;
    const sdf = (x, y) => roundBox(x, y, radius - 3, radius - 3, 22);
    c = raster(TILE, 2, (x, y, px) => {
      const d = sdf(x - cx, y - cy);
      const ds = sdf(x - cx, y - cy - sdy);
      let result = [0.05, 0.02, 0.15, clamp01(0.5 - ds / 3) * 0.35];
      const a = clamp01(0.5 - d / (px * 2));
      if (a > 0) {
        const t = clamp01((y - (cy - radius)) / (radius * 2));
        let col = t < 0.55 ? lerpC(dark, color, t / 0.55) : lerpC(color, light, (t - 0.55) / 0.45);
        const rimK = clamp01(1 - (-d - 1) / 4);
        const bevel = clamp01(1 - Math.abs(-d - 8) / 4) * clamp01((y - cy) / radius);
        col = lerpC(col, WHITE, bevel * 0.35);
        col = lerpC(col, rim, rimK * 0.9);
        result = over([col[0], col[1], col[2], a], result);
      }
      return result;
    });
    tileCache.set(key, c);
    return c;
  }

  // ---------- Кнопка (9-slice) ----------

  const BTN = 96, BTN_RADIUS = 30, BTN_LIP = 9, BTN_BORDER = BTN_RADIUS + BTN_LIP;
  const buttonCache = new Map();

  function buttonSprite(color) {
    const key = color.join(",");
    let c = buttonCache.get(key);
    if (c) return c;
    const light = lerpC(color, WHITE, 0.3), dark = lerpC(color, BLACK, 0.15);
    const lipColor = lerpC(color, BLACK, 0.45), rim = lerpC(color, BLACK, 0.55);
    const half = BTN / 2;
    c = raster(BTN, 2, (x, y, px) => {
      const p0 = x - half, p1 = y - half;
      const outer = roundBox(p0, p1, half - 1, half - 1, BTN_RADIUS);
      const a = clamp01(0.5 - outer / (px * 2));
      if (a <= 0) return [0, 0, 0, 0];
      const face = roundBox(p0, p1 - BTN_LIP * 0.5, half - 1 - 3, half - 1 - (BTN_LIP * 0.5 + 3), BTN_RADIUS - 3);
      let col;
      if (face < 0) {
        const t = clamp01((p1 + half) / (half * 2));
        col = lerpC(dark, light, t);
        const gloss = clamp01((p1 - 4) / (half - 10)) * clamp01(-face / 6);
        col = lerpC(col, WHITE, gloss * 0.3);
      } else {
        col = p1 < 0 ? lipColor : rim;
      }
      col = lerpC(col, rim, clamp01(1 - (-outer - 0.5) / 3));
      return [col[0], col[1], col[2], a];
    });
    buttonCache.set(key, c);
    return c;
  }

  /** 9-slice: углы border×border (в единицах спрайта), уменьшаются, если прямоугольник меньше двух бордеров. */
  function drawSliced(ctx, img, spriteSize, border, x, y, w, h) {
    const s = img.width / spriteSize; // пикселей спрайта на единицу
    const b = Math.min(border, w / 2, h / 2);
    const sb = border * s;
    const sw = img.width;
    const xs = [x, x + b, x + w - b, x + w], ys = [y, y + b, y + h - b, y + h];
    const sxs = [0, sb, sw - sb, sw], sys = [0, sb, sw - sb, sw];
    for (let j = 0; j < 3; j++)
      for (let i = 0; i < 3; i++) {
        const dw = xs[i + 1] - xs[i], dh = ys[j + 1] - ys[j];
        if (dw <= 0 || dh <= 0) continue;
        ctx.drawImage(img, sxs[i], sys[j], sxs[i + 1] - sxs[i], sys[j + 1] - sys[j], xs[i], ys[j], dw, dh);
      }
  }

  function drawButtonBg(ctx, color, x, y, w, h) { drawSliced(ctx, buttonSprite(color), BTN, BTN_BORDER, x, y, w, h); }

  // ---------- Мягкий круг и звёздочка ----------

  const tintCache = new Map();
  let softCircleImg = null, starImg = null;

  function softCircle() {
    if (!softCircleImg)
      softCircleImg = raster(64, 1, (x, y) => {
        const a = clamp01(1 - Math.hypot(x - 32, y - 32) / 32);
        return [1, 1, 1, a * a * (3 - 2 * a)];
      });
    return softCircleImg;
  }

  function star() {
    if (!starImg)
      starImg = raster(64, 1, (x, y) => {
        const v = Math.sqrt(Math.abs((x - 32) / 32)) + Math.sqrt(Math.abs((y - 32) / 32));
        return [1, 1, 1, clamp01((1 - v) * 6)];
      });
    return starImg;
  }

  /** Белый спрайт, перекрашенный в color (как Image.color в Unity). Кешируется. */
  function tinted(img, color) {
    if (color[0] === 1 && color[1] === 1 && color[2] === 1) return img;
    if (!img.__id) img.__id = Math.random().toString(36).slice(2);
    const key = img.__id + color.slice(0, 3).join(",");
    let c = tintCache.get(key);
    if (c) return c;
    c = document.createElement("canvas");
    c.width = img.width; c.height = img.height;
    const ctx = c.getContext("2d");
    ctx.drawImage(img, 0, 0);
    ctx.globalCompositeOperation = "source-in";
    ctx.fillStyle = css(color, 1);
    ctx.fillRect(0, 0, c.width, c.height);
    tintCache.set(key, c);
    return c;
  }

  // ---------- Иконки (порт Icons.cs) ----------

  const inTriangle = (px, py, a, b, c) => {
    const side = (ox, oy, u, v) => (u[0] - ox) * (v[1] - oy) - (u[1] - oy) * (v[0] - ox);
    const d1 = side(px, py, a, b), d2 = side(px, py, b, c), d3 = side(px, py, c, a);
    return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
  };
  const inBox = (px, py, cx, cy, ax, ay, hl, hw) => {
    const dx = px - cx, dy = py - cy;
    return Math.abs(dx * ax + dy * ay) <= hl && Math.abs(dx * -ay + dy * ax) <= hw;
  };

  const SHAPES = {
    hammer(x, y) {
      const k = 0.7071;
      if (inBox(x, y, 52, 52, k, k, 40, 7)) return true;
      return inBox(x, y, 52 + k * 36, 52 + k * 36, -k, k, 32, 15);
    },
    arrow(x, y) {
      if (x >= 22 && x <= 92 && Math.abs(y - 64) <= 6) return true;
      if (inTriangle(x, y, [84, 38], [84, 90], [118, 64])) return true;
      if (inTriangle(x, y, [10, 40], [34, 64], [26, 64]) || inTriangle(x, y, [10, 88], [34, 64], [26, 64])) return true;
      return inTriangle(x, y, [10, 40], [22, 40], [34, 64]) || inTriangle(x, y, [10, 88], [22, 88], [34, 64]);
    },
    cannon(x, y) {
      if (Math.abs(x - 64) <= 14 && y >= 40 && y <= 104) return true;
      if (Math.abs(x - 64) <= 19 && Math.abs(y - 104) <= 7) return true;
      if (Math.hypot(x - 64, y - 34) <= 20) return true;
      return Math.abs(x - 64) <= 38 && Math.abs(y - 18) <= 7;
    },
    ball: (x, y) => Math.hypot(x - 64, y - 64) <= 56,
    soundOn: (x, y) => speaker(x, y) || waves(x, y),
    soundOff: (x, y) => speaker(x, y) || cross(x, y),
    restart(x, y) {
      const dx = x - 64, dy = y - 64, radius = 38;
      let angle = (Math.atan2(dy, dx) * 180) / Math.PI;
      if (angle < 0) angle += 360;
      if (Math.abs(Math.hypot(dx, dy) - radius) <= 7 && (angle < 15 || angle > 75)) return true;
      const t = (75 * Math.PI) / 180, nx = Math.cos(t), ny = Math.sin(t), tx = Math.sin(t), ty = -Math.cos(t);
      const tip = [64 + nx * radius + tx * 24, 64 + ny * radius + ty * 24];
      const b1 = [64 + nx * (radius + 20) - tx * 4, 64 + ny * (radius + 20) - ty * 4];
      const b2 = [64 + nx * (radius - 20) - tx * 4, 64 + ny * (radius - 20) - ty * 4];
      return inTriangle(x, y, tip, b1, b2);
    },
  };
  function speaker(x, y) {
    if (x >= 20 && x <= 42 && Math.abs(y - 64) <= 17) return true;
    if (x < 42 || x > 70) return false;
    return Math.abs(y - 64) <= 17 + ((x - 42) / 28) * 23;
  }
  function waves(x, y) {
    const dx = x - 70, dy = y - 64;
    if (dx <= 0 || Math.abs(Math.atan2(dy, dx)) > 0.85) return false;
    const r = Math.hypot(dx, dy);
    return Math.abs(r - 22) <= 5 || Math.abs(r - 40) <= 5;
  }
  function cross(x, y) {
    const dx = x - 96, dy = y - 64;
    if (Math.abs(dx) > 17 || Math.abs(dy) > 17) return false;
    return Math.abs(dx - dy) <= 7 || Math.abs(dx + dy) <= 7;
  }

  const iconCache = new Map();
  /** Белая иконка 128 ед. со сглаживанием 3×3 (рисуется в 1.5× разрешении). */
  function icon(name) {
    let c = iconCache.get(name);
    if (c) return c;
    const shape = SHAPES[name], ss = 3;
    c = raster(128, 1.5, (x, y, px) => {
      let hits = 0;
      for (let sy = 0; sy < ss; sy++)
        for (let sx = 0; sx < ss; sx++)
          if (shape(x - px / 2 + ((sx + 0.5) / ss) * px, y - px / 2 + ((sy + 0.5) / ss) * px)) hits++;
      return [1, 1, 1, hits / (ss * ss)];
    });
    iconCache.set(name, c);
    return c;
  }

  // ---------- Векторные примитивы ----------

  function roundRectPath(ctx, x, y, w, h, r) {
    r = Math.max(0, Math.min(r, w / 2, h / 2));
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.arcTo(x + w, y, x + w, y + h, r);
    ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r);
    ctx.arcTo(x, y, x + w, y, r);
    ctx.closePath();
  }

  /** Скруглённый прямоугольник (UiFactory.RoundedSprite: радиус 18). */
  function fillRounded(ctx, color, x, y, w, h, r) {
    roundRectPath(ctx, x, y, w, h, r === undefined ? 18 : r);
    ctx.fillStyle = css(color);
    ctx.fill();
  }

  /** Рамка (UiFactory.OutlineSprite: радиус 18, толщина 6). */
  function strokeRounded(ctx, color, x, y, w, h, thickness) {
    const t = thickness || 6;
    const r = Math.min(18, w / 2, h / 2);
    roundRectPath(ctx, x + t / 2, y + t / 2, w - t, h - t, Math.max(0, r - t / 2));
    ctx.lineWidth = t;
    ctx.strokeStyle = css(color);
    ctx.stroke();
  }

  /** Панель: подложка радиуса 30 + светлая кайма (UiFactory.Panel). */
  function drawPanel(ctx, color, x, y, w, h) {
    fillRounded(ctx, color, x, y, w, h, 30);
    strokeRounded(ctx, [1, 1, 1, 0.28], x, y, w, h);
  }

  // ---------- Текст ----------

  const FONT = "Nunito";
  const fontStr = (size) => size.toFixed(1) + "px " + FONT + ", 'Arial Rounded MT Bold', Arial, sans-serif";

  /** Перенос по словам под ширину maxW (и по \n). */
  function wrapLines(ctx, text, maxW) {
    const out = [];
    for (const para of String(text).split("\n")) {
      const words = para.split(" ");
      let line = "";
      for (const w of words) {
        const test = line ? line + " " + w : w;
        if (line && ctx.measureText(test).width > maxW) { out.push(line); line = w; }
        else line = test;
      }
      out.push(line);
    }
    return out;
  }

  const fitCache = new Map();
  /** Подбор размера шрифта (resizeTextForBestFit): самый крупный из [min, max], при котором текст влезает в w×h. */
  function fitText(ctx, text, w, h, max, min) {
    const key = text + "|" + Math.round(w) + "|" + Math.round(h) + "|" + max + "|" + min;
    let r = fitCache.get(key);
    if (r) return r;
    for (let size = max; size >= min; size -= size > 40 ? 2 : 1) {
      ctx.font = fontStr(size);
      const lines = wrapLines(ctx, text, w);
      const lh = size * 1.2;
      const widest = Math.max(...lines.map((l) => ctx.measureText(l).width));
      if (lines.length * lh <= h && widest <= w) { r = { size, lines }; break; }
    }
    if (!r) { ctx.font = fontStr(min); r = { size: min, lines: wrapLines(ctx, text, w) }; }
    if (fitCache.size > 500) fitCache.clear();
    fitCache.set(key, r);
    return r;
  }

  /**
   * Текст в прямоугольнике. opts: size, color, align ("center"|"left"), valign ("middle"|"top"),
   * bold (контур + тень, «мультяшный» стиль), fit [min] (подбор размера), alpha, outline (цвет контура).
   */
  function drawText(ctx, text, x, y, w, h, opts) {
    if (text === null || text === undefined || text === "") return;
    const o = opts || {};
    let size = o.size || 40, lines;
    if (o.fit) {
      const r = fitText(ctx, String(text), w, h, size, o.fit);
      size = r.size; lines = r.lines;
    } else {
      ctx.font = fontStr(size);
      lines = o.wrap === false ? String(text).split("\n") : wrapLines(ctx, text, w);
    }
    ctx.font = fontStr(size);
    ctx.textAlign = o.align === "left" ? "left" : "center";
    ctx.textBaseline = "alphabetic";
    const lh = size * 1.2;
    const total = lines.length * lh;
    let top = o.valign === "top" ? y : y + (h - total) / 2;
    const tx = o.align === "left" ? x : x + w / 2;
    const alpha = o.alpha === undefined ? 1 : o.alpha;
    const base = size * 0.93; // базовая линия внутри строки: заглавные визуально по центру
    for (const line of lines) {
      const by = top + base;
      if (o.bold) {
        const width = o.outlineWidth || 3;
        ctx.lineJoin = "round";
        ctx.lineWidth = width * 2;
        // Тень под контуром.
        ctx.strokeStyle = css([0, 0, 0, 0.35], alpha);
        ctx.strokeText(line, tx, by + width + 2);
        ctx.strokeStyle = css(o.outline || Palette.TextOutline, alpha);
        ctx.strokeText(line, tx, by);
      } else if (o.shadow) {
        ctx.fillStyle = css(o.shadow, alpha);
        ctx.fillText(line, tx, by + (o.shadowOffset || 3));
      }
      ctx.fillStyle = css(o.color || WHITE, alpha);
      ctx.fillText(line, tx, by);
      top += lh;
    }
  }

  // ---------- Плитка с буквой (кеш готовых картинок) ----------

  const letterTileCache = new Map();

  /**
   * Плитка с буквой размером s (клетка без зазора), как BlockView: спрайт плитки чуть шире клетки,
   * белая буква с контуром цвета плитки (или тёмная буква без контура на светлой плитке слова).
   * px — сколько пикселей экрана в единице (для чёткости). Возвращает {img, ox, oy, w, h} относительно центра.
   */
  function letterTile(style, letter, s, px) {
    const scale = Math.max(0.5, Math.min(4, px));
    const key = style.key + "|" + letter + "|" + Math.round(s * scale);
    let t = letterTileCache.get(key);
    if (t) return t;
    // Область: от -0.6s-0.06s до +0.6s… — с запасом под тень.
    const ext = s * 0.62;
    const n = Math.ceil(ext * 2 * scale);
    const c = document.createElement("canvas");
    c.width = c.height = n;
    const ctx = c.getContext("2d");
    ctx.scale(n / (ext * 2), n / (ext * 2));
    ctx.translate(ext, ext);
    ctx.drawImage(tileSprite(style.tile), -s / 2 - s * 0.06, -s / 2 - s * 0.04, s * 1.12, s * 1.12);
    // Буква: центр на 0.02s выше центра плитки.
    const size = Math.round(s * 0.5);
    ctx.font = fontStr(size);
    ctx.textAlign = "center";
    ctx.textBaseline = "alphabetic";
    const by = -s * 0.02 + size * 0.35;
    const ow = Math.max(2, s * 0.025);
    ctx.lineJoin = "round";
    // Тень (Shadow: 0, -max(3, 0.04s)) — вместе с контуром.
    ctx.fillStyle = "rgba(0,0,0,0.3)";
    ctx.strokeStyle = "rgba(0,0,0,0.3)";
    ctx.lineWidth = ow * 2;
    const sh = Math.max(3, s * 0.04);
    if (style.outline) ctx.strokeText(letter, 0, by + sh);
    ctx.fillText(letter, 0, by + sh);
    if (style.outline) {
      ctx.strokeStyle = css(style.outline);
      ctx.strokeText(letter, 0, by);
    }
    ctx.fillStyle = css(style.letter);
    ctx.fillText(letter, 0, by);
    t = { img: c, ext };
    if (letterTileCache.size > 400) letterTileCache.clear();
    letterTileCache.set(key, t);
    return t;
  }

  const blockStyles = Palette.BlockColors.map((col, i) => ({
    key: "b" + i, tile: col, letter: WHITE, outline: lerpC(col, BLACK, 0.55),
  }));
  const wordStyle = { key: "w", tile: Palette.WordTile, letter: Palette.WordLetter, outline: null };

  /** Нарисовать плитку с буквой с центром (x, y), размер s, масштаб sc, прозрачность alpha. */
  function drawLetterTile(ctx, style, letter, x, y, s, px, sx, sy, alpha) {
    const t = letterTile(style, letter, s, px);
    const e = t.ext;
    if (alpha !== undefined && alpha < 1) ctx.globalAlpha = alpha;
    ctx.drawImage(t.img, x - e * sx, y - e * sy, e * 2 * sx, e * 2 * sy);
    if (alpha !== undefined && alpha < 1) ctx.globalAlpha = 1;
  }

  function clearScaledCaches() { letterTileCache.clear(); fitCache.clear(); }

  Object.assign(WB, {
    Palette, css, withAlpha, lerpC, WHITE, BLACK, hex,
    tileSprite, buttonSprite, drawButtonBg, drawSliced, softCircle, star, tinted, icon,
    roundRectPath, fillRounded, strokeRounded, drawPanel, drawText, fitText, fontStr, wrapLines,
    letterTile, drawLetterTile, blockStyles, wordStyle, clearScaledCaches,
  });
})(typeof window !== "undefined" ? window : globalThis);
