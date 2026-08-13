using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// 送信する 1 打鍵ぶんの情報（修飾キー + メインキー）。
    /// 「Ctrl + Shift + S」のような組み合わせも 1 つの KeyStroke で表す。
    /// </summary>
    public sealed class KeyStroke
    {
        public KeyStroke(Keys keyCode, bool ctrl, bool shift, bool alt)
        {
            KeyCode = keyCode;
            Ctrl = ctrl;
            Shift = shift;
            Alt = alt;
        }

        /// <summary>メインキー（修飾キー単体を登録した場合は ShiftKey などが入る）。</summary>
        public Keys KeyCode { get; private set; }

        public bool Ctrl { get; private set; }
        public bool Shift { get; private set; }
        public bool Alt { get; private set; }

        /// <summary>Keys 値（修飾フラグ込み）から KeyStroke を作る。</summary>
        public static KeyStroke FromKeyData(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            bool ctrl = (keyData & Keys.Control) == Keys.Control;
            bool shift = (keyData & Keys.Shift) == Keys.Shift;
            bool alt = (keyData & Keys.Alt) == Keys.Alt;

            // 修飾キー単体を押した場合は、その修飾キー自体を送信対象にする。
            if (IsModifierKey(code))
            {
                return new KeyStroke(NormalizeModifier(code), false, false, false);
            }
            return new KeyStroke(code, ctrl, shift, alt);
        }

        public static bool IsModifierKey(Keys code)
        {
            switch (code)
            {
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                    return true;
                default:
                    return false;
            }
        }

        private static Keys NormalizeModifier(Keys code)
        {
            switch (code)
            {
                case Keys.LControlKey:
                case Keys.RControlKey:
                    return Keys.ControlKey;
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                    return Keys.ShiftKey;
                case Keys.LMenu:
                case Keys.RMenu:
                    return Keys.Menu;
                default:
                    return code;
            }
        }

        /// <summary>画面表示用の文字列（例: "Ctrl + S", "SPACE"）。</summary>
        public string DisplayName
        {
            get
            {
                var sb = new StringBuilder();
                if (Ctrl) sb.Append("Ctrl + ");
                if (Shift) sb.Append("Shift + ");
                if (Alt) sb.Append("Alt + ");
                sb.Append(GetKeyName(KeyCode));
                return sb.ToString();
            }
        }

        public override string ToString()
        {
            return DisplayName;
        }

        private static readonly Dictionary<Keys, string> WellKnownNames = new Dictionary<Keys, string>
        {
            { Keys.Space,      "SPACE" },
            { Keys.Return,     "ENTER" },   // Keys.Enter は Keys.Return と同じ値なので登録しない
            { Keys.Tab,        "TAB" },
            { Keys.Escape,     "ESC" },
            { Keys.Back,       "BACKSPACE" },
            { Keys.Delete,     "DELETE" },
            { Keys.Insert,     "INSERT" },
            { Keys.Home,       "HOME" },
            { Keys.End,        "END" },
            { Keys.PageUp,     "PAGE UP" },
            { Keys.PageDown,   "PAGE DOWN" },
            { Keys.Up,         "↑ (UP)" },
            { Keys.Down,       "↓ (DOWN)" },
            { Keys.Left,       "← (LEFT)" },
            { Keys.Right,      "→ (RIGHT)" },
            { Keys.ControlKey, "Ctrl" },
            { Keys.ShiftKey,   "Shift" },
            { Keys.Menu,       "Alt" },
            { Keys.CapsLock,   "CAPS LOCK" },
            { Keys.Multiply,   "テンキー *" },
            { Keys.Add,        "テンキー +" },
            { Keys.Subtract,   "テンキー -" },
            { Keys.Divide,     "テンキー /" },
            { Keys.Decimal,    "テンキー ." },
        };

        /// <summary>仮想キーコードから人が読める名前を作る。</summary>
        public static string GetKeyName(Keys code)
        {
            string name;
            if (WellKnownNames.TryGetValue(code, out name))
            {
                return name;
            }
            if (code >= Keys.F1 && code <= Keys.F24)
            {
                return code.ToString();
            }
            if (code >= Keys.D0 && code <= Keys.D9)
            {
                return ((char)('0' + (code - Keys.D0))).ToString();
            }
            if (code >= Keys.NumPad0 && code <= Keys.NumPad9)
            {
                return "テンキー " + (char)('0' + (code - Keys.NumPad0));
            }
            if (code >= Keys.A && code <= Keys.Z)
            {
                return code.ToString();
            }

            // 記号キーはキーボードレイアウトに応じた文字を取得する
            try
            {
                uint mapped = NativeMethods.MapVirtualKey((uint)code, NativeMethods.MAPVK_VK_TO_CHAR);
                char ch = (char)(mapped & 0x7FFF);
                if (ch != '\0' && !char.IsControl(ch) && ch != ' ')
                {
                    return char.ToUpperInvariant(ch).ToString();
                }
            }
            catch
            {
                // 取得できない場合は列挙名にフォールバック
            }
            return code.ToString().ToUpperInvariant();
        }
    }
}
