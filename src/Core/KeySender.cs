using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// SendInput API を使ってキー入力を送信する。
    /// 文字列を流し込むのではなく「キーを押す → 離す」という物理キー相当の入力を送る。
    /// </summary>
    public static class KeySender
    {
        /// <summary>キーを押してから離すまでの保持時間 (ms)。実キー入力に近づけるための待ち。</summary>
        public const int KeyHoldMilliseconds = 30;

        private static readonly int InputSize = Marshal.SizeOf(typeof(NativeMethods.INPUT));

        /// <summary>
        /// 1 打鍵を送信する。押す → (保持) → 離す の順で送る。
        /// </summary>
        /// <returns>すべての入力イベントが受理された場合 true。</returns>
        public static bool Send(KeyStroke stroke)
        {
            if (stroke == null) throw new ArgumentNullException("stroke");

            var down = new List<NativeMethods.INPUT>();
            var up = new List<NativeMethods.INPUT>();

            // 修飾キーを押す（Ctrl → Shift → Alt）
            if (stroke.Ctrl) down.Add(CreateInput(Keys.ControlKey, false));
            if (stroke.Shift) down.Add(CreateInput(Keys.ShiftKey, false));
            if (stroke.Alt) down.Add(CreateInput(Keys.Menu, false));

            // メインキーを押す
            down.Add(CreateInput(stroke.KeyCode, false));

            // メインキーを離す
            up.Add(CreateInput(stroke.KeyCode, true));

            // 修飾キーを離す（押した逆順）
            if (stroke.Alt) up.Add(CreateInput(Keys.Menu, true));
            if (stroke.Shift) up.Add(CreateInput(Keys.ShiftKey, true));
            if (stroke.Ctrl) up.Add(CreateInput(Keys.ControlKey, true));

            bool okDown = SendRaw(down);
            if (KeyHoldMilliseconds > 0)
            {
                Thread.Sleep(KeyHoldMilliseconds);
            }
            bool okUp = SendRaw(up);

            return okDown && okUp;
        }

        private static bool SendRaw(List<NativeMethods.INPUT> inputs)
        {
            if (inputs.Count == 0) return true;
            var array = inputs.ToArray();
            uint sent = NativeMethods.SendInput((uint)array.Length, array, InputSize);
            return sent == (uint)array.Length;
        }

        private static NativeMethods.INPUT CreateInput(Keys key, bool keyUp)
        {
            ushort vk = (ushort)key;
            ushort scan;
            bool extended;
            GetScanCode(vk, out scan, out extended);

            uint flags = 0;
            if (keyUp) flags |= NativeMethods.KEYEVENTF_KEYUP;
            if (extended) flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;

            var input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            input.u.ki = new NativeMethods.KEYBDINPUT
            {
                wVk = vk,
                wScan = scan,   // スキャンコードも併せて渡す（ゲーム等での認識率を上げるため）
                dwFlags = flags,
                time = 0,
                dwExtraInfo = IntPtr.Zero,
            };
            return input;
        }

        private static void GetScanCode(ushort vk, out ushort scan, out bool extended)
        {
            uint mapped = NativeMethods.MapVirtualKey(vk, NativeMethods.MAPVK_VK_TO_VSC_EX);
            extended = ((mapped >> 8) & 0xFF) == 0xE0;
            scan = (ushort)(mapped & 0xFF);
            if (scan == 0)
            {
                scan = (ushort)NativeMethods.MapVirtualKey(vk, NativeMethods.MAPVK_VK_TO_VSC);
            }
        }
    }
}
