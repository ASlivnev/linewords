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
        private const float PortraitHudHeight = 330f;

        private ScreenAdapter _screen;
        private RectTransform _root;
        private LanguagePack _lang;
        private DifficultySettings _difficulty;
        private GameSession _session;
        private BoardView _board;
        private HudView _hud;
        private WordPopup _popup;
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

        }

        private void Start()
        {
            // SDK площадки инициализируем здесь, а не в RuntimeInitializeOnLoadMethod (требование CrazyGames).
            // Сохранения (язык, звук, история слов) читаются только после инициализации.
            GamePlatform.Current.Init(OnPlatformReady);
        }

        private void OnPlatformReady()
        {
            Debug.Log($"[WordsBlocks] Platform: {GamePlatform.Current.Name}");
            AudioManager.Instance.LoadSettings();
            LoadLanguage(LanguageRegistry.Current);
            ShowMenu();
        }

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
        }

        private void ShowMenu()
        {
            ClearScreen();
            GamePlatform.Current.GameplayStop();
            MenuScreen.Create(_root, _lang, d => StartRound(d), SwitchLanguage);
        }

        private void SwitchLanguage()
        {
            var list = LanguageRegistry.Available;
            var next = list[(list.ToList().IndexOf(_lang.Code) + 1) % list.Count];
            LanguageRegistry.Current = next;
            LoadLanguage(next);
            ShowMenu();
        }

        /// <param name="target">null — выбрать новое слово; иначе повторить раунд с этим словом.</param>
        private void StartRound(DifficultySettings difficulty, string target = null)
        {
            ClearScreen();
            _difficulty = difficulty;

            if (target == null)
            {
                target = PickTarget(difficulty, avoid: null);
            }
            _session = new GameSession(difficulty, _lang.Words, _lang.LetterWeights, _lang.Words.MaxLength, target, _random);

            _board = BoardView.Create(_root);
            _board.ColumnClicked += OnColumnClicked;
            _hud = HudView.Create(_root, ShowMenu, Restart, NewWord);
            _hud.Bind(_lang, target);
            _popup = WordPopup.Create(_root);

            Relayout();
            GamePlatform.Current.GameplayStart();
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

        /// <summary>Начать заново с другим целевым словом.</summary>
        private void NewWord()
        {
            if (_session == null) return;
            AudioManager.Instance?.Play(Sfx.Click);
            StartRound(_difficulty, PickTarget(_difficulty, _session.Target));
        }

        private void Restart()
        {
            if (_session == null) return;
            AudioManager.Instance?.Play(Sfx.Click);
            StartRound(_difficulty, _session.Target);
        }

        private void OnScreenChanged()
        {
            if (_session == null) return;
            if (_busy) _relayoutPending = true; // перестроим после анимации хода
            else Relayout();
        }

        /// <summary>Раскладка игрового экрана: портрет — панель сверху, альбом — панель слева.</summary>
        private void Relayout()
        {
            var r = _root.rect;
            var full = new Rect(-r.width * 0.5f + Margin, -r.height * 0.5f + Margin, r.width - Margin * 2f,
                r.height - Margin * 2f);
            Rect boardArea;

            if (_screen.IsLandscape)
            {
                var hudW = Mathf.Clamp(full.width * 0.34f, 420f, 640f);
                _hud.LayoutLandscape(new Rect(full.xMin, full.yMin, hudW, full.height));
                boardArea = new Rect(full.xMin + hudW + Margin, full.yMin, full.width - hudW - Margin, full.height);
            }
            else
            {
                var hudH = Mathf.Min(PortraitHudHeight, full.height * 0.25f);
                _hud.LayoutPortrait(new Rect(full.xMin, full.yMax - hudH, full.width, hudH));
                boardArea = new Rect(full.xMin, full.yMin, full.width, full.height - hudH - Margin);
            }

            _board.Build(_difficulty.Columns, _difficulty.Rows, boardArea.size);
            ((RectTransform)_board.transform).anchoredPosition = boardArea.center;
            _board.Restore(_session.Grid, _session.IsOver ? null : _session.Next);
            _board.SetInteractable(!_session.IsOver);
        }

        private void OnColumnClicked(int column)
        {
            if (_busy || _session == null || !_session.CanShoot(column)) return;
            StartCoroutine(PlayShot(column));
        }

        private IEnumerator PlayShot(int column)
        {
            _busy = true;
            _board.SetInteractable(false);
            var audio = AudioManager.Instance;

            var result = _session.Shoot(column);
            audio?.Play(Sfx.Shot);
            yield return _board.AnimateShot(result.Block, result.Landed);

            foreach (var step in result.Steps)
            {
                var hasWord = step.Matches.Any(m => m.Kind == MatchKind.Word);
                audio?.Play(hasWord ? Sfx.Word : Sfx.Clear);
                yield return _board.AnimateHighlight(step.Removed);
                foreach (var m in step.Matches.Where(m => m.Kind == MatchKind.Word))
                    yield return _popup.Show(_lang, m.Word, m.Word == _session.Target);
                yield return _board.AnimateRemove(step.Removed);
                yield return _board.AnimateMoves(step.Moves);
            }

            _hud.SetScore(_session.Score);
            for (var c = 0; c < _session.Grid.Columns; c++)
                _board.SetColumnBlocked(c, _session.Grid.IsColumnFull(c));

            if (_session.IsOver)
            {
                audio?.Play(_session.IsWon ? Sfx.Win : Sfx.Lose);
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
                _board.SetNext(_session.Next);
                _board.SetInteractable(true);
            }
        }

        private void ShowResult()
        {
            var won = _session.IsWon;
            var target = _session.Target;
            var title = _lang.Tr(won ? "win_title" : "lose_title");
            var text = won
                ? _lang.Tr("win_text", target, _session.Shots, _session.Score)
                : _lang.Tr("lose_text", target, _session.Score);
            GamePlatform.Current.GameplayStop();
            if (won && _difficulty.Id == DifficultyPresets.Hard.Id) GamePlatform.Current.HappyTime();

            // После победы — новое слово, после поражения — то же самое.
            // Между раундами — межраундовая реклама (площадка сама решает, показывать ли её).
            ResultScreen.Create(_root, title, text, won ? Palette.Accent : Palette.BlockColor(0), _lang,
                () => AfterBreak(() => StartRound(_difficulty, won ? null : target)),
                () => AfterBreak(ShowMenu));
        }

        private bool _adInProgress;

        private void AfterBreak(System.Action next)
        {
            if (_adInProgress) return;
            _adInProgress = true;
            GamePlatform.Current.ShowMidgameAd(() =>
            {
                _adInProgress = false;
                next();
            });
        }
    }
}
