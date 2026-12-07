#!/usr/bin/env node
// Сборка HTML5-версии для публикации: dist/ (index.html + один минифицированный game.js + данные + шрифт)
// и dist/word-builder.zip для загрузки на CrazyGames.
// Запуск: node WordBuilderHTML5/tools/build.js
// Минификация — через esbuild (npx скачает его при первом запуске); без него — просто склейка файлов.
"use strict";
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const { execFileSync } = require("child_process");

const ROOT = path.join(__dirname, "..");
const SRC = path.join(ROOT, "src");
const DIST = path.join(ROOT, "dist");
const SCRIPTS = ["core.js", "art.js", "audio.js", "platform.js", "engine.js", "game.js"];

function minify(code) {
  const tmp = path.join(DIST, ".bundle.js");
  fs.writeFileSync(tmp, code);
  try {
    return execFileSync("npx", ["--yes", "esbuild@0.24.0", tmp, "--minify", "--target=es2018", "--legal-comments=none"], {
      encoding: "utf8", stdio: ["ignore", "pipe", "inherit"], maxBuffer: 64 << 20,
    });
  } catch (e) {
    console.warn("esbuild unavailable, bundle is not minified:", e.message);
    return code;
  } finally {
    fs.rmSync(tmp, { force: true });
  }
}

function copyDir(from, to, filter) {
  fs.mkdirSync(to, { recursive: true });
  for (const f of fs.readdirSync(from)) if (!filter || filter(f)) fs.copyFileSync(path.join(from, f), path.join(to, f));
}

fs.rmSync(DIST, { recursive: true, force: true });
fs.mkdirSync(DIST, { recursive: true });

const bundle = SCRIPTS.map((f) => fs.readFileSync(path.join(SRC, "js", f), "utf8")).join(";\n");
const js = minify(bundle);
const hash = crypto.createHash("sha1").update(js).digest("hex").slice(0, 8);
fs.writeFileSync(path.join(DIST, "game.js"), js);

let html = fs.readFileSync(path.join(SRC, "index.html"), "utf8");
html = html.replace(/<!--SCRIPTS-->[\s\S]*?<!--\/SCRIPTS-->/, `<script defer src="game.js?v=${hash}"></script>`);
fs.writeFileSync(path.join(DIST, "index.html"), html);

copyDir(path.join(SRC, "data"), path.join(DIST, "data"), (f) => f.endsWith(".json"));
copyDir(path.join(SRC, "fonts"), path.join(DIST, "fonts"));

const zip = path.join(DIST, "word-builder.zip");
try {
  execFileSync("zip", ["-r", "-q", "-9", zip, "index.html", "game.js", "data", "fonts"], { cwd: DIST });
} catch (e) {
  console.warn("zip failed:", e.message);
}

const gz = (f) => require("zlib").gzipSync(fs.readFileSync(f), { level: 9 }).length;
for (const f of ["index.html", "game.js", "fonts/nunito-black.woff", "data/en.json", "data/ru.json", "data/en.defs.json", "data/ru.defs.json"]) {
  const p = path.join(DIST, f);
  console.log(f.padEnd(26), String(fs.statSync(p).size).padStart(9), "bytes, gzip", String(gz(p)).padStart(8));
}
if (fs.existsSync(zip)) console.log("word-builder.zip".padEnd(26), String(fs.statSync(zip).size).padStart(9), "bytes");
