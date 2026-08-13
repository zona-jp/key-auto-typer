using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;

namespace KeyAutoTyper.Core
{
    /// <summary>自動入力が停止した理由。</summary>
    public enum StopReason
    {
        /// <summary>画面の「停止」ボタンで停止した。</summary>
        UserStopped,
        /// <summary>F8 グローバルホットキーで停止した。</summary>
        HotkeyStopped,
        /// <summary>終了条件（回数など）を満たして自動停止した。</summary>
        Completed,
        /// <summary>対象ウィンドウが閉じられた／見つからない。</summary>
        TargetWindowLost,
        /// <summary>対象ウィンドウを前面にできず、誤送信を避けるため停止した。</summary>
        ActivationFailed,
        /// <summary>キー入力の送信に失敗した。</summary>
        SendFailed,
        /// <summary>想定外のエラー。</summary>
        Error,
    }

    public sealed class ProgressEventArgs : EventArgs
    {
        public ProgressEventArgs(int sentCount) { SentCount = sentCount; }
        public int SentCount { get; private set; }
    }

    public sealed class StoppedEventArgs : EventArgs
    {
        public StoppedEventArgs(StopReason reason, int sentCount, string message)
        {
            Reason = reason;
            SentCount = sentCount;
            Message = message;
        }

        public StopReason Reason { get; private set; }
        public int SentCount { get; private set; }
        public string Message { get; private set; }

        /// <summary>正常終了（ユーザー操作・条件達成）かどうか。</summary>
        public bool IsNormal
        {
            get
            {
                return Reason == StopReason.UserStopped
                    || Reason == StopReason.HotkeyStopped
                    || Reason == StopReason.Completed;
            }
        }
    }

    /// <summary>自動入力の設定。</summary>
    public sealed class AutoTypeSettings
    {
        public AutoTypeSettings()
        {
            Keys = new List<KeyStroke>();
            Targets = new List<TargetWindow>();
            IntervalSeconds = 1.0;
            StopCondition = new InfiniteStopCondition();
            ActivateTargetWindow = true;
        }

        /// <summary>送信するキー。複数登録すると順番に送信する（将来拡張: 複数キー送信）。</summary>
        public List<KeyStroke> Keys { get; private set; }

        /// <summary>入力先ウィンドウ。複数登録すると順番に送信する（将来拡張: 複数ウィンドウ送信）。</summary>
        public List<TargetWindow> Targets { get; private set; }

        /// <summary>入力間隔（秒）。</summary>
        public double IntervalSeconds { get; set; }

        /// <summary>終了条件。</summary>
        public IStopCondition StopCondition { get; set; }

        /// <summary>送信前に対象ウィンドウを前面へ出すか。
        /// 多くのアプリは非アクティブ状態ではキー入力を受け付けないため既定は true。</summary>
        public bool ActivateTargetWindow { get; set; }

        /// <summary>設定の妥当性を検証する。問題があればメッセージを返す（正常時は null）。</summary>
        public string Validate()
        {
            if (Keys.Count == 0) return "入力キーが設定されていません。「入力キー」欄をクリックして、送信したいキーを押してください。";
            if (Targets.Count == 0) return "入力先ウィンドウが選択されていません。「選択」ボタンから対象ウィンドウを選んでください。";
            if (double.IsNaN(IntervalSeconds) || IntervalSeconds < 0.1 || IntervalSeconds > 3600)
                return "入力間隔が不正です。0.1 秒から 3600 秒の間で指定してください。";
            if (StopCondition == null) return "実行方法が選択されていません。";

            foreach (var t in Targets)
            {
                if (!t.IsAlive)
                {
                    return string.Format("対象ウィンドウ「{0}」が見つかりません。すでに閉じられている可能性があります。\r\n「選択」から選び直してください。",
                        TargetWindow.Truncate(t.Title, 40));
                }
            }
            return null;
        }
    }

    /// <summary>
    /// 自動入力の実行エンジン。
    /// 専用スレッドで「送信 → 待機」を繰り返し、停止要求には即座に反応する。
    /// </summary>
    public sealed class AutoTypeEngine
    {
        /// <summary>この回数だけ連続で送信／前面化に失敗したら停止する。</summary>
        private const int MaxConsecutiveFailures = 5;

        private readonly AutoTypeSettings _settings;
        private readonly ManualResetEvent _stopSignal = new ManualResetEvent(false);
        private Thread _thread;
        private int _sentCount;
        private StopReason _requestedReason = StopReason.UserStopped;

        public AutoTypeEngine(AutoTypeSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        /// <summary>イベントをこのコントロールのスレッド（UI スレッド）へマーシャリングする。</summary>
        public ISynchronizeInvoke SyncInvoker { get; set; }

        /// <summary>対象ウィンドウを前面化する処理。UI スレッドで実行される。</summary>
        public Func<IntPtr, bool> ActivateWindow { get; set; }

        public event EventHandler<ProgressEventArgs> Progress;
        public event EventHandler<StoppedEventArgs> Stopped;

        public bool IsRunning { get; private set; }

        public int SentCount { get { return _sentCount; } }

        public AutoTypeSettings Settings { get { return _settings; } }

        public void Start()
        {
            if (IsRunning) return;

            _sentCount = 0;
            _stopSignal.Reset();
            IsRunning = true;

            _thread = new Thread(Worker);
            _thread.IsBackground = true;
            _thread.Name = "AutoTypeEngine";
            _thread.Start();
        }

        /// <summary>停止を要求する（スレッドセーフ）。</summary>
        public void Stop(StopReason reason)
        {
            if (!IsRunning) return;
            _requestedReason = reason;
            _stopSignal.Set();
        }

        /// <summary>停止を要求し、ワーカースレッドの終了を短時間だけ待つ。</summary>
        public void StopAndWait(StopReason reason)
        {
            Stop(reason);
            var t = _thread;
            if (t != null && t.IsAlive && t != Thread.CurrentThread)
            {
                // ワーカーが Invoke 待ちの場合に UI を長く止めないよう、待ち時間は短めにする
                t.Join(500);
            }
        }

        private void Worker()
        {
            var reason = StopReason.UserStopped;
            string message = null;
            var stopwatch = Stopwatch.StartNew();
            int intervalMs = (int)Math.Round(_settings.IntervalSeconds * 1000.0);
            if (intervalMs < 1) intervalMs = 1;

            int keyIndex = 0;
            int targetIndex = 0;
            int consecutiveFailures = 0;

            try
            {
                while (true)
                {
                    if (_stopSignal.WaitOne(0)) { reason = _requestedReason; break; }

                    if (_settings.StopCondition.IsCompleted(_sentCount, stopwatch.Elapsed))
                    {
                        reason = StopReason.Completed;
                        break;
                    }

                    TargetWindow target = _settings.Targets[targetIndex];
                    if (!target.IsAlive)
                    {
                        reason = StopReason.TargetWindowLost;
                        message = string.Format("対象ウィンドウ「{0}」が閉じられたため停止しました。",
                            TargetWindow.Truncate(target.Title, 40));
                        break;
                    }

                    // 前面化に失敗したまま送信すると、別のウィンドウへキーが入ってしまうため送信しない
                    if (_settings.ActivateTargetWindow && !TryActivate(target))
                    {
                        consecutiveFailures++;
                        if (consecutiveFailures >= MaxConsecutiveFailures)
                        {
                            reason = StopReason.ActivationFailed;
                            message = string.Format(
                                "対象ウィンドウ「{0}」を前面に表示できなかったため停止しました。\r\n" +
                                "対象アプリが管理者権限で動作している場合、本ツールも管理者として実行する必要があります。",
                                TargetWindow.Truncate(target.Title, 40));
                            break;
                        }
                        if (_stopSignal.WaitOne(intervalMs)) { reason = _requestedReason; break; }
                        continue;
                    }

                    bool sent;
                    try
                    {
                        sent = KeySender.Send(_settings.Keys[keyIndex]);
                    }
                    catch (Exception ex)
                    {
                        sent = false;
                        message = ex.Message;
                    }

                    if (!sent)
                    {
                        consecutiveFailures++;
                        if (consecutiveFailures >= MaxConsecutiveFailures)
                        {
                            reason = StopReason.SendFailed;
                            message = "キー入力の送信に失敗したため停止しました。\r\n" +
                                      "対象アプリがキー入力を受け付けない設定になっている可能性があります。";
                            break;
                        }
                    }
                    else
                    {
                        consecutiveFailures = 0;
                        _sentCount++;
                        keyIndex = (keyIndex + 1) % _settings.Keys.Count;
                        targetIndex = (targetIndex + 1) % _settings.Targets.Count;
                        RaiseProgress(_sentCount);
                    }

                    // 最後の 1 回を送った直後は待たずに終了する
                    if (_settings.StopCondition.IsCompleted(_sentCount, stopwatch.Elapsed))
                    {
                        reason = StopReason.Completed;
                        break;
                    }

                    if (_stopSignal.WaitOne(intervalMs)) { reason = _requestedReason; break; }
                }
            }
            catch (Exception ex)
            {
                reason = StopReason.Error;
                message = "予期しないエラーが発生したため停止しました。\r\n" + ex.Message;
            }
            finally
            {
                IsRunning = false;
                RaiseStopped(reason, _sentCount, message);
            }
        }

        private bool TryActivate(TargetWindow target)
        {
            var activate = ActivateWindow;
            if (activate == null) return true;

            try
            {
                var invoker = SyncInvoker;
                if (invoker != null && invoker.InvokeRequired)
                {
                    // 前面化は UI スレッド（メッセージキューを持つスレッド）で実行する
                    object result = invoker.Invoke(activate, new object[] { target.Handle });
                    return result is bool && (bool)result;
                }
                return activate(target.Handle);
            }
            catch
            {
                return false;
            }
        }

        private void RaiseProgress(int count)
        {
            var handler = Progress;
            if (handler == null) return;
            Post(() => handler(this, new ProgressEventArgs(count)));
        }

        private void RaiseStopped(StopReason reason, int count, string message)
        {
            var handler = Stopped;
            if (handler == null) return;
            Post(() => handler(this, new StoppedEventArgs(reason, count, message)));
        }

        private void Post(Action action)
        {
            try
            {
                var invoker = SyncInvoker;
                if (invoker != null && invoker.InvokeRequired)
                {
                    invoker.BeginInvoke(action, null);
                }
                else
                {
                    action();
                }
            }
            catch
            {
                // 画面が閉じられている最中などは無視する
            }
        }
    }
}
