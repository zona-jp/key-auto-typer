using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using KeyAutoTyper.Core;

namespace KeyAutoTyper.SelfTest
{
    /// <summary>
    /// 動作確認用のテストランナー（配布物には含めない開発用ツール）。
    ///
    ///   SelfTest.exe                          … テストを実行する
    ///   SelfTest.exe receiver &lt;出力ファイル&gt;  … 受信専用ウィンドウとして起動する
    ///
    /// 受信モードを別プロセスとして起動することで、
    /// 「他プロセスのウィンドウを検出 → 前面化 → SendInput で入力」という
    /// 本ツール本来の経路をそのまま検証する。
    /// </summary>
    internal static class SelfTest
    {
        private const string ReceiverTitle = "KeyAutoTyper SelfTest Receiver";

        private static int _failed;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "receiver")
            {
                // 第 3 引数でウィンドウタイトルを差し替えられる（画面資料の作成用）
                RunReceiver(args[1], args.Length >= 3 ? args[2] : ReceiverTitle);
                return 0;
            }

            try
            {
                TestKeyStrokeNames();
                TestStopConditions();
                TestGlobalHotkeyRegistration();
                TestCrossProcessSend();
                TestCountAndAutoStop();
                TestManualStop();
                TestValidation();
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  NG   テスト実行中に例外: " + ex.GetType().Name + " / " + ex.Message);
            }

            Console.WriteLine();
            Console.WriteLine(_failed == 0 ? "== すべてのテストに成功しました ==" : "== 失敗: " + _failed + " 件 ==");
            return _failed == 0 ? 0 : 1;
        }

        // ==================================================================
        // 受信モード: キーを受け取り、入力が途切れたら内容をファイルへ書いて終了
        // ==================================================================
        private static void RunReceiver(string outputPath, string windowTitle)
        {
            var textBox = new TextBox { Multiline = true, Dock = DockStyle.Fill };
            var form = new Form
            {
                Text = windowTitle,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(40, 620),
                ClientSize = new Size(360, 140),
            };
            form.Controls.Add(textBox);

            var idleTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            var hardLimit = new System.Windows.Forms.Timer { Interval = 20000 };
            bool finished = false;

            Action finish = () =>
            {
                if (finished) return;
                finished = true;
                idleTimer.Stop();
                hardLimit.Stop();
                try { File.WriteAllText(outputPath, textBox.Text, Encoding.UTF8); }
                catch { /* 書けない場合は親側のタイムアウトで検出される */ }
                Application.Exit();
            };

            textBox.TextChanged += (s, e) => { idleTimer.Stop(); idleTimer.Start(); };
            idleTimer.Tick += (s, e) => finish();
            hardLimit.Tick += (s, e) => finish();

            form.Shown += (s, e) => { textBox.Focus(); hardLimit.Start(); };
            Application.Run(form);
        }

        // ==================================================================
        // 1. キー名の表示
        // ==================================================================
        private static void TestKeyStrokeNames()
        {
            Section("キー名の変換");
            Check("SPACE", KeyStroke.FromKeyData(Keys.Space).DisplayName == "SPACE");
            Check("ENTER", KeyStroke.FromKeyData(Keys.Return).DisplayName == "ENTER");
            Check("TAB", KeyStroke.FromKeyData(Keys.Tab).DisplayName == "TAB");
            Check("A", KeyStroke.FromKeyData(Keys.A).DisplayName == "A");
            Check("F1", KeyStroke.FromKeyData(Keys.F1).DisplayName == "F1");
            Check("Ctrl + S", KeyStroke.FromKeyData(Keys.S | Keys.Control).DisplayName == "Ctrl + S");
            Check("Ctrl + Shift + S", KeyStroke.FromKeyData(Keys.S | Keys.Control | Keys.Shift).DisplayName == "Ctrl + Shift + S");
            Check("修飾キー単体 (Ctrl)", KeyStroke.FromKeyData(Keys.ControlKey | Keys.Control).DisplayName == "Ctrl");
            Check("修飾キー単体 (Shift)", KeyStroke.FromKeyData(Keys.ShiftKey | Keys.Shift).DisplayName == "Shift");
        }

        // ==================================================================
        // 2. 終了条件
        // ==================================================================
        private static void TestStopConditions()
        {
            Section("終了条件");
            IStopCondition infinite = new InfiniteStopCondition();
            Check("停止するまで続ける（終わらない）", !infinite.IsCompleted(100000, TimeSpan.FromHours(1)));

            IStopCondition count = new CountStopCondition(3);
            Check("回数指定 2回目では終わらない", !count.IsCompleted(2, TimeSpan.Zero));
            Check("回数指定 3回目で終わる", count.IsCompleted(3, TimeSpan.Zero));

            IStopCondition duration = new DurationStopCondition(TimeSpan.FromSeconds(5));
            Check("時間指定 4秒では終わらない", !duration.IsCompleted(0, TimeSpan.FromSeconds(4)));
            Check("時間指定 5秒で終わる", duration.IsCompleted(0, TimeSpan.FromSeconds(5)));

            IStopCondition any = new AnyOfStopCondition(new CountStopCondition(10), new DurationStopCondition(TimeSpan.FromSeconds(2)));
            Check("複合条件（時間側で終わる）", any.IsCompleted(1, TimeSpan.FromSeconds(3)));
        }

        // ==================================================================
        // 3. グローバルホットキー
        // ==================================================================
        private static void TestGlobalHotkeyRegistration()
        {
            Section("グローバルホットキー (F8)");
            using (var hotkey = new GlobalHotkey())
            {
                bool ok = hotkey.Register(Keys.F8);
                Check("F8 を登録できる", ok, hotkey.UsingFallbackHook ? "フックにフォールバック" : "RegisterHotKey");
                hotkey.Unregister();
                Check("登録解除できる", !hotkey.IsRegistered);
            }
        }

        // ==================================================================
        // 4. 別プロセスのウィンドウを検出して実際に入力する（本命の経路）
        // ==================================================================
        private static void TestCrossProcessSend()
        {
            Section("別プロセスのウィンドウへの入力");

            string outputPath = Path.Combine(Path.GetTempPath(), "keyautotyper_selftest_" + Guid.NewGuid().ToString("N") + ".txt");
            Process receiver = null;
            using (var invoker = new Form())
            {
                IntPtr dummy = invoker.Handle; // Invoke 用にハンドルだけ作る（表示はしない）
                GC.KeepAlive(dummy);

                try
                {
                    receiver = Process.Start(Application.ExecutablePath, "receiver \"" + outputPath + "\"");

                    TargetWindow target = null;
                    for (int i = 0; i < 40 && target == null; i++)
                    {
                        Application.DoEvents();
                        Thread.Sleep(150);
                        target = WindowEnumerator.GetWindows()
                            .Find(w => w.Title == ReceiverTitle && w.ProcessId == (uint)receiver.Id);
                    }

                    Check("別プロセスのウィンドウを一覧から検出できる", target != null);
                    if (target == null) return;

                    Check("実行ファイル名を取得できる", target.ExecutableName.Length > 0, target.ExecutableName);
                    Check("プロセスIDを取得できる", target.ProcessId == (uint)receiver.Id, target.ProcessId.ToString());
                    Check("ウィンドウハンドルが有効", target.IsAlive);
                    Check("前面化できる", WindowEnumerator.Activate(target.Handle));

                    var settings = new AutoTypeSettings { IntervalSeconds = 0.2, ActivateTargetWindow = true };
                    settings.Keys.Add(KeyStroke.FromKeyData(Keys.B));
                    settings.Targets.Add(target);
                    settings.StopCondition = new CountStopCondition(4);

                    var result = RunEngine(settings, invoker, null);
                    Check("4 回送信して自動停止する", result != null && result.Reason == StopReason.Completed && result.SentCount == 4,
                        result == null ? "停止せず" : result.Reason + " / " + result.SentCount + " 回");

                    string received = WaitForFile(outputPath, TimeSpan.FromSeconds(15));
                    Check("受信側プロセスに 4 文字届いている",
                        received != null && received.Length == 4 && received.ToLowerInvariant() == "bbbb",
                        received == null ? "受信ファイルなし" : "\"" + received + "\" (" + received.Length + " 文字)");
                }
                finally
                {
                    KillIfAlive(receiver);
                    TryDelete(outputPath);
                }
            }
        }

        // ==================================================================
        // 5. 回数指定での自動停止（自プロセスのウィンドウで高速に確認）
        // ==================================================================
        private static void TestCountAndAutoStop()
        {
            Section("回数指定での自動停止（5 回）");

            using (var form = CreateReceiverForm())
            {
                var textBox = (TextBox)form.Tag;
                form.Show();
                Application.DoEvents();
                WindowEnumerator.Activate(form.Handle);

                var settings = new AutoTypeSettings { IntervalSeconds = 0.1, ActivateTargetWindow = true };
                settings.Keys.Add(KeyStroke.FromKeyData(Keys.A));
                settings.Targets.Add(new TargetWindow(form.Handle, form.Text, (uint)Process.GetCurrentProcess().Id, "selftest.exe"));
                settings.StopCondition = new CountStopCondition(5);

                var result = RunEngine(settings, form, null);

                Check("自動停止する", result != null);
                if (result != null)
                {
                    Check("停止理由が「条件達成」", result.Reason == StopReason.Completed, result.Reason.ToString());
                    Check("入力回数が 5 回", result.SentCount == 5, result.SentCount + " 回");
                }
                Check("受信側に 5 文字届いている", textBox.Text.Length == 5 && textBox.Text.ToLowerInvariant() == "aaaaa",
                    "\"" + textBox.Text + "\" (" + textBox.Text.Length + " 文字)");
            }
        }

        // ==================================================================
        // 6. 実行中の停止
        // ==================================================================
        private static void TestManualStop()
        {
            Section("実行中の停止（停止するまで続けるモード）");

            using (var form = CreateReceiverForm())
            {
                form.Show();
                Application.DoEvents();
                WindowEnumerator.Activate(form.Handle);

                var settings = new AutoTypeSettings { IntervalSeconds = 0.2, ActivateTargetWindow = true };
                settings.Keys.Add(KeyStroke.FromKeyData(Keys.B));
                settings.Targets.Add(new TargetWindow(form.Handle, form.Text, (uint)Process.GetCurrentProcess().Id, "selftest.exe"));
                settings.StopCondition = new InfiniteStopCondition();

                var sw = Stopwatch.StartNew();
                // 3 回送信された時点で停止要求を出す（F8 相当）
                var result = RunEngine(settings, form, engine =>
                {
                    if (engine.SentCount >= 3) engine.Stop(StopReason.HotkeyStopped);
                });
                sw.Stop();

                Check("停止要求で止まる", result != null);
                if (result != null)
                {
                    Check("停止理由が「F8で停止」", result.Reason == StopReason.HotkeyStopped, result.Reason.ToString());
                    Check("送信回数がほぼ 3 回", result.SentCount >= 3 && result.SentCount <= 4, result.SentCount + " 回");
                }
                Check("停止までの時間が短い（1.5 秒以内）", sw.Elapsed < TimeSpan.FromSeconds(1.5),
                    sw.Elapsed.TotalSeconds.ToString("0.00") + " 秒");
            }
        }

        // ==================================================================
        // 7. 入力チェック
        // ==================================================================
        private static void TestValidation()
        {
            Section("設定の入力チェック");

            var noKey = new AutoTypeSettings();
            noKey.Targets.Add(new TargetWindow(IntPtr.Zero, "dummy", 0, "dummy.exe"));
            Check("入力キー未設定を検出", (noKey.Validate() ?? string.Empty).Contains("入力キー"));

            var noTarget = new AutoTypeSettings();
            noTarget.Keys.Add(KeyStroke.FromKeyData(Keys.Space));
            Check("入力先未設定を検出", (noTarget.Validate() ?? string.Empty).Contains("入力先"));

            var badInterval = new AutoTypeSettings { IntervalSeconds = 0 };
            badInterval.Keys.Add(KeyStroke.FromKeyData(Keys.Space));
            badInterval.Targets.Add(new TargetWindow(IntPtr.Zero, "dummy", 0, "dummy.exe"));
            Check("入力間隔が不正なことを検出", (badInterval.Validate() ?? string.Empty).Contains("入力間隔"));

            var deadWindow = new AutoTypeSettings();
            deadWindow.Keys.Add(KeyStroke.FromKeyData(Keys.Space));
            deadWindow.Targets.Add(new TargetWindow(new IntPtr(0x7FFFFFF0), "閉じたウィンドウ", 0, "dummy.exe"));
            Check("閉じた対象ウィンドウを検出", (deadWindow.Validate() ?? string.Empty).Contains("見つかりません"));
        }

        // ==================================================================
        // ヘルパー
        // ==================================================================
        private static Form CreateReceiverForm()
        {
            var textBox = new TextBox { Multiline = true, Dock = DockStyle.Fill };
            var form = new Form
            {
                Text = "SelfTest 受信用ウィンドウ",
                StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(320, 120),
                TopMost = true,
            };
            form.Controls.Add(textBox);
            form.Tag = textBox;
            form.Shown += (s, e) => textBox.Focus();
            return form;
        }

        /// <summary>エンジンを動かし、停止するまでメッセージループを回す。</summary>
        private static StoppedEventArgs RunEngine(AutoTypeSettings settings, Form uiForm, Action<AutoTypeEngine> onProgress)
        {
            var engine = new AutoTypeEngine(settings);
            engine.SyncInvoker = uiForm;
            engine.ActivateWindow = hwnd => WindowEnumerator.Activate(hwnd);

            StoppedEventArgs stopped = null;
            engine.Stopped += (s, e) => stopped = e;
            if (onProgress != null)
            {
                engine.Progress += (s, e) => onProgress(engine);
            }

            engine.Start();

            var timeout = Stopwatch.StartNew();
            while (stopped == null && timeout.Elapsed < TimeSpan.FromSeconds(20))
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
            return stopped;
        }

        private static string WaitForFile(string path, TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < timeout)
            {
                Application.DoEvents();
                Thread.Sleep(100);
                try
                {
                    if (File.Exists(path)) return File.ReadAllText(path, Encoding.UTF8);
                }
                catch
                {
                    // 書き込み中の可能性があるので少し待って再試行
                }
            }
            return null;
        }

        private static void KillIfAlive(Process process)
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited)
                {
                    process.CloseMainWindow();
                    if (!process.WaitForExit(2000)) process.Kill();
                }
            }
            catch
            {
                // 後始末の失敗はテスト結果に影響させない
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { }
        }

        private static void Section(string name)
        {
            Console.WriteLine();
            Console.WriteLine("[" + name + "]");
        }

        private static void Check(string label, bool ok, string detail = null)
        {
            if (!ok) _failed++;
            Console.WriteLine("  " + (ok ? "OK   " : "NG   ") + label + (detail != null ? "  -> " + detail : string.Empty));
        }
    }
}
