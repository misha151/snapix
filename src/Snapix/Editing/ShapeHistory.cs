namespace Snapix.Editing;

/// <summary>Список пометок с отменой и повтором.</summary>
internal sealed class ShapeHistory
{
    private readonly List<IShape> _items = [];
    private readonly Stack<IShape> _redo = new();

    public IReadOnlyList<IShape> Items => _items;
    public bool CanUndo => _items.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Add(IShape shape)
    {
        _items.Add(shape);
        _redo.Clear();
    }

    public void Undo()
    {
        if (!CanUndo) return;
        _redo.Push(_items[^1]);
        _items.RemoveAt(_items.Count - 1);
    }

    public void Redo()
    {
        if (CanRedo) _items.Add(_redo.Pop());
    }

    public int CountOf<T>() where T : IShape => _items.Count(s => s is T);
}
