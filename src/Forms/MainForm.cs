using System;
using System.Drawing;
using System.Windows.Forms;
using KeyAutoTyper.Core;

namespace KeyAutoTyper.Forms
{
    /// <summary>メイン画面。設定して「開始」を押すだけで使えるようにする。</summary>
    public sealed class MainForm : Form
    {
        /// <summary>緊急停止に使うグローバルホットキー。</summary>
        private const Keys StopHotkey = Keys.F8;

        private readonly KeyCaptureBox _keyBox;
        private readonly TextBox _targetBox;
        private readonly Button _selectButton;
        private readonly NumericUpDown _intervalUpDown;
        private readonly RadioButton _countRadio;
        private readonly RadioButton _infiniteRadio;
        private readonly NumericUpDown _countUpDown;
        private readonly Button _startButton;
        private readonly Label _statusLabel;
        private readonly Label _keyHintLabel;
        private readonly Label _targetHintLabel;

        private TargetWindow _target;
        private AutoTypeEngine _engine;
        private GlobalHotkey _hotkey;
        private RunningForm _runningForm;

        public MainForm()
        {
            Text = "キー自動入力ツール";
            Font = UiTheme.BaseFont;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 432);

            // ---------------- 入力キー ----------------
            Controls.Add(CreateCaption("入力キー", 24, 26));

            _keyBox = new KeyCaptureBox
            {
                Location = new Point(150, 18),
                Size = new Size(200, 34),
                Font = UiTheme.KeyFont,
            };
            _keyBox.KeyValidator = ValidateCapturedKey;
            _keyBox.KeyRejected += (s, e) => ShowStatus(e.Reason, true);
            _keyBox.StrokeChanged += (s, e) =>
            {
                _keyHintLabel.Text = "※ 続けて押すと登録し直せます（枠の外をクリックで確定）";
                ShowStatus(string.Empty, false);
            };
            Controls.Add(_keyBox);

            _keyHintLabel = CreateHint("※ 枠をクリックしてから、送信したいキーを押してください", 150, 56, 300);
            Controls.Add(_keyHintLabel);

            // ---------------- 入力先ウィンドウ ----------------
            Controls.Add(CreateCaption("入力先ウィンドウ", 24, 96));

            _targetBox = new TextBox
            {
                Location = new Point(150, 92),
                Size = new Size(200, 26),
                ReadOnly = true,
                BackColor = Color.White,
                Text = "（未選択）",
            };
            Controls.Add(_targetBox);

            _selectButton = new Button
            {
                Text = "選択",
                Location = new Point(360, 91),
                Size = new Size(76, 28),
            };
            _selectButton.Click += SelectButtonClick;
            Controls.Add(_selectButton);

            _targetHintLabel = CreateHint("※ 「選択」から入力先のウィンドウを選んでください", 150, 122, 300);
            Controls.Add(_targetHintLabel);

            // ---------------- 入力間隔 ----------------
            Controls.Add(CreateCaption("入力間隔", 24, 162));

            _intervalUpDown = new NumericUpDown
            {
                Location = new Point(150, 158),
                Size = new Size(80, 26),
                DecimalPlaces = 1,
                Increment = 0.1m,
                Minimum = 0.1m,
                Maximum = 3600m,
                Value = 1.0m,
                TextAlign = HorizontalAlignment.Right,
            };
            Controls.Add(_intervalUpDown);
            Controls.Add(CreateCaption("秒ごと", 238, 162));
            Controls.Add(CreateHint("（0.1〜3600 秒）", 300, 163, 140));

            // ---------------- 実行方法 ----------------
            var methodGroup = new GroupBox
            {
                Text = "実行方法",
                Location = new Point(24, 196),
                Size = new Size(412, 100),
                BackColor = Color.White,
            };

            _countRadio = new RadioButton
            {
                Text = "回数を指定する",
                Location = new Point(18, 28),
                Size = new Size(140, 24),
            };
            _countRadio.CheckedChanged += (s, e) => UpdateMethodControls();

            _countUpDown = new NumericUpDown
            {
                Location = new Point(170, 26),
                Size = new Size(80, 26),
                Minimum = 1,
                Maximum = 999999,
                Value = 100,
                TextAlign = HorizontalAlignment.Right,
                Enabled = false,
            };

            _infiniteRadio = new RadioButton
            {
                Text = "停止するまで続ける",
                Location = new Point(18, 62),
                Size = new Size(200, 24),
                Checked = true,
            };

            methodGroup.Controls.Add(_countRadio);
            methodGroup.Controls.Add(_countUpDown);
            methodGroup.Controls.Add(new Label
            {
                Text = "回",
                Location = new Point(258, 30),
                Size = new Size(30, 20),
            });
            methodGroup.Controls.Add(_infiniteRadio);
            Controls.Add(methodGroup);

            // ---------------- 開始 ----------------
            _startButton = new Button
            {
                Text = "開始",
                Font = UiTheme.ButtonFont,
                BackColor = UiTheme.StartButtonColor,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(130, 312),
                Size = new Size(200, 48),
            };
            _startButton.FlatAppearance.BorderColor = UiTheme.BorderColor;
            _startButton.Click += StartButtonClick;
            Controls.Add(_startButton);

            _statusLabel = new Label
            {
                Location = new Point(24, 370),
                Size = new Size(412, 22),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = UiTheme.HintColor,
            };
            Controls.Add(_statusLabel);

            Controls.Add(new Label
            {
                Text = "実行中は F8 キーでいつでも停止できます",
                Font = UiTheme.SmallFont,
                ForeColor = UiTheme.HintColor,
                Location = new Point(24, 398),
                Size = new Size(412, 20),
                TextAlign = ContentAlignment.MiddleCenter,
            });

            Activated += (s, e) => RefreshTargetDisplay();
            FormClosing += MainFormClosing;

            // 起動直後にキー登録欄へフォーカスが当たっていると、
            // 意図しないキーが登録されてしまうため「選択」ボタンから始める
            Shown += (s, e) => ActiveControl = _selectButton;
        }

        // ------------------------------------------------------------------
        // 画面部品のヘルパー
        // ------------------------------------------------------------------
        private static Label CreateCaption(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
            };
        }

        private static Label CreateHint(string text, int x, int y, int width)
        {
            return new Label
            {
                Text = text,
                Font = UiTheme.SmallFont,
                ForeColor = UiTheme.HintColor,
                Location = new Point(x, y),
                Size = new Size(width, 18),
            };
        }

        private void UpdateMethodControls()
        {
            _countUpDown.Enabled = _countRadio.Checked;
        }

        private void ShowStatus(string message, bool warning)
        {
            _statusLabel.ForeColor = warning ? Color.FromArgb(190, 60, 60) : UiTheme.HintColor;
            _statusLabel.Text = message ?? string.Empty;
        }

        private string ValidateCapturedKey(KeyStroke stroke)
        {
            if (stroke.KeyCode == StopHotkey && !stroke.Ctrl && !stroke.Shift && !stroke.Alt)
            {
                return "F8 は停止用のため、入力キーには登録できません。";
            }
            return null;
        }

        // ------------------------------------------------------------------
        // ウィンドウ選択
        // ------------------------------------------------------------------
        private void SelectButtonClick(object sender, EventArgs e)
        {
            try
            {
                using (var picker = new WindowPickerForm(_target))
                {
                    if (picker.ShowDialog(this) == DialogResult.OK && picker.SelectedTarget != null)
                    {
                        _target = picker.SelectedTarget;
                        RefreshTargetDisplay();
                        ShowStatus(string.Empty, false);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowError("ウィンドウ一覧を表示できませんでした。", ex);
            }
        }

        private void RefreshTargetDisplay()
        {
            if (_target == null)
            {
                _targetBox.Text = "（未選択）";
                _targetBox.ForeColor = SystemColors.WindowText;
                _targetHintLabel.Text = "※ 「選択」から入力先のウィンドウを選んでください";
                _targetHintLabel.ForeColor = UiTheme.HintColor;
                return;
            }

            if (!_target.IsAlive)
            {
                _targetBox.Text = TargetWindow.Truncate(_target.Title, 30);
                _targetBox.ForeColor = Color.FromArgb(190, 60, 60);
                _targetHintLabel.Text = "※ このウィンドウは閉じられています。選び直してください";
                _targetHintLabel.ForeColor = Color.FromArgb(190, 60, 60);
                return;
            }

            _targetBox.Text = TargetWindow.Truncate(_target.GetCurrentTitle(), 30);
            _targetBox.ForeColor = SystemColors.WindowText;
            _targetHintLabel.Text = "※ " + _target.ExecutableName;
            _targetHintLabel.ForeColor = UiTheme.HintColor;
        }

        // ------------------------------------------------------------------
        // 開始 / 停止
        // ------------------------------------------------------------------
        private AutoTypeSettings BuildSettings()
        {
            var settings = new AutoTypeSettings();
            if (_keyBox.Stroke != null) settings.Keys.Add(_keyBox.Stroke);
            if (_target != null) settings.Targets.Add(_target);
            settings.IntervalSeconds = (double)_intervalUpDown.Value;
            settings.StopCondition = _countRadio.Checked
                ? (IStopCondition)new CountStopCondition((int)_countUpDown.Value)
                : new InfiniteStopCondition();
            settings.ActivateTargetWindow = true;
            return settings;
        }

        private void StartButtonClick(object sender, EventArgs e)
        {
            if (_engine != null && _engine.IsRunning) return;

            AutoTypeSettings settings;
            try
            {
                settings = BuildSettings();
            }
            catch (Exception ex)
            {
                ShowError("設定の読み取りに失敗しました。", ex);
                return;
            }

            string error = settings.Validate();
            if (error != null)
            {
                MessageBox.Show(this, error, "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                StartEngine(settings);
            }
            catch (Exception ex)
            {
                CleanUpRun();
                ShowError("自動入力を開始できませんでした。", ex);
            }
        }

        private void StartEngine(AutoTypeSettings settings)
        {
            // F8 の緊急停止を最優先で用意する
            _hotkey = new GlobalHotkey();
            _hotkey.Pressed += (s, e) => StopEngine(StopReason.HotkeyStopped);
            if (!_hotkey.Register(StopHotkey))
            {
                var answer = MessageBox.Show(this,
                    "F8 キーによる停止を登録できませんでした（他のアプリが F8 を使用している可能性があります）。\r\n" +
                    "実行中画面の「停止」ボタンでのみ停止できます。開始しますか？",
                    "確認", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                if (answer != DialogResult.OK)
                {
                    CleanUpRun();
                    return;
                }
            }

            _engine = new AutoTypeEngine(settings);
            _engine.SyncInvoker = this;
            _engine.ActivateWindow = hwnd => WindowEnumerator.Activate(hwnd);
            _engine.Progress += EngineProgress;
            _engine.Stopped += EngineStopped;

            _runningForm = new RunningForm(settings);
            _runningForm.StopRequested += (s, e) => StopEngine(StopReason.UserStopped);
            _runningForm.MoveToBottomRight();
            _runningForm.Show();

            Hide();
            _engine.Start();
        }

        private void EngineProgress(object sender, ProgressEventArgs e)
        {
            if (_runningForm != null && !_runningForm.IsDisposed)
            {
                _runningForm.UpdateCount(e.SentCount);
            }
        }

        private void EngineStopped(object sender, StoppedEventArgs e)
        {
            CleanUpRun();

            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            RefreshTargetDisplay();

            switch (e.Reason)
            {
                case StopReason.Completed:
                    ShowStatus(string.Format("{0:#,##0} 回入力して自動停止しました。", e.SentCount), false);
                    break;
                case StopReason.HotkeyStopped:
                    ShowStatus(string.Format("F8 キーで停止しました。（{0:#,##0} 回入力）", e.SentCount), false);
                    break;
                case StopReason.UserStopped:
                    ShowStatus(string.Format("停止しました。（{0:#,##0} 回入力）", e.SentCount), false);
                    break;
                default:
                    ShowStatus(string.Format("停止しました。（{0:#,##0} 回入力）", e.SentCount), true);
                    MessageBox.Show(this,
                        (e.Message ?? "自動入力を続行できませんでした。") +
                        string.Format("\r\n\r\n入力回数: {0:#,##0} 回", e.SentCount),
                        "自動入力を停止しました", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
            }
        }

        private void StopEngine(StopReason reason)
        {
            if (_engine != null && _engine.IsRunning)
            {
                _engine.Stop(reason);   // 実際の後始末は Stopped イベントで行う
            }
        }

        private void CleanUpRun()
        {
            if (_hotkey != null)
            {
                _hotkey.Dispose();
                _hotkey = null;
            }
            if (_runningForm != null)
            {
                if (!_runningForm.IsDisposed) _runningForm.CloseByProgram();
                _runningForm.Dispose();
                _runningForm = null;
            }
        }

        private void MainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_engine != null && _engine.IsRunning)
            {
                _engine.Progress -= EngineProgress;
                _engine.Stopped -= EngineStopped;
                _engine.StopAndWait(StopReason.UserStopped);
            }
            CleanUpRun();
        }

        private void ShowError(string message, Exception ex)
        {
            ShowStatus(message, true);
            MessageBox.Show(this, message + "\r\n\r\n" + (ex != null ? ex.Message : string.Empty),
                "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
