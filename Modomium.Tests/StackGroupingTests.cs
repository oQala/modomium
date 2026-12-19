using System;
using Modomium.Features.ChestFill;

namespace Modomium.Tests
{
    /// <summary>
    /// <see cref="StackGrouping"/> grids: one string per row (y growing downwards), one letter per cell: <c>.</c> free,
    /// <c>S</c> the item being added, <c>x</c> excluded (hotbar, HotbarSlots slots), any other letter another item
    /// (<c>o</c>, <c>a</c>, <c>b</c>…: same letter = same item).
    /// </summary>
    internal static class StackGroupingTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunRows();
            RunFallback();
            RunColumns();
            Console.WriteLine(s_failures == 0 ? "StackGrouping: all tests pass" : $"StackGrouping: failures: {s_failures}");
            return s_failures;
        }

        /// <summary>Rows mode: choosing and extending the run.</summary>
        private static void RunRows()
        {
            // Extended to the right of the longest horizontal run.
            Check("horizontal, extended right", true, 3, 1,
                "........",
                "SSS.....",
                "........",
                "........");
            // End taken: just before the start.
            Check("horizontal, extended left", true, 0, 1,
                "........",
                ".SSSo...",
                "........",
                "........");
            // No horizontal run ≥ 2 (horizontal pairs of other items): vertical, extended below.
            Check("vertical, extended below", true, 4, 3,
                "ooooS.S.",
                "....S...",
                "....S...",
                "........");
            // Scattered single copies: the one with a free neighbor, extended right.
            Check("singles, the one with a free neighbor", true, 6, 2,
                "So......",
                "o.......",
                ".....S..",
                "........");
            // The longest wins over reading order.
            Check("longest before first", true, 3, 2,
                "SS......",
                "........",
                "SSS.....",
                "........");
            // Player inventory: row 0 excluded (even a run there is ignored), HotbarSlots cell (5,1) excluded.
            Check("player, exclusions", true, 2, 1,
                "xxxxxxxx",
                "...SSx..",
                "........",
                "........");
            // No copy: no grouping.
            Check("no copy", true, -1, -1,
                "oo......",
                "........",
                "........",
                "........");
            // No free cell left outside exclusions: no grouping.
            Check("full", true, -1, -1,
                "xxxxxxxx",
                "SSoooooo",
                "oooooooo",
                "oooooooo");
        }

        /// <summary>Run blocked at both ends: row below, then above, independently of topFirst.</summary>
        private static void RunFallback()
        {
            // Both ends taken: the row just below, under the run.
            Check("horizontal blocked, row below", true, 1, 2,
                "........",
                "oSSo....",
                "........",
                "........");
            // Same grid, vanilla bottom-first order (ChestFill disabled): same result.
            Check("horizontal blocked, row below (vanilla)", false, 1, 2,
                "........",
                "oSSo....",
                "........",
                "........");
            // Full row: first free cell of the row below under the run, not the leftmost one.
            Check("full row, under the run", true, 2, 2,
                "........",
                "ooSSSooo",
                "o.......",
                "........");
            // Row below full too: row above.
            Check("full row, below full, above", true, 2, 0,
                "........",
                "ooSSSooo",
                "oooooooo",
                "........");
            // A single row: the run's own row as a last resort.
            Check("horizontal blocked, same row last", true, 4, 0,
                "oSSo....");
            // Vertical run blocked (rows mode): column to the right, the facing cell being taken.
            Check("vertical blocked, column to the right", true, 2, 4,
                "oooooooo",
                "oSo.....",
                "oSo.....",
                "ooo.....",
                "........");
        }

        /// <summary>Columns mode (more vertical than horizontal pairs over the whole chest).</summary>
        private static void RunColumns()
        {
            // Vertical run preferred to horizontal, extended below.
            Check("columns, vertical run preferred", true, 0, 3,
                "SSa.....",
                "S.a.....",
                "S.a.....",
                "..a.....");
            // Single copy treated as vertical: below.
            Check("columns, single below", true, 1, 1,
                "aS......",
                "a.......",
                "a.......",
                "........");
            // Mode detected by the other items only (the item being added has a single stack).
            Check("columns detected by the other items", true, 2, 1,
                "a.S.....",
                "a.......",
                "a.......",
                "........");
            // Single copy blocked above and below: column to the right, facing it.
            Check("columns, single blocked, column to the right", true, 3, 1,
                "a.o.....",
                "a.S.....",
                "a.o.....",
                "........");
            // Equal pairs: rows mode, single extended right.
            Check("equal pairs, rows", true, 3, 1,
                "aa......",
                "b.S.....",
                "b.......",
                "........");
        }

        private static void Check(string name, bool topFirst, int x, int y, params string[] rows)
        {
            var cell = StackGrouping.Choose(Parse(rows), topFirst, out string trace);
            bool ok = cell.X == x && cell.Y == y;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}: {trace}{(ok ? "" : $" (expected ({x},{y}))")}");
            if (!ok)
                s_failures++;
        }

        private static int[,] Parse(string[] rows)
        {
            var grid = new int[rows[0].Length, rows.Length];
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    grid[x, y] = rows[y][x] switch
                    {
                        '.' => StackGrouping.Free,
                        'S' => StackGrouping.Self,
                        'x' => StackGrouping.Excluded,
                        char c => StackGrouping.Self + 1 + c,
                    };
            return grid;
        }
    }
}
