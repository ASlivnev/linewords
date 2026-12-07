# Строитель слов (Word Builder)

Репозиторий: linewords.

Мобильная игра в слова на Unity 6 (6000.6). Стреляешь кубиками с буквами снизу вверх, они прилипают к потолку.
Собери слово по горизонтали (слева направо) или вертикали (сверху вниз) — кубики исчезнут и покажется толкование.
Четыре одинаковых цвета или буквы подряд тоже исчезают. Цель раунда — собрать заданное слово.

- Сложности: 4×6, 5×6, 6×6 (`Assets/Scripts/Core/DifficultySettings.cs`)
- Языки: `Assets/Resources/Languages/` (сейчас русский; инструкция по добавлению — в README там же)
- Словарь: Викисловарь (CC BY-SA 4.0) через wiktextract / kaikki.org, сборка — `Tools/DictionaryBuilder/`
- Слова на поле (ru): список существительных Harrix/Russian-Nouns (MIT, © Sergienko Anton), `Tools/DictionaryBuilder/sources/`
- Портретная и альбомная ориентация, safe area; музыка и звуки синтезируются кодом
- Стиль «три в ряд»: глянцевые плитки, графика генерируется кодом (`View/CandyArt.cs`)
- Шрифт: Nunito Black (SIL OFL 1.1), `Assets/Resources/Fonts`

## CrazyGames

- SDK: `Assets/CrazySDK` (официальный пакет, обновлять через [UnityCrazySDK.unitypackage](https://sdk.crazygames.com/UnityCrazySDK.unitypackage)).
- Мост: `Assets/Platforms/CrazyGames/CrazyGamesPlatform.cs` реализует `WordsBlocks.Platform.IGamePlatform`.
  Включается сам на crazygames.com, localhost и в редакторе; на мобильных сборках используется `DefaultPlatform`.
- Что подключено: `GameplayStart/Stop`, межраундовая реклама (midgame) на экране результата,
  `HappyTime` при победе на сложной сложности, сохранения через модуль Data (облако для залогиненных игроков).
- Сборка: WebGL, шаблон **CrazyGames** (Player Settings → WebGL → Resolution and Presentation → WebGL Template),
  сжатие Brotli или Gzip.

Запуск: открыть проект в Unity, сцена `Assets/Scenes/SampleScene.unity`, Play — игра собирается из кода автоматически.
