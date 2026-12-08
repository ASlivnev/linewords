# Word Builder / Строитель слов — HTML5

Версия игры на чистом HTML + JS (Canvas 2D), без движка: та же логика и графика, что в Unity-версии,
подключён CrazyGames SDK v3. Стартовая загрузка — около 100 КБ (gzip).

## Структура

- `src/index.html` — страница: экран загрузки, загрузка SDK и данных языка параллельно со скриптами.
- `src/js/core.js` — игровая логика без DOM (порт `Assets/Scripts/Core`): поле, совпадения, каскад, генератор, бустеры, сохранение.
- `src/js/art.js` — процедурная графика (порт `CandyArt`, `Icons`, `Palette`): плитки, кнопки, иконки, текст.
- `src/js/audio.js` — процедурный звук на WebAudio (порт `Synth`, `AudioManager`).
- `src/js/platform.js` — CrazyGames SDK: реклама, gameplayStart/Stop, happytime, облачные сохранения, язык; без SDK — localStorage.
- `src/js/engine.js` — экран, твины, ввод, частицы, фон.
- `src/js/game.js` — экраны и ход игры (порт `GameController`, `Screens`, `BoardView`, обучение).
- `src/data/` — тексты и слова (`<lang>.json`) и толкования (`<lang>.defs.json`, грузятся в фоне).
- `src/fonts/` — Nunito Black (OFL), урезанный до нужных символов.
- `tools/target_stoplist.json` — какие слова не выпадают целью (имена, сленг, не начальные формы) и сколько самых частотных целей оставить.

Раскладка: в портрете (телефон) — колонка: панель цели, поле, бустеры снизу; в альбоме (окно 16:9 на десктопе,
телефон боком) — поле крупно по центру, цель и очки слева, бустеры справа.

## Команды (из корня репозитория)

```sh
python3 -I WordBuilderHTML5/tools/make_data.py   # данные из Assets/Resources/Languages
python3 -I WordBuilderHTML5/tools/make_font.py   # урезать шрифт (нужен fonttools)
node WordBuilderHTML5/tools/test_core.js         # автотесты логики (--sim — симуляция баланса)
node WordBuilderHTML5/tools/build.js             # сборка в WordBuilderHTML5/dist + word-builder.zip
```

Запуск локально: `cd WordBuilderHTML5/src && python3 -m http.server 8777` → http://127.0.0.1:8777
(на localhost включены отладочная панель на клавишу P и тестовая реклама SDK; на других адресах — `?debug`).

## Публикация на CrazyGames

Обложки (1920×1080, 800×1200, 800×800) — в `covers/`; нарисованы графикой игры страницей `src/covers.html`
(открыть через локальный сервер, чтобы перерисовать).


Загрузить `dist/word-builder.zip` как HTML5-игру (index.html в корне архива).
