using System;
using System.Drawing;
using System.Windows.Forms;
using KeyAutoTyper.Core;

namespace KeyAutoTyper.Forms
{
    /// <summary>
    /// 実行中に表示する小さなステータス画面。常に手前に表示し、
    /// フォーカスを奪わないようにして対象ウィンドウの邪魔をしない。
    /// </summary>
    public sealed class RunningForm : Form
    {
        private readonly Label _countLabel;
        private readonly Label _targetLabel;
        private bool _closingByProgram;

        public RunningForm(AutoTypeSettings settings)
        {
            Text = "実行中";
            Font = UiTheme.BaseFont;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(320, 250);

            int labelX = 20;
            int valueX = 96;
            int y = 18;

            Controls.Add(new Label
            {
                Text = "自動入力を実行中です",
                Font = UiTheme.KeyFont,
                Location = new Point(labelX, y),
                AutoSize = true,
            });
            y += 38;

            AddRow("キー", settings.Keys.Count == 1
                ? settings.Keys[0].DisplayName
                : string.Join(" → ", settings.Keys.ConvertAll(k => k.DisplayName).ToArray()), labelX, valueX, ref y);

            _targetLabel = AddRow("対象", TargetWindow.Truncate(settings.Targets[0].GetCurrentTitle(), 60), labelX, valueX, ref y);
            AddRow("間隔", settings.IntervalSeconds.ToString("0.0") + " 秒ごと", labelX, valueX, ref y);
            AddRow("実行方法", settings.StopCondition.Describe(), labelX, valueX, ref y);

            Controls.Add(new Label
            {
                Text = "入力回数",
                Location = new Point(labelX, y + 6),
                Size = new Size(72, 20),
                ForeColor = UiTheme.HintColor,
            });
            _countLabel = new Label
            {
                Text = "0 回",
                Font = UiTheme.CounterFont,
                ForeColor = Color.FromArgb(0, 90, 180),
                Location = new Point(valueX, y - 4),
                Size = new Size(200, 34),
            };
            Controls.Add(_countLabel);

            var stopButton = new Button
            {
                Text = "停止（F8）",
                Font = UiTheme.ButtonFont,
                BackColor = UiTheme.StopButtonColor,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(labelX, 190),
                Size = new Size(280, 44),
                TabStop = false,
            };
            stopButton.FlatAppearance.BorderColor = UiTheme.BorderColor;
            stopButton.Click += (s, e) => RaiseStopRequested();
            Controls.Add(stopButton);

            FormClosing += OnFormClosing;
        }

        /// <summary>ユーザーが停止を要求したときに発生する。</summary>
        public event EventHandler StopRequested;

        /// <summary>フォーカスを奪わないウィンドウにする（対象アプリの入力を妨げないため）。</summary>
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        /// <summary>クリックしても前面化しない（フォーカスを奪わない）。</summary>
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void UpdateCount(int count)
        {
            _countLabel.Text = count.ToString("#,##0") + " 回";
        }

        public void UpdateTargetTitle(string title)
        {
            _targetLabel.Text = TargetWindow.Truncate(title, 60);
        }

        /// <summary>プログラム側から閉じる（停止要求イベントを発生させない）。</summary>
        public void CloseByProgram()
        {
            _closingByProgram = true;
            Close();
        }

        /// <summary>画面右下に配置する。</summary>
        public void MoveToBottomRight()
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);
        }

        private Label AddRow(string caption, string value, int labelX, int valueX, ref int y)
        {
            Controls.Add(new Label
            {
                Text = caption,
                Location = new Point(labelX, y),
                Size = new Size(72, 20),
                ForeColor = UiTheme.HintColor,
            });
            var valueLabel = new Label
            {
                Text = value,
                Location = new Point(valueX, y),
                Size = new Size(204, 20),
                AutoEllipsis = true,
            };
            Controls.Add(valueLabel);
            y += 26;
            return valueLabel;
        }

        private void RaiseStopRequested()
        {
            var handler = StopRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_closingByProgram) return;

            // ×ボタンで閉じた場合も「停止」として扱う
            e.Cancel = true;
            RaiseStopRequested();
        }
    }
}
