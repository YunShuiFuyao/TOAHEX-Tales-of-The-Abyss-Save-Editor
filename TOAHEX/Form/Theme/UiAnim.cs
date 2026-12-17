using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>统一动画驱动：一个 ~60fps 计时器驱动若干并行动画。每个动画的 tick 接收 0..1 的进度，结束时必有一次 p=1。</summary>
    internal static class UiAnim
    {
        private static Timer _timer;
        private static readonly Stopwatch _clock = new Stopwatch();
        private static readonly List<Job> _jobs = new List<Job>();
        public static bool Enabled = true;

        private class Job
        {
            public double Start;
            public double Duration;
            public Action<double> Tick;
            public bool Done;
        }

        /// <summary>启动动画；durationMs 为时长，tick(p) 中 p 从 0 到 1。</summary>
        public static void Run(double durationMs, Action<double> tick)
        {
            if (tick == null) return;
            if (!Enabled || durationMs <= 0 || !SystemInformation.UserInteractive)
            {
                try { tick(1.0); } catch { }
                return;
            }
            EnsureTimer();
            var job = new Job { Start = _clock.Elapsed.TotalMilliseconds, Duration = durationMs, Tick = tick };
            _jobs.Add(job);
        }

        private static void EnsureTimer()
        {
            if (_timer != null) return;
            _clock.Start();
            _timer = new Timer { Interval = 15 };
            _timer.Tick += (s, e) => Step();
            _timer.Start();
        }

        private static void Step()
        {
            if (_jobs.Count == 0) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            Job[] copy = _jobs.ToArray();
            foreach (var j in copy)
            {
                if (j.Done) continue;
                double p = j.Duration <= 0 ? 1.0 : Math.Min(1.0, (now - j.Start) / j.Duration);
                try { j.Tick(p); } catch { j.Done = true; }
                if (p >= 1.0) j.Done = true;
            }
            _jobs.RemoveAll(j => j.Done);
        }

        // ---------- 缓动函数 ----------
        public static float EaseOutCubic(float t)
        {
            t = Clamp01(t); float u = 1f - t; return 1f - u * u * u;
        }

        /// <summary>回弹缓动：t=1 时回到 1，且中途会略微越过 1（果冻感）。</summary>
        public static float EaseOutBack(float t, float s = 1.70158f)
        {
            t = Clamp01(t); float u = t - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }

        public static float Clamp01(float t) { return t < 0f ? 0f : (t > 1f ? 1f : t); }
    }
}
