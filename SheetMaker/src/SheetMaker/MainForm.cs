using System.Globalization;

namespace SheetMaker;

public sealed class MainForm : Form
{
    private MonthPlan _plan = new();
    private ServiceEntry? _current;
    private bool _loading;
    private bool _dirty;
    private string? _lastFolder;

    private readonly ComboBox _month = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly NumericUpDown _year = new() { Minimum = 2000, Maximum = 2100, Width = 80 };
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Label _heading = new() { AutoSize = true, Font = new Font("Segoe UI", 15f, FontStyle.Bold), Margin = new Padding(3, 3, 3, 10) };
    private readonly Label _position = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 8, 12, 0) };
    private readonly TextBox _closing = new();

    private readonly TextBox _note = Box();
    private readonly TextBox _sermon = Box();
    private readonly TextBox _scripture = Box();
    private readonly TextBox _advent = Box();
    private readonly TextBox _praise = Box();
    private readonly TextBox _prayer = Box();
    private readonly TextBox _communion = Box();
    private readonly TextBox _invitation = Box();
    private readonly TextBox _children = Box();
    private readonly TextBox _other = Box(3);
    private readonly TextBox _ctw = Box(12);
    private readonly Label _adventLabel = FieldLabel("Advent Candle:");
    private readonly Label _adventHint = HintLabel("");

    private readonly ToolTip _tips = new() { AutoPopDelay = 15000, InitialDelay = 400 };
    private readonly Panel _editor = new() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(10) };

    public MainForm()
    {
        Text = "FCC Sheet Maker";
        Font = new Font("Segoe UI", 11f);
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1200, 900);
        Width = Math.Min(1200, area.Width - 40);
        Height = Math.Min(1000, area.Height - 40);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 600);

        var months = CultureInfo.GetCultureInfo("en-US").DateTimeFormat.MonthNames.Take(12).ToArray();
        _month.Items.AddRange(months);
        var next = DateTime.Today.AddMonths(1);
        _month.SelectedIndex = next.Month - 1;
        _year.Value = next.Year;

        // ---- top bar
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8), WrapContents = true };
        top.Controls.Add(new Label { Text = "Month:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 0) });
        top.Controls.Add(_month);
        top.Controls.Add(new Label { Text = "Year:", AutoSize = true, Margin = new Padding(12, 8, 3, 0) });
        top.Controls.Add(_year);
        var start = Button("Start this month", (_, _) => StartMonth());
        _tips.SetToolTip(start, "Lists every Sunday of the month you picked, plus Christmas Eve, Maundy Thursday and Good Friday when they fall in it.");
        top.Controls.Add(start);
        var open = Button("Open a sheet...", (_, _) => OpenSheet());
        _tips.SetToolTip(open, "Open a sheet you saved before, or an older hand-made one, to finish it or make changes.");
        top.Controls.Add(open);
        var save = Button("Save Word sheet...", (_, _) => SaveSheet());
        save.Font = new Font(Font, FontStyle.Bold);
        _tips.SetToolTip(save, "Saves the whole month as a Word document (.docx) that FCC Service Builder can open.");
        top.Controls.Add(save);
        var steps = new Label
        {
            Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 0, 8, 8), ForeColor = Color.DimGray,
            Text = "1. Pick the month and year, then press Start this month.   2. Click a date on the left (or use Next >) and fill in its boxes.   3. Press Save Word sheet.",
        };

        // ---- left: the services of the month
        var left = new TableLayoutPanel { Dock = DockStyle.Left, Width = 300, ColumnCount = 1, RowCount = 3, Padding = new Padding(8, 0, 0, 8) };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(new Label { Text = "Services this month:", AutoSize = true }, 0, 0);
        left.Controls.Add(_list, 0, 1);
        var leftButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var addDate = Button("Add a date...", (_, _) => AddDate());
        _tips.SetToolTip(addDate, "Add an extra service on any date, for example a Thanksgiving Eve service.");
        leftButtons.Controls.Add(addDate);
        var removeDate = Button("Remove date", (_, _) => RemoveDate());
        _tips.SetToolTip(removeDate, "Take the selected date off the sheet, for example a Sunday with no service.");
        leftButtons.Controls.Add(removeDate);
        left.Controls.Add(leftButtons, 0, 2);
        _list.SelectedIndexChanged += (_, _) => { if (!_loading) ShowSelected(); };

        // ---- right: the fields of one service
        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(Control label, Control field)
        {
            int r = grid.RowCount++;
            grid.Controls.Add(label, 0, r);
            grid.Controls.Add(field, 1, r);
        }
        void Hint(string text)
        {
            int r = grid.RowCount++;
            grid.Controls.Add(HintLabel(text), 1, r);
        }
        grid.Controls.Add(_heading, 0, grid.RowCount++);
        grid.SetColumnSpan(_heading, 2);
        Row(FieldLabel("Note after the date:"), _note);
        Hint("Optional. Words printed after the date, like Baptism Sunday or 6pm service. Easter, Christmas Eve and the other special days are already filled in.");
        Row(FieldLabel("Sermon:"), _sermon);
        Row(FieldLabel("Scripture:"), _scripture);
        Hint("For example: Matthew 25:31-46");
        Row(_adventLabel, _advent);
        _adventHint.Text = "For example: Hope:  Silent Night #145 verse 1";
        grid.Controls.Add(_adventHint, 1, grid.RowCount++);
        Row(FieldLabel("Praise:"), _praise);
        Hint("For each song type the title, then # and the hymn number if it has one, e.g. Crown Him With Many Crowns #234. Leave a box blank if the song is not picked yet.");
        Row(FieldLabel("Prayer:"), _prayer);
        Row(FieldLabel("Communion:"), _communion);
        Row(FieldLabel("Invitation:"), _invitation);
        Row(FieldLabel("Children's Sermon:"), _children);
        var ctwButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var paste = Button("Paste Call to Worship", (_, _) => PasteCtw());
        paste.Font = new Font(Font, FontStyle.Bold);
        ctwButtons.Controls.Add(paste);
        _tips.SetToolTip(paste, "Copy the Call to Worship in Word or an email (select it, then Ctrl+C), then press this. Each speaker gets its own line.");
        var clear = Button("Clear", (_, _) => { _ctw.Clear(); _ctw.Focus(); });
        _tips.SetToolTip(clear, "Empty the Call to Worship box for this service.");
        ctwButtons.Controls.Add(clear);
        ctwButtons.Controls.Add(Button("Add Leader line", (_, _) => AddSpeaker("Leader")));
        ctwButtons.Controls.Add(Button("Add People line", (_, _) => AddSpeaker("People")));
        Row(FieldLabel("Call to Worship:"), ctwButtons);
        Row(new Label(), _ctw);
        Hint("Paste it with the button above, or type it in the box. Start each speaker's part with Leader:, People: or All:");
        Row(FieldLabel("Other lines:"), _other);
        Hint("Optional. Anything else to print for this service, one item per line, e.g. Camp Daily Statement: ... or, on Christmas Eve, the songs for each part of the story.");
        _editor.Controls.Add(grid);

        // ---- bottom: closing song and stepping
        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8), ColumnCount = 6 };
        for (int c = 0; c < 5; c++) bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.Controls.Add(Button("< Previous", (_, _) => Step(-1)));
        bottom.Controls.Add(Button("Next >", (_, _) => Step(+1)));
        bottom.Controls.Add(_position);
        var closingLabel = new Label { Text = "Closing song for the month (optional):", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(20, 0, 3, 0) };
        _tips.SetToolTip(closingLabel, "Sung at the end of every service this month. Leave it blank to keep the usual closing song.");
        _tips.SetToolTip(_closing, "Sung at the end of every service this month. Leave it blank to keep the usual closing song.");
        bottom.Controls.Add(closingLabel);
        _closing.Dock = DockStyle.Fill;
        _closing.Margin = new Padding(3, 8, 3, 3);
        bottom.Controls.Add(_closing);
        bottom.SetColumnSpan(_closing, 2);

        Controls.Add(_editor);
        Controls.Add(left);
        Controls.Add(bottom);
        Controls.Add(steps);
        Resize += (_, _) => steps.MaximumSize = new Size(Math.Max(200, ClientSize.Width - 20), 0);
        steps.MaximumSize = new Size(Math.Max(200, ClientSize.Width - 20), 0);
        Controls.Add(top);

        foreach (var tb in new[] { _note, _sermon, _scripture, _advent, _praise, _prayer, _communion, _invitation, _children, _other, _ctw })
            tb.TextChanged += (_, _) => FieldChanged();
        _closing.TextChanged += (_, _) => { if (!_loading) { _plan.ClosingSong = _closing.Text; _dirty = true; } };

        FormClosing += (_, e) => { if (!ConfirmDiscard("close the program")) e.Cancel = true; };

        _plan = MonthPlan.ForMonth((int)_year.Value, _month.SelectedIndex + 1);
        Bind();
    }

    // ---- building blocks ------------------------------------------------------------------------

    private static TextBox Box(int lines = 1)
    {
        var tb = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 6) };
        if (lines > 1)
        {
            tb.Multiline = true;
            tb.ScrollBars = ScrollBars.Vertical;
            tb.AcceptsReturn = true;
            tb.Height = 26 * lines;
        }
        return tb;
    }

    private static Label FieldLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(3, 6, 10, 3) };

    private static Label HintLabel(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(3, 0, 3, 8) };

    private static Button Button(string text, EventHandler click)
    {
        var b = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2), Margin = new Padding(4) };
        b.Click += click;
        return b;
    }

    // ---- showing and keeping the fields ---------------------------------------------------------

    private void Bind(int select = 0)
    {
        _loading = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var s in _plan.Services) _list.Items.Add(s.ListText);
        _list.EndUpdate();
        _closing.Text = _plan.ClosingSong;
        _loading = false;
        _current = null;
        if (_plan.Services.Count > 0) _list.SelectedIndex = Math.Clamp(select, 0, _plan.Services.Count - 1);
        else ShowSelected();
    }

    private void ShowSelected()
    {
        int i = _list.SelectedIndex;
        _current = i >= 0 && i < _plan.Services.Count ? _plan.Services[i] : null;
        _loading = true;
        var s = _current ?? new ServiceEntry();
        _note.Text = s.Note;
        _sermon.Text = s.Sermon;
        _scripture.Text = s.Scripture;
        _advent.Text = s.AdventCandle;
        _praise.Text = s.Praise;
        _prayer.Text = s.Prayer;
        _communion.Text = s.Communion;
        _invitation.Text = s.Invitation;
        _children.Text = s.ChildrenSermon;
        _other.Text = s.OtherLines;
        _ctw.Text = s.CallToWorship;
        _loading = false;

        bool candle = _current != null && (ChurchCalendar.HasAdventCandle(s.Date) || s.AdventCandle.Length > 0);
        _adventLabel.Visible = _advent.Visible = _adventHint.Visible = candle;
        _editor.Enabled = _current != null;
        _heading.Text = _current == null ? "No services yet. Pick the month and year at the top, then press Start this month." : s.Heading;
        _position.Text = _current == null ? "" : $"Service {i + 1} of {_plan.Services.Count}";
        _editor.AutoScrollPosition = new Point(0, 0);
        if (_current != null) ActiveControl = _sermon;
    }

    private void FieldChanged()
    {
        if (_loading || _current == null) return;
        var s = _current;
        s.Note = _note.Text;
        s.Sermon = _sermon.Text;
        s.Scripture = _scripture.Text;
        s.AdventCandle = _advent.Text;
        s.Praise = _praise.Text;
        s.Prayer = _prayer.Text;
        s.Communion = _communion.Text;
        s.Invitation = _invitation.Text;
        s.ChildrenSermon = _children.Text;
        s.OtherLines = _other.Text;
        s.CallToWorship = _ctw.Text;
        _dirty = true;
        _heading.Text = s.Heading;
        int i = _list.SelectedIndex;
        if (i >= 0 && (string)_list.Items[i] != s.ListText)
        {
            _loading = true;
            _list.Items[i] = s.ListText;   // can clear the selection; put it back without reloading the fields
            if (_list.SelectedIndex != i) _list.SelectedIndex = i;
            _loading = false;
        }
    }

    private void Step(int delta)
    {
        if (_plan.Services.Count == 0) return;
        int i = _list.SelectedIndex + delta;
        if (i < 0) return;
        if (i >= _plan.Services.Count)
        {
            if (MessageBox.Show(this, "That was the last service of the month.\n\nSave the Word sheet now?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                SaveSheet();
            return;
        }
        _list.SelectedIndex = i;
    }

    private void PasteCtw()
    {
        string text;
        try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (System.Runtime.InteropServices.ExternalException) { text = ""; }
        if (text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Nothing to paste. Copy the Call to Worship first (select it and press Ctrl+C), then press this button.", Text);
            return;
        }
        var lines = SheetWriter.TidyCallToWorship(text);
        if (lines.Count > 0 && lines[0].StartsWith("Call to Worship", StringComparison.OrdinalIgnoreCase))
        {
            var rest = lines[0].Substring("Call to Worship".Length).TrimStart(':', ' ');
            if (rest.Length == 0) lines.RemoveAt(0); else lines[0] = rest;
        }
        var cleaned = string.Join(Environment.NewLine, lines);
        if (_ctw.Text.Trim().Length > 0)
        {
            var r = MessageBox.Show(this, "There is already a Call to Worship for this service.\n\nYes = replace it with the pasted text\nNo = add the pasted text at the end\nCancel = leave it as it is",
                Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            if (r == DialogResult.No) cleaned = _ctw.Text.TrimEnd() + Environment.NewLine + cleaned;
        }
        _ctw.Text = cleaned;
        _ctw.Focus();
        _ctw.SelectionStart = _ctw.TextLength;
        _ctw.ScrollToCaret();
    }

    private void AddSpeaker(string role)
    {
        var t = _ctw.Text.TrimEnd();
        _ctw.Text = (t.Length == 0 ? "" : t + Environment.NewLine) + role + ": ";
        _ctw.Focus();
        _ctw.SelectionStart = _ctw.TextLength;
        _ctw.ScrollToCaret();
    }

    // ---- month, dates ---------------------------------------------------------------------------

    private void StartMonth()
    {
        if (!ConfirmDiscard("start a new month")) return;
        _plan = MonthPlan.ForMonth((int)_year.Value, _month.SelectedIndex + 1);
        _dirty = false;
        Bind();
    }

    private void AddDate()
    {
        var first = _plan.Services.Count > 0 ? _plan.Services[0].Date : new DateOnly((int)_year.Value, _month.SelectedIndex + 1, 1);
        using var dlg = new Form
        {
            Text = "Add a service date", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, Padding = new Padding(10),
        };
        var picker = new DateTimePicker { Format = DateTimePickerFormat.Long, Width = 300, Value = first.ToDateTime(TimeOnly.MinValue) };
        var ok = new Button { Text = "Add", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown };
        flow.Controls.Add(new Label { Text = "Date of the extra service:", AutoSize = true });
        flow.Controls.Add(picker);
        var buttons = new FlowLayoutPanel { AutoSize = true };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        flow.Controls.Add(buttons);
        dlg.Controls.Add(flow);
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var date = DateOnly.FromDateTime(picker.Value);
        int existing = _plan.Services.FindIndex(s => s.Date == date);
        if (existing >= 0)
        {
            MessageBox.Show(this, $"{date.ToString("MMMM d, yyyy", ServiceEntry.Us)} is already on the list.", Text);
            _list.SelectedIndex = existing;
            return;
        }
        var entry = new ServiceEntry { Date = date, Note = ChurchCalendar.NoteFor(date) };
        _plan.Services.Add(entry);
        _plan.SortServices();
        _dirty = true;
        Bind(_plan.Services.IndexOf(entry));
    }

    private void RemoveDate()
    {
        if (_current == null) return;
        if (MessageBox.Show(this, $"Remove {_current.Heading} and everything typed for it?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        int i = _list.SelectedIndex;
        _plan.Services.Remove(_current);
        _dirty = true;
        Bind(i);
    }

    // ---- files ----------------------------------------------------------------------------------

    private bool ConfirmDiscard(string action)
    {
        if (!_dirty) return true;
        var r = MessageBox.Show(this, $"You have changes that are not saved to a Word sheet yet.\n\nSave them before you {action}?",
            Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) return SaveSheet();
        return true;
    }

    private void OpenSheet()
    {
        if (!ConfirmDiscard("open another sheet")) return;
        using var dlg = new OpenFileDialog
        {
            Title = "Open a monthly sheet",
            Filter = "Word documents (*.docx)|*.docx",
            InitialDirectory = _lastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var plan = SheetReader.Read(dlg.FileName, out var warnings);
            if (plan.Services.Count == 0)
            {
                MessageBox.Show(this, "No services (date lines like \"January 3, 2027\") were found in that document.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _plan = plan;
            _lastFolder = Path.GetDirectoryName(dlg.FileName);
            var first = plan.Services[0].Date;
            _month.SelectedIndex = first.Month - 1;
            _year.Value = first.Year;
            _dirty = false;
            Bind();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Could not open that document:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool SaveSheet()
    {
        if (_plan.Services.Count == 0)
        {
            MessageBox.Show(this, "There are no services to save. Pick a month and press Start this month.", Text);
            return false;
        }

        var missing = new List<string>();
        foreach (var s in _plan.Services)
        {
            var empty = new List<string>();
            if (string.IsNullOrWhiteSpace(s.Sermon)) empty.Add("Sermon");
            if (string.IsNullOrWhiteSpace(s.Scripture)) empty.Add("Scripture");
            if (string.IsNullOrWhiteSpace(s.Praise)) empty.Add("Praise");
            if (string.IsNullOrWhiteSpace(s.Prayer)) empty.Add("Prayer");
            if (string.IsNullOrWhiteSpace(s.Communion)) empty.Add("Communion");
            if (string.IsNullOrWhiteSpace(s.Invitation)) empty.Add("Invitation");
            if (string.IsNullOrWhiteSpace(s.CallToWorship)) empty.Add("Call to Worship");
            if (empty.Count > 0) missing.Add($"{s.Date.ToString("MMM d", ServiceEntry.Us)}: {string.Join(", ", empty)}");
        }
        if (missing.Count > 0 &&
            MessageBox.Show(this, "These boxes are still blank. That is fine if they are not decided yet; you can open the sheet later and fill them in.\n\n" + string.Join("\n", missing.Take(15)) +
                (missing.Count > 15 ? "\n..." : "") + "\n\nSave anyway?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return false;

        using var dlg = new SaveFileDialog
        {
            Title = "Save the Word sheet",
            Filter = "Word document (*.docx)|*.docx",
            FileName = _plan.MonthName + ".docx",
            InitialDirectory = _lastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return false;
        try
        {
            SheetWriter.Save(_plan, dlg.FileName, DateTime.Today);
            _lastFolder = Path.GetDirectoryName(dlg.FileName);
            _dirty = false;
            if (MessageBox.Show(this, $"Saved {Path.GetFileName(dlg.FileName)}.\n\nOpen it in Word now?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(this, "Could not open it: " + ex.Message, Text); }
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Could not save the sheet. If it is open in Word, close it there and try again.\n\n" + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }
}
