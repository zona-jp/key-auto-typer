using System;
using System.IO;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// 入力先ウィンドウの情報。
    /// タイトルは変化しうるので、ウィンドウハンドル / プロセスID / 実行ファイル名を保持する。
    /// </summary>
    public sealed class TargetWindow
    {
        public TargetWindow(IntPtr handle, string title, uint processId, string executablePath)
        {
            Handle = handle;
            Title = title ?? string.Empty;
            ProcessId = processId;
            ExecutablePath = executablePath ?? string.Empty;
        }

        public IntPtr Handle { get; private set; }

        /// <summary>登録した時点でのウィンドウタイトル。</summary>
        public string Title { get; private set; }

        public uint ProcessId { get; private set; }

        public string ExecutablePath { get; private set; }

        /// <summary>実行ファイル名（例: notepad.exe）。取得できない場合は "不明"。</summary>
        public string ExecutableName
        {
            get
            {
                if (string.IsNullOrEmpty(ExecutablePath)) return "不明";
                try { return Path.GetFileName(ExecutablePath); }
                catch { return ExecutablePath; }
            }
        }

        /// <summary>ウィンドウがまだ存在するか。</summary>
        public bool IsAlive
        {
            get { return Handle != IntPtr.Zero && NativeMethods.IsWindow(Handle); }
        }

        /// <summary>最小化されているか（同じタイトルのウィンドウを見分けるために使う）。</summary>
        public bool IsMinimized
        {
            get { return IsAlive && NativeMethods.IsIconic(Handle); }
        }

        /// <summary>現在のウィンドウタイトルを取り直す（閉じている場合は登録時のタイトル）。</summary>
        public string GetCurrentTitle()
        {
            if (!IsAlive) return Title;
            string title = WindowEnumerator.GetWindowTitle(Handle);
            return string.IsNullOrEmpty(title) ? Title : title;
        }

        /// <summary>一覧やステータス表示用の文字列。</summary>
        public string DisplayName
        {
            get { return string.Format("{0}（{1}）", Truncate(GetCurrentTitle(), 60), ExecutableName); }
        }

        public static string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.Length <= maxLength) return text;
            return text.Substring(0, Math.Max(1, maxLength - 1)) + "…";
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }
}
