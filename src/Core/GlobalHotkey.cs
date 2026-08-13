using System;
using System.Windows.Forms;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// Windows 全体で有効なホットキー（本ツールでは F8 = 緊急停止）。
    /// RegisterHotKey が失敗した場合は低レベルキーボードフックへ自動的にフォールバックする。
    /// 必ず UI スレッドから生成・登録すること。
    /// </summary>
    public sealed class GlobalHotkey : IDisposable
    {
        private const int HotkeyId = 0x4B41; // 'KA'

        private readonly MessageWindow _window;
        private NativeMethods.LowLevelKeyboardProc _hookProc; // GC 回収防止のため保持
        private IntPtr _hookHandle = IntPtr.Zero;
        private Keys _key = Keys.None;
        private bool _disposed;

        public GlobalHotkey()
        {
            _window = new MessageWindow(OnHotkeyMessage);
        }

        /// <summary>ホットキーが押されたときに発生する（UI スレッド）。</summary>
        public event EventHandler Pressed;

        /// <summary>登録済みかどうか。</summary>
        public bool IsRegistered { get; private set; }

        /// <summary>RegisterHotKey ではなくフックで実現しているか（診断用）。</summary>
        public bool UsingFallbackHook { get { return _hookHandle != IntPtr.Zero; } }

        /// <summary>ホットキーを登録する。</summary>
        /// <returns>いずれかの方法で登録できた場合 true。</returns>
        public bool Register(Keys key)
        {
            Unregister();
            _key = key;

            if (NativeMethods.RegisterHotKey(_window.Handle, HotkeyId, NativeMethods.MOD_NOREPEAT, (uint)key))
            {
                IsRegistered = true;
                return true;
            }

            // 他アプリが同じキーを押さえている場合などはフックで検知する
            _hookProc = HookCallback;
            _hookHandle = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_KEYBOARD_LL, _hookProc, NativeMethods.GetModuleHandle(null), 0);

            IsRegistered = _hookHandle != IntPtr.Zero;
            return IsRegistered;
        }

        public void Unregister()
        {
            if (IsRegistered && _hookHandle == IntPtr.Zero)
            {
                try { NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId); }
                catch { /* 解放失敗は致命的ではない */ }
            }
            if (_hookHandle != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_hookHandle); }
                catch { /* 同上 */ }
                _hookHandle = IntPtr.Zero;
                _hookProc = null;
            }
            IsRegistered = false;
        }

        private void OnHotkeyMessage(int id)
        {
            if (id == HotkeyId) RaisePressed();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 &&
                    (wParam.ToInt32() == NativeMethods.WM_KEYDOWN || wParam.ToInt32() == NativeMethods.WM_SYSKEYDOWN))
                {
                    var data = (NativeMethods.KBDLLHOOKSTRUCT)
                        System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                    if (data.vkCode == (uint)_key)
                    {
                        RaisePressed();
                    }
                }
            }
            catch
            {
                // フック内で例外を出さない
            }
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        private void RaisePressed()
        {
            var handler = Pressed;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Unregister();
            _window.DestroyHandle();
        }

        /// <summary>WM_HOTKEY を受け取るためだけの不可視ウィンドウ。</summary>
        private sealed class MessageWindow : NativeWindow
        {
            private readonly Action<int> _onHotkey;

            public MessageWindow(Action<int> onHotkey)
            {
                _onHotkey = onHotkey;
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_HOTKEY)
                {
                    _onHotkey(m.WParam.ToInt32());
                }
                base.WndProc(ref m);
            }
        }
    }
}
