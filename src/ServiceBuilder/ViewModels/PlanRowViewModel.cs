using System.Windows.Input;
using System.Windows.Media;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Settings;

namespace ServiceBuilder.ViewModels;

/// <summary>One row of the running order, as the grid shows it.</summary>
public sealed class PlanRowViewModel : ViewModelBase
{
    private static readonly Brush Green = Frozen(0x1E, 0x7B, 0x34);
    private static readonly Brush Amber = Frozen(0xB3, 0x6B, 0x00);
    private static readonly Brush Red = Frozen(0xC6, 0x28, 0x28);
    private static readonly Brush Blue = Frozen(0x1F, 0x5F, 0xA8);
    private static readonly Brush Grey = Frozen(0x66, 0x66, 0x66);

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly ServiceViewModel _owner;
    private int _number;

    public PlanRowViewModel(ServiceViewModel owner, PlanRow row)
    {
        _owner = owner;
        Row = row;
        ChangeCommand = new RelayCommand(() => _owner.ChangeRow(this));
        ConfirmCommand = new RelayCommand(() => _owner.ConfirmRow(this));
        RemoveCommand = new RelayCommand(() => _owner.RemoveRow(this));
    }

    public PlanRow Row { get; }

    public ICommand ChangeCommand { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand RemoveCommand { get; }

    public int Number { get => _number; set { Set(ref _number, value); } }

    public string SlotName => Row.SlotName;

    /// <summary>The song text from the sheet with its hymn number and note, or a short remark for other rows.</summary>
    public string FromSheet
    {
        get
        {
            if (Row.SheetSong is { } s)
                return string.IsNullOrWhiteSpace(s.Note) ? s.DisplayText : $"{s.DisplayText}  ({s.Note})";
            return Row.Slot.Kind switch
            {
                SlotKind.CallToWorship => Row.Note ?? "",
                SlotKind.FromSheet => Row.Status == RowStatus.Fixed ? "not on the sheet; usual file" : "not on the sheet",
                SlotKind.Fixed => Row.IsExtra ? "added by you" : "usual file",
                _ => "",
            };
        }
    }

    public string FileName => string.IsNullOrEmpty(Row.FilePath) ? "" : Path.GetFileName(Row.FilePath);
    public string FullPath => Row.FilePath ?? "";

    public string StatusText
    {
        get
        {
            if (Row.Status == RowStatus.Close)
                return Row.Confirmed ? "Confirmed" : (Row.Match?.NeedsChoice == true ? "Pick a version" : "Close");
            return Row.Status switch
            {
                RowStatus.Fixed => "Fixed",
                RowStatus.Remembered => "Remembered",
                RowStatus.Exact => "Exact",
                RowStatus.NotFound => "Not found",
                RowStatus.WillCreate => "Will create",
                RowStatus.Empty => "Empty",
                RowStatus.Skipped => "Skipped",
                _ => Row.Status.ToString(),
            };
        }
    }

    public Brush StatusBrush => Row.Status switch
    {
        RowStatus.Remembered or RowStatus.Exact => Green,
        RowStatus.Close => Row.Confirmed ? Green : Amber,
        RowStatus.NotFound => Red,
        RowStatus.Empty => Row.Slot.Optional ? Grey : Red,
        RowStatus.WillCreate => Blue,
        _ => Grey,
    };

    /// <summary>A plain explanation shown when the pointer rests on the status.</summary>
    public string StatusTip => string.IsNullOrWhiteSpace(Row.Note) ? StatusText : Row.Note!;

    public bool IsCallToWorship => Row.Slot.Kind == SlotKind.CallToWorship;
    public bool CanChange => !IsCallToWorship;
    public bool CanConfirm => Row.Status == RowStatus.Close && !Row.Confirmed && Row.Match?.NeedsChoice != true;
    public bool CanRemove => Row.IsExtra;

    /// <summary>The volume as 0 to 100 for the slider.</summary>
    public double VolumePercent
    {
        get => Math.Round(Row.Volume * 100);
        set
        {
            double v = Math.Clamp(double.IsFinite(value) ? value : 100, 0, 100) / 100.0;
            if (Math.Abs(v - Row.Volume) < 0.0001) return;
            Row.Volume = v;
            Raise(nameof(VolumePercent));
            Raise(nameof(VolumeText));
        }
    }

    public string VolumeText => $"{VolumePercent:0}%";

    public void Refresh() => Raise(string.Empty);
}
