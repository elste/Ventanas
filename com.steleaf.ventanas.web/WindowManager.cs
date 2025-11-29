using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
using com.steleaf.ventanas.web.Models;

namespace com.steleaf.ventanas.web
{
    public static class WindowManager
    {
        public static IReadOnlyList<WindowInfo> GetOpenWindows(
            bool onlyVisible = true,
            bool skipEmptyTitles = true,
            bool onlyUserApplications = false)
        {
            List<WindowInfo> list = new List<WindowInfo>();
            nint shellWindow = Win32.GetShellWindow();
            int currentSessionId = -1;
            try { currentSessionId = Process.GetCurrentProcess().SessionId; } catch { }

            // Known process names/class names to exclude (system hosts, settings, etc.).
            HashSet<string> excludedProcessNames = new(StringComparer.OrdinalIgnoreCase)
            {
                "ApplicationFrameHost",
                "TextInputHost",
                "SystemSettings",
                "ShellExperienceHost",
                "LogonUI",
                "LockApp"
            };

            HashSet<string> excludedClassNames = new(StringComparer.OrdinalIgnoreCase)
            {
                "ApplicationFrameWindow",
                "Windows.UI.Core.CoreWindow",
                "Windows.UI.Input.InputSite",
                "TextInputHost",
                "Shell_TrayWnd"
            };

            Win32.EnumWindows((hWnd, lParam) =>
            {
                if (hWnd == shellWindow) return true;
                if (onlyVisible && !Win32.IsWindowVisible(hWnd)) return true;

                // Exclude windows that have an owner (owned windows are often tool or system windows)
                if (Win32.GetWindow(hWnd, Win32.GW_OWNER) != IntPtr.Zero) return true;

                // Exclude child windows
                try
                {
                    nint stylePtr = Win32.GetWindowLongPtr(hWnd, Win32.GWL_STYLE);
                    long style = stylePtr.ToInt64();
                    if ((style & Win32.WS_CHILD) != 0) return true;
                }
                catch
                {
                    // ignore failures retrieving styles
                }

                // Exclude by class name if matches known system/class hosts
                try
                {
                    StringBuilder classSb = new(256);
                    if (Win32.GetClassName(hWnd, classSb, classSb.Capacity) > 0)
                    {
                        string className = classSb.ToString();
                        if (!string.IsNullOrEmpty(className) && excludedClassNames.Contains(className))
                            return true;
                    }
                }
                catch { }

                int length = Win32.GetWindowTextLength(hWnd);
                if (skipEmptyTitles && length == 0) return true;

                StringBuilder sb = new(length + 1);
                Win32.GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (skipEmptyTitles && string.IsNullOrWhiteSpace(title)) return true;

                Win32.GetWindowThreadProcessId(hWnd, out int pid);

                string processName = string.Empty;
                try
                {
                    using Process proc = Process.GetProcessById(pid);

                    // If requested, only include processes running in the same interactive session
                    if (onlyUserApplications && currentSessionId >= 0)
                    {
                        try
                        {
                            if (proc.SessionId != currentSessionId) return true;
                        }
                        catch
                        {
                            return true;
                        }
                    }

                    processName = proc.ProcessName;

                    // Exclude known system process names
                    if (excludedProcessNames.Contains(processName)) return true;
                }
                catch
                {
                    // Process may have exited or be inaccessible; ignore.
                    return true;
                }

                // Try to obtain icon and convert to PNG base64 (may be null)
                Icon? icon = TryGetIcon(hWnd);
                string? iconBase64 = IconToPngBase64(icon);

                var wi = new WindowInfo(
                    Handle: hWnd.ToInt64(),
                    ProcessId: pid,
                    ProcessName: processName,
                    Title: title,
                    IconPngBase64: iconBase64);
                list.Add(wi);
                return true;
            }, IntPtr.Zero);

            list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        // Convert an Icon to a PNG and return base64 string. Destroys native icon handle and disposes Icon.
        public static string? IconToPngBase64(Icon? icon)
        {
            if (icon is null) return null;

            try
            {
                using Bitmap bmp = icon.ToBitmap();

                // Destroy native handle if present (best-effort)
                try
                {
                    IntPtr nativeHandle = icon.Handle;
                    if (nativeHandle != IntPtr.Zero)
                    {
                        Win32.DestroyIcon(nativeHandle);
                    }
                }
                catch
                {
                    // ignore
                }

                try { icon.Dispose(); } catch { }

                using MemoryStream ms = new();
                bmp.Save(ms, ImageFormat.Png);
                byte[] pngBytes = ms.ToArray();
                return Convert.ToBase64String(pngBytes);
            }
            catch
            {
                try { icon.Dispose(); } catch { }
                return null;
            }
        }

        public static Icon? TryGetIcon(IntPtr hWnd)
        {
            IntPtr hIcon = IntPtr.Zero;

            // WM_GETICON attempts.
            hIcon = Win32.SendMessage(hWnd, Win32.WM_GETICON, (IntPtr)Win32.ICON_SMALL2, IntPtr.Zero);
            if (hIcon == IntPtr.Zero)
                hIcon = Win32.SendMessage(hWnd, Win32.WM_GETICON, (IntPtr)Win32.ICON_SMALL, IntPtr.Zero);
            if (hIcon == IntPtr.Zero)
                hIcon = Win32.SendMessage(hWnd, Win32.WM_GETICON, (IntPtr)Win32.ICON_BIG, IntPtr.Zero);

            // Class fallbacks.
            if (hIcon == IntPtr.Zero)
                hIcon = Win32.GetClassLongPtr(hWnd, Win32.GCL_HICON);
            if (hIcon == IntPtr.Zero)
                hIcon = Win32.GetClassLongPtr(hWnd, Win32.GCL_HICONSM);

            if (hIcon == IntPtr.Zero)
                return null;

            // Copy the icon so we own the handle.
            IntPtr copy = Win32.CopyIcon(hIcon);
            if (copy == IntPtr.Zero) return null;

            // Create managed Icon. Caller should dispose (see helper below).
            return Icon.FromHandle(copy);
        }

        // Optional helper to persist icon safely to .ico file and release native handle.
        public static void SaveIcon(WindowInfo window, string filePath)
        {
            if (window.IconPngBase64 is null) return;
            byte[] bytes = Convert.FromBase64String(window.IconPngBase64);
            using FileStream fs = File.Create(filePath);
            fs.Write(bytes, 0, bytes.Length);
        }

        // New helper: focus a window (restore if minimized, then set foreground)
        public static bool FocusWindow(long handle)
        {
            nint hWnd = new(handle);
            if (hWnd == IntPtr.Zero) return false;

            // Try to restore if minimized, then set foreground
            const int SW_RESTORE = 9;
            Win32.ShowWindow(hWnd, SW_RESTORE);
            return Win32.SetForegroundWindow(hWnd);
        }

        // New helper: move a window by dx,dy (relative move)
        public static bool MoveWindowBy(long handle, int dx, int dy)
        {
            nint hWnd = new(handle);
            if (hWnd == IntPtr.Zero) return false;

            if (!Win32.GetWindowRect(hWnd, out Win32.RECT rect)) return false;

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            int newX = rect.Left + dx;
            int newY = rect.Top + dy;

            // SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10
            const uint SWP_NOZORDER = 0x0004;
            const uint SWP_NOACTIVATE = 0x0010;

            return Win32.SetWindowPos(hWnd, IntPtr.Zero, newX, newY, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        // New method: move a window to a specific monitor by index
        public static bool MoveWindowToMonitor(IntPtr hWnd, int monitorIndex)
        {
            if (hWnd == IntPtr.Zero) return false;

            List<Win32.RECT> monitors = new List<Win32.RECT>();
            Win32.MonitorEnumProc callback = (IntPtr hMonitor, IntPtr hdcMonitor, ref Win32.RECT lprcMonitor, IntPtr data) =>
            {
                Win32.MONITORINFO mi = new Win32.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(Win32.MONITORINFO));
                if (Win32.GetMonitorInfo(hMonitor, ref mi))
                {
                    monitors.Add(mi.rcWork);
                }
                else
                {
                    monitors.Add(lprcMonitor);
                }
                return true;
            };

            Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);

            if (monitorIndex < 0 || monitorIndex >= monitors.Count) return false;

            Win32.RECT target = monitors[monitorIndex];

            int targetWidth = target.Right - target.Left;
            int targetHeight = target.Bottom - target.Top;

            // First, move/resize window to the work area of the target monitor so subsequent maximize uses that monitor
            const uint SWP_NOZORDER = 0x0004;
            const uint SWP_SHOWWINDOW = 0x0040;
            bool moved = Win32.SetWindowPos(hWnd, IntPtr.Zero, target.Left, target.Top, targetWidth, targetHeight, SWP_NOZORDER | SWP_SHOWWINDOW);

            // Ensure window is not minimized
            Win32.ShowWindow(hWnd, Win32.SW_RESTORE);

            // Try to set WINDOWPLACEMENT so maximize occurs on the target monitor
            try
            {
                if (Win32.GetWindowPlacement(hWnd, out Win32.WINDOWPLACEMENT wp))
                {
                    // Ensure length is set
                    wp.length = Marshal.SizeOf(typeof(Win32.WINDOWPLACEMENT));

                    // Set normal position to target work area
                    wp.rcNormalPosition = target;

                    // Set ptMaxPosition to target origin so maximized position is on the correct monitor
                    wp.ptMaxPosition.X = target.Left;
                    wp.ptMaxPosition.Y = target.Top;

                    // Request maximized state
                    wp.showCmd = Win32.SW_MAXIMIZE;

                    if (Win32.SetWindowPlacement(hWnd, ref wp))
                    {
                        Win32.SetForegroundWindow(hWnd);
                        return moved;
                    }
                }
            }
            catch
            {
                // ignore and fallback
            }

            // Fallback: send WM_SYSCOMMAND SC_MAXIMIZE
            Win32.SendMessage(hWnd, Win32.WM_SYSCOMMAND, new IntPtr(Win32.SC_MAXIMIZE), IntPtr.Zero);
            Win32.SetForegroundWindow(hWnd);

            return moved;
        }

        // New helper: get monitor count
        public static int GetMonitorCount()
        {
            int count = 0;
            Win32.MonitorEnumProc callback = (IntPtr hMonitor, IntPtr hdcMonitor, ref Win32.RECT lprcMonitor, IntPtr data) =>
            {
                count++;
                return true;
            };
            Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            return count;
        }

        private static class Win32
        {
            internal delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

            internal const uint WM_GETICON = 0x007F;
            internal const int ICON_SMALL = 0;
            internal const int ICON_BIG = 1;
            internal const int ICON_SMALL2 = 2;

            internal const int GCL_HICON = -14;
            internal const int GCL_HICONSM = -34;

            internal const int GWL_STYLE = -16;
            internal const uint WS_CHILD = 0x40000000;
            internal const int GW_OWNER = 4;

            [DllImport("user32.dll")]
            internal static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern int GetWindowTextLength(IntPtr hWnd);

            [DllImport("user32.dll")]
            internal static extern bool IsWindowVisible(IntPtr hWnd);

            [DllImport("user32.dll")]
            internal static extern IntPtr GetShellWindow();

            [DllImport("user32.dll")]
            internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern IntPtr CopyIcon(IntPtr hIcon);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool DestroyIcon(IntPtr hIcon);

            [DllImport("user32.dll")]
            internal static extern bool SetForegroundWindow(IntPtr hWnd);

            [DllImport("user32.dll")]
            internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern IntPtr GetWindow(IntPtr hWnd, int uCmd);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

            [StructLayout(LayoutKind.Sequential)]
            internal struct RECT
            {
                public int Left;
                public int Top;
                public int Right;
                public int Bottom;
            }

            // Monitor APIs
            internal delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

            [DllImport("user32.dll")]
            internal static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

            [StructLayout(LayoutKind.Sequential)]
            internal struct MONITORINFO
            {
                public int cbSize;
                public RECT rcMonitor;
                public RECT rcWork;
                public uint dwFlags;
            }

            internal const uint SC_MAXIMIZE = 0xF030;
            internal const uint WM_SYSCOMMAND = 0x0112;

            // Show window commands
            internal const int SW_RESTORE = 9;
            internal const int SW_MAXIMIZE = 3;

            [StructLayout(LayoutKind.Sequential)]
            internal struct POINT
            {
                public int X;
                public int Y;
            }

            [StructLayout(LayoutKind.Sequential)]
            internal struct WINDOWPLACEMENT
            {
                public int length;
                public int flags;
                public int showCmd;
                public POINT ptMinPosition;
                public POINT ptMaxPosition;
                public RECT rcNormalPosition;
            }

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool GetWindowPlacement(IntPtr hWnd, out WINDOWPLACEMENT lpwndpl);

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool SetWindowPlacement(IntPtr hWnd, [In] ref WINDOWPLACEMENT lpwndpl);

        }
    }
}
