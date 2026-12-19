using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MicBoost;

internal sealed class MainForm : Form
{
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ON = 1;
    private const int HOTKEY_OFF = 2;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // Palette
    private static readonly Color Bg = Color.FromArgb(16, 20, 28);
    private static readonly Color Card = Color.FromArgb(28, 34, 46);
    private static readonly Color CardLight = Color.FromArgb(36, 43, 58);
    private static readonly Color Accent = Color.FromArgb(56, 189, 248);
    private static readonly Color AccentDark = Color.FromArgb(14, 116, 144);
    private static readonly Color Fg = Color.FromArgb(226, 232, 240);
    private static readonly Color TextDim = Color.FromArgb(148, 163, 184);
    private static readonly Color Danger = Color.FromArgb(248, 113, 113);
    private static readonly Color Success = Color.FromArgb(74, 222, 128);

    private readonly AppConfig _config = AppConfig.Load();
    private readonly SoftwarePreamp _preamp = new();
    private readonly List<MicrophoneDevice> _devices = new();
    private readonly List<CoreAudio.VirtualOutput> _outputs = new();
    private readonly ComboBox _deviceCombo;
    private readonly ComboBox _outputCombo;
    private readonly TextBox _gainInput;
    private readonly Label _gainValue;
    private readonly LevelMeter _meter;
    private readonly Label _statusDot;
    private readonly Label _statusText;
    private readonly Label _hotkeyOpen;
    private readonly Label _hotkeyClose;
    private readonly Button _powerButton;
    private readonly CheckBox _autoSwitchCheck;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly Container _components = new();
    private readonly System.Windows.Forms.Timer _meterTimer;

    private bool _hotkeysRegistered;
    private bool _exitRequested;
    private double _currentGainDb;
    private Dictionary<int, string>? _savedDefaults;
    private DefaultDeviceSwitcher.Snapshot? _savedRenderDefaults;
    private bool _defaultSwitched;

    public MainForm()
    {
        Text = "MicBoost";
        Icon = Program.AppIcon;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(430, 602);
        BackColor = Bg;
        Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
        ForeColor = Fg;

        // Header
        var header = new Panel { Location = new Point(0, 0), Size = new Size(430, 66), BackColor = Color.FromArgb(20, 26, 36) };
        header.Controls.Add(new Label
        {
            Text = "MicBoost", Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold),
            ForeColor = Fg, Location = new Point(20, 10), Size = new Size(200, 30)
        });
        header.Controls.Add(new Label
        {
            Text = "麦克风软件前级 · 实时增益", ForeColor = TextDim,
            Location = new Point(21, 40), Size = new Size(260, 20)
        });
        _statusDot = new Label { Text = "●", Font = new Font("Microsoft YaHei UI", 14F), ForeColor = TextDim,
            Location = new Point(340, 16), Size = new Size(24, 26), TextAlign = ContentAlignment.MiddleCenter };
        _statusText = new Label { Text = "已停止", ForeColor = TextDim, Font = new Font("Microsoft YaHei UI", 9F),
            Location = new Point(360, 22), Size = new Size(60, 20) };
        header.Controls.Add(_statusDot);
        header.Controls.Add(_statusText);

        // Device card
        var deviceCard = MakeCard("输入设备", 78);
        _deviceCombo = MakeCombo(new Point(16, 30), new Size(398, 32));
        deviceCard.Controls.Add(_deviceCombo);
        _deviceCombo.SelectedIndexChanged += (_, _) => RestartFromUi(saveConfig: true);

        // Output card
        var outputCard = MakeCard("虚拟输出  ·  自动设为系统默认麦克风", 172);
        outputCard.Size = new Size(430, 110);
        _outputCombo = MakeCombo(new Point(16, 28), new Size(398, 30));
        outputCard.Controls.Add(_outputCombo);
        _outputCombo.SelectedIndexChanged += (_, _) => RestartFromUi(saveConfig: true);
        _autoSwitchCheck = new CheckBox
        {
            Text = "启动时自动把虚拟麦克风设为默认输入（应用无需手动切换）",
            ForeColor = Fg, Checked = _config.AutoSwitchDefaultMic,
            Location = new Point(16, 66), Size = new Size(400, 26),
            FlatStyle = FlatStyle.Flat
        };
        _autoSwitchCheck.CheckedChanged += (_, _) =>
        {
            _config.AutoSwitchDefaultMic = _autoSwitchCheck.Checked;
            _config.Save();
            if (!_autoSwitchCheck.Checked && _defaultSwitched) RestoreDefaultDevice();
        };
        outputCard.Controls.Add(_autoSwitchCheck);

        // Gain card with big number
        var gainCard = MakeCard("增益", 288);
        gainCard.Size = new Size(430, 106);
        _gainValue = new Label
        {
            Text = "+0 dB", Font = new Font("Microsoft YaHei UI", 30F, FontStyle.Bold),
            ForeColor = Accent, Location = new Point(14, 26), Size = new Size(180, 48)
        };
        gainCard.Controls.Add(_gainValue);
        _gainInput = new TextBox
        {
            Text = "20", Font = new Font("Microsoft YaHei UI", 11F), ForeColor = Fg,
            BackColor = CardLight, BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(300, 34), Size = new Size(70, 30), TextAlign = HorizontalAlignment.Center
        };
        gainCard.Controls.Add(_gainInput);
        var applyBtn = MakeButton("应用", 374, 34, 40, 30, AccentDark, true);
        applyBtn.Click += (_, _) => ApplyGainFromInput();
        gainCard.Controls.Add(applyBtn);
        var minusBtn = MakeButton("−", 14, 76, 54, 26, CardLight, false);
        minusBtn.Click += (_, _) => SetAbsoluteGain(_currentGainDb - 1);
        gainCard.Controls.Add(minusBtn);
        var plusBtn = MakeButton("+", 76, 76, 54, 26, CardLight, false);
        plusBtn.Click += (_, _) => SetAbsoluteGain(_currentGainDb + 1);
        gainCard.Controls.Add(plusBtn);
        var zeroBtn = MakeButton("归零", 138, 76, 60, 26, CardLight, false);
        zeroBtn.Click += (_, _) => SetAbsoluteGain(0);
        gainCard.Controls.Add(zeroBtn);

        // Meter card
        var meterCard = MakeCard("输入电平  ·  对着麦克风说话", 400);
        _meter = new LevelMeter { Location = new Point(16, 30), Size = new Size(398, 40) };
        meterCard.Controls.Add(_meter);
        var meterHint = new Label
        {
            Text = "有信号跳动说明麦克风检测成功；增益越大，输出声音越响。",
            ForeColor = TextDim, Location = new Point(16, 74), Size = new Size(398, 20)
        };
        meterCard.Controls.Add(meterHint);

        // Hotkeys row
        var hotkeyPanel = new Panel { Location = new Point(0, 498), Size = new Size(430, 44), BackColor = Bg };
        _hotkeyOpen = new Label { Text = "开前级: --", ForeColor = TextDim, Location = new Point(16, 12), Size = new Size(120, 22) };
        _hotkeyClose = new Label { Text = "关前级: --", ForeColor = TextDim, Location = new Point(142, 12), Size = new Size(120, 22) };
        var setHotkey = MakeButton("设置热键", 280, 8, 70, 26, CardLight, false);
        setHotkey.Click += (_, _) => ShowHotkeySettings();
        hotkeyPanel.Controls.Add(_hotkeyOpen);
        hotkeyPanel.Controls.Add(_hotkeyClose);
        hotkeyPanel.Controls.Add(setHotkey);

        // Power button
        _powerButton = MakeButton("启动前级", 16, 548, 280, 34, Accent, true);
        _powerButton.Click += (_, _) => TogglePreamp();
        var trayBtn = MakeButton("托盘", 304, 548, 110, 34, CardLight, false);
        trayBtn.Click += (_, _) => HideToTray();

        Controls.AddRange(new Control[]
        {
            header, deviceCard, outputCard, gainCard, meterCard, hotkeyPanel,
            _powerButton, trayBtn
        });

        _trayMenu = new ContextMenuStrip(_components);
        _trayMenu.Items.Add("打开调节窗口", null, (_, _) => ShowWindow());
        _trayMenu.Items.Add("退出", null, (_, _) => ExitApplication());
        _trayIcon = new NotifyIcon(_components)
        {
            Icon = Program.AppIcon, Text = "MicBoost - 麦克风软件前级",
            Visible = true, ContextMenuStrip = _trayMenu
        };
        _trayIcon.DoubleClick += (_, _) => ShowWindow();

        _meterTimer = new System.Windows.Forms.Timer(_components) { Interval = 60 };
        _meterTimer.Tick += (_, _) => _meter.SetLevel(_preamp.SamplePeak());

        FormClosing += OnFormClosing;
        UpdateHotkeyLabels();
        LoadDevices();
        _currentGainDb = Math.Clamp(_config.GainDb, -60, 60);
        _gainInput.Text = "20";
        UpdateGainDisplay();
        _meterTimer.Start();

        Shown += (_, _) => ShowFirstRunNotice();
    }

    /// <summary>One-time notice on first launch: reboot may be needed for the virtual driver.</summary>
    private void ShowFirstRunNotice()
    {
        if (_config.FirstRunNoticeShown) return;
        _config.FirstRunNoticeShown = true;
        _config.Save();
        MessageBox.Show(this,
            "欢迎使用 MicBoost！\n\n如果设置后没有效果，请重启电脑后再次运行本程序。\n" +
            "（首次安装虚拟音频驱动后，通常需要重启才能生效）",
            "MicBoost", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private Panel MakeCard(string title, int y)
    {
        var card = new Panel { Location = new Point(0, y), Size = new Size(430, 88), BackColor = Card };
        card.Controls.Add(new Label
        {
            Text = title, ForeColor = TextDim, Font = new Font("Microsoft YaHei UI", 8.5F),
            Location = new Point(16, 8), Size = new Size(398, 18)
        });
        return card;
    }

    private ComboBox MakeCombo(Point location, Size size)
    {
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = location, Size = size,
            BackColor = CardLight, ForeColor = Fg, FlatStyle = FlatStyle.Flat
        };
        return combo;
    }

    private Button MakeButton(string text, int x, int y, int w, int h, Color back, bool primary)
    {
        var b = new Button
        {
            Text = text, Location = new Point(x, y), Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = primary ? Color.White : Fg,
            Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular)
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
        return b;
    }

    private static bool IsVirtualCapture(string name) => CoreAudio.IsVirtualCapture(name);

    private void LoadDevices()
    {
        try
        {
            string? oldInput = SelectedDevice?.Id;
            string? oldOutput = SelectedOutput?.Id;

            _devices.Clear();
            _devices.AddRange(CoreAudio.EnumerateMicrophones());
            _outputs.Clear();
            _outputs.AddRange(CoreAudio.EnumerateVirtualOutputs());

            _deviceCombo.Items.Clear();
            foreach (var d in _devices.Where(d => !IsVirtualCapture(d.Name))) _deviceCombo.Items.Add(d);
            _outputCombo.Items.Clear();
            foreach (var o in _outputs) _outputCombo.Items.Add(o);

            MicrophoneDevice? wantedDevice = null;
            string wantedInput = oldInput ?? _config.DeviceId;
            if (!string.IsNullOrEmpty(wantedInput))
                wantedDevice = _devices.FirstOrDefault(d => d.Id == wantedInput && !IsVirtualCapture(d.Name));
            wantedDevice ??= _devices.FirstOrDefault(d => !IsVirtualCapture(d.Name));
            if (wantedDevice != null) _deviceCombo.SelectedItem = wantedDevice;

            CoreAudio.VirtualOutput? wantedOutputDevice = null;
            string wantedOutput = oldOutput ?? _config.OutputDeviceId;
            if (!string.IsNullOrEmpty(wantedOutput))
                wantedOutputDevice = _outputs.FirstOrDefault(o => o.Id == wantedOutput);
            wantedOutputDevice ??= _outputs.FirstOrDefault(o => o.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
            wantedOutputDevice ??= _outputs.FirstOrDefault();
            if (wantedOutputDevice.HasValue) _outputCombo.SelectedItem = wantedOutputDevice.Value;

            if (_deviceCombo.Items.Count == 0)
                SetStatus("未检测到麦克风，请检查设备后重开程序。", true);
            else if (_outputCombo.Items.Count == 0)
                SetStatus("未检测到虚拟输出，请安装 VB-Audio Virtual Cable。", true);
            else
                SetStatus("设备已就绪", false);

            if (_config.PreampRunning && _deviceCombo.Items.Count > 0 && _outputCombo.Items.Count > 0)
                StartPreamp();
        }
        catch (Exception ex)
        {
            SetStatus("设备读取失败：" + ex.Message, true);
        }
    }

    private MicrophoneDevice? SelectedDevice =>
        _deviceCombo.SelectedIndex >= 0 && _deviceCombo.SelectedIndex < _deviceCombo.Items.Count
            ? _deviceCombo.Items[_deviceCombo.SelectedIndex] as MicrophoneDevice
            : null;

    private CoreAudio.VirtualOutput? SelectedOutput =>
        _outputCombo.SelectedIndex >= 0 && _outputCombo.SelectedIndex < _outputCombo.Items.Count
            ? _outputCombo.Items[_outputCombo.SelectedIndex] as CoreAudio.VirtualOutput?
            : null;

    private void RestartFromUi(bool saveConfig)
    {
        var device = SelectedDevice;
        var output = SelectedOutput;
        if (saveConfig && device != null) _config.DeviceId = device.Id;
        if (saveConfig && output.HasValue) _config.OutputDeviceId = output.Value.Id;
        if (saveConfig) _config.Save();
        if (_preamp.IsRunning) StartPreamp();
    }

    private void StartPreamp()
    {
        var device = SelectedDevice;
        var output = SelectedOutput;
        if (device == null || !output.HasValue)
        {
            SetStatus("请先选择麦克风和虚拟输出设备。", true);
            return;
        }
        try
        {
            if (_preamp.IsRunning) _preamp.Stop();
            _preamp.Start(device.Id, output.Value.Id, _currentGainDb);
            _config.PreampRunning = true;
            _config.Save();
            SwitchToVirtualMic();
            SetStatus("前级运行中", false);
        }
        catch (Exception ex)
        {
            SetStatus("启动失败：" + ex.Message, true);
        }
        UpdatePowerUi();
    }

    private void TogglePreamp()
    {
        if (_preamp.IsRunning)
        {
            _preamp.Stop();
            RestoreDefaultDevice();
            _config.PreampRunning = false;
            _config.Save();
            SetStatus("已停止", false);
        }
        else StartPreamp();
        UpdatePowerUi();
    }

    private void StopPreamp()
    {
        if (!_preamp.IsRunning) return;
        _preamp.Stop();
        RestoreDefaultDevice();
        _config.PreampRunning = false;
        _config.Save();
        SetStatus("已停止", false);
        UpdatePowerUi();
    }

    /// <summary>Records the current default capture device and points it at the virtual mic.</summary>
    private void SwitchToVirtualMic()
    {
        if (!_autoSwitchCheck.Checked) return;
        // The default CAPTURE device must be the virtual microphone (a capture endpoint),
        // e.g. "CABLE Output", NOT the render endpoint "CABLE Input" we stream into.
        var virtualMic = _devices.FirstOrDefault(d => CoreAudio.IsVirtualCapture(d.Name));
        if (virtualMic == null)
        {
            SetStatus("未找到虚拟麦克风输入设备，无法自动切换。", true);
            return;
        }
        try
        {
            if (!_defaultSwitched)
            {
                // Snapshot BOTH capture and render defaults. Windows may link the two
                // for the same ERole, so we can restore the speakers if they change.
                _savedDefaults = DefaultDeviceSwitcher.CaptureDefaults();
                _savedRenderDefaults = DefaultDeviceSwitcher.GetDefaults(NAudio.CoreAudioApi.DataFlow.Render);
            }
            bool ok = DefaultDeviceSwitcher.SetDefaultCapture(virtualMic.Id);
            // VB-CABLE's driver installer may point some render roles (eCommunications)
            // at "CABLE Input". Repair those so the user's speakers stay the default.
            RepairSpeakerDefaults();
            _defaultSwitched = ok;
            if (!ok) SetStatus("前级已启动，但自动切换默认麦克风失败，请在系统声音设置里手动选择。", true);
        }
        catch (Exception ex)
        {
            SetStatus("自动切换默认麦克风失败：" + ex.Message, true);
        }
    }

    /// <summary>
    /// Ensures the system's default speakers are a real render device, not the virtual
    /// cable. VB-CABLE's installer can point eCommunications at "CABLE Input"; that makes
    /// it look like the speakers were swapped when the mic is switched.
    /// </summary>
    private void RepairSpeakerDefaults()
    {
        try
        {
            var realSpeaker = CoreAudio.FindRealRenderDevice();
            if (realSpeaker == null) return;
            using var enumerator = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            foreach (int role in new[] { 0, 1, 2 })
            {
                try
                {
                    var current = enumerator.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, (NAudio.CoreAudioApi.Role)role);
                    if (current != null && !CoreAudio.IsVirtualCapture(current.FriendlyName ?? string.Empty))
                        continue; // already a real speaker for this role
                }
                catch { }
                DefaultDeviceSwitcher.SetRenderRole(realSpeaker.Value.Id, role);
            }
        }
        catch { }
    }

    /// <summary>Restores the default capture device that was active before the preamp started.</summary>
    private void RestoreDefaultDevice()
    {
        if (!_defaultSwitched || _savedDefaults == null) return;
        try
        {
            DefaultDeviceSwitcher.RestoreCaptureDefaults(_savedDefaults);
            _defaultSwitched = false;
            _savedRenderDefaults = null;
        }
        catch { }
    }

    private void ApplyGainFromInput()
    {
        if (!TryParseDb(_gainInput.Text, out double delta))
        {
            SetStatus("请输入有效数值，如 20 或 -5。", true);
            return;
        }
        if (Math.Abs(delta) < 0.01) return;
        SetAbsoluteGain(_currentGainDb + delta);
        _gainInput.Text = "0";
    }

    private void SetAbsoluteGain(double gainDb)
    {
        _currentGainDb = Math.Clamp(gainDb, -60, 60);
        _config.GainDb = _currentGainDb;
        _config.Save();
        if (_preamp.IsRunning) _preamp.SetGainDb(_currentGainDb);
        else StartPreamp();
        UpdateGainDisplay();
    }

    private void UpdateGainDisplay()
    {
        _gainValue.Text = (_currentGainDb >= 0 ? "+" : "") + _currentGainDb.ToString("0.#") + " dB";
        _gainValue.ForeColor = _currentGainDb > 0 ? Accent : (_currentGainDb < 0 ? Danger : Fg);
    }

    private void UpdatePowerUi()
    {
        bool running = _preamp.IsRunning;
        _powerButton.Text = running ? "停止前级" : "启动前级";
        _powerButton.BackColor = running ? Danger : Accent;
        _statusDot.Text = running ? "●" : "○";
        _statusDot.ForeColor = running ? Success : TextDim;
        _statusText.ForeColor = running ? Success : TextDim;
    }

    private static bool TryParseDb(string? input, out double db)
    {
        db = 0;
        if (string.IsNullOrWhiteSpace(input)) return false;
        string text = input.Trim().Replace(" ", "");
        if (text.EndsWith("dB", StringComparison.OrdinalIgnoreCase)) text = text[..^2];
        if (text.StartsWith('+')) text = text[1..];
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out db);
    }

    private void SetStatus(string message, bool isError)
    {
        _statusText.Text = isError ? "异常" : (message == "设备已就绪" ? "就绪" : "运行中");
        _statusText.ForeColor = isError ? Danger : Success;
        _trayIcon.Text = "MicBoost - " + message;
    }

    private void UpdateHotkeyLabels()
    {
        _hotkeyOpen.Text = "开前级: " + (string.IsNullOrEmpty(_config.OpenHotkey) ? "--" : _config.OpenHotkey);
        _hotkeyClose.Text = "关前级: " + (string.IsNullOrEmpty(_config.CloseHotkey) ? "--" : _config.CloseHotkey);
    }

    private void ShowHotkeySettings()
    {
        using var dialog = new HotkeySettingsDialog(_config.OpenHotkey, _config.CloseHotkey);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        UnregisterHotkeys();
        _config.OpenHotkey = dialog.OpenHotkey;
        _config.CloseHotkey = dialog.CloseHotkey;
        _config.Save();
        UpdateHotkeyLabels();
        RegisterHotkeys();
    }

    private void RegisterHotkeys()
    {
        if (!IsHandleCreated) return;
        bool ok = true;
        if (HotkeyCombo.TryParse(_config.OpenHotkey, out var open))
            ok &= RegisterHotKey(Handle, HOTKEY_ON, (uint)open.NativeModifiers, (uint)open.Key);
        if (HotkeyCombo.TryParse(_config.CloseHotkey, out var close))
            ok &= RegisterHotKey(Handle, HOTKEY_OFF, (uint)close.NativeModifiers, (uint)close.Key);
        _hotkeysRegistered = ok;
    }

    private void UnregisterHotkeys()
    {
        if (!_hotkeysRegistered || !IsHandleCreated) return;
        UnregisterHotKey(Handle, HOTKEY_ON);
        UnregisterHotKey(Handle, HOTKEY_OFF);
        _hotkeysRegistered = false;
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RegisterHotkeys(); }
    protected override void OnHandleDestroyed(EventArgs e) { UnregisterHotkeys(); base.OnHandleDestroyed(e); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case HOTKEY_ON: StartPreamp(); return;
                case HOTKEY_OFF: StopPreamp(); return;
            }
        }
        base.WndProc(ref m);
    }

    private void ShowWindow()
    {
        Show(); WindowState = FormWindowState.Normal; Activate(); BringToFront();
    }

    private void HideToTray()
    {
        Hide();
        _trayIcon.ShowBalloonTip(2000, "MicBoost", "前级在后台运行。双击图标或按热键打开。", ToolTipIcon.Info);
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        RestoreDefaultDevice();
        _preamp.Stop();
        _trayIcon.Visible = false;
        UnregisterHotkeys();
        Application.Exit();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_exitRequested && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _preamp.Dispose();
            UnregisterHotkeys();
            _components.Dispose();
        }
        base.Dispose(disposing);
    }
}
