using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using WordsBlocks.Audio;
using WordsBlocks.Core;
using WordsBlocks.Platform;
using WordsBlocks.UI;
using WordsBlocks.View;
using WordsBlocks.Words;

namespace WordsBlocks.Game
{
    /// <summary>Точка входа: строит UI, переключает меню / игру / результат, проигрывает ходы.</summary>
    public sealed class GameController : MonoBehaviour
    {
        private const float Margin = 30f;
        private const float PortraitHudHeight = 360f;
        private const float BoosterBarHeight = 150f;

        /// <summary>
        /// Игровой экран верстается в «мобильных» координатах: ширина 1080, высота — по пропорциям экрана
        /// в пределах [MinDesignHeight, MaxDesignHeight], и целиком масштабируется под окно. На широком мониторе —
        /// уменьшенная копия мобильной версии по центру.
        /// </summary>
        private const float DesignWidth = 1080f;
        private const float MinDesignHeight = 1620f;
        private const float MaxDesignHeight = 2340f;

        private ScreenAdapter _screen;
        private RectTransform _root;
        private LanguagePack _lang;
        private DifficultySettings _difficulty;
        private GameSession _session;
        private BoardView _board;
        private HudView _hud;
        private WordPopup _popup;
        private BoosterBar _boosters;
        private BoosterShop _shop;
        private BoosterType? _pendingBooster;
        private Wallet _wallet;

        private const string TutorialDoneKey = "WordsBlocks.TutorialDone";
        private TutorialOverlay _tutorial;
        private bool _tutorialActive;
        private int _tutorialColumn;
        private ShotResult _tutorialLastTurn;

        // Рекорд: сколько целевых слов собрано за одну игру (отдельно по сложностям).
        private int _bestWords;
        private int _bestAtGameStart;
        private bool _recordCelebrated;

        private static string BestWordsKey(DifficultySettings d) => $"WordsBlocks.BestWords.{d.Id}";
        private Rect _hudArea;
        private RectTransform _game; // контейнер игрового экрана (масштабируется целиком)
        private bool _busy;
        private bool _relayoutPending;
        private System.Random _random;

        // Создаёт игру автоматически в любой сцене, где её ещё нет.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<GameController>() != null) return;
            new GameObject("Game").AddComponent<GameController>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Работаем в любой ориентации, кроме перевёрнутого портрета.
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            _random = new System.Random();
            SetupCamera();
            AudioManager.Create(transform);

            _screen = ScreenAdapter.Create(transform);
            _screen.Changed += OnScreenChanged;
            _root = _screen.SafeRoot;
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            // Сразу — экран загрузки (продолжает полосу HTML-загрузчика с 70%), чтобы не было «просто фона».
            _loading = LoadingScreen.Create(_screen.transform, 0.7f);
        }

        private LoadingScreen _loading;
        private const float PlatformInitTimeout = 10f;

        private void Start() => StartCoroutine(Boot());

        /// <summary>
        /// Загрузка по шагам, между которыми отрисовывается кадр — полоса загрузки движется, экран не «висит»:
        /// SDK площадки → сохранения → словарь → меню/обучение/продолжение. Музыка — только после этого.
        /// </summary>
        private IEnumerator Boot()
        {
            yield return null;

            // SDK площадки инициализируем здесь, а не в RuntimeInitializeOnLoadMethod (требование CrazyGames).
            var ready = false;
            GamePlatform.Current.Init(() => ready = true);
            for (var t = 0f; !ready && t < PlatformInitTimeout; t += Time.unscaledDeltaTime)
            {
                _loading.SetProgress(0.7f + 0.1f * t / PlatformInitTimeout);
                yield return null;
            }
            if (!ready)
            {
                Debug.LogWarning("[WordsBlocks] Platform init timed out, continuing without it");
                GamePlatform.Current = new DefaultPlatform();
            }
            Debug.Log($"[WordsBlocks] Platform: {GamePlatform.Current.Name}, locale: {GamePlatform.Current.Locale}");

            // Сохранения (звук, кошелёк) — быстро.
            _loading.SetProgress(0.82f);
            AudioManager.Instance.LoadSettings();
            _wallet = new Wallet(GamePlatform.Current);
            _wallet.Changed += OnWalletChanged;
            yield return null;
            yield return null;

            // Словарь — самый тяжёлый шаг (разбор JSON). Перед ним даём отрисоваться полосе.
            _loading.SetProgress(0.9f);
            yield return null;
            LoadLanguage(LanguageRegistry.Current);
            _loading.SetProgress(0.98f);
            yield return null;

            StartupRoute();
            _loading.Hide();
            _loading = null;
            AudioManager.Instance.StartMusic(); // генерация музыки — когда игра уже на экране
        }

        /// <summary>
        /// Куда попадает игрок при запуске: нет сохранений (новый игрок или всё стёрто) — обучение;
        /// есть незаконченная игра — продолжаем её; иначе — меню.
        /// </summary>
        private void StartupRoute()
        {
            if (GamePlatform.Current.GetInt(TutorialDoneKey, 0) == 0) StartTutorial();
            else if (!TryContinueSavedGame()) ShowMenu();
        }

        /// <summary>Прочитать всё сохранённое: звук, кошелёк, язык.</summary>
        private void LoadSaves()
        {
            AudioManager.Instance.LoadSettings();
            if (_wallet != null) _wallet.Changed -= OnWalletChanged;
            _wallet = new Wallet(GamePlatform.Current);
            _wallet.Changed += OnWalletChanged;
            LoadLanguage(LanguageRegistry.Current);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // ---------- Отладка (клавиша P). В релизной сборке этого кода нет. ----------

        private DebugPanel _debugPanel;

        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.pKey.wasPressedThisFrame || _wallet == null) return;
            if (_debugPanel != null) _debugPanel.Close();
            else OpenDebugPanel();
        }

        private void OpenDebugPanel()
        {
            _debugPanel = DebugPanel.Create(_screen.transform, new DebugPanel.Actions
            {
                Languages = LanguageRegistry.Available.Select(c => (c, LanguageRegistry.DisplayName(c))).ToList(),
                Info = () => $"Платформа: {GamePlatform.Current.Name}\nЯзык: {_lang?.Code}, слов: {_lang?.Words.Count}\n" +
                             $"Очки: {_wallet.Points}, купленные бустеры: " +
                             string.Join(" / ", BoosterConfig.All.Select(t => $"{t} {_wallet.Owned(t)}")),
                ClearSaves = () =>
                {
                    // Сначала закрываем текущий экран (выход из обучения пишет «пройдено»), потом стираем всё.
                    _debugPanel.Close();
                    ClearScreen();
                    GamePlatform.Current.DeleteAllSaves();
                    LoadSaves();
                    StartupRoute(); // как у нового игрока — с обучения
                    Debug.Log("[WordsBlocks] Debug: saves cleared");
                },
                SetLanguage = code =>
                {
                    LanguageRegistry.Current = code;
                    LoadLanguage(code);
                    _debugPanel.Close();
                    ShowMenu();
                },
                AddPoints = () => _wallet.AddPoints(1000),
                AdsDisabled = () => AdsDisabledForDebug,
                ToggleAds = () => AdsDisabledForDebug = !AdsDisabledForDebug,
            });
            _debugPanel.transform.SetAsLastSibling();
        }
#endif

        private static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.BackgroundBottom;
        }

        private void LoadLanguage(string code)
        {
            _lang = LanguagePack.Load(code);
            Debug.Log($"[WordsBlocks] Language '{_lang.Code}': {_lang.Words.Count} words, {_lang.Words.Targets.Count} targets");
        }

        private void ClearScreen()
        {
            StopAllCoroutines();
            _busy = false;
            _relayoutPending = false;
            UiFactory.DestroyChildren(_root);
            _session = null;
            _board = null;
            _hud = null;
            _popup = null;
            _game = null;
            _boosters = null;
            _shop = null;
            _pendingBooster = null;
            // Ушли из обучения любым путём (меню, пропуск, конец) — больше автоматически не показываем.
            if (_tutorialActive) MarkTutorialDone();
            _tutorialActive = false;
            _tutorial = null;
        }

        private void ShowMenu()
        {
            ClearScreen();
            GamePlatform.Current.GameplayStop();
            System.Action onContinue = LoadSavedGame() != null ? () => TryContinueSavedGame() : (System.Action)null;
            MenuScreen.Create(_root, _lang, d => StartRound(d), StartTutorial, onContinue);
        }

        /// <param name="target">null — выбрать новое слово; иначе повторить раунд с этим словом.</param>
        /// <param name="scripted">Заранее заданные первые кубики (обучение).</param>
        /// <param name="persist">Сохранять ли игру для продолжения (обучение не сохраняется).</param>
        private void StartRound(DifficultySettings difficulty, string target = null,
            System.Collections.Generic.IEnumerable<(char, int)> scripted = null, bool persist = true)
        {
            ClearScreen();
            _difficulty = difficulty;

            if (target == null)
            {
                target = PickTarget(difficulty, avoid: null);
            }
            _session = new GameSession(difficulty, _lang.Words.Board, _lang.LetterWeights, _lang.Words.MaxLength, target, _random,
                scripted);

            _wallet.StartRound();
            _bestWords = GamePlatform.Current.GetInt(BestWordsKey(difficulty), 0);
            _bestAtGameStart = _bestWords;
            BuildGameScreen();
            if (persist) SaveGame();
        }

        /// <summary>Экран игры для текущей _session: поле, HUD, бустеры, окно слова.</summary>
        private void BuildGameScreen()
        {
            _recordCelebrated = _session.Solved > _bestAtGameStart; // при продолжении — салют уже был
            _game = UiFactory.Rect("Game", _root);
            _game.anchorMin = _game.anchorMax = new Vector2(0.5f, 0.5f);
            _game.pivot = new Vector2(0.5f, 0.5f);
            _board = BoardView.Create(_game);
            _board.CellClicked += OnCellClicked;
            _hud = HudView.Create(_game, ShowMenu, Restart);
            _hud.Bind(_lang, _session.Target);
            _hud.SetWords(_session.Solved, _bestWords, _session.Solved > _bestAtGameStart);
            _boosters = BoosterBar.Create(_game, OnBoosterClicked);
            _popup = WordPopup.Create(_root);
            OnWalletChanged();

            Relayout();
            GamePlatform.Current.GameplayStart();
        }

        // ---------- Сохранение игры для продолжения ----------

        private void SaveGame()
        {
            if (_session == null || _tutorialActive || _session.IsOver) return;
            var saved = SavedGame.Capture(_session, _wallet, _lang.Code, _bestAtGameStart);
            GamePlatform.Current.SetString(SavedGame.Key, JsonUtility.ToJson(saved));
        }

        private static void ClearSavedGame() => GamePlatform.Current.SetString(SavedGame.Key, "");

        /// <summary>Сохранённая игра для текущего языка или null.</summary>
        private SavedGame LoadSavedGame()
        {
            var json = GamePlatform.Current.GetString(SavedGame.Key, "");
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var saved = JsonUtility.FromJson<SavedGame>(json);
                return saved != null && saved.IsValidFor(_lang) ? saved : null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[WordsBlocks] Saved game is corrupted, ignoring: {e.Message}");
                return null;
            }
        }

        /// <summary>Продолжить сохранённую игру: те же плитки, цель, счёт, бустеры. false — сохранения нет.</summary>
        private bool TryContinueSavedGame()
        {
            var saved = LoadSavedGame();
            if (saved == null) return false;

            ClearScreen();
            _difficulty = saved.Difficulty;
            _session = saved.Restore(_lang, _random);
            _wallet.StartRound();
            if (saved.freeBoosters != null)
                for (var i = 0; i < BoosterConfig.All.Length && i < saved.freeBoosters.Length; i++)
                    _wallet.RestoreFree(BoosterConfig.All[i], saved.freeBoosters[i]);
            _bestWords = GamePlatform.Current.GetInt(BestWordsKey(_difficulty), 0);
            _bestAtGameStart = saved.bestAtStart;
            BuildGameScreen();
            Debug.Log($"[WordsBlocks] Continued saved game: {saved.difficulty}, target {saved.target}, words {saved.solved}");
            return true;
        }

        /// <summary>Следующее слово из «колоды»: без повторов, пока не выпадут все слова этой длины.</summary>
        private string PickTarget(DifficultySettings difficulty, string avoid)
        {
            var maxTarget = Mathf.Min(difficulty.TargetMaxLength, Mathf.Max(difficulty.Columns, difficulty.Rows));
            var key = $"WordsBlocks.UsedTargets.{_lang.Code}.{difficulty.TargetMinLength}-{maxTarget}";
            var used = GamePlatform.Current.GetString(key, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);

            var deck = new TargetDeck(_lang.Words.TargetPool(difficulty.TargetMinLength, maxTarget), used, _random);
            var target = deck.Next(avoid);
            GamePlatform.Current.SetString(key, string.Join(",", deck.Used));
            return target;
        }

        /// <summary>Кнопка «Заново»: новая игра на чистом поле и с новым целевым словом.</summary>
        private void Restart()
        {
            if (_session == null || _tutorialActive) return;
            AudioManager.Instance?.Play(Sfx.Click);
            StartRound(_difficulty, PickTarget(_difficulty, _session.Target));
        }

        private void OnScreenChanged()
        {
            if (_session == null) return;
            if (_busy) _relayoutPending = true; // перестроим после анимации хода
            else Relayout();
        }

        /// <summary>Раскладка игрового экрана: вертикальная колонка по центру в любой ориентации.</summary>
        private void Relayout()
        {
            // Игровой экран — колонка в «мобильных» координатах, вписанная в окно целиком (см. DesignWidth).
            var r = _root.rect;
            var designH = Mathf.Clamp(DesignWidth * r.height / Mathf.Max(1f, r.width), MinDesignHeight, MaxDesignHeight);
            var scale = Mathf.Min(r.width / DesignWidth, r.height / designH);
            _game.sizeDelta = new Vector2(DesignWidth, designH);
            _game.anchoredPosition = Vector2.zero;
            _game.localScale = new Vector3(scale, scale, 1f);
            var full = new Rect(-DesignWidth * 0.5f + Margin, -designH * 0.5f + Margin, DesignWidth - Margin * 2f,
                designH - Margin * 2f);

            // Сверху панель, под ней поле с пушкой, внизу бустеры.
            var hudH = Mathf.Min(PortraitHudHeight, full.height * 0.25f);
            var barH = Mathf.Min(BoosterBarHeight, full.height * 0.1f);
            _hudArea = new Rect(full.xMin, full.yMax - hudH, full.width, hudH);
            _hud.LayoutPortrait(_hudArea);
            _boosters.Layout(new Rect(full.xMin, full.yMin, full.width, barH));
            var top = full.yMax - hudH - Margin;
            var bottom = full.yMin + barH + Margin;
            var boardArea = new Rect(full.xMin, bottom, full.width, top - bottom);

            _board.Build(_difficulty.Columns, _difficulty.Rows, boardArea.size);
            ((RectTransform)_board.transform).anchoredPosition = boardArea.center;
            _board.Restore(_session.Grid, _session.IsOver ? null : _session.Next);
            _board.SetInteractable(!_session.IsOver);
            _board.SetHint(BoosterHint());
            _boosters.Refresh(_wallet, _pendingBooster);
            if (_tutorialActive && !_session.IsOver) _board.SetColumnHighlight(_tutorialColumn);
        }

        private void OnWalletChanged()
        {
            if (_hud != null) _hud.SetScore(_wallet.Points);
            if (_boosters != null) _boosters.Refresh(_wallet, _pendingBooster);
        }

        private void OnCellClicked(int column, int row)
        {
            if (_busy || _session == null || _session.IsOver) return;
            if (_tutorialActive && column != _tutorialColumn) return; // в обучении стреляем только в подсвеченный столбец

            if (_pendingBooster is BoosterType booster)
            {
                TryUseBooster(booster, new CellPos(column, row));
                return;
            }

            if (!_session.CanShoot(column)) return;
            StartCoroutine(PlayTurn(_session.Shoot(column)));
        }

        // ---------- Бустеры ----------

        private void OnBoosterClicked(BoosterType type)
        {
            if (_busy || _session == null || _session.IsOver || _tutorialActive) return;
            AudioManager.Instance?.Play(Sfx.Click);

            if (_pendingBooster == type) SetPendingBooster(null); // повторное нажатие — отмена
            else if (_wallet.Available(type) > 0) SetPendingBooster(type);
            else OpenShop(type);
        }

        private void SetPendingBooster(BoosterType? type)
        {
            _pendingBooster = type;
            _board.SetHint(BoosterHint());
            _boosters.Refresh(_wallet, _pendingBooster);
        }

        private string BoosterHint()
        {
            if (_pendingBooster == null) return null;
            return _lang.Tr("pick_" + _pendingBooster.Value.ToString().ToLowerInvariant());
        }

        private void TryUseBooster(BoosterType type, CellPos target)
        {
            if (!_session.CanUseBooster(type, target)) return; // пустая клетка/строка/столбец — ждём другой выбор
            if (!_wallet.TryUse(type))
            {
                SetPendingBooster(null);
                return;
            }

            SetPendingBooster(null);
            StartCoroutine(PlayTurn(_session.UseBooster(type, target)));
        }

        private void OpenShop(BoosterType type)
        {
            SetPendingBooster(null);
            _shop = BoosterShop.Create(_root, _lang, type, _wallet, GamePlatform.Current.RewardedAvailable,
                onBuy: () =>
                {
                    if (!_wallet.TryBuy(type)) return;
                    AudioManager.Instance?.Play(Sfx.Clear);
                    CloseShop();
                    SetPendingBooster(type); // сразу предлагаем применить купленное
                },
                onWatchAd: done => ShowRewarded(ok =>
                {
                    if (ok)
                    {
                        _wallet.Grant(type);
                        CloseShop();
                        SetPendingBooster(type);
                    }
                    done(ok);
                }),
                onClose: CloseShop);
        }

        private void CloseShop()
        {
            if (_shop != null) Destroy(_shop.gameObject);
            _shop = null;
        }

        // ---------- Проигрывание хода ----------

        /// <summary>Анимирует ход: выстрел или бустер, затем каскад совпадений.</summary>
        private IEnumerator PlayTurn(ShotResult result)
        {
            if (result == null) yield break;
            _busy = true;
            _board.SetInteractable(false);
            var audio = AudioManager.Instance;

            // Итог хода фиксируем сразу (до анимаций), чтобы закрытие игры посреди анимации ничего не потеряло.
            var turnTarget = _session.Target;
            _wallet.AddPoints(result.ScoreGained);
            if (result.Won && !_tutorialActive)
            {
                SaveRecord();
                _session.SetTarget(PickTarget(_difficulty, turnTarget));
            }
            if (_session.IsOver) ClearSavedGame();
            else SaveGame();

            if (result.Block != null)
            {
                audio?.Play(Sfx.Shot);
                yield return _board.AnimateShot(result.Block, result.Landed);
            }

            foreach (var step in result.Steps)
            {
                if (step.IsBooster)
                {
                    switch (result.Booster)
                    {
                        case BoosterType.Hammer:
                            yield return _board.AnimateHammer(result.Landed, step.Removed,
                                () => audio?.Play(Sfx.HammerHit));
                            break;
                        case BoosterType.Row:
                            audio?.Play(Sfx.ArrowWhoosh);
                            yield return _board.AnimateArrow(result.Landed.Row, step.Removed);
                            break;
                        default:
                            yield return _board.AnimateCannon(result.Landed.Col, step.Removed,
                                () => audio?.Play(Sfx.CannonBoom));
                            break;
                    }
                    yield return _board.AnimateMoves(step.Moves);
                    continue;
                }

                var hasWord = step.Matches.Any(m => m.Kind == MatchKind.Word);
                audio?.Play(hasWord ? Sfx.Word : Sfx.Clear);
                _board.ShowFloatingText(step.Removed, "+" + step.Score, Palette.Accent);
                if (step.Chain >= 2) _board.ShowCenterText(_lang.Tr("combo", step.Chain), Palette.BlockColor(5));
                yield return _board.AnimateHighlight(step.Removed);
                foreach (var m in step.Matches.Where(m => m.Kind == MatchKind.Word))
                {
                    // Окно со значением и «ОК»; у цели — ещё счёт слов и рекорд (в обучении без счёта).
                    var isTarget = m.Word == turnTarget;
                    var stats = isTarget && !_tutorialActive
                        ? _lang.Tr("words_solved", _session.Solved, Mathf.Max(_bestWords, _session.Solved))
                        : null;
                    yield return _popup.Show(_lang, m.Word, isTarget, stats);
                    // После «ОК» — межстраничная реклама (частоту ограничивает площадка; в обучении не показываем).
                    if (!_tutorialActive) yield return ShowInterstitial();
                }
                yield return _board.AnimateRemove(step.Removed);
                yield return _board.AnimateMoves(step.Moves);
            }

            for (var c = 0; c < _session.Grid.Columns; c++)
                _board.SetColumnBlocked(c, _session.Grid.IsColumnFull(c));

            if (_tutorialActive)
            {
                // Обучением управляет TutorialFlow: сообщаем итог хода и ждём следующего шага.
                _busy = false;
                _tutorialLastTurn = result;
                if (!_session.IsOver)
                {
                    _board.SetNext(_session.Next);
                    _board.SetInteractable(true);
                }
                yield break;
            }

            if (result.Won)
            {
                // Цель собрана — игра продолжается на том же поле с новой целью.
                audio?.Play(Sfx.Win);
                CelebrateRecordIfBeaten();
                _hud.SetWords(_session.Solved, _bestWords, _session.Solved > _bestAtGameStart, animate: true);
                _hud.SetTarget(_session.Target); // новая цель уже выбрана и сохранена в начале хода
            }

            if (_session.IsOver)
            {
                audio?.Play(Sfx.Lose);
                yield return new WaitForSeconds(0.3f);
                _busy = false;
                ShowResult();
                yield break;
            }

            _busy = false;
            if (_relayoutPending)
            {
                _relayoutPending = false;
                Relayout(); // заодно покажет следующий кубик
            }
            else
            {
                if (result.Block != null) _board.SetNext(_session.Next);
                _board.SetInteractable(true);
            }
        }

        // ---------- Обучение ----------

        /// <summary>Этап обучения: заранее расставленные кубики, следующие кубики, подсвеченный столбец.</summary>
        private sealed class TutorialStage
        {
            public (int col, char letter, int color)[] Presets = new (int, char, int)[0];
            public (char letter, int color)[] Next;
            public int Column;
            public string HintKey;
            public object HintArg;
            public string DoneKey;
            public bool UntilWin; // этап с целью раунда — до победы; остальные — до первого исчезновения
        }

        /// <summary>
        /// Интерактивное обучение на «Лёгкой»: цель по вертикали, слово по горизонтали, одинаковые цвета,
        /// одинаковые буквы; затем карточки про бустеры и проигрыш. Данные — в language.json (tutorial).
        /// </summary>
        private void StartTutorial()
        {
            var t = _lang.Tutorial;
            if (t == null)
            {
                MarkTutorialDone();
                ShowMenu();
                return;
            }

            var colors = DifficultyPresets.Easy.ColorCount;
            StartRound(DifficultyPresets.Easy, t.target, t.target.Select((ch, i) => (ch, i % colors)).ToList(), persist: false);
            _tutorialActive = true;
            _tutorial = TutorialOverlay.Create(_root, _lang, SkipTutorial);
            StartCoroutine(TutorialFlow(t));
        }

        private IEnumerator TutorialFlow(TutorialJson t)
        {
            var stages = new[]
            {
                // Первое поле уже создано в StartTutorial: цель по вертикали в столбце 0.
                new TutorialStage
                {
                    Column = 0, HintKey = "tut_shoot", HintArg = t.target, DoneKey = "tut_word_done", UntilWin = true,
                },
                new TutorialStage
                {
                    Presets = new[] { (0, t.rowWord[0], 0), (1, t.rowWord[1], 1) },
                    Next = new[] { (t.rowWord[2], 2) },
                    Column = 2, HintKey = "tut_row_hint", HintArg = t.rowWord, DoneKey = "tut_row_done",
                },
                new TutorialStage
                {
                    Presets = new[] { (0, t.colorLetters[0], 0), (1, t.colorLetters[1], 0) },
                    Next = new[] { (t.colorLetters[2], 0) },
                    Column = 2, HintKey = "tut_color_hint", DoneKey = "tut_color_done",
                },
                new TutorialStage
                {
                    Presets = new[] { (0, t.sameLetter[0], 0), (1, t.sameLetter[0], 1) },
                    Next = new[] { (t.sameLetter[0], 2) },
                    Column = 2, HintKey = "tut_letter_hint", HintArg = t.sameLetter, DoneKey = "tut_letter_done",
                },
            };

            _tutorialColumn = stages[0].Column;
            _board.SetColumnHighlight(_tutorialColumn);

            for (var i = 0; i < stages.Length; i++)
            {
                var stage = stages[i];
                if (i > 0) SetupTutorialStage(t.target, stage);
                _board.SetColumnHighlight(_tutorialColumn);

                var hint = stage.HintArg != null ? _lang.Tr(stage.HintKey, stage.HintArg) : _lang.Tr(stage.HintKey);
                _tutorial.ShowHint(hint, HudAreaInRoot);

                // Ждём ходов игрока, пока этап не выполнен.
                while (true)
                {
                    _tutorialLastTurn = null;
                    while (_tutorialLastTurn == null) yield return null;
                    if (stage.UntilWin ? _tutorialLastTurn.Won : _tutorialLastTurn.Steps.Count > 0) break;
                }

                _board.SetColumnHighlight(-1);
                yield return _tutorial.ShowCard(_lang.Tr(stage.DoneKey), null, _lang.Tr("tut_next"));
            }

            yield return _tutorial.ShowCard(_lang.Tr("tut_boosters"), _boosters.Bounds, _lang.Tr("tut_next"));
            yield return _tutorial.ShowCard(_lang.Tr("tut_lose"), null, _lang.Tr("tut_play"));
            FinishTutorial();
        }

        /// <summary>Новое поле для этапа: свежая сессия с расставленными кубиками, UI остаётся тем же.</summary>
        private void SetupTutorialStage(string target, TutorialStage stage)
        {
            _session = new GameSession(DifficultyPresets.Easy, _lang.Words.Board, _lang.LetterWeights, _lang.Words.MaxLength,
                target, _random, stage.Next);
            foreach (var (col, letter, color) in stage.Presets) _session.AddPreset(col, 0, letter, color);
            _tutorialColumn = stage.Column;
            Relayout();
        }

        private void FinishTutorial()
        {
            MarkTutorialDone();
            _tutorialActive = false;
            StartRound(DifficultyPresets.Easy);
        }

        private void SkipTutorial()
        {
            MarkTutorialDone();
            _tutorialActive = false;
            ShowMenu();
        }

        /// <summary>Область HUD в координатах _root (игровой экран масштабирован, а оверлей обучения — нет).</summary>
        private Rect HudAreaInRoot()
        {
            if (_game == null) return _hudArea;
            Vector2 a = _root.InverseTransformPoint(_game.TransformPoint(new Vector3(_hudArea.xMin, _hudArea.yMin)));
            Vector2 b = _root.InverseTransformPoint(_game.TransformPoint(new Vector3(_hudArea.xMax, _hudArea.yMax)));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        private static void MarkTutorialDone() => GamePlatform.Current.SetInt(TutorialDoneKey, 1);

        /// <summary>Сохранить рекорд сразу после хода (до анимаций).</summary>
        private void SaveRecord()
        {
            if (_session.Solved <= _bestWords) return;
            _bestWords = _session.Solved;
            GamePlatform.Current.SetInt(BestWordsKey(_difficulty), _bestWords);
        }

        /// <summary>Рекорд побит — конфетти один раз за игру, в момент, когда счёт превысил прежний рекорд.</summary>
        private void CelebrateRecordIfBeaten()
        {
            if (_recordCelebrated || _session.Solved <= _bestAtGameStart) return;
            _recordCelebrated = true;
            Confetti.Burst(_screen.transform, _lang.Tr("new_record")); // поверх всего экрана, даже экрана проигрыша
            AudioManager.Instance?.Play(Sfx.Word);
            // Праздник на стороне площадки (CrazyGames) — только если был настоящий прежний рекорд.
            if (_bestAtGameStart > 0) GamePlatform.Current.HappyTime();
        }

        /// <summary>Экран конца игры (поле заполнено): собрано слов, рекорд, очки.</summary>
        private void ShowResult()
        {
            var newRecord = _session.Solved > _bestAtGameStart;
            var text = _lang.Tr("lose_text", _session.Solved, _bestWords, _session.Score);
            if (newRecord) text += "\n" + _lang.Tr("new_record");
            GamePlatform.Current.GameplayStop();
            ClearSavedGame();

            // Между играми — межраундовая реклама (площадка сама решает, показывать ли её).
            ResultScreen.Create(_root, _lang.Tr("lose_title"), text, newRecord ? Palette.Accent : Palette.BlockColor(0),
                _lang, () => AfterBreak(() => StartRound(_difficulty)), () => AfterBreak(ShowMenu));
        }

        // ---------- Реклама ----------

        private const string DebugNoAdsKey = "WordsBlocks.Debug.NoAds";

        /// <summary>Флажок «не показывать рекламу» из дебаг-панели. В релизной сборке всегда false.</summary>
        private static bool AdsDisabledForDebug
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            get => PlayerPrefs.GetInt(DebugNoAdsKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(DebugNoAdsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
#else
            get => false;
            set { }
#endif
        }

        private void ShowMidgame(System.Action done)
        {
            if (AdsDisabledForDebug)
            {
                done();
                return;
            }
            GamePlatform.Current.ShowMidgameAd(done);
        }

        /// <summary>Межстраничная реклама как корутина: ждёт, пока реклама закончится (или будет пропущена).</summary>
        private IEnumerator ShowInterstitial()
        {
            var finished = false;
            ShowMidgame(() => finished = true);
            while (!finished) yield return null;
        }

        /// <summary>Реклама за награду. С флажком «без рекламы» награда выдаётся сразу (для тестов).</summary>
        private void ShowRewarded(System.Action<bool> onResult)
        {
            if (AdsDisabledForDebug)
            {
                onResult(true);
                return;
            }
            GamePlatform.Current.ShowRewardedAd(onResult);
        }

        private bool _adInProgress;

        private void AfterBreak(System.Action next)
        {
            if (_adInProgress) return;
            _adInProgress = true;
            ShowMidgame(() =>
            {
                _adInProgress = false;
                next();
            });
        }
    }
}
