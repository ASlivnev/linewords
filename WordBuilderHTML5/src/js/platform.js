/*
 * Word Builder — площадка (порт Platform/GamePlatform.cs + CrazyGamesPlatform.cs).
 * CrazyGames SDK v3 (HTML5): init, loadingStart/Stop, gameplayStart/Stop, happytime, midgame/rewarded реклама,
 * облачные сохранения (data), язык игрока (user.systemInfo.locale), настройка muteAudio.
 * Без SDK (другой сайт, SDK не загрузился) — сохранения в localStorage, реклама пропускается.
 */
(function (root) {
  "use strict";
  const WB = root.WB || (root.WB = {});

  const INIT_TIMEOUT_MS = 6000;

  const local = {
    get(k) { try { return root.localStorage.getItem(k); } catch (e) { return null; } },
    set(k, v) { try { root.localStorage.setItem(k, v); } catch (e) { /* приватный режим */ } },
    clear() {
      try {
        const keys = [];
        for (let i = 0; i < root.localStorage.length; i++) keys.push(root.localStorage.key(i));
        keys.filter((k) => k && k.indexOf("WordsBlocks.") === 0 && k.indexOf("WordsBlocks.Debug.") !== 0)
          .forEach((k) => root.localStorage.removeItem(k));
      } catch (e) { /* ignore */ }
    },
  };

  class Platform {
    constructor() {
      this.name = "Default";
      this.sdk = null;
      this.inGameplay = false;
      this.onSettings = null;
    }

    /** Инициализация SDK (с таймаутом: игра запустится, даже если SDK не ответит). */
    async init() {
      // Скрипт SDK грузится асинхронно из index.html (window.__WB_SDK) — ждём его, но не дольше таймаута.
      if (root.__WB_SDK)
        await Promise.race([root.__WB_SDK, new Promise((r) => setTimeout(r, INIT_TIMEOUT_MS))]);
      const sdk = root.CrazyGames && root.CrazyGames.SDK;
      if (!sdk) return;
      try {
        await Promise.race([
          sdk.init(),
          new Promise((_, reject) => setTimeout(() => reject(new Error("timeout")), INIT_TIMEOUT_MS)),
        ]);
        if (sdk.environment === "disabled") return;
        this.sdk = sdk;
        this.name = "CrazyGames (" + sdk.environment + ")";
        try {
          sdk.game.addSettingsChangeListener((s) => this.onSettings && this.onSettings(s));
        } catch (e) { /* старый SDK */ }
      } catch (e) {
        console.warn("[WordsBlocks] CrazyGames SDK unavailable:", e && e.message);
      }
    }

    get settings() { try { return (this.sdk && this.sdk.game.settings) || {}; } catch (e) { return {}; } }

    get locale() {
      try { return (this.sdk && this.sdk.user.systemInfo && this.sdk.user.systemInfo.locale) || null; } catch (e) { return null; }
    }

    call(fn) { if (!this.sdk) return; try { fn(this.sdk); } catch (e) { console.warn("[WordsBlocks]", e); } }

    loadingStart() { this.call((s) => s.game.loadingStart()); }
    loadingStop() { this.call((s) => s.game.loadingStop()); }

    gameplayStart() {
      if (this.inGameplay) return;
      this.inGameplay = true;
      this.call((s) => s.game.gameplayStart());
    }

    gameplayStop() {
      if (!this.inGameplay) return;
      this.inGameplay = false;
      this.call((s) => s.game.gameplayStop());
    }

    happyTime() { this.call((s) => s.game.happytime()); }

    get rewardedAvailable() { return !!this.sdk; }

    /**
     * Реклама: перерыв в геймплее и тишина на время показа, затем возврат. Возвращает Promise<boolean>
     * (для rewarded — получена ли награда).
     */
    showAd(type) {
      return new Promise((resolve) => {
        if (!this.sdk) { resolve(false); return; }
        const wasPlaying = this.inGameplay;
        this.gameplayStop();
        let done = false;
        const finish = (ok) => {
          if (done) return;
          done = true;
          WB.audio.silence("ad", false);
          if (wasPlaying) this.gameplayStart();
          resolve(ok);
        };
        try {
          this.sdk.ad.requestAd(type, {
            adStarted: () => WB.audio.silence("ad", true),
            adFinished: () => finish(true),
            adError: () => finish(false),
          });
        } catch (e) {
          console.warn("[WordsBlocks] ad error", e);
          finish(false);
        }
      });
    }

    // ---------- Сохранения ----------

    getString(key, def) {
      let v = null;
      if (this.sdk) { try { v = this.sdk.data.getItem(key); } catch (e) { v = null; } }
      else v = local.get(key);
      return v === null || v === undefined ? def : v;
    }

    setString(key, value) {
      if (this.sdk) { try { this.sdk.data.setItem(key, String(value)); return; } catch (e) { /* fallback */ } }
      local.set(key, String(value));
    }

    getInt(key, def) {
      const v = parseInt(this.getString(key, ""), 10);
      return isNaN(v) ? def : v;
    }

    setInt(key, value) { this.setString(key, String(value | 0)); }

    deleteAllSaves() {
      if (this.sdk) { try { this.sdk.data.clear(); } catch (e) { /* ignore */ } }
      local.clear();
    }
  }

  WB.platform = new Platform();
  WB.localStore = local;
})(typeof window !== "undefined" ? window : globalThis);
