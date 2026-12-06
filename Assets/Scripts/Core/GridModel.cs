using System;
using System.Collections.Generic;

namespace WordsBlocks.Core
{
    public readonly struct CellPos : IEquatable<CellPos>
    {
        public readonly int Col;
        public readonly int Row;

        public CellPos(int col, int row)
        {
            Col = col;
            Row = row;
        }

        public bool Equals(CellPos other) => Col == other.Col && Row == other.Row;
        public override bool Equals(object obj) => obj is CellPos other && Equals(other);
        public override int GetHashCode() => Col * 397 ^ Row;
        public override string ToString() => $"({Col},{Row})";
    }

    public readonly struct BlockMove
    {
        public readonly Block Block;
        public readonly CellPos From;
        public readonly CellPos To;

        public BlockMove(Block block, CellPos from, CellPos to)
        {
            Block = block;
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// Поле Columns x Rows. Строка 0 — верхняя. Кубики выстреливаются снизу
    /// и «прилипают» к потолку, поэтому столбец всегда заполнен сверху без дыр.
    /// </summary>
    public sealed class GridModel
    {
        private readonly Block[,] _cells;

        public int Columns { get; }
        public int Rows { get; }

        public GridModel(int columns, int rows)
        {
            if (columns <= 0 || rows <= 0) throw new ArgumentOutOfRangeException();
            Columns = columns;
            Rows = rows;
            _cells = new Block[columns, rows];
        }

        public Block this[int col, int row]
        {
            get => _cells[col, row];
            set => _cells[col, row] = value;
        }

        public Block this[CellPos p]
        {
            get => _cells[p.Col, p.Row];
            set => _cells[p.Col, p.Row] = value;
        }

        public bool IsColumnFull(int col) => _cells[col, Rows - 1] != null;

        public bool IsFull
        {
            get
            {
                for (var c = 0; c < Columns; c++)
                    if (!IsColumnFull(c)) return false;
                return true;
            }
        }

        /// <summary>Строка, в которую встанет выстреленный кубик, или -1 если столбец заполнен.</summary>
        public int LandingRow(int col)
        {
            for (var r = 0; r < Rows; r++)
                if (_cells[col, r] == null) return r;
            return -1;
        }

        public int Place(int col, Block block)
        {
            var row = LandingRow(col);
            if (row < 0) throw new InvalidOperationException($"Column {col} is full");
            _cells[col, row] = block;
            return row;
        }

        public void Remove(IEnumerable<CellPos> cells)
        {
            foreach (var p in cells) _cells[p.Col, p.Row] = null;
        }

        /// <summary>Сдвигает кубики к потолку, убирая пустоты. Возвращает перемещения.</summary>
        public List<BlockMove> ApplyGravity()
        {
            var moves = new List<BlockMove>();
            for (var c = 0; c < Columns; c++)
            {
                var write = 0;
                for (var r = 0; r < Rows; r++)
                {
                    var b = _cells[c, r];
                    if (b == null) continue;
                    if (r != write)
                    {
                        _cells[c, write] = b;
                        _cells[c, r] = null;
                        moves.Add(new BlockMove(b, new CellPos(c, r), new CellPos(c, write)));
                    }
                    write++;
                }
            }
            return moves;
        }

        public void Clear() => Array.Clear(_cells, 0, _cells.Length);
    }
}
