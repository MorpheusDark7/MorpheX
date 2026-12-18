using System.Drawing;
using System.Runtime.InteropServices;

namespace MorpheX.Core.Detection;

public sealed class FullscreenDetector
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    // Snapped windows can cover a display together even if none is maximized.
    internal static bool IsCovered(Rectangle area)
    {
        if (area.Width <= 0 || area.Height <= 0) return false;
        var remaining = new List<Rectangle> { area };
        Desktop.NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!Desktop.NativeMethods.IsWindowVisible(hwnd) || Desktop.NativeMethods.IsIconic(hwnd) ||
                !Desktop.NativeMethods.GetWindowRect(hwnd, out var bounds) ||
                !area.IntersectsWith(bounds.ToRectangle()) || IsIgnoredWindow(hwnd)) return true;
            SubtractWindow(remaining, bounds.ToRectangle());
            return remaining.Count > 0;
        }, IntPtr.Zero);
        return remaining.Count == 0;
    }

    internal static void SubtractWindow(List<Rectangle> remaining, Rectangle window)
    {
        void Add(int left, int top, int right, int bottom)
        {
            if (left < right && top < bottom) remaining.Add(Rectangle.FromLTRB(left, top, right, bottom));
        }
        for (int i = remaining.Count - 1; i >= 0; i--)
        {
            var r = remaining[i];
            var cut = Rectangle.Intersect(r, window);
            if (cut.Width <= 0 || cut.Height <= 0) continue;
            remaining.RemoveAt(i);
            Add(r.Left, r.Top, r.Right, cut.Top);
            Add(r.Left, cut.Bottom, r.Right, r.Bottom);
            Add(r.Left, cut.Top, cut.Left, cut.Bottom);
            Add(cut.Right, cut.Top, r.Right, cut.Bottom);
        }
    }

    public bool Check(Rectangle monitorBounds, Rectangle workArea, IntPtr monitorHandle,
                      out bool isFullscreen, out bool isMaximized)
    {
        isFullscreen = false;
        isMaximized = false;

        var fgWindow = Desktop.NativeMethods.GetForegroundWindow();
        if (fgWindow != IntPtr.Zero && !IsIgnoredWindow(fgWindow))
        {
            var fgMonitor = Desktop.NativeMethods.MonitorFromWindow(fgWindow,
                Desktop.NativeMethods.MONITOR_DEFAULTTONEAREST);

            if (fgMonitor == monitorHandle)
            {
                EvaluateWindow(fgWindow, monitorBounds, workArea, out isFullscreen, out isMaximized);
                if (isFullscreen || isMaximized)
                {
                    return true;
                }
            }
        }

        bool foundFullscreen = false;
        bool foundMaximized = false;

        Desktop.NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!Desktop.NativeMethods.IsWindowVisible(hWnd) || Desktop.NativeMethods.IsIconic(hWnd))
                return true;

            if (IsIgnoredWindow(hWnd))
                return true;

            var hMon = Desktop.NativeMethods.MonitorFromWindow(hWnd,
                Desktop.NativeMethods.MONITOR_DEFAULTTONEAREST);

            if (hMon != monitorHandle)
                return true;

            if (!Desktop.NativeMethods.GetWindowRect(hWnd, out var wr))
                return true;

            int width = wr.Right - wr.Left;
            int height = wr.Bottom - wr.Top;
            if (width < 150 || height < 150)
                return true;

            EvaluateWindow(hWnd, monitorBounds, workArea, out foundFullscreen, out foundMaximized);
            if (foundFullscreen || foundMaximized)
                return false;

            return true;
        }, IntPtr.Zero);

        isFullscreen = foundFullscreen;
        isMaximized = foundMaximized;
        return true;
    }

    private static void EvaluateWindow(IntPtr hWnd, Rectangle monitorBounds, Rectangle workArea,
                                       out bool fullscreen, out bool maximized)
    {
        fullscreen = false;
        maximized = false;

        if (!Desktop.NativeMethods.GetWindowRect(hWnd, out var windowRect))
            return;

        var winBounds = windowRect.ToRectangle();

        fullscreen = winBounds.Left <= monitorBounds.Left &&
                     winBounds.Top <= monitorBounds.Top &&
                     winBounds.Right >= monitorBounds.Right &&
                     winBounds.Bottom >= monitorBounds.Bottom;

        if (fullscreen)
        {
            maximized = true;
            return;
        }

        if (Desktop.NativeMethods.IsZoomed(hWnd))
        {
            maximized = true;
            return;
        }

        var style = Desktop.NativeMethods.GetWindowLong(hWnd, Desktop.NativeMethods.GWL_STYLE);
        const int WS_MAXIMIZE = 0x01000000;
        if ((style & WS_MAXIMIZE) != 0)
        {
            maximized = true;
            return;
        }

        if (winBounds.Left <= workArea.Left + 10 &&
            winBounds.Top <= workArea.Top + 10 &&
            winBounds.Right >= workArea.Right - 10 &&
            winBounds.Bottom >= workArea.Bottom - 10)
        {
            maximized = true;
        }
    }

    private static bool IsIgnoredWindow(IntPtr hWnd)
    {
        const int cloaked = 14;
        return ShellWindowHelper.IsShellOrDesktopWindow(hWnd) ||
            (DwmGetWindowAttribute(hWnd, cloaked, out int hidden, sizeof(int)) == 0 && hidden != 0);
    }
}
