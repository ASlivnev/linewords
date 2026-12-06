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
            var bg = UiFactory.Image("Background", rt, Palette.Board);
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

            var launcher = UiFactory.Image("Launcher", _blocksRoot, new Color(1f, 1f, 1f, 0.08f));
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
            yield return Tween.Scale(view.transform, 1.12f, 1f, 0.1f);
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

            yield return Tween.Run(0.2f, k =>
            {
                foreach (var v in list) if (v) v.transform.localScale = Vector3.one * (1f - k);
            }, Tween.EaseInCubic);

            foreach (var v in list) if (v) Destroy(v.gameObject);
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
