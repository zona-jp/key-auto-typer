using System;

namespace KeyAutoTyper.Core
{
    /// <summary>
    /// 自動入力の終了条件。
    /// 「回数指定」「停止するまで」以外（時間指定など）を足す場合は、
    /// このインターフェースの実装を追加するだけでエンジン側は変更不要。
    /// </summary>
    public interface IStopCondition
    {
        /// <summary>終了条件を満たしたか。</summary>
        bool IsCompleted(int sentCount, TimeSpan elapsed);

        /// <summary>画面表示用の説明。</summary>
        string Describe();
    }

    /// <summary>停止操作があるまで無制限に続ける。</summary>
    public sealed class InfiniteStopCondition : IStopCondition
    {
        public bool IsCompleted(int sentCount, TimeSpan elapsed) { return false; }
        public string Describe() { return "停止するまで続ける"; }
    }

    /// <summary>指定回数を入力したら終了する。</summary>
    public sealed class CountStopCondition : IStopCondition
    {
        public CountStopCondition(int maxCount)
        {
            if (maxCount < 1) throw new ArgumentOutOfRangeException("maxCount");
            MaxCount = maxCount;
        }

        public int MaxCount { get; private set; }

        public bool IsCompleted(int sentCount, TimeSpan elapsed) { return sentCount >= MaxCount; }
        public string Describe() { return MaxCount + " 回"; }
    }

    /// <summary>
    /// 指定時間が経過したら終了する。（将来拡張用: 現時点では UI から未使用）
    /// </summary>
    public sealed class DurationStopCondition : IStopCondition
    {
        public DurationStopCondition(TimeSpan duration)
        {
            if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException("duration");
            Duration = duration;
        }

        public TimeSpan Duration { get; private set; }

        public bool IsCompleted(int sentCount, TimeSpan elapsed) { return elapsed >= Duration; }
        public string Describe() { return Duration.TotalSeconds + " 秒間"; }
    }

    /// <summary>
    /// 複数条件のいずれかを満たしたら終了する。（将来拡張用: 回数 + 時間 の併用など）
    /// </summary>
    public sealed class AnyOfStopCondition : IStopCondition
    {
        private readonly IStopCondition[] _conditions;

        public AnyOfStopCondition(params IStopCondition[] conditions)
        {
            _conditions = conditions ?? new IStopCondition[0];
        }

        public bool IsCompleted(int sentCount, TimeSpan elapsed)
        {
            foreach (var c in _conditions)
            {
                if (c.IsCompleted(sentCount, elapsed)) return true;
            }
            return false;
        }

        public string Describe()
        {
            return string.Join(" または ", Array.ConvertAll(_conditions, c => c.Describe()));
        }
    }
}
