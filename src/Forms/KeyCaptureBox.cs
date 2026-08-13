using System;
using System.Drawing;
using System.Windows.Forms;
using KeyAutoTyper.Core;

namespace KeyAutoTyper.Forms
{
    /// <summary>
    /// フォーカス中に押されたキーをそのまま登録する入力欄。
    /// Ctrl + S のような組み合わせにも対応する。
    /// </summary>
    public sealed class KeyCaptureBox : TextBox
    {
        private static readonly Color NormalBackColor = Color.White;
        private static readonly Color FocusedBackColor = Color.FromArgb(255, 250, 205);

        public KeyCaptureBox()
        {
            ReadOnly = true;
            TextAlign = HorizontalAlignment.Center;
            BackColor = NormalBackColor;
            Cursor = Cursors.Hand;
            ShortcutsEnabled = false;
            Text = "（未設定）";
        }

        /// <summary>現在登録されているキー。未設定なら null。</summary>
        public KeyStroke Stroke { get; private set; }

        /// <summary>キーが変更されたときに発生する。</summary>
        public event EventHandler StrokeChanged;

        /// <summary>
        /// 登録を拒否したいキーを判定する。拒否理由の文字列を返すと登録されない。
        /// </summary>
        public Func<KeyStroke, string> KeyValidator { get; set; }

        /// <summary>登録を拒否したときに発生する（引数は理由）。</summary>
        public event EventHandler<KeyRejectedEventArgs> KeyRejected;

        public void SetStroke(KeyStroke stroke)
        {
            Stroke = stroke;
            Text = stroke == null ? "（未設定）" : stroke.DisplayName;
            var handler = StrokeChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            BackColor = FocusedBackColor;
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            BackColor = NormalBackColor;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Focused)
            {
                // Alt+F4 だけはウィンドウを閉じる操作として通す
                bool isAltF4 = (keyData & Keys.KeyCode) == Keys.F4 && (keyData & Keys.Alt) == Keys.Alt;
                if (!isAltF4)
                {
                    CaptureKey(keyData);
                    return true; // 通常のキー処理は行わない
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            e.Handled = true; // ビープ音を鳴らさない
            base.OnKeyPress(e);
        }

        private void CaptureKey(Keys keyData)
        {
            KeyStroke stroke;
            try
            {
                stroke = KeyStroke.FromKeyData(keyData);
            }
            catch
            {
                return;
            }

            var validator = KeyValidator;
            if (validator != null)
            {
                string reason = validator(stroke);
                if (!string.IsNullOrEmpty(reason))
                {
                    var handler = KeyRejected;
                    if (handler != null) handler(this, new KeyRejectedEventArgs(stroke, reason));
                    return;
                }
            }

            SetStroke(stroke);
        }
    }

    public sealed class KeyRejectedEventArgs : EventArgs
    {
        public KeyRejectedEventArgs(KeyStroke stroke, string reason)
        {
            Stroke = stroke;
            Reason = reason;
        }

        public KeyStroke Stroke { get; private set; }
        public string Reason { get; private set; }
    }
}
