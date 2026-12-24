using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Midi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace ProDjStudio;

public sealed class MainForm : Form
{
    private readonly MixingSampleProvider _mixer;
    private WasapiOut? _output;
    private MMDeviceEnumerator? _deviceEnumerator;
    private readonly List<MMDevice> _audioDevices = new();
    private readonly Deck[] _decks = new Deck[4];
    private readonly Panel[] _deckPanels = new Panel[4];
    private readonly Label[] _trackLabels = new Label[4];
    private readonly Button[] _playButtons = new Button[4];
    private readonly TrackBar[] _gainSliders = new TrackBar[4];
    private readonly Panel[] _waveformPanels = new Panel[4];
    private readonly float[][] _waveformPeaks = new float[4][];
    private readonly ComboBox _midiCombo = new();
    private readonly ComboBox _audioCombo = new();
    private readonly ComboBox _learnCombo = new();
    private readonly Label _midiStatus = new();
    private readonly Label _audioStatus = new();
    private readonly TextBox _midiLog = new();
    private MidiIn? _midiIn;
    private readonly Dictionary<string, string> _mappings = new();
    private string? _learnTarget;
    private readonly string _mappingPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DJTAVALOD", "ddj-t1-midi-map.json");

    public MainForm()
    {
        Text = "DJTAVALOD — نسخه کنترلر پایونیر";
        MinimumSize = new Size(1080, 720);
        Size = new Size(1240, 820);
        BackColor = Color.FromArgb(11, 18, 32);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9F);
        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2))
        {
            ReadFully = true
        };

        LoadMappings();
        BuildInterface();
        EnumerateAudioDevices();
        EnumerateMidiDevices();

        FormClosing += (_, _) => ShutdownAudioAndMidi();
        Shown += async (_, _) => await CheckForUpdatesAsync(false);
    }

    private async Task CheckForUpdatesAsync(bool showUpToDate)
    {
        try
        {
            var update = await UpdateService.GetLatestAsync();
            var current = typeof(MainForm).Assembly.GetName().Version ?? new Version(0, 0, 0);
            if (update == null || update.Version <= current)
            {
                if (showUpToDate)
                    MessageBox.Show(this, "برنامه به‌روز است.", "به‌روزرسانی DJTAVALOD",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var answer = MessageBox.Show(this,
                $"نسخه جدید {update.Version} منتشر شده است. نسخه فعلی: {current}\nآیا دانلود و نصب شود؟",
                "به‌روزرسانی DJTAVALOD", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer != DialogResult.Yes) return;

            UseWaitCursor = true;
            await UpdateService.DownloadAndInstallAsync(update);
            Application.Exit();
        }
        catch (Exception ex)
        {
            if (showUpToDate)
                MessageBox.Show(this, "بررسی یا دریافت به‌روزرسانی ناموفق بود:\n" + ex.Message,
                    "به‌روزرسانی", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { UseWaitCursor = false; }
    }

    private void BuildInterface()
    {
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5,
            Padding = new Padding(14), BackColor = BackColor
        };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
        Controls.Add(main);

        var header = new Panel { Dock = DockStyle.Fill };
        var logo = new Label
        {
            Text = "DJTAVALOD", Font = new Font("Segoe UI", 22, FontStyle.Bold),
            ForeColor = Color.FromArgb(32, 214, 162), AutoSize = true, Location = new Point(4, 8)
        };
        var edition = new Label
        {
            Text = "پشتیبانی کنترلر پایونیر  •  چهار دک",
            ForeColor = Color.LightGray, AutoSize = true, Location = new Point(260, 22)
        };
        header.Controls.Add(logo);
        header.Controls.Add(edition);
        var updateButton = MakeButton("بررسی به‌روزرسانی");
        updateButton.Size = new Size(155, 34);
        updateButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        updateButton.Location = new Point(Width - 210, 8);
        updateButton.Click += async (_, _) => await CheckForUpdatesAsync(true);
        header.Resize += (_, _) => updateButton.Location = new Point(header.ClientSize.Width - updateButton.Width - 8, 8);
        header.Controls.Add(updateButton);
        main.Controls.Add(header, 0, 0);

        var decksGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = BackColor
        };
        decksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        decksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        decksGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        decksGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        for (int i = 0; i < 4; i++)
        {
            _decks[i] = new Deck(_mixer);
            var panel = CreateDeckPanel(i);
            _deckPanels[i] = panel;
            decksGrid.Controls.Add(panel, i % 2, i / 2);
        }
        main.Controls.Add(decksGrid, 0, 1);

        var devices = new GroupBox
        {
            Text = "اتصال دستگاه‌ها", Dock = DockStyle.Fill,
            ForeColor = Color.White, Padding = new Padding(10)
        };
        var deviceGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 3 };
        deviceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        deviceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        deviceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        deviceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        AddDeviceRow(deviceGrid, 0, "ورودی کنترلر", _midiCombo, "خروجی صدا", _audioCombo);
        var midiRefresh = MakeButton("تازه‌سازی کنترلر");
        midiRefresh.Click += (_, _) => EnumerateMidiDevices();
        var midiConnect = MakeButton("اتصال کنترلر");
        midiConnect.Click += (_, _) => ConnectMidi();
        var audioRefresh = MakeButton("تازه‌سازی صدا");
        audioRefresh.Click += (_, _) => EnumerateAudioDevices();
        var audioConnect = MakeButton("فعال‌سازی خروجی");
        audioConnect.Click += (_, _) => StartAudioOutput();
        deviceGrid.Controls.Add(midiRefresh, 1, 1);
        deviceGrid.Controls.Add(midiConnect, 1, 2);
        deviceGrid.Controls.Add(audioRefresh, 3, 1);
        deviceGrid.Controls.Add(audioConnect, 3, 2);
        _midiStatus.Text = "کنترلر: متصل نیست";
        _audioStatus.Text = "صدا: شروع نشده";
        _midiStatus.ForeColor = Color.Khaki;
        _audioStatus.ForeColor = Color.Khaki;
        deviceGrid.Controls.Add(_midiStatus, 0, 1);
        deviceGrid.SetColumnSpan(_midiStatus, 1);
        deviceGrid.Controls.Add(_audioStatus, 2, 1);
        devices.Controls.Add(deviceGrid);
        main.Controls.Add(devices, 0, 2);

        var crossfaderPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 29, 46), Padding = new Padding(12, 4, 12, 2) };
        var crossfaderLabel = new Label { Text = "کراس‌فیدر  •  چپ: دک‌های A/B     راست: دک‌های C/D", ForeColor = Color.Gainsboro, AutoSize = true, Location = new Point(8, 8) };
        var crossfader = new TrackBar { Minimum = 0, Maximum = 100, Value = 50, TickFrequency = 10, Width = 330, Height = 42, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(crossfaderPanel.ClientSize.Width - 340, 2), BackColor = crossfaderPanel.BackColor };
        crossfader.Scroll += (_, _) =>
        {
            float position = crossfader.Value / 100f;
            for (int i = 0; i < _decks.Length; i++)
                _decks[i].CrossfadeVolume = i < 2 ? Math.Clamp(1f - position, 0f, 1f) : Math.Clamp(position, 0f, 1f);
        };
        crossfaderPanel.Resize += (_, _) => crossfader.Location = new Point(crossfaderPanel.ClientSize.Width - crossfader.Width - 8, 2);
        crossfaderPanel.Controls.Add(crossfaderLabel);
        crossfaderPanel.Controls.Add(crossfader);
        main.Controls.Add(crossfaderPanel, 0, 3);

        var bottom = new GroupBox
        {
            Text = "یادگیری کنترل‌ها / نمایش ورودی", Dock = DockStyle.Fill,
            ForeColor = Color.White, Padding = new Padding(10)
        };
        var bottomLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        bottomLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        bottomLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _learnCombo.Dock = DockStyle.Fill;
        foreach (var action in LearnActions()) _learnCombo.Items.Add(action);
        _learnCombo.SelectedIndex = 0;
        var learnButton = MakeButton("یادگیری کنترل بعدی");
        learnButton.Click += (_, _) =>
        {
            _learnTarget = _learnCombo.SelectedItem?.ToString();
            if (_learnTarget != null)
                _midiStatus.Text = "کنترلر: کنترل را حرکت دهید برای " + _learnTarget;
        };
        var learnRow = new FlowLayoutPanel { Dock = DockStyle.Fill };
        learnRow.Controls.Add(_learnCombo);
        learnRow.Controls.Add(learnButton);
        bottomLayout.Controls.Add(learnRow, 0, 0);
        _midiLog.Multiline = true;
        _midiLog.ReadOnly = true;
        _midiLog.ScrollBars = ScrollBars.Vertical;
        _midiLog.Dock = DockStyle.Fill;
        _midiLog.BackColor = Color.FromArgb(15, 23, 42);
        _midiLog.ForeColor = Color.FromArgb(180, 220, 220);
        bottomLayout.Controls.Add(_midiLog, 0, 1);
        bottomLayout.SetColumnSpan(_midiLog, 2);
        bottom.Controls.Add(bottomLayout);
        main.Controls.Add(bottom, 0, 4);
    }

    private void AddDeviceRow(TableLayoutPanel grid, int row, string left, Control leftControl, string right, Control rightControl)
    {
        var l = new Label { Text = left, ForeColor = Color.LightGray, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var r = new Label { Text = right, ForeColor = Color.LightGray, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        leftControl.Dock = DockStyle.Fill;
        rightControl.Dock = DockStyle.Fill;
        grid.Controls.Add(l, 0, row);
        grid.Controls.Add(leftControl, 1, row);
        grid.Controls.Add(r, 2, row);
        grid.Controls.Add(rightControl, 3, row);
    }

    private Panel CreateDeckPanel(int index)
    {
        string deckName = ((char)('A' + index)).ToString();
        Color accent = new[] { Color.DeepSkyBlue, Color.Violet, Color.MediumSeaGreen, Color.Orange }[index];
        var panel = new Panel
        {
            Dock = DockStyle.Fill, Margin = new Padding(6), Padding = new Padding(10),
            BackColor = Color.FromArgb(18, 29, 46), BorderStyle = BorderStyle.FixedSingle
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            BackColor = panel.BackColor, Padding = new Padding(2)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(layout);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = panel.BackColor };
        var title = new Label
        {
            Text = "دک " + deckName, Font = new Font("Segoe UI", 15, FontStyle.Bold),
            ForeColor = accent, AutoSize = true, Location = new Point(2, 1)
        };
        _trackLabels[index] = new Label
        {
            Text = "هنوز آهنگی بارگذاری نشده", ForeColor = Color.Gainsboro,
            AutoEllipsis = true, TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(100, 2), Size = new Size(330, 25),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var load = MakeButton("انتخاب آهنگ");
        load.Size = new Size(105, 28);
        load.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        load.Location = new Point(Math.Max(110, panel.Width - 125), 0);
        load.Click += (_, _) => LoadTrack(index);
        header.Resize += (_, _) => load.Location = new Point(header.ClientSize.Width - load.Width, 0);
        header.Controls.AddRange(new Control[] { title, _trackLabels[index], load });
        layout.Controls.Add(header, 0, 0);

        var waveform = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Color.FromArgb(9, 17, 30),
            Margin = new Padding(0, 3, 0, 3)
        };
        _waveformPanels[index] = waveform;
        waveform.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int mid = waveform.Height / 2;
            using var centerPen = new Pen(Color.FromArgb(55, 75, 96), 1);
            g.DrawLine(centerPen, 0, mid, waveform.Width, mid);
            var peaks = _waveformPeaks[index];
            if (peaks == null || peaks.Length == 0)
            {
                using var hintBrush = new SolidBrush(Color.FromArgb(190, 225, 235, 245));
                using var hintFont = new Font("Segoe UI", 8, FontStyle.Regular);
                g.DrawString("پس از بارگذاری آهنگ، شکل موج واقعی نمایش داده می‌شود", hintFont, hintBrush, 7, 3);
            }
            else
            {
                int stride = Math.Max(1, peaks.Length / Math.Max(1, waveform.Width));
                using var waveBrush = new SolidBrush(Color.FromArgb(205, accent));
                for (int x = 0; x < waveform.Width; x++)
                {
                    int p = Math.Min(peaks.Length - 1, x * stride);
                    int h = Math.Max(2, (int)(peaks[p] * (waveform.Height - 8)));
                    g.FillRectangle(waveBrush, x, mid - h / 2, 1, h);
                }
            }
        };
        layout.Controls.Add(waveform, 0, 1);

        var controls = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, AutoScroll = true, BackColor = panel.BackColor,
            Padding = new Padding(0, 3, 0, 0)
        };
        var jog = new Panel
        {
            Size = new Size(82, 82), Margin = new Padding(4, 2, 10, 2),
            BackColor = Color.FromArgb(10, 18, 30)
        };
        jog.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var outer = new Pen(accent, 3);
            using var inner = new Pen(Color.FromArgb(75, 95, 118), 2);
            using var fill = new SolidBrush(Color.FromArgb(27, 40, 58));
            g.FillEllipse(fill, 3, 3, 76, 76);
            g.DrawEllipse(outer, 3, 3, 76, 76);
            g.DrawEllipse(inner, 15, 15, 52, 52);
            g.DrawLine(inner, 41, 8, 41, 20);
            using var font = new Font("Segoe UI", 8, FontStyle.Bold);
            using var textBrush = new SolidBrush(Color.WhiteSmoke);
            var textSize = g.MeasureString("چرخ", font);
            g.DrawString("چرخ", font, textBrush, 41 - textSize.Width / 2, 36);
        };
        controls.Controls.Add(jog);

        var buttonColumn = new FlowLayoutPanel
        {
            Size = new Size(190, 78), Margin = new Padding(0, 4, 8, 0),
            FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
            BackColor = panel.BackColor
        };
        var play = MakeButton("پخش");
        play.Size = new Size(88, 32);
        _playButtons[index] = play;
        play.Click += (_, _) => ToggleDeck(index);
        var cue = MakeButton("ثبت نقطه");
        cue.Size = new Size(88, 32);
        cue.Click += (_, _) => _decks[index].SetCue();
        var cueReturn = MakeButton("بازگشت");
        cueReturn.Size = new Size(88, 32);
        cueReturn.Click += (_, _) => { _decks[index].ReturnCue(); _playButtons[index].Text = "پخش"; };
        var loop = MakeButton("حلقه");
        loop.Size = new Size(88, 32);
        loop.Enabled = false;
        buttonColumn.Controls.AddRange(new Control[] { play, cue, cueReturn, loop });
        controls.Controls.Add(buttonColumn);

        var gainColumn = new Panel
        {
            Size = new Size(150, 78), Margin = new Padding(4, 2, 2, 0),
            BackColor = panel.BackColor
        };
        var gainLabel = new Label
        {
            Text = "بلندی صدای دک", ForeColor = Color.LightGray,
            AutoSize = true, Location = new Point(2, 0)
        };
        _gainSliders[index] = new TrackBar
        {
            Minimum = 0, Maximum = 100, Value = 80, TickFrequency = 20,
            Location = new Point(0, 20), Size = new Size(145, 42), BackColor = panel.BackColor
        };
        int deckIndex = index;
        _gainSliders[index].ValueChanged += (_, _) => _decks[deckIndex].Gain = _gainSliders[deckIndex].Value / 100f;
        gainColumn.Controls.AddRange(new Control[] { gainLabel, _gainSliders[index] });
        controls.Controls.Add(gainColumn);
        layout.Controls.Add(controls, 0, 2);
        return panel;
    }

    private Button MakeButton(string text)
    {
        return new Button
        {
            Text = text, Size = new Size(86, 34), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(38, 52, 73), ForeColor = Color.White,
            FlatAppearance = { BorderColor = Color.FromArgb(60, 80, 105) }
        };
    }

    private IEnumerable<string> LearnActions()
    {
        for (int i = 0; i < 4; i++)
        {
            string d = ((char)('A' + i)).ToString();
            yield return $"پخش_{d}";
            yield return $"CUE_{d}";
            yield return $"CUE_RETURN_{d}";
        }
    }

    private void LoadTrack(int index)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "بارگذاری آهنگ در دک " + (char)('A' + index),
            Filter = "فایل‌های صوتی|*.wav;*.mp3;*.aiff;*.aif;*.flac;*.wma;*.mp4;*.m4a|همه فایل‌ها|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            _decks[index].Load(dialog.FileName);
            _trackLabels[index].Text = Path.GetFileName(dialog.FileName);
            _playButtons[index].Text = "پخش";
            _waveformPeaks[index] = Array.Empty<float>();
            _waveformPanels[index].Invalidate();
            _trackLabels[index].Text = Path.GetFileName(dialog.FileName) + " — در حال تحلیل موج";
            _ = Task.Run(() => BuildWaveform(dialog.FileName)).ContinueWith(task =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    if (task.Status == TaskStatus.RanToCompletion)
                    {
                        _waveformPeaks[index] = task.Result;
                        _trackLabels[index].Text = Path.GetFileName(dialog.FileName);
                        _waveformPanels[index].Invalidate();
                    }
                    else
                    {
                        _trackLabels[index].Text = Path.GetFileName(dialog.FileName) + " — تحلیل موج ناموفق بود";
                    }
                }));
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "بارگذاری آهنگ ناموفق بود", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static float[] BuildWaveform(string path)
    {
        const int bucketCount = 2400;
        var peaks = new float[bucketCount];
        using var reader = new AudioFileReader(path);
        int channels = Math.Max(1, reader.WaveFormat.Channels);
        long estimatedSamples = Math.Max(1L,
            (long)(reader.TotalTime.TotalSeconds * reader.WaveFormat.SampleRate * channels));
        var buffer = new float[16384];
        long samplePosition = 0;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                int bucket = (int)Math.Min(bucketCount - 1,
                    samplePosition * bucketCount / estimatedSamples);
                float amplitude = Math.Abs(buffer[i]);
                if (amplitude > peaks[bucket]) peaks[bucket] = amplitude;
                samplePosition++;
            }
        }
        for (int i = 0; i < peaks.Length; i++)
            peaks[i] = Math.Clamp((float)Math.Sqrt(peaks[i]), 0.025f, 1f);
        return peaks;
    }

    private void ToggleDeck(int index)
    {
        _decks[index].Toggle();
        _playButtons[index].Text = _decks[index].IsPlaying ? "مکث" : "پخش";
    }

    private void EnumerateMidiDevices()
    {
        _midiCombo.Items.Clear();
        try
        {
            for (int i = 0; i < MidiIn.NumberOfDevices; i++)
            {
                var info = MidiIn.DeviceInfo(i);
                _midiCombo.Items.Add($"{i}: {info.ProductName}");
            }
            if (_midiCombo.Items.Count > 0) _midiCombo.SelectedIndex = 0;
            _midiStatus.Text = _midiCombo.Items.Count == 0 ? "کنترلری پیدا نشد" : $"کنترلر: {_midiCombo.Items.Count} input(s) found";
        }
        catch (Exception ex) { _midiStatus.Text = "کنترلر: " + ex.Message; }
    }

    private void ConnectMidi()
    {
        try
        {
            _midiIn?.Stop();
            _midiIn?.Dispose();
            if (_midiCombo.SelectedIndex < 0) throw new InvalidOperationException("هیچ ورودی کنترلی انتخاب نشده است.");
            _midiIn = new MidiIn(_midiCombo.SelectedIndex);
            _midiIn.MessageReceived += MidiMessageReceived;
            _midiIn.ErrorReceived += (_, e) => BeginInvoke(new Action(() => LogMidi("خطای کنترلر: " + e.ToString())));
            _midiIn.Start();
            _midiStatus.Text = "کنترلر متصل است — یک دکمه را حرکت دهید";
            _midiStatus.ForeColor = Color.LightGreen;
        }
        catch (Exception ex)
        {
            _midiStatus.Text = "اتصال کنترلر ناموفق بود";
            MessageBox.Show(this, ex.Message, "اتصال کنترلر", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void MidiMessageReceived(object? sender, MidiInMessageEventArgs e)
    {
        int raw = e.RawMessage;
        int status = raw & 0xFF;
        int data1 = (raw >> 8) & 0x7F;
        int data2 = (raw >> 16) & 0x7F;
        string key = $"{status:X2}:{data1:X2}";
        BeginInvoke(new Action(() =>
        {
            LogMidi($"MIDI {key} value={data2}");
            if (_learnTarget != null)
            {
                _mappings[key] = _learnTarget;
                LogMidi($"اختصاص داده شد {key} → {_learnTarget}");
                _learnTarget = null;
                SaveMappings();
                return;
            }
            if (data2 == 0 || !_mappings.TryGetValue(key, out string? action)) return;
            RunMappedAction(action);
        }));
    }

    private void RunMappedAction(string action)
    {
        string[] parts = action.Split('_');
        if (parts.Length < 2) return;
        int index = parts[^1][0] - 'A';
        if (index < 0 || index > 3) return;
        if (action.StartsWith("پخش_")) ToggleDeck(index);
        else if (action.StartsWith("CUE_RETURN_")) { _decks[index].ReturnCue(); _playButtons[index].Text = "پخش"; }
        else if (action.StartsWith("CUE_")) _decks[index].SetCue();
    }

    private void LogMidi(string message)
    {
        _midiLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        if (_midiLog.Lines.Length > 250)
            _midiLog.Lines = _midiLog.Lines.Skip(_midiLog.Lines.Length - 200).ToArray();
    }

    private void LoadMappings()
    {
        try
        {
            if (File.Exists(_mappingPath))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_mappingPath));
                if (loaded != null)
                    foreach (var item in loaded) _mappings[item.Key] = item.Value;
            }
        }
        catch { }
    }

    private void SaveMappings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_mappingPath)!);
            File.WriteAllText(_mappingPath, JsonSerializer.Serialize(_mappings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { LogMidi("ذخیره تنظیمات کنترلر ناموفق بود: " + ex.Message); }
    }

    private void EnumerateAudioDevices()
    {
        _audioCombo.Items.Clear();
        foreach (var device in _audioDevices) device.Dispose();
        _audioDevices.Clear();
        try
        {
            _deviceEnumerator ??= new MMDeviceEnumerator();
            var devices = _deviceEnumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                _audioDevices.Add(device);
                _audioCombo.Items.Add(device.FriendlyName);
            }
            if (_audioCombo.Items.Count > 0) _audioCombo.SelectedIndex = 0;
            _audioStatus.Text = _audioCombo.Items.Count == 0 ? "خروجی صدا پیدا نشد" : $"صدا: {_audioCombo.Items.Count} output(s) found";
        }
        catch (Exception ex) { _audioStatus.Text = "صدا: " + ex.Message; }
    }

    private void StartAudioOutput()
    {
        try
        {
            if (_audioCombo.SelectedIndex < 0) throw new InvalidOperationException("یک خروجی صدا انتخاب کنید.");
            _output?.Stop();
            _output?.Dispose();
            _output = new WasapiOut(_audioDevices[_audioCombo.SelectedIndex], AudioClientShareMode.Shared, true, 80);
            _output.Init(_mixer);
            _output.Play();
            _audioStatus.Text = "خروجی صدا فعال است — " + _audioCombo.SelectedItem;
            _audioStatus.ForeColor = Color.LightGreen;
        }
        catch (Exception ex)
        {
            _audioStatus.Text = "راه‌اندازی صدا ناموفق بود";
            MessageBox.Show(this, ex.Message, "خروجی صدا", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShutdownAudioAndMidi()
    {
        try { _midiIn?.Stop(); _midiIn?.Dispose(); } catch { }
        try { _output?.Stop(); _output?.Dispose(); } catch { }
        foreach (var deck in _decks) deck?.Dispose();
        foreach (var device in _audioDevices) device.Dispose();
        _deviceEnumerator?.Dispose();
    }
}

internal sealed class Deck : IDisposable
{
    private readonly MixingSampleProvider _mixer;
    private AudioFileReader? _reader;
    private MediaFoundationResampler? _resampler;
    private DeckGate? _gate;
    private long _cuePosition;
    public bool IsPlaying => _gate?.Playing ?? false;
    public float Gain { get => _gate?.Volume ?? 0; set { if (_gate != null) _gate.Volume = value; } }\n    public float CrossfadeVolume { get => _gate?.CrossfadeVolume ?? 1f; set { if (_gate != null) _gate.CrossfadeVolume = value; } }

    public Deck(MixingSampleProvider mixer) => _mixer = mixer;

    public void Load(string path)
    {
        DisposeTrack();
        _reader = new AudioFileReader(path);
        _resampler = new MediaFoundationResampler(_reader, new WaveFormat(44100, 16, 2))
        {
            ResamplerQuality = 60
        };
        _gate = new DeckGate(_resampler.ToSampleProvider());
        _mixer.AddMixerInput(_gate);
        _cuePosition = 0;
    }

    public void Toggle()
    {
        if (_gate == null) return;
        if (!_gate.Playing && _reader != null && _reader.Position >= _reader.Length)
            _reader.Position = 0;
        _gate.Playing = !_gate.Playing;
    }

    public void SetCue()
    {
        if (_reader != null) _cuePosition = _reader.Position;
    }

    public void ReturnCue()
    {
        if (_reader == null || _gate == null) return;
        _gate.Playing = false;
        _reader.Position = Math.Clamp(_cuePosition, 0, _reader.Length);
    }

    private void DisposeTrack()
    {
        if (_gate != null) _mixer.RemoveMixerInput(_gate);
        _gate = null;
        _resampler?.Dispose();
        _resampler = null;
        _reader?.Dispose();
        _reader = null;
    }

    public void Dispose() => DisposeTrack();
}

internal sealed class DeckGate : ISampleProvider
{
    private readonly ISampleProvider _source;
    public WaveFormat WaveFormat => _source.WaveFormat;
    public bool Playing { get; set; }
    public float Volume { get; set; } = 0.8f;\n    public float CrossfadeVolume { get; set; } = 1f;

    public DeckGate(ISampleProvider source) => _source = source;

    public int Read(float[] buffer, int offset, int count)
    {
        if (!Playing)
        {
            Array.Clear(buffer, offset, count);
            return count;
        }
        int read = _source.Read(buffer, offset, count);
        for (int i = 0; i < read; i++) buffer[offset + i] *= Volume * CrossfadeVolume;
        if (read < count)
        {
            Array.Clear(buffer, offset + read, count - read);
            Playing = false;
            return count;
        }
        return read;
    }
}
