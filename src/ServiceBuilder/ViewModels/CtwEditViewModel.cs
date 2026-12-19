using System.Collections.ObjectModel;
using System.Windows.Input;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.ViewModels;

public sealed class CtwLineViewModel : ViewModelBase
{
    private string _role;
    private string _text;
    public CtwLineViewModel(string role, string text) { _role = role; _text = text; }
    public string Role { get => _role; set => Set(ref _role, value); }
    public string Text { get => _text; set => Set(ref _text, value); }
}

/// <summary>Edits the Call to Worship reading line by line. Only the copy in memory changes; the sheet is never touched.</summary>
public sealed class CtwEditViewModel : ViewModelBase
{
    public static IReadOnlyList<string> Roles { get; } = new[] { "Leader", "People", "All" };

    private CtwLineViewModel? _selected;

    public CtwEditViewModel(IReadOnlyList<CtwLine> lines)
    {
        foreach (var l in lines) Lines.Add(new CtwLineViewModel(l.Role, l.Text));
        AddCommand = new RelayCommand(Add);
        RemoveCommand = new RelayCommand(Remove, () => Selected != null);
        UpCommand = new RelayCommand(() => Move(-1), () => Selected != null && Lines.IndexOf(Selected) > 0);
        DownCommand = new RelayCommand(() => Move(1), () => Selected != null && Lines.IndexOf(Selected) < Lines.Count - 1);
    }

    public ObservableCollection<CtwLineViewModel> Lines { get; } = new();

    public CtwLineViewModel? Selected { get => _selected; set => Set(ref _selected, value); }

    public ICommand AddCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand UpCommand { get; }
    public ICommand DownCommand { get; }

    private void Add()
    {
        string role = Selected == null ? "Leader"
            : Selected.Role == "Leader" ? "People" : "Leader";
        var line = new CtwLineViewModel(role, "");
        int at = Selected == null ? Lines.Count : Lines.IndexOf(Selected) + 1;
        Lines.Insert(at, line);
        Selected = line;
    }

    private void Remove()
    {
        if (Selected == null) return;
        int i = Lines.IndexOf(Selected);
        Lines.Remove(Selected);
        Selected = Lines.Count == 0 ? null : Lines[Math.Min(i, Lines.Count - 1)];
    }

    private void Move(int delta)
    {
        if (Selected == null) return;
        int from = Lines.IndexOf(Selected), to = from + delta;
        if (to < 0 || to >= Lines.Count) return;
        Lines.Move(from, to);
    }

    /// <summary>The edited lines; empty text is dropped.</summary>
    public List<CtwLine> ToLines() =>
        Lines.Where(l => !string.IsNullOrWhiteSpace(l.Text)).Select(l => new CtwLine(l.Role, l.Text.Trim())).ToList();
}
