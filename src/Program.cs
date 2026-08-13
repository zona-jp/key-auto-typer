using System;
using System.Threading;
using System.Windows.Forms;
using KeyAutoTyper.Forms;

namespace KeyAutoTyper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 最新のアクセシビリティ実装を有効にする（スクリーンリーダーや自動化ツールから
            // ボタン・入力欄として正しく認識されるようにする）。
            // 画面を作る前に設定する必要があるため、最初に実行する。
            EnableModernAccessibility();

            // 想定外の例外でもアプリを落とさず、原因を画面に出す
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ReportFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ReportFatal(e.ExceptionObject as Exception);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ReportFatal(ex);
            }
        }

        /// <summary>
        /// .NET Framework の新しいアクセシビリティ機能を有効化する。
        /// 通常は app.config で指定するが、単体 EXE で配布するためコードで設定する。
        /// </summary>
        private static void EnableModernAccessibility()
        {
            string[] switches =
            {
                "Switch.UseLegacyAccessibilityFeatures",
                "Switch.UseLegacyAccessibilityFeatures.2",
                "Switch.UseLegacyAccessibilityFeatures.3",
                "Switch.UseLegacyAccessibilityFeatures.4",
            };
            foreach (var name in switches)
            {
                try { AppContext.SetSwitch(name, false); }
                catch { /* 古い環境では無視して既定動作のまま続行する */ }
            }
        }

        private static void ReportFatal(Exception ex)
        {
            try
            {
                MessageBox.Show(
                    "エラーが発生しました。\r\n\r\n" + (ex != null ? ex.Message : "詳細不明") +
                    "\r\n\r\n動作を継続できない場合は、アプリを再起動してください。",
                    "キー自動入力ツール", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
                // メッセージすら出せない状況では何もしない
            }
        }
    }
}
