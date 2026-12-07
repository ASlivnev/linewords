using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WordsBlocks.Core;

namespace WordsBlocks.View
{
    /// <summary>Отрисовка поля любого размера, «пушка» снизу и анимации каскада.</summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const float Padding = 14f;
        private const float Gap = 8f;

        private readonly Dictionary<int, BlockView> _views = new Dictionary<int, BlockView>();
        private BoardInput _input;
        private int _highlightColumn = -1;
        private Text _hint;
        private readonly List<Image> _columnHints = new List<Image>();

        private RectTransform _blocksRoot;
        private BlockView _nextPreview;
        private int _columns;
        private int _rows;
        private float _cell;
        private float _shooterY;

        /// <summary>Нажатие по полю: столбец и строка (row = -1, если нажали ниже поля — в зону пушки).</summary>
        public event Action<int, int> CellClicked;

        public static BoardView Create(Transform parent) =>
            UiFactory.Rect("Board", parent).gameObject.AddComponent<BoardView>();

        /// <summary>Строит поле columns x rows, вписывая его в area (размер в единицах канваса).</summary>
        public void Build(int columns, int rows, Vector2 area)
        {
            UiFactory.DestroyChildren(transform);
            _views.Clear();
            _columnHints.Clear();
            _highlightColumn = -1;
            _columns = columns;
            _rows = rows;

            // Под полем нужно место ещё примерно на 1.5 клетки для пушки.
            _cell = Mathf.Floor(Mathf.Min(
                (area.x - Padding * 2f) / columns,
                (area.y - Padding * 2f) / (rows + 1.6f)));

            var boardSize = new Vector2(columns * _cell + Padding * 2f, rows * _cell + Padding * 2f);
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = area;

            var boardOffsetY = _cell * 0.8f;
            var bg = UiFactory.Panel("Background", rt, Palette.Board);
            bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, boardOffsetY), boardSize);

            var cellsRoot = UiFactory.Rect("Cells", rt);
            cellsRoot.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, boardOffsetY), Vector2.zero);
            for (var c = 0; c < columns; c++)
            for (var r = 0; r < rows; r++)
            {
                var cell = UiFactory.Image($"Cell_{c}_{r}", cellsRoot, Palette.Cell);
                cell.rectTransform.Place(new Vector2(0.5f, 0.5f), CellPosition(c, r), Vector2.one * (_cell - Gap));
            }

            for (var c = 0; c < columns; c++)
            {
                var hint = UiFactory.Image($"ColumnHint_{c}", cellsRoot, new Color(1f, 1f, 1f, 0f));
                hint.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(CellPosition(c, 0).x, 0f),
                    new Vector2(_cell - Gap * 0.5f, rows * _cell));
                _columnHints.Add(hint);
            }

            _blocksRoot = UiFactory.Rect("Blocks", rt);
            _blocksRoot.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, boardOffsetY), Vector2.zero);

            _shooterY = -(rows * 0.5f + 1.0f) * _cell;

            var launcher = UiFactory.Panel("Launcher", _blocksRoot, new Color(0.08f, 0.03f, 0.25f, 0.45f));
            launcher.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, _shooterY),
                new Vector2(columns * _cell, _cell * 0.9f));

            _hint = UiFactory.Text("Hint", _blocksRoot, "", Mathf.RoundToInt(Mathf.Clamp(_cell * 0.3f, 28f, 48f)),
                Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            _hint.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, _shooterY),
                new Vector2(columns * _cell, _cell * 0.9f));
            _hint.gameObject.SetActive(false);

            // Одна прозрачная зона ввода на всё поле + зону пушки; клетку вычисляем по точке нажатия.
            var top = rows * 0.5f * _cell + Padding;
            var bottom = _shooterY - _cell * 0.6f;
            var inputImg = UiFactory.Image("Input", _blocksRoot, new Color(0f, 0f, 0f, 0f), false);
            inputImg.raycastTarget = true;
            inputImg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, (top + bottom) * 0.5f),
                new Vector2(columns * _cell, top - bottom));
            _input = inputImg.gameObject.AddComponent<BoardInput>();
            _input.Clicked = OnInputClicked;
        }

        private void OnInputClicked(Vector2 localInBlocks)
        {
            var col = Mathf.FloorToInt(localInBlocks.x / _cell + _columns * 0.5f);
            if (col < 0 || col >= _columns) return;
            var fromTop = _rows * 0.5f * _cell - localInBlocks.y;
            var row = fromTop >= 0f && fromTop < _rows * _cell ? Mathf.FloorToInt(fromTop / _cell) : -1;
            CellClicked?.Invoke(col, row);
        }

        /// <summary>Подсказка в зоне пушки (например, «Выбери строку»); null — показать следующий кубик.</summary>
        public void SetHint(string text)
        {
            var on = !string.IsNullOrEmpty(text);
            _hint.text = text ?? "";
            _hint.gameObject.SetActive(on);
            if (_nextPreview != null) _nextPreview.gameObject.SetActive(!on);
        }

        /// <summary>Расставляет кубики по текущему состоянию поля (после перестройки под новый экран).</summary>
        public void Restore(GridModel grid, Block next)
        {
            for (var c = 0; c < grid.Columns; c++)
            {
                for (var r = 0; r < grid.Rows; r++)
                {
                    var b = grid[c, r];
                    if (b == null) continue;
                    var view = BlockView.Create(_blocksRoot, b, _cell - Gap);
                    view.Rect.anchoredPosition = CellPosition(c, r);
                    _views[b.Id] = view;
                }
                SetColumnBlocked(c, grid.IsColumnFull(c));
            }
            SetNext(next);
        }

        public Vector2 CellPosition(int col, int row) => new Vector2(
            (col - (_columns - 1) * 0.5f) * _cell,
            ((_rows - 1) * 0.5f - row) * _cell);

        public void SetInteractable(bool value)
        {
            if (_input != null) _input.Interactable = value;
        }

        /// <summary>Пульсирующая подсветка столбца (обучение); -1 — выключить.</summary>
        public void SetColumnHighlight(int col)
        {
            if (_highlightColumn >= 0 && _highlightColumn < _columnHints.Count)
                _columnHints[_highlightColumn].color = new Color(1f, 1f, 1f, 0f);
            _highlightColumn = col;
        }

        private void Update()
        {
            if (_highlightColumn < 0 || _highlightColumn >= _columnHints.Count) return;
            var a = 0.18f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f);
            var c = Palette.Accent;
            _columnHints[_highlightColumn].color = new Color(c.r, c.g, c.b, a);
        }

        public void SetColumnBlocked(int col, bool blocked) =>
            _columnHints[col].color = blocked ? new Color(0.9f, 0.2f, 0.2f, 0.12f) : new Color(1f, 1f, 1f, 0f);

        public void SetNext(Block block)
        {
            if (_nextPreview != null) Destroy(_nextPreview.gameObject);
            if (block == null) return;
            _nextPreview = BlockView.Create(_blocksRoot, block, _cell - Gap);
            _nextPreview.Rect.anchoredPosition = new Vector2(0f, _shooterY);
            if (_hint != null && _hint.gameObject.activeSelf) _nextPreview.gameObject.SetActive(false);
            StartCoroutine(Tween.Scale(_nextPreview.transform, 0.3f, 1f, 0.18f, Tween.EaseOutBack));
        }

        public IEnumerator AnimateShot(Block block, CellPos landed)
        {
            BlockView view;
            if (_nextPreview != null && _nextPreview.Block == block)
            {
                view = _nextPreview;
                _nextPreview = null;
            }
            else
            {
                view = BlockView.Create(_blocksRoot, block, _cell - Gap);
            }

            _views[block.Id] = view;
            var target = CellPosition(landed.Col, landed.Row);
            view.Rect.anchoredPosition = new Vector2(target.x, _shooterY);
            view.transform.localScale = Vector3.one;
            var distance = _shooterY - target.y;
            yield return Tween.Move(view.Rect, target, Mathf.Clamp(Mathf.Abs(distance) / (_cell * 22f), 0.08f, 0.25f),
                Tween.EaseInCubic);
            // Приземление: сплющивается о потолок и упруго возвращается.
            yield return Tween.Run(0.22f, k =>
            {
                if (!view) return;
                var e = Tween.EaseOutBack(k);
                view.transform.localScale = new Vector3(Mathf.LerpUnclamped(1.18f, 1f, e), Mathf.LerpUnclamped(0.8f, 1f, e), 1f);
            }, x => x);
        }

        public IEnumerator AnimateHighlight(IEnumerable<Block> blocks)
        {
            var list = new List<BlockView>();
            foreach (var b in blocks)
                if (_views.TryGetValue(b.Id, out var v))
                {
                    v.SetHighlight(true);
                    list.Add(v);
                }

            yield return Tween.Run(0.3f, k =>
            {
                var s = 1f + Mathf.Sin(k * Mathf.PI) * 0.12f;
                foreach (var v in list) if (v) v.transform.localScale = Vector3.one * s;
            }, x => x);
        }

        public IEnumerator AnimateRemove(IEnumerable<Block> blocks)
        {
            var list = new List<BlockView>();
            foreach (var b in blocks)
                if (_views.TryGetValue(b.Id, out var v))
                {
                    list.Add(v);
                    _views.Remove(b.Id);
                }

            foreach (var v in list) Fx.Burst(_blocksRoot, v.Rect.anchoredPosition, v.TileColor, _cell / 110f);
            yield return Tween.Run(0.2f, k =>
            {
                foreach (var v in list)
                    if (v) v.transform.localScale = Vector3.one * (k < 0.3f ? Mathf.Lerp(1f, 1.2f, k / 0.3f) : Mathf.Lerp(1.2f, 0f, (k - 0.3f) / 0.7f));
            }, x => x);

            foreach (var v in list) if (v) Destroy(v.gameObject);
        }

        /// <summary>Всплывающий текст над центром группы плиток (например, «+30»). Вызывать до удаления плиток.</summary>
        public void ShowFloatingText(IEnumerable<Block> blocks, string text, Color color, float sizeInCells = 0.45f)
        {
            var sum = Vector2.zero;
            var n = 0;
            foreach (var b in blocks)
                if (_views.TryGetValue(b.Id, out var v))
                {
                    sum += v.Rect.anchoredPosition;
                    n++;
                }
            if (n == 0) return;
            Fx.FloatingText(_blocksRoot, sum / n, text, color, Mathf.RoundToInt(_cell * sizeInCells), _cell * 1.1f);
        }

        /// <summary>Крупная надпись по центру поля (комбо).</summary>
        public void ShowCenterText(string text, Color color)
        {
            Fx.FloatingText(_blocksRoot, new Vector2(0f, _cell * 0.5f), text, color, Mathf.RoundToInt(_cell * 0.7f),
                _cell * 1.4f, 1.1f);
        }

        // ---------- Анимации бустеров ----------

        /// <summary>Молоток: появляется над плиткой, замахивается и бьёт; плитка разлетается, поле вздрагивает.</summary>
        public IEnumerator AnimateHammer(CellPos target, List<Block> removed, Action onImpact)
        {
            var cellPos = CellPosition(target.Col, target.Row);
            var size = _cell * 1.3f;
            // Пивот у конца рукояти; бойок смотрит из пивота под углом 45° + поворот.
            var hammer = UiFactory.Image("Hammer", _blocksRoot, new Color(0.92f, 0.9f, 0.86f), false);
            hammer.sprite = Icons.Hammer;
            var rt = hammer.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.15f, 0.15f);
            rt.sizeDelta = Vector2.one * size;
            // Рукоять справа снизу от плитки, чтобы в конце удара (поворот 90°) бойок пришёлся точно в плитку.
            var reach = size * 0.76f;
            rt.anchoredPosition = cellPos + new Vector2(0.7071f, -0.7071f) * reach;
            AddShadow(hammer);

            yield return Tween.Run(0.12f, k =>
            {
                rt.localScale = Vector3.one * k;
                rt.localEulerAngles = new Vector3(0f, 0f, 20f);
            }, Tween.EaseOutBack);
            yield return Tween.Run(0.14f, k => rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(20f, -10f, k)));
            yield return Tween.Run(0.09f, k => rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-10f, 90f, k)),
                Tween.EaseInCubic);

            onImpact?.Invoke();
            StartCoroutine(Shake(_blocksRoot, _cell * 0.06f, 0.18f));
            foreach (var b in removed) StartCoroutine(Pop(b, true));
            yield return Tween.Run(0.08f, k => rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(90f, 75f, k)));
            yield return Tween.Run(0.18f, k => hammer.color = new Color(0.92f, 0.9f, 0.86f, 1f - k));
            Destroy(hammer.gameObject);
            yield return new WaitForSeconds(0.05f);
        }

        /// <summary>Стрела: пролетает строку слева направо, плитки лопаются по мере пролёта.</summary>
        public IEnumerator AnimateArrow(int row, List<Block> removed)
        {
            var y = CellPosition(0, row).y;
            var size = _cell * 1.1f;
            var arrow = UiFactory.Image("Arrow", _blocksRoot, Palette.Accent, false);
            arrow.sprite = Icons.Arrow;
            var rt = arrow.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.one * size;
            AddShadow(arrow);

            var fromX = -(_columns * 0.5f + 1f) * _cell;
            var toX = (_columns * 0.5f + 1f) * _cell;
            var pending = new List<Block>(removed);
            yield return Tween.Run(0.45f, k =>
            {
                var x = Mathf.Lerp(fromX, toX, k);
                rt.anchoredPosition = new Vector2(x, y + Mathf.Sin(k * Mathf.PI * 3f) * _cell * 0.03f);
                // Остриё — правый край стрелы.
                var tip = x + size * 0.45f;
                for (var i = pending.Count - 1; i >= 0; i--)
                {
                    if (!_views.TryGetValue(pending[i].Id, out var v) || v.Rect.anchoredPosition.x > tip) continue;
                    StartCoroutine(Pop(pending[i], false));
                    pending.RemoveAt(i);
                }
            }, x => x);
            foreach (var b in pending) StartCoroutine(Pop(b, false));
            Destroy(arrow.gameObject);
            yield return new WaitForSeconds(0.15f);
        }

        /// <summary>Пушка: появляется под столбцом, стреляет с отдачей; ядро летит вверх и выбивает плитки.</summary>
        public IEnumerator AnimateCannon(int col, List<Block> removed, Action onFire)
        {
            var x = CellPosition(col, 0).x;
            var cannon = UiFactory.Image("Cannon", _blocksRoot, new Color(0.75f, 0.78f, 0.86f), false);
            cannon.sprite = Icons.Cannon;
            var crt = cannon.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = Vector2.one * _cell * 1.1f;
            var basePos = new Vector2(x, _shooterY);
            crt.anchoredPosition = basePos;
            AddShadow(cannon);
            if (_nextPreview != null) _nextPreview.gameObject.SetActive(false);

            yield return Tween.Scale(crt, 0f, 1f, 0.15f, Tween.EaseOutBack);
            yield return new WaitForSeconds(0.08f);

            // Выстрел: вспышка у дула, отдача вниз.
            onFire?.Invoke();
            var muzzle = basePos + new Vector2(0f, _cell * 0.5f);
            var flash = UiFactory.Image("Flash", _blocksRoot, new Color(1f, 0.85f, 0.4f, 0.9f), false);
            flash.sprite = Icons.Ball;
            flash.rectTransform.anchorMin = flash.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            flash.rectTransform.anchoredPosition = muzzle;
            flash.rectTransform.sizeDelta = Vector2.one * _cell * 0.7f;
            StartCoroutine(FadeOut(flash, 0.2f, 1.6f));
            StartCoroutine(Tween.Run(0.25f, k =>
                crt.anchoredPosition = basePos - new Vector2(0f, _cell * 0.2f * Mathf.Sin(k * Mathf.PI))));
            StartCoroutine(Shake(_blocksRoot, _cell * 0.05f, 0.2f));

            var ball = UiFactory.Image("Ball", _blocksRoot, new Color(0.18f, 0.18f, 0.22f), false);
            ball.sprite = Icons.Ball;
            var brt = ball.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = Vector2.one * _cell * 0.42f;
            AddShadow(ball);

            var fromY = muzzle.y;
            var toY = (_rows * 0.5f + 0.8f) * _cell;
            var pending = new List<Block>(removed);
            yield return Tween.Run(0.4f, k =>
            {
                var y = Mathf.Lerp(fromY, toY, k);
                brt.anchoredPosition = new Vector2(x, y);
                for (var i = pending.Count - 1; i >= 0; i--)
                {
                    if (!_views.TryGetValue(pending[i].Id, out var v) || v.Rect.anchoredPosition.y > y) continue;
                    StartCoroutine(Pop(pending[i], true));
                    pending.RemoveAt(i);
                }
            }, Tween.EaseInCubic);
            foreach (var b in pending) StartCoroutine(Pop(b, true));
            StartCoroutine(FadeOut(ball, 0.15f, 1.5f));
            yield return Tween.Scale(crt, 1f, 0f, 0.15f, Tween.EaseInCubic);
            Destroy(cannon.gameObject);
            if (_nextPreview != null && !(_hint != null && _hint.gameObject.activeSelf))
                _nextPreview.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.1f);
        }

        /// <summary>Плитка «лопается»: вспышка, рост и исчезновение; при burst — ещё и встряска.</summary>
        private IEnumerator Pop(Block block, bool burst)
        {
            if (!_views.TryGetValue(block.Id, out var view)) yield break;
            _views.Remove(block.Id);
            view.SetHighlight(true);
            Fx.Burst(_blocksRoot, view.Rect.anchoredPosition, view.TileColor, _cell / 100f, 12);
            if (burst) yield return Shake(view.Rect, _cell * 0.08f, 0.08f);
            yield return Tween.Run(0.16f, k =>
            {
                if (!view) return;
                var s = k < 0.4f ? Mathf.Lerp(1f, 1.3f, k / 0.4f) : Mathf.Lerp(1.3f, 0f, (k - 0.4f) / 0.6f);
                view.transform.localScale = Vector3.one * s;
            }, x => x);
            if (view) Destroy(view.gameObject);
        }

        private static IEnumerator Shake(RectTransform rt, float amplitude, float duration)
        {
            var origin = rt.anchoredPosition;
            for (var t = 0f; t < duration; t += Time.deltaTime)
            {
                if (!rt) yield break;
                var damp = 1f - t / duration;
                rt.anchoredPosition = origin + UnityEngine.Random.insideUnitCircle * amplitude * damp;
                yield return null;
            }
            if (rt) rt.anchoredPosition = origin;
        }

        private static IEnumerator FadeOut(Image img, float duration, float grow)
        {
            var c = img.color;
            var rt = img.rectTransform;
            var size = rt.sizeDelta;
            yield return Tween.Run(duration, k =>
            {
                if (!img) return;
                img.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
                rt.sizeDelta = size * Mathf.Lerp(1f, grow, k);
            }, x => x);
            if (img) Destroy(img.gameObject);
        }

        private static void AddShadow(Image img)
        {
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            shadow.effectDistance = new Vector2(4f, -6f);
        }

        public IEnumerator AnimateMoves(List<BlockMove> moves)
        {
            if (moves.Count == 0) yield break;
            const float duration = 0.15f;
            foreach (var m in moves)
                if (_views.TryGetValue(m.Block.Id, out var v))
                    StartCoroutine(Tween.Move(v.Rect, CellPosition(m.To.Col, m.To.Row), duration));
            yield return new WaitForSeconds(duration);
        }
    }

    /// <summary>Приёмник нажатий по полю: переводит точку экрана в координаты слоя кубиков.</summary>
    public sealed class BoardInput : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Clicked;
        public bool Interactable = true;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Interactable) return;
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position,
                    eventData.pressEventCamera, out var local)) return;
            // Пивот в центре; переводим в координаты родителя (слоя кубиков).
            Clicked?.Invoke(local + rt.anchoredPosition);
        }
    }
}
