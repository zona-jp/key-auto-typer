using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// 現在開いているウィンドウの一覧を取得する。
    /// </summary>
    public static class WindowEnumerator
    {
        /// <summary>
        /// ユーザーが選択できる（＝Alt+Tab に出るような）ウィンドウを列挙する。
        /// </summary>
        public static List<TargetWindow> GetWindows()
        {
            var result = new List<TargetWindow>();
            uint ownPid = (uint)Process.GetCurrentProcess().Id;

            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                try
                {
                    if (!IsAltTabWindow(hWnd)) return true;

                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                    if (pid == ownPid) return true;   // 自分自身は除外

                    string title = GetWindowTitle(hWnd);
                    if (string.IsNullOrEmpty(title)) return true;

                    result.Add(new TargetWindow(hWnd, title, pid, GetExecutablePath(pid)));
                }
                catch
                {
                    // 1 ウィンドウの取得失敗で列挙全体を止めない
                }
                return true;
            }, IntPtr.Zero);

            result.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        private static bool IsAltTabWindow(IntPtr hWnd)
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return false;

            int exStyle = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return false;

            // オーナーウィンドウを持つ場合は原則除外（WS_EX_APPWINDOW 指定時のみ許可）
            IntPtr owner = NativeMethods.GetWindow(hWnd, NativeMethods.GW_OWNER);
            if (owner != IntPtr.Zero && (exStyle & NativeMethods.WS_EX_APPWINDOW) == 0) return false;

            // Windows 10/11 のストアアプリなどの「見えないが存在する」ウィンドウを除外
            if (IsCloaked(hWnd)) return false;

            return true;
        }

        private static bool IsCloaked(IntPtr hWnd)
        {
            try
            {
                int cloaked;
                int hr = NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_CLOAKED, out cloaked, sizeof(int));
                return hr == 0 && cloaked != 0;
            }
            catch
            {
                return false;
            }
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            int length = NativeMethods.GetWindowTextLength(hWnd);
            if (length <= 0) return string.Empty;

            var sb = new StringBuilder(length + 1);
            NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>プロセスIDから実行ファイルのフルパスを取得する。失敗時は空文字。</summary>
        public static string GetExecutablePath(uint processId)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
                if (handle != IntPtr.Zero)
                {
                    var sb = new StringBuilder(1024);
                    int size = sb.Capacity;
                    if (NativeMethods.QueryFullProcessImageName(handle, 0, sb, ref size))
                    {
                        return sb.ToString();
                    }
                }
            }
            catch
            {
                // 権限不足などで取得できないケースは名前だけでフォールバック
            }
            finally
            {
                if (handle != IntPtr.Zero) NativeMethods.CloseHandle(handle);
            }

            try
            {
                return Process.GetProcessById((int)processId).ProcessName + ".exe";
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 対象ウィンドウを前面に出す。UI スレッドから呼ぶこと。
        /// </summary>
        /// <returns>前面化に成功した場合 true。</returns>
        public static bool Activate(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !NativeMethods.IsWindow(hWnd)) return false;
            if (NativeMethods.GetForegroundWindow() == hWnd) return true;

            try
            {
                if (NativeMethods.IsIconic(hWnd))
                {
                    NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
                }

                uint currentThread = NativeMethods.GetCurrentThreadId();
                uint dummy;
                uint foregroundThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out dummy);
                uint targetThread = NativeMethods.GetWindowThreadProcessId(hWnd, out dummy);

                bool attachedFg = foregroundThread != 0 && foregroundThread != currentThread &&
                                  NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
                bool attachedTarget = targetThread != 0 && targetThread != currentThread &&
                                      NativeMethods.AttachThreadInput(currentThread, targetThread, true);
                try
                {
                    NativeMethods.BringWindowToTop(hWnd);
                    NativeMethods.SetForegroundWindow(hWnd);
                }
                finally
                {
                    if (attachedTarget) NativeMethods.AttachThreadInput(currentThread, targetThread, false);
                    if (attachedFg) NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
                }
            }
            catch
            {
                return false;
            }

            return NativeMethods.GetForegroundWindow() == hWnd;
        }
    }
}
