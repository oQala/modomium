using System.Collections.Generic;

namespace Modomium.Features.ChestFill
{
    /// <summary>Grid cell (x column, y row); -1,-1 = none.</summary>
    internal readonly struct GridCell
    {
        public readonly int X;
        public readonly int Y;
        public GridCell(int x, int y) { X = x; Y = y; }
        public bool IsNone => X < 0;
        public static readonly GridCell None = new GridCell(-1, -1);
        public override string ToString() => $"({X},{Y})";
    }

    /// <summary>
    /// Choice of the slot of a new stack next to the existing stacks of the same item. Pure logic (no Unity/Valheim
    /// dependency), tested by <c>Modomium.Tests</c>. Grid indexed <c>[x, y]</c> of item ids: <see cref="Free"/>,
    /// <see cref="Excluded"/> (neither run nor candidate), <see cref="Self"/> = the item being added, any other integer =
    /// another item (same integer = same item). Rules:
    /// 0. storage orientation: pairs of adjacent cells holding the same item (all items, excluded ones aside); more
    ///    vertical pairs than horizontal → "columns" mode (main axis vertical), otherwise "rows" mode (main axis
    ///    horizontal);
    /// 1. the longest run (≥ 2 contiguous cells of the item) on the main axis, otherwise on the other axis, otherwise a
    ///    single copy (preferably with a free neighbor cell), treated as a run on the main axis; tie: first in reading
    ///    order (top left if <c>topFirst</c>, otherwise bottom left like vanilla);
    /// 2. extend the run: just after its end (right / below), otherwise just before its start (left / above);
    /// 3. otherwise fallback, independent of <c>topFirst</c>: the rows (horizontal run) or columns (vertical) parallel to
    ///    the run, nearest first, below before above (right before left) at equal distance, the run's own one last; in
    ///    each, the free cells facing the run, then the others, from left to right (top to bottom).
    /// </summary>
    internal static class StackGrouping
    {
        public const int Free = 0;
        public const int Excluded = -1;
        public const int Self = 1;

        private sealed class Run
        {
            public readonly List<GridCell> Cells = new List<GridCell>();
            public bool Horizontal;
            public GridCell First => Cells[0];
            public GridCell Last => Cells[Cells.Count - 1];
        }

        public static GridCell Choose(int[,] grid, bool topFirst, out string trace)
        {
            CountPairs(grid, out int rowPairs, out int columnPairs);
            bool rows = columnPairs <= rowPairs;
            string mode = $"{(rows ? "rows" : "columns")} mode (horizontal pairs: {rowPairs}, vertical: {columnPairs})";
            var run = BestRun(FindRuns(grid, rows), grid, topFirst)
                ?? BestRun(FindRuns(grid, !rows), grid, topFirst)
                ?? BestSingle(grid, rows, topFirst);
            if (run == null)
            {
                trace = $"{mode}, no copy";
                return GridCell.None;
            }
            string kind = run.Cells.Count == 1 ? "single" : run.Horizontal ? "horizontal" : "vertical";
            var cell = Extend(run, grid);
            string how = "extended";
            if (cell.IsNone)
            {
                cell = Fallback(run, grid);
                how = run.Horizontal ? "neighbor row" : "neighbor column";
            }
            trace = $"{mode}, {kind} run {run.First}-{run.Last} x{run.Cells.Count} → {cell} ({(cell.IsNone ? "no free cell" : how)})";
            return cell;
        }

        /// <summary>Pairs of adjacent cells (horizontally / vertically) holding the same item, all items together.</summary>
        private static void CountPairs(int[,] grid, out int horizontal, out int vertical)
        {
            int w = grid.GetLength(0), h = grid.GetLength(1);
            horizontal = vertical = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int id = grid[x, y];
                    if (id <= Free)
                        continue;
                    if (x + 1 < w && grid[x + 1, y] == id)
                        horizontal++;
                    if (y + 1 < h && grid[x, y + 1] == id)
                        vertical++;
                }
        }

        /// <summary>Cell number <paramref name="i"/> of row (if horizontal) or column number <paramref name="line"/>.</summary>
        private static GridCell At(bool horizontal, int i, int line) =>
            horizontal ? new GridCell(i, line) : new GridCell(line, i);

        /// <summary>Runs of ≥ 2 cells of the item being added, horizontal (per row) or vertical (per column).</summary>
        private static List<Run> FindRuns(int[,] grid, bool horizontal)
        {
            int w = grid.GetLength(0), h = grid.GetLength(1);
            var runs = new List<Run>();
            int lines = horizontal ? h : w, length = horizontal ? w : h;
            for (int line = 0; line < lines; line++)
            {
                Run current = null;
                for (int i = 0; i <= length; i++)
                {
                    var cell = At(horizontal, i, line);
                    if (i < length && grid[cell.X, cell.Y] == Self)
                    {
                        current ??= new Run { Horizontal = horizontal };
                        current.Cells.Add(cell);
                        continue;
                    }
                    if (current != null && current.Cells.Count >= 2)
                        runs.Add(current);
                    current = null;
                }
            }
            return runs;
        }

        /// <summary>The longest, on a tie the first in reading order.</summary>
        private static Run BestRun(List<Run> runs, int[,] grid, bool topFirst)
        {
            Run best = null;
            foreach (var run in runs)
                if (best == null || run.Cells.Count > best.Cells.Count
                    || (run.Cells.Count == best.Cells.Count && Rank(run, grid, topFirst) < Rank(best, grid, topFirst)))
                    best = run;
            return best;
        }

        /// <summary>Single copy: first those with a free neighbor cell, then reading order.</summary>
        private static Run BestSingle(int[,] grid, bool horizontal, bool topFirst)
        {
            int w = grid.GetLength(0), h = grid.GetLength(1);
            Run best = null;
            bool bestHasFree = false;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (grid[x, y] != Self)
                        continue;
                    var run = new Run { Horizontal = horizontal };
                    run.Cells.Add(new GridCell(x, y));
                    bool hasFree = HasFreeNeighbour(grid, x, y);
                    if (best == null || (hasFree && !bestHasFree)
                        || (hasFree == bestHasFree && Rank(run, grid, topFirst) < Rank(best, grid, topFirst)))
                    {
                        best = run;
                        bestHasFree = hasFree;
                    }
                }
            return best;
        }

        private static bool HasFreeNeighbour(int[,] grid, int x, int y) =>
            IsFree(grid, x + 1, y) || IsFree(grid, x - 1, y) || IsFree(grid, x, y + 1) || IsFree(grid, x, y - 1);

        private static bool IsFree(int[,] grid, int x, int y) =>
            x >= 0 && y >= 0 && x < grid.GetLength(0) && y < grid.GetLength(1) && grid[x, y] == Free;

        /// <summary>Position in reading order (rows from top to bottom if <paramref name="topFirst"/>, otherwise bottom to top).</summary>
        private static int Rank(GridCell cell, int[,] grid, bool topFirst)
        {
            int w = grid.GetLength(0), h = grid.GetLength(1);
            int row = topFirst ? cell.Y : h - 1 - cell.Y;
            return row * w + cell.X;
        }

        private static int Rank(Run run, int[,] grid, bool topFirst)
        {
            int best = int.MaxValue;
            foreach (var cell in run.Cells)
                best = System.Math.Min(best, Rank(cell, grid, topFirst));
            return best;
        }

        /// <summary>Cell just after the end of the run, otherwise just before its start; None if both are taken.</summary>
        private static GridCell Extend(Run run, int[,] grid)
        {
            int dx = run.Horizontal ? 1 : 0, dy = run.Horizontal ? 0 : 1;
            var after = new GridCell(run.Last.X + dx, run.Last.Y + dy);
            if (IsFree(grid, after.X, after.Y))
                return after;
            var before = new GridCell(run.First.X - dx, run.First.Y - dy);
            return IsFree(grid, before.X, before.Y) ? before : GridCell.None;
        }

        /// <summary>
        /// Rows (columns) parallel to the run, nearest first, below (right) before above (left) at equal distance, the
        /// run's own one last.
        /// </summary>
        private static GridCell Fallback(Run run, int[,] grid)
        {
            int lines = run.Horizontal ? grid.GetLength(1) : grid.GetLength(0);
            int own = run.Horizontal ? run.First.Y : run.First.X;
            for (int d = 1; d < lines; d++)
            {
                var cell = FirstFreeInLine(run, grid, own + d);
                if (cell.IsNone)
                    cell = FirstFreeInLine(run, grid, own - d);
                if (!cell.IsNone)
                    return cell;
            }
            return FirstFreeInLine(run, grid, own);
        }

        /// <summary>First free cell of the row (column): facing the run first, then the others, from left to right (top to bottom).</summary>
        private static GridCell FirstFreeInLine(Run run, int[,] grid, int line)
        {
            int lines = run.Horizontal ? grid.GetLength(1) : grid.GetLength(0);
            if (line < 0 || line >= lines)
                return GridCell.None;
            int length = run.Horizontal ? grid.GetLength(0) : grid.GetLength(1);
            int start = run.Horizontal ? run.First.X : run.First.Y, end = run.Horizontal ? run.Last.X : run.Last.Y;
            for (int i = start; i <= end; i++)
            {
                var cell = At(run.Horizontal, i, line);
                if (IsFree(grid, cell.X, cell.Y))
                    return cell;
            }
            for (int i = 0; i < length; i++)
            {
                var cell = At(run.Horizontal, i, line);
                if (IsFree(grid, cell.X, cell.Y))
                    return cell;
            }
            return GridCell.None;
        }
    }
}
