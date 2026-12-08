using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Tests;

// The object-world built states (stateful-chain.md, third round): the hook empties the grid at a present, places copies of real
// objects around a mover (a chain of props, a stack of two or more on one, a stack lifted, a rider, a ring, a diagonal wall's face, a start in solid, the map's
// edge), runs world_move_ on them with the push code, and puts everything back, the journal's memory included. Here each such state runs per call as a real
// outermost move would, compared field by field, world around it included; then the journal and the C#'s world are rolled back to where the hook put them.
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordWorldBegin = 15, RecordWorldEnd = 16;

    private static string ArrangementName(int kind) => kind switch
    {
        1 => "a chain of props", 2 => "a stack of two or more on one", 3 => "a stack lifted or lowered", 4 => "a rider in the way", 5 => "a ring of props",
        6 => "a diagonal wall's face", 7 => "a start in solid", 8 => "beyond the map's edge", 9 => "a head in the ceiling (the special move)", 10 => "a start in a turning model", 11 => "a turning model's ladder", 12 => "a ship", _ => "kind " + kind,
    };

    /// <summary>The journal's undo for one object-world state: what each record changed, put back at <see cref="Rollback"/>, as the hook puts its own memory back.</summary>
    private sealed partial class Journal
    {
        private List<Action>? _undo;
        private (Dictionary<uint, byte[]?> Objects, HashSet<(int X, int Z)> Cells, HashSet<(int X, int Z)> New, uint[] Party, byte[]?[] Members, long Writes) _marked;

        public void Mark()
        {
            _undo = [];
            _marked = (new(ChangedObjects), [.. ChangedCells], [.. NewCells], (uint[])Party.Clone(), (byte[]?[])Members.Clone(), _writes);
        }

        private void BeforeCell((int X, int Z) cell)
        {
            if (_undo is null)
            {
                return;
            }
            var had = Cells.TryGetValue(cell, out var list);
            var hadWritten = CellWritten.TryGetValue(cell, out var written);
            _undo.Add(() =>
            {
                if (had) { Cells[cell] = list!; } else { Cells.Remove(cell); }
                if (hadWritten) { CellWritten[cell] = written; } else { CellWritten.Remove(cell); }
            });
        }

        private void BeforeObject(uint address)
        {
            if (_undo is null)
            {
                return;
            }
            var had = Objects.TryGetValue(address, out var record);
            _undo.Add(() =>
            {
                if (had) { Objects[address] = record!; } else { Objects.Remove(address); }
            });
        }

        public void Rollback()
        {
            for (var i = (_undo?.Count ?? 0) - 1; i >= 0; i--)
            {
                _undo![i]();
            }
            _undo = null;
            ChangedObjects.Clear();
            foreach (var (a, was) in _marked.Objects)
            {
                ChangedObjects[a] = was;
            }
            ChangedCells.Clear();
            ChangedCells.UnionWith(_marked.Cells);
            NewCells.Clear();
            NewCells.UnionWith(_marked.New);
            Array.Copy(_marked.Party, Party, Party.Length);
            Array.Copy(_marked.Members, Members, Members.Length);
            _writes = _marked.Writes;
        }
    }

    private sealed partial class Replay
    {
        private int _arrangement;

        /// <summary>
        /// One object-world state. Per call: the move runs as a real outermost one (push code included, the world around it compared after). Free-running: passed
        /// over, as the hook ran it outside the game's own frames. Either way the journal, and per call the C#'s grid and slot tables, are put back after it.
        /// </summary>
        private void WorldState()
        {
            _in.U8();
            var kind = _in.U8();
            _journal.Mark();
            var saved = _free ? null : SaveWorld();
            if (saved is not null)
            {
                // the hook emptied the whole grid; the journal gives back only the cells around the move, so the rest is emptied here as there
                _grid.Clear();
            }
            try
            {
                if (_free)
                {
                    while (_in.Peek != RecordWorldEnd)
                    {
                        _in.SkipRecord();
                    }
                }
                else if (_in.Peek == RecordEnter)
                {
                    _arrangement = kind;
                    OneCall();
                }
            }
            finally
            {
                _arrangement = 0;
            }
            if (_in.Peek != RecordWorldEnd)
            {
                throw new InvalidDataException("an object-world state does not end at " + _in.At);
            }
            _in.U8();
            _journal.Rollback();
            if (saved is not null)
            {
                RestoreWorld(saved);
            }
        }

        private sealed record WorldSave(uint[][] Table, WorldObject?[] Heads, Dictionary<int, WorldObject> Creatures, Dictionary<int, WorldObject> Terrain, HashSet<uint> Known);

        private WorldSave SaveWorld()
        {
            var heads = new WorldObject?[ObjectGrid.Size * ObjectGrid.Size];
            for (var x = 0; x < ObjectGrid.Size; x++)
            {
                for (var z = 0; z < ObjectGrid.Size; z++)
                {
                    heads[x * ObjectGrid.Size + z] = _grid.Head(x, z);
                }
            }
            return new WorldSave(TableCopy(), heads, new(_world.CreatureObjects), new(_world.TerrainObjects), [.. _own.Keys]);
        }

        private void RestoreWorld(WorldSave s)
        {
            for (var x = 0; x < ObjectGrid.Size; x++)
            {
                for (var z = 0; z < ObjectGrid.Size; z++)
                {
                    _grid.SetHead(x, z, s.Heads[x * ObjectGrid.Size + z]);
                }
            }
            _world.CreatureObjects.Clear();
            foreach (var (slot, o) in s.Creatures)
            {
                _world.CreatureObjects[slot] = o;
            }
            _world.TerrainObjects.Clear();
            foreach (var (slot, o) in s.Terrain)
            {
                _world.TerrainObjects[slot] = o;
            }
            TableBack(s.Table);
            // the copies' objects go too: a later built state looks for objects of its own tag among all the C#'s objects (WithBuiltCreature)
            foreach (var address in _own.Keys.Where(a => !s.Known.Contains(a)).ToList())
            {
                _addressOf.Remove(_own[address]);
                _own.Remove(address);
            }
        }
    }
}
