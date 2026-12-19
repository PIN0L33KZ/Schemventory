namespace Schemventory.Services;

internal sealed class MaterialHistoryService(Guid projectId)
{
    // Material History
    private const int MaterialHistoryLimit = 50;

    private readonly object _sync = new();
    private readonly List<HistoryEntry> _undoEntries = [];
    private readonly List<HistoryEntry> _redoEntries = [];

    internal Guid ProjectId { get; } = projectId;

    internal event EventHandler? Changed;

    internal bool CanUndo
    {
        get
        {
            lock(_sync)
                return _undoEntries.Count > 0;
        }
    }

    internal bool CanRedo
    {
        get
        {
            lock(_sync)
                return _redoEntries.Count > 0;
        }
    }

    internal void Record(MaterialSnapshot[] before, MaterialSnapshot[] after)
    {
        if(before.SequenceEqual(after))
            return;

        lock(_sync)
        {
            MaterialSnapshot[]? current = _undoEntries.Count > 0 ? _undoEntries[^1].After : _redoEntries.Count > 0 ? _redoEntries[^1].Before : null;

            if(current is not null)
            {
                if(current.SequenceEqual(before))
                {
                    before = current;
                }
                else
                {
                    _undoEntries.Clear();
                    _redoEntries.Clear();
                }
            }

            _redoEntries.Clear();
            _undoEntries.Add(new HistoryEntry(before, after));

            if(_undoEntries.Count > MaterialHistoryLimit)
                _undoEntries.RemoveAt(0);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal bool Undo(Action<MaterialSnapshot[], MaterialSnapshot[]> restore)
    {
        return Move(_undoEntries, _redoEntries, true, restore);
    }

    internal bool Redo(Action<MaterialSnapshot[], MaterialSnapshot[]> restore)
    {
        return Move(_redoEntries, _undoEntries, false, restore);
    }

    private bool Move(List<HistoryEntry> source, List<HistoryEntry> destination, bool undo, Action<MaterialSnapshot[], MaterialSnapshot[]> restore)
    {
        lock(_sync)
        {
            if(source.Count == 0)
                return false;

            HistoryEntry entry = source[^1];

            restore(undo ? entry.After : entry.Before, undo ? entry.Before : entry.After);

            source.RemoveAt(source.Count - 1);
            destination.Add(entry);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal readonly record struct MaterialSnapshot(string ItemId, long RequiredAmount, long CollectedAmount, ProjectMaterialState State, string? ReplacementItemId, int? SortOrder);

    private sealed record HistoryEntry(MaterialSnapshot[] Before, MaterialSnapshot[] After);
}