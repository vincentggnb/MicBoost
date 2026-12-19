using System.Drawing;
using System.Windows.Forms;

namespace MicBoost;

/// <summary>Dialog for binding two global hotkeys. Supports single keys and combos.</summary>
internal sealed class HotkeySettingsDialog : Form
{
    private readonly TextBox _openBox;
    private readonly TextBox _closeBox;
    private int _capturing; // 1 = open, 2 = close

    public string OpenHotkey { get; private set; }
    public string CloseHotkey { get; private set; }

    public HotkeySettingsDialog(string open, string close)
    {
        Text = "设置热键";
        Icon = Program.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 230);
        BackColor = Color.FromArgb(16, 20, 28);
        ForeColor = Color.FromArgb(226, 232, 240);
        Font = new Font("Microsoft YaHei UI", 9F);
        KeyPreview = true;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;

        Controls.Add(new Label
        {
            Text = "点击文本框后按下按键，控制前级开 / 关（支持单键，例如 F8）",
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(18, 14), Size = new Size(384, 20)
        });

        Controls.Add(new Label { Text = "开启前级", ForeColor = Color.FromArgb(148, 163, 184), Location = new Point(18, 52), Size = new Size(80, 24) });
        _openBox = new TextBox { Text = open, Location = new Point(98, 50), Size = new Size(300, 28), BackColor = Color.FromArgb(36, 43, 58), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true };
        _openBox.Click += (_, _) => BeginCapture(1, _openBox);
        Controls.Add(_openBox);

        Controls.Add(new Label { Text = "关闭前级", ForeColor = Color.FromArgb(148, 163, 184), Location = new Point(18, 92), Size = new Size(80, 24) });
        _closeBox = new TextBox { Text = close, Location = new Point(98, 90), Size = new Size(300, 28), BackColor = Color.FromArgb(36, 43, 58), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true };
        _closeBox.Click += (_, _) => BeginCapture(2, _closeBox);
        Controls.Add(_closeBox);

        var clear = new Button { Text = "清除", Location = new Point(98, 132), Size = new Size(72, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(36, 43, 58), ForeColor = Color.White };
        clear.FlatAppearance.BorderSize = 0;
        clear.Click += (_, _) => { _openBox.Text = ""; _closeBox.Text = ""; };
        var ok = new Button { Text = "确定", Location = new Point(260, 132), Size = new Size(68, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(14, 116, 144), ForeColor = Color.White, DialogResult = DialogResult.OK };
        ok.FlatAppearance.BorderSize = 0;
        ok.Click += (_, _) => { OpenHotkey = _openBox.Text.Trim(); CloseHotkey = _closeBox.Text.Trim(); };
        var cancel = new Button { Text = "取消", Location = new Point(336, 132), Size = new Size(62, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(36, 43, 58), ForeColor = Color.White, DialogResult = DialogResult.Cancel };
        cancel.FlatAppearance.BorderSize = 0;
        Controls.Add(clear); Controls.Add(ok); Controls.Add(cancel);

        OpenHotkey = open; CloseHotkey = close;
        AcceptButton = ok; CancelButton = cancel;
    }

    private void BeginCapture(int which, TextBox box)
    {
        _capturing = which;
        box.Text = "请按键…";
        box.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_capturing != 0)
        {
            if (e.KeyCode == Keys.Escape) { _capturing = 0; return; }
            var combo = HotkeyCombo.FromInput(e.KeyCode, e.Modifiers);
            if (combo.IsValid)
            {
                string text = combo.ToString();
                if (_capturing == 1) { _openBox.Text = text; OpenHotkey = text; }
                else { _closeBox.Text = text; CloseHotkey = text; }
                _capturing = 0;
            }
            e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }
}
