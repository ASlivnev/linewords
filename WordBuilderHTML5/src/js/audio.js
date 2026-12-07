/*
 * Word Builder — процедурный звук (порт Audio/Synth.cs и AudioManager.cs) на WebAudio.
 * Звуки генерируются при первом касании (браузер не даёт играть звук раньше), музыка — по частям
 * в свободное время, чтобы не тормозить игру.
 */
(function (root) {
  "use strict";
  const WB = root.WB || (root.WB = {});

  const SR = 32000;
  const TWO_PI = Math.PI * 2;
  const midi = (n) => 440 * Math.pow(2, (n - 69) / 12);

  const warm = (phase) => {
    const s = Math.sin(phase), c = Math.cos(phase);
    return s + 0.18 * 2 * s * c + 0.06 * (3 * s - 4 * s * s * s);
  };
  const bell = (phase, t) => Math.sin(phase) + 0.35 * Math.sin(2 * phase) * Math.exp(-t * 18) + 0.1 * Math.sin(3.01 * phase);

  /** Детерминированный ГСЧ для музыки (чтобы петля звучала одинаково). */
  function rng(seed) {
    let a = seed >>> 0;
    return () => {
      a = (a + 0x6d2b79f5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  function addPluck(buf, total, at, freq, amp, decay, isBell) {
    const len = Math.floor(decay * 5 * SR);
    for (let i = 0; i < len; i++) {
      const t = i / SR;
      const env = Math.min(1, t / 0.006) * Math.exp(-t / decay);
      const phase = TWO_PI * freq * t;
      buf[(at + i) % total] += amp * env * (isBell ? bell(phase, t) : warm(phase));
    }
  }

  const PROGRESSION = [
    { bass: 48, pad: [52, 55, 59, 60] }, // Cmaj7
    { bass: 45, pad: [52, 55, 57, 60] }, // Am7
    { bass: 41, pad: [53, 57, 60, 64] }, // Fmaj7
    { bass: 43, pad: [50, 55, 59, 62] }, // G6
  ];

  /** Лоу-фай петля (~27 с) по шагам: генератор отдаёт null между порциями работы и в конце — буфер. */
  function* musicSteps(seed) {
    const beat = 60 / 72, beatsPerChord = 8, chordLen = beat * beatsPerChord;
    const total = Math.floor(chordLen * PROGRESSION.length * SR);
    const pad = new Float32Array(total), arp = new Float32Array(total);
    const rnd = rng(seed || 7);
    for (let ci = 0; ci < PROGRESSION.length; ci++) {
      const chord = PROGRESSION[ci];
      const start = Math.floor(ci * chordLen * SR);
      const attack = 1.4, release = 2.2, padLen = Math.floor((chordLen + release) * SR);
      for (const note of chord.pad) {
        const f = midi(note);
        for (let detune = -1; detune <= 1; detune += 2) {
          const fd = f * (1 + detune * 0.002);
          const phase = rnd() * TWO_PI;
          for (let i = 0; i < padLen; i++) {
            const t = i / SR;
            let env = t < attack ? t / attack : t > chordLen ? Math.max(0, 1 - (t - chordLen) / release) : 1;
            env = env * env * (3 - 2 * env);
            const trem = 1 + 0.12 * Math.sin(TWO_PI * 0.25 * t + note);
            pad[(start + i) % total] += 0.026 * env * trem * warm(phase + TWO_PI * fd * t);
          }
          yield null;
        }
      }
      for (let b = 0; b < beatsPerChord; b += 2)
        addPluck(pad, total, start + Math.floor(b * beat * SR), midi(chord.bass - 12), 0.16, 1.1, false);
      const tones = [chord.pad[0] + 12, chord.pad[1] + 12, chord.pad[2] + 12, chord.pad[3] + 12, chord.pad[1] + 24];
      const pattern = [0, 2, 1, 3, 4, 3, 2, 1];
      for (let step = 0; step < beatsPerChord * 2; step++) {
        if (step % 8 !== 0 && rnd() < 0.22) continue;
        const note = tones[pattern[step % pattern.length]];
        const swing = step % 2 === 1 ? 0.06 * beat : 0;
        const at = start + Math.floor((step * 0.5 * beat + swing) * SR);
        addPluck(arp, total, at, midi(note), 0.055 + 0.02 * rnd(), 0.45, true);
      }
      yield null;
    }
    const delay = Math.floor(beat * 0.75 * SR);
    const echo = new Float32Array(total);
    for (let pass = 0; pass < 3; pass++) {
      for (let i = 0; i < total; i++) {
        const j = (i - delay + total) % total;
        echo[i] = (arp[j] + echo[j]) * 0.38;
      }
      yield null;
    }
    const mix = new Float32Array(total);
    let peak = 0, lp = 0;
    for (let i = 0; i < total; i++) {
      lp += (pad[i] + arp[i] + echo[i] - lp) * 0.35;
      mix[i] = lp;
      peak = Math.max(peak, Math.abs(lp));
    }
    const gain = peak > 0 ? 0.55 / peak : 1;
    for (let i = 0; i < total; i++) mix[i] *= gain;
    yield mix;
  }

  function notes(list, step, decay, amp) {
    const len = Math.floor((step * list.length + decay * 4) * SR);
    const buf = new Float32Array(len);
    list.forEach((n, k) => {
      const at = Math.floor(k * step * SR), f = midi(n);
      for (let i = 0; at + i < len; i++) {
        const t = i / SR;
        buf[at + i] += amp * Math.min(1, t / 0.004) * Math.exp(-t / decay) * bell(TWO_PI * f * t, t);
      }
    });
    return buf;
  }

  function noise(duration, amp, cutoffFrom, cutoffTo, attack, boomHz, seed) {
    const len = Math.floor(duration * SR);
    const buf = new Float32Array(len);
    const rnd = rng(seed || 1);
    let lp = 0, phase = 0;
    for (let i = 0; i < len; i++) {
      const k = i / len;
      const env = Math.min(1, k / Math.max(attack, 0.001)) * (1 - k) * (1 - k);
      lp += (rnd() * 2 - 1 - lp) * (cutoffFrom + (cutoffTo - cutoffFrom) * k);
      let x = lp;
      if (boomHz > 0) {
        phase += (TWO_PI * boomHz * (1 - 0.5 * k)) / SR;
        x = x * 0.6 + Math.sin(phase) * 0.8;
      }
      buf[i] = amp * env * x;
    }
    return buf;
  }

  function blip(fromHz, toHz, duration, amp) {
    const len = Math.floor(duration * SR);
    const buf = new Float32Array(len);
    let phase = 0;
    for (let i = 0; i < len; i++) {
      const k = i / len;
      phase += (TWO_PI * (fromHz + (toHz - fromHz) * k)) / SR;
      buf[i] = amp * Math.min(1, k * 20) * (1 - k) * (1 - k) * Math.sin(phase);
    }
    return buf;
  }

  const SFX = {
    shot: () => blip(420, 820, 0.09, 0.35),
    click: () => blip(700, 900, 0.05, 0.25),
    booster: () => blip(520, 140, 0.22, 0.45),
    hammer: () => noise(0.18, 0.9, 0.25, 0.05, 0.02, 110, 3),
    arrow: () => noise(0.45, 0.5, 0.05, 0.45, 0.6, 0, 5),
    cannon: () => noise(0.55, 1, 0.35, 0.02, 0.01, 70, 7),
    clear: () => notes([76, 83], 0.07, 0.25, 0.25),
    word: () => notes([72, 76, 79, 84], 0.08, 0.35, 0.22),
    win: () => notes([72, 76, 79, 84, 88, 91], 0.1, 0.5, 0.22),
    lose: () => notes([67, 63, 60], 0.18, 0.5, 0.22),
  };

  const MUSIC_VOLUME = 0.45;

  /**
   * Звук игры. muted — выбор игрока (сохраняется), external — заглушено снаружи (реклама, настройки площадки,
   * вкладка в фоне). Контекст создаётся при первом касании.
   */
  class Audio {
    constructor() {
      this.ctx = null;
      this.master = null;
      this.musicGain = null;
      this.buffers = {};
      this.muted = false;
      this.external = new Set();
      this.musicStarted = false;
      this.onMutedChanged = null;
    }

    /** Вызывать из обработчика касания: создать/возобновить AudioContext. */
    unlock() {
      const AC = root.AudioContext || root.webkitAudioContext;
      if (!AC) return;
      if (!this.ctx) {
        try { this.ctx = new AC(); } catch (e) { return; }
        this.master = this.ctx.createGain();
        this.master.connect(this.ctx.destination);
        this.musicGain = this.ctx.createGain();
        this.musicGain.gain.value = MUSIC_VOLUME;
        this.musicGain.connect(this.master);
        this.applyMute();
        if (this.wantMusic) this.startMusic();
      }
      if (this.ctx.state === "suspended") this.ctx.resume().catch(() => {});
    }

    buffer(data) {
      const b = this.ctx.createBuffer(1, data.length, SR);
      b.getChannelData(0).set(data);
      return b;
    }

    play(name, volume) {
      if (!this.ctx || this.isSilent) return;
      let b = this.buffers[name];
      if (!b) b = this.buffers[name] = this.buffer(SFX[name]());
      const src = this.ctx.createBufferSource();
      src.buffer = b;
      if (volume !== undefined && volume !== 1) {
        const g = this.ctx.createGain();
        g.gain.value = volume;
        src.connect(g); g.connect(this.master);
      } else src.connect(this.master);
      src.start();
    }

    /** Музыка: генерация мелкими порциями между кадрами, затем бесконечная петля. */
    startMusic() {
      this.wantMusic = true;
      if (!this.ctx || this.musicStarted) return;
      this.musicStarted = true;
      const steps = musicSteps(7);
      const work = () => {
        const t0 = performance.now();
        for (;;) {
          const r = steps.next();
          if (r.done) return;
          if (r.value) {
            const src = this.ctx.createBufferSource();
            src.buffer = this.buffer(r.value);
            src.loop = true;
            src.connect(this.musicGain);
            src.start();
            return;
          }
          if (performance.now() - t0 > 8) break; // не больше ~8 мс за раз — кадр не проседает
        }
        setTimeout(work, 16);
      };
      setTimeout(work, 50);
    }

    get isSilent() { return this.muted || this.external.size > 0; }

    setMuted(v) {
      this.muted = !!v;
      this.applyMute();
      if (this.onMutedChanged) this.onMutedChanged(this.muted);
    }

    toggleMute() { this.setMuted(!this.muted); }

    /** Временно заглушить по причине reason (реклама, площадка, вкладка в фоне). */
    silence(reason, on) {
      if (on) this.external.add(reason); else this.external.delete(reason);
      this.applyMute();
    }

    applyMute() {
      if (!this.master) return;
      this.master.gain.setValueAtTime(this.isSilent ? 0 : 1, this.ctx.currentTime);
    }
  }

  WB.audio = new Audio();
  WB.Synth = { musicSteps, notes, noise, blip, SR };
})(typeof window !== "undefined" ? window : globalThis);
