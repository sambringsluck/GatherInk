using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace GatherInk;

internal static class Win
{
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] internal static extern nint GetClipboardOwner();
    [DllImport("user32")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32")] internal static extern bool AddClipboardFormatListener(nint hwnd);
    [DllImport("user32")] internal static extern bool RemoveClipboardFormatListener(nint hwnd);
    [DllImport("user32")] internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("wtsapi32")] internal static extern bool WTSRegisterSessionNotification(nint hwnd, uint flags);
    [DllImport("wtsapi32")] internal static extern bool WTSUnRegisterSessionNotification(nint hwnd);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32")] internal static extern bool DestroyIcon(nint icon);

    public static bool Safe(nint window, string exclusions)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out uint pid) == 0 ||
            pid == Environment.ProcessId) return false;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return !Guard.Blocked(p.ProcessName, exclusions);
        }
        catch { return false; } // fail closed when a process exits or is inaccessible
    }
}

internal readonly record struct Selection(bool Blocked, Rectangle Bounds, string? Text)
{
    // Do not let a non-responsive provider stall the tray or fill the thread pool.
    static readonly SemaphoreSlim providers = new(2);
    public static async Task<Selection> Inspect(bool needText, string exclusions)
    {
        if (!providers.Wait(0)) return new(true, default, null);
        var query = Task.Run(() =>
        {
            try { return Read(needText, exclusions); }
            catch { return new Selection(true, default, null); }
            finally { providers.Release(); }
        });
        try { return await query.WaitAsync(TimeSpan.FromMilliseconds(750)); }
        catch (TimeoutException) { return new(true, default, null); }
    }

    static Selection Read(bool needText, string exclusions)
    {
        var focus = AutomationElement.FocusedElement;
        if (focus == null || focus.Current.IsPassword) return new(true, default, null);
        using var source = Process.GetProcessById(focus.Current.ProcessId);
        if (Guard.Blocked(source.ProcessName, exclusions)) return new(true, default, null);
        // Only inspect the focused element and its ancestors, never enumerate page content.
        for (int depth = 0; depth < 6 && focus != null; depth++, focus = TreeWalker.ControlViewWalker.GetParent(focus))
        {
            if (focus.Current.IsPassword) return new(true, default, null);
            if (!focus.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) continue;
            var ranges = ((TextPattern)pattern).GetSelection();
            if (ranges.Length > 1) return new(true, default, null);
            if (ranges.Length == 0) continue;
            var range = ranges[0];
            if (range.CompareEndpoints(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,
                range, System.Windows.Automation.Text.TextPatternRangeEndpoint.End) == 0) continue;
            string? content = needText ? range.GetText(Draft.Limit + 1) : null;
            Rectangle anchor = default;
            try
            {
                var boxes = range.GetBoundingRectangles();
                if (boxes.Length > 0)
                {
                    var box = boxes[^1];
                    if (box.Width is > 0 and < 30000 && box.Height is > 0 and < 500)
                        anchor = new((int)box.X, (int)box.Y, (int)Math.Ceiling(box.Width), (int)Math.Ceiling(box.Height));
                }
            }
            catch { /* a text provider may have no screen geometry */ }
            return new(false, anchor, content);
        }
        return new(false, default, null);
    }
}

internal static class Board
{
    const uint Unicode = 13, Files = 15;
    [DllImport("user32")] static extern bool OpenClipboard(nint hwnd);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32")] static extern nint GetClipboardData(uint format);
    [DllImport("user32")] static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string format);
    [DllImport("kernel32")] static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32")] static extern nint GlobalFree(nint data);
    [DllImport("kernel32")] static extern nint GlobalLock(nint data);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint data);
    [DllImport("kernel32")] static extern nuint GlobalSize(nint data);
    static readonly uint Exclude = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    static readonly uint History = RegisterClipboardFormat("CanIncludeInClipboardHistory");
    static readonly uint Cloud = RegisterClipboardFormat("CanUploadToCloudClipboard");

    static bool Restricted(uint format)
    {
        if (format == 0) return true;
        if (!IsClipboardFormatAvailable(format)) return false;
        var mem = GetClipboardData(format);
        if (mem == 0 || GlobalSize(mem) < 4) return true;
        var address = GlobalLock(mem);
        if (address == 0) return true;
        try { return Marshal.ReadInt32(address) != 1; }
        finally { GlobalUnlock(mem); }
    }

    public static string? Read(uint version, string exclusions)
    {
        for (int i = 0; i < 6; i++)
        {
            if (!OpenClipboard(0)) { Thread.Sleep(12); continue; }
            try
            {
                if (Win.GetClipboardSequenceNumber() != version || !Win.Safe(Win.GetClipboardOwner(), exclusions) ||
                    Exclude == 0 || IsClipboardFormatAvailable(Exclude) || IsClipboardFormatAvailable(Files) ||
                    !IsClipboardFormatAvailable(Unicode) || Restricted(History) || Restricted(Cloud)) return null;
                var data = GetClipboardData(Unicode);
                if (data == 0) return null;
                var bytes = GlobalSize(data);
                if (bytes < 2 || bytes > (Draft.Limit + 128) * 2) return null;
                var ptr = GlobalLock(data);
                if (ptr == 0) return null;
                try
                {
                    string raw = Marshal.PtrToStringUni(ptr, (int)bytes / 2)!;
                    int end = raw.IndexOf('\0');
                    return end > 0 ? raw[..end] : null;
                }
                finally { GlobalUnlock(data); }
            }
            finally { CloseClipboard(); }
        }
        return null;
    }

    static nint Allocate(string text)
    {
        nint data = GlobalAlloc(0x42, checked((nuint)((text.Length + 1) * 2))); // MOVEABLE + ZEROINIT
        if (data == 0) return 0;
        nint address = GlobalLock(data);
        if (address == 0) { GlobalFree(data); return 0; }
        try { Marshal.Copy(text.ToCharArray(), 0, address, text.Length); }
        finally { GlobalUnlock(data); }
        return data;
    }

    public static bool Write(nint host, uint expected, string text)
    {
        if (Exclude == 0 || !Guard.Usable(text)) return false;
        nint data = Allocate(text), privacy = Allocate("1");
        try
        {
            if (data == 0 || privacy == 0) return false;
            for (int i = 0; i < 5 ; i++)
            {
                if (!OpenClipboard(host)) { Thread.Sleep(8); continue; }
                try
                {
                    // Compare while locked so a late UIA response never replaces a newer copy.
                    if (expected != Win.GetClipboardSequenceNumber() || !EmptyClipboard()) return false;
                    if (SetClipboardData(Exclude, privacy) == 0) return false;
                    privacy = 0; // Windows now owns the handle
                    if (SetClipboardData(Unicode, data) == 0) return false;
                    data = 0;
                    return true;
                }
                finally { CloseClipboard(); }
            }
            return false;
        }
        finally
        {
            if (data != 0) GlobalFree(data);
            if (privacy != 0) GlobalFree(privacy);
        }
    }
}
