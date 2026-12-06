using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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
        private readonly List<Button> _columnButtons = new List<Button>();
        private readonly List<Image> _columnHints = new List<Image>();

        private RectTransform _blocksRoot;
        private BlockView _nextPreview;
        private int _columns;
        private int _rows;
        private float _cell;
        private float _shooterY;

        public event Action<int> ColumnClicked;

        public static BoardView Create(Transform parent) =>
            UiFactory.Rect("Board", parent).gameObject.AddComponent<BoardView>();

        /// <summary>Строит поле columns x rows, вписывая его в area (размер в единицах канваса).</summary>
        public void Build(int columns, int rows, Vector2 area)
        {
            UiFactory.DestroyChildren(transform);
            _views.Clear();
            _columnButtons.Clear();
            _columnHints.Clear();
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

            // Прозрачные кнопки на всю высоту столбца + зону пушки.
            var inputRoot = UiFactory.Rect("ColumnInput", _blocksRoot);
            inputRoot.Place(new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var top = rows * 0.5f * _cell + Padding;
            var bottom = _shooterY - _cell * 0.6f;
            for (var c = 0; c < columns; c++)
            {
                var column = c;
                var img = UiFactory.Image($"Column_{c}", inputRoot, new Color(0f, 0f, 0f, 0f), false);
                img.raycastTarget = true;
                img.rectTransform.Place(new Vector2(0.5f, 0.5f),
                    new Vector2(CellPosition(c, 0).x, (top + bottom) * 0.5f), new Vector2(_cell, top - bottom));
                var btn = img.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => ColumnClicked?.Invoke(column));
                _columnButtons.Add(btn);
            }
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
            foreach (var b in _columnButtons) b.interactable = value;
        }

        public void SetColumnBlocked(int col, bool blocked) =>
            _columnHints[col].color = blocked ? new Color(0.9f, 0.2f, 0.2f, 0.12f) : new Color(1f, 1f, 1f, 0f);

        public void SetNext(Block block)
        {
            if (_nextPreview != null) Destroy(_nextPreview.gameObject);
            if (block == null) return;
            _nextPreview = BlockView.Create(_blocksRoot, block, _cell - Gap);
            _nextPreview.Rect.anchoredPosition = new Vector2(0f, _shooterY);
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
}
