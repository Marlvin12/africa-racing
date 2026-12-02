// FZ-PREP / BP P1-5, WL #12 (F2): one toast on screen, a priority queue, collapsed repeats. Plain C# (no UnityEngine),
// so Tests/ForzaLogicTests.cs runs it headless. RaceHUD owns one ToastQueue, implements IToastView with its existing
// Toast widget, and calls Tick(Time.unscaledTime) every frame.
//
// Rules
//   * Priority FinalLap (3) > FastestLap (2) > NewRecord (1) > Callout (0). Equal priority = first in, first out.
//   * One visible. A higher-priority push preempts the visible toast; a preempted FastestLap/NewRecord goes back to the
//     head of its priority with its remaining time (≥ MinRequeueSeconds); a preempted Callout is dropped (it is stale).
//   * Repeats collapse: a push with the same title+sub as the visible toast restarts its timer and bumps Count ("×2");
//     the same as a queued toast bumps that one instead of adding a second.
//   * Duration = the seconds provider (AccessibilitySettings.NotifySeconds: 2/4/6) at the moment the toast shows.
//   * Callouts waiting longer than CalloutMaxWait are dropped. Hold (e.g. the last sector, WL #12) keeps everything
//     but FinalLap queued until released.
//   * KindFor(title) maps today's RaceHUD.ShowToast titles, so ShowToast(title, sub, accent) can keep its signature.
// Accent is opaque here (RaceHUD stores its Color; boxing is fine at toast rates).
using System;
using System.Collections.Generic;

public enum ToastKind { Callout = 0, NewRecord = 1, FastestLap = 2, FinalLap = 3 }

public sealed class ToastItem
{
    public ToastKind Kind;
    public string Title, Sub;
    public object Accent;
    public int Count = 1;
    /// <summary>Seconds left on screen (set when shown, kept when preempted).</summary>
    public float Remaining = -1f;
    public float QueuedAt;
    /// <summary>"SUB" or "SUB  ×3" for a collapsed repeat.</summary>
    public string SubWithCount => Count > 1 ? (string.IsNullOrEmpty(Sub) ? "×" + Count : Sub + "  ×" + Count) : Sub;
    public bool Same(string title, string sub) => Title == title && (Sub ?? "") == (sub ?? "");
}

/// <summary>What RaceHUD implements (a thin wrapper around its Toast widget).</summary>
public interface IToastView
{
    /// <summary>Show (or re-show after a collapse) this toast; refreshed = same toast, new count/timer.</summary>
    void Show(ToastItem item, bool refreshed);
    void Hide();
}

public sealed class ToastQueue
{
    public const float CalloutMaxWait = 3f, MinRequeueSeconds = 1f;

    readonly IToastView view;
    readonly Func<float> seconds;
    readonly List<ToastItem> pending = new List<ToastItem>();
    float shownAt;

    public ToastItem Visible { get; private set; }
    public int PendingCount => pending.Count;
    /// <summary>True: only FinalLap may show; everything else waits (not dropped, except stale callouts).</summary>
    public bool Hold { get; set; }
    /// <summary>Total toasts shown (tests).</summary>
    public int ShownCount { get; private set; }

    public ToastQueue(IToastView view, Func<float> secondsProvider)
    {
        this.view = view;
        seconds = secondsProvider ?? (() => 4f);
    }

    public static ToastKind KindFor(string title)
    {
        switch (title)
        {
            case "FINAL LAP": return ToastKind.FinalLap;
            case "FASTEST LAP": return ToastKind.FastestLap;
            case "NEW LAP RECORD": case "PERSONAL BEST": case "NEW RECORD": return ToastKind.NewRecord;
            default: return ToastKind.Callout;
        }
    }

    public void Push(string title, string sub, object accent, float now) => Push(KindFor(title), title, sub, accent, now);

    public void Push(ToastKind kind, string title, string sub, object accent, float now)
    {
        if (Visible != null && Visible.Same(title, sub))
        {
            Visible.Count++; Visible.Accent = accent ?? Visible.Accent;
            Visible.Remaining = Duration(); shownAt = now;
            view?.Show(Visible, true);
            return;
        }
        foreach (var q in pending) if (q.Same(title, sub)) { q.Count++; return; }

        var item = new ToastItem { Kind = kind, Title = title, Sub = sub, Accent = accent, QueuedAt = now };
        if (Visible == null) { Enqueue(item, false); Tick(now); return; }
        if (kind > Visible.Kind && Allowed(kind))
        {
            var old = Visible;
            float left = old.Remaining - (now - shownAt);
            Visible = null;
            if (old.Kind != ToastKind.Callout && left >= MinRequeueSeconds) { old.Remaining = left; Enqueue(old, true); }
            ShowItem(item, now);
            return;
        }
        Enqueue(item, false);
    }

    /// <summary>Call every frame with unscaled time.</summary>
    public void Tick(float now)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
            if (pending[i].Kind == ToastKind.Callout && now - pending[i].QueuedAt > CalloutMaxWait) pending.RemoveAt(i);
        if (Visible != null && now - shownAt >= Visible.Remaining) { Visible = null; view?.Hide(); }
        if (Visible != null) return;
        for (int i = 0; i < pending.Count; i++)
        {
            if (!Allowed(pending[i].Kind)) continue;
            var next = pending[i]; pending.RemoveAt(i);
            ShowItem(next, now);
            return;
        }
    }

    /// <summary>Drop everything (race restart, results screen).</summary>
    public void Clear() { pending.Clear(); if (Visible != null) { Visible = null; view?.Hide(); } }

    bool Allowed(ToastKind k) => !Hold || k == ToastKind.FinalLap;

    float Duration() => Math.Max(0.5f, seconds());

    void ShowItem(ToastItem item, float now)
    {
        if (item.Remaining <= 0f) item.Remaining = Duration();
        Visible = item; shownAt = now; ShownCount++;
        view?.Show(item, false);
    }

    // Sorted by priority (high first); within a priority FIFO, or at its head when requeued after a preemption.
    void Enqueue(ToastItem item, bool head)
    {
        int i = 0;
        while (i < pending.Count && (pending[i].Kind > item.Kind || (!head && pending[i].Kind == item.Kind))) i++;
        pending.Insert(i, item);
    }
}
