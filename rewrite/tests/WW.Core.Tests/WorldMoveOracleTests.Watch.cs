namespace WW.Core.Tests;

/// <summary>
/// A debugging aid: WW_WATCH_CELL=x,z logs every change of that grid cell's list, the C#'s and the journal's, with the record that came before it,
/// to watch.txt next to the corpus. Off unless the variable is set.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay
    {
        private (int X, int Z)? _watchCell = Environment.GetEnvironmentVariable("WW_WATCH_CELL") is { Length: > 0 } w ? (int.Parse(w.Split(',')[0]), int.Parse(w.Split(',')[1])) : null;
        private string _watchMine = "", _watchTheirs = "";
        public List<string> WatchLog { get; } = [];

        private string MineList((int X, int Z) cell)
        {
            var list = new List<string>();
            for (var o = _grid.Head(cell.X, cell.Z); o is not null && list.Count < 40; o = o.GridNext)
            {
                list.Add(_addressOf.GetValueOrDefault(o).ToString("X"));
            }
            return string.Join(",", list);
        }

        /// <summary>Logs the watched cell when either side changed since the last look.</summary>
        private void Watch(string where)
        {
            if (_watchCell is not { } cell || WatchLog.Count > 400000)
            {
                return;
            }
            var mine = MineList(cell);
            var theirs = string.Join(",", (_journal.Cells.GetValueOrDefault(cell) ?? []).Select(a => a.ToString("X")));
            if (mine == _watchMine && theirs == _watchTheirs)
            {
                return;
            }
            WatchLog.Add($"frame {CurrentFrame} at {_in.At} {where}: mine [{mine}] theirs [{theirs}] written {_journal.CellWritten.GetValueOrDefault(cell)}");
            (_watchMine, _watchTheirs) = (mine, theirs);
        }
    }
}
