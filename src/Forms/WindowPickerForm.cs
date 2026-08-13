using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KeyAutoTyper.Core;

namespace KeyAutoTyper.Forms
{
    /// <summary>入力先ウィンドウを一覧から選ぶ画面。</summary>
    public sealed class WindowPickerForm : Form
    {
        private readonly ListView _listView;
        private readonly Button _refreshButton;
        private readonly Button _okButton;
        private readonly Button _cancelButton;
        private readonly Label _hintLabel;

        private IntPtr _preselectHandle;

        public WindowPickerForm(TargetWindow current)
        {
            _preselectHandle = current != null ? current.Handle : IntPtr.Zero;

            Text = "ウィンドウを選択してください";
            Font = UiTheme.BaseFont;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 420);

            var titleLabel = new Label
            {
                Text = "入力先にしたいウィンドウを選んでください",
                Location = new Point(20, 16),
                AutoSize = true,
            };

            _listView = new ListView
            {
                Location = new Point(20, 44),
                Size = new Size(520, 296),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BackColor = Color.White,
            };
            _listView.Columns.Add("ウィンドウタイトル", 350);
            _listView.Columns.Add("実行ファイル", 148);
            _listView.DoubleClick += (s, e) => TryAccept();
            _listView.SelectedIndexChanged += (s, e) => UpdateButtons();
            _listView.KeyDown += ListViewKeyDown;

            _hintLabel = new Label
            {
                Location = new Point(20, 346),
                Size = new Size(320, 20),
                ForeColor = UiTheme.HintColor,
                Text = string.Empty,
            };

            _refreshButton = new Button
            {
                Text = "更新",
                Location = new Point(20, 372),
                Size = new Size(96, 32),
            };
            _refreshButton.Click += (s, e) => ReloadWindows();

            _okButton = new Button
            {
                Text = "決定",
                Location = new Point(336, 372),
                Size = new Size(96, 32),
                DialogResult = DialogResult.None,
            };
            _okButton.Click += (s, e) => TryAccept();

            _cancelButton = new Button
            {
                Text = "キャンセル",
                Location = new Point(444, 372),
                Size = new Size(96, 32),
                DialogResult = DialogResult.Cancel,
            };

            Controls.Add(titleLabel);
            Controls.Add(_listView);
            Controls.Add(_hintLabel);
            Controls.Add(_refreshButton);
            Controls.Add(_okButton);
            Controls.Add(_cancelButton);

            AcceptButton = _okButton;
            CancelButton = _cancelButton;

            Load += (s, e) => ReloadWindows();
        }

        /// <summary>選択されたウィンドウ。キャンセル時は null。</summary>
        public TargetWindow SelectedTarget { get; private set; }

        private void ListViewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                TryAccept();
            }
            else if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                ReloadWindows();
            }
        }

        private void ReloadWindows()
        {
            List<TargetWindow> windows;
            try
            {
                windows = WindowEnumerator.GetWindows();
            }
            catch (Exception ex)
            {
                windows = new List<TargetWindow>();
                MessageBox.Show(this, "ウィンドウ一覧の取得に失敗しました。\r\n" + ex.Message,
                    "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                foreach (var w in windows)
                {
                    // 同じタイトルのウィンドウが複数ある場合に見分けられるようにする
                    string label = TargetWindow.Truncate(w.Title, 70) + (w.IsMinimized ? "　［最小化中］" : string.Empty);
                    var item = new ListViewItem(label);
                    item.SubItems.Add(w.ExecutableName);
                    item.Tag = w;
                    item.ToolTipText = w.Title;
                    _listView.Items.Add(item);

                    if (w.Handle == _preselectHandle)
                    {
                        item.Selected = true;
                        item.EnsureVisible();
                    }
                }
            }
            finally
            {
                _listView.EndUpdate();
            }

            _listView.ShowItemToolTips = true;
            _hintLabel.Text = string.Format("{0} 件のウィンドウが見つかりました", _listView.Items.Count);

            if (_listView.SelectedItems.Count == 0 && _listView.Items.Count > 0)
            {
                _listView.Items[0].Selected = true;
            }
            if (_listView.Items.Count > 0)
            {
                _listView.Focus();
            }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _okButton.Enabled = _listView.SelectedItems.Count > 0;
        }

        private void TryAccept()
        {
            if (_listView.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "ウィンドウが選択されていません。一覧から選んでください。",
                    "確認", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var target = _listView.SelectedItems[0].Tag as TargetWindow;
            if (target == null) return;

            if (!target.IsAlive)
            {
                MessageBox.Show(this, "選択したウィンドウは既に閉じられています。「更新」を押して一覧を取り直してください。",
                    "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ReloadWindows();
                return;
            }

            SelectedTarget = target;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
