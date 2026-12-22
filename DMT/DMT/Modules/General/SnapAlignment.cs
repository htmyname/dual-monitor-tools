// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Runtime.InteropServices;
	using System.Windows.Forms;
	using DMT.Library.PInvoke;
	using Rect = DMT.Library.PInvoke.NativeMethods.RECT;

	// Windows Snap can reuse an old work area even after Explorer has accepted
	// the new one. Check the final visible frame once the snap animation ends.
	sealed class SnapAlignment : IDisposable
	{
		const uint MoveEnd = 0x000B, LocationChanged = 0x800B;
		const uint ResizeFlags = 0x4216; // Async, no move, activation, Z order or owner changes.
		readonly Timer _settle = new Timer { Interval = 180 };
		readonly WinEvent _callback;
		readonly IDictionary<IntPtr, int> _bars;
		readonly HashSet<IntPtr> _pending = new HashSet<IntPtr>();
		IntPtr _move, _location, _lastWindow;
		int _lastAttempt;

		public SnapAlignment(IDictionary<IntPtr, int> bars)
		{
			_bars = bars;
			_callback = OnWindow;
			_settle.Tick += delegate
			{
				_settle.Stop();
				var windows = new List<IntPtr>(_pending);
				_pending.Clear();
				if (Control.MouseButtons == MouseButtons.None)
					foreach (var window in windows) Align(window);
			};
		}

		public void Start()
		{
			if (_move == IntPtr.Zero) _move = SetWinEventHook(MoveEnd, MoveEnd, IntPtr.Zero, _callback, 0, 0, 0);
			if (_location == IntPtr.Zero) _location = SetWinEventHook(LocationChanged, LocationChanged, IntPtr.Zero, _callback, 0, 0, 0);
		}

		void OnWindow(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (obj != 0 || child != 0 || window == IntPtr.Zero || _bars.Count == 0) return;
			// Keyboard snaps can skip move/size end. Snap Assist takes focus
			// before the final location event and can move multiple tiles.
			if (ev == LocationChanged && !IsWindowArranged(window)) return;
			if (hook != _location && hook != _move) return;
			_pending.Add(window);
			_settle.Start();
		}

		internal static int Correction(Rect screen, Rect work, Rect bar, int height, Rect frame, int dpi)
		{
			if (bar.left != screen.left || bar.right != screen.right || bar.bottom != screen.bottom ||
				bar.bottom - bar.top != height || work.bottom != bar.top || height <= 0 || dpi <= 0 ||
				frame.left < work.left - 1 || frame.right > work.right + 1 || frame.right <= frame.left ||
				frame.top < work.top - 1 || frame.top >= work.bottom || frame.top >= frame.bottom) return 0;
			int gap = bar.top - frame.bottom;
			int standard = (BarSize.Standard.Height * dpi + 48) / 96;
			// Accept a small rounding error or a tile still using the default
			// work area. Leave upper tiles and deliberate offsets alone.
			return Math.Abs(gap) <= (4 * dpi + 48) / 96 ||
				Math.Abs(frame.bottom - (screen.bottom - standard)) <= 1 ? gap : 0;
		}

		internal bool Align(IntPtr window)
		{
			if (!NativeMethods.IsWindowVisible(window) || IsIconic(window) || IsZoomed(window) ||
				!IsWindowArranged(window) || NativeMethods.GetParent(window) != IntPtr.Zero ||
				(NativeMethods.GetWindowLong(window, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOOLWINDOW) != 0 ||
				NotificationSender.IsCloaked(window)) return false;
			IntPtr monitor = MonitorFromWindow(window, 0);
			var info = new NativeMethods.MONITORINFOEX(0);
			if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info)) return false;
			foreach (var target in _bars)
			{
				Rect bar, raw, frame;
				if (MonitorFromWindow(target.Key, 0) != monitor || !NativeMethods.GetWindowRect(target.Key, out bar) ||
					!NativeMethods.GetWindowRect(window, out raw) || DwmGetWindowAttribute(window, 9, out frame, 16) != 0) continue;
				int gap = Correction(info.rcMonitor, info.rcWork, bar, target.Value, frame, GetDpiForWindow(target.Key));
				if (gap == 0 || raw.bottom - raw.top + gap <= 0) return false;
				int now = Environment.TickCount;
				if (window == _lastWindow && unchecked((uint)(now - _lastAttempt)) < 500) return false;
				_lastWindow = window;
				_lastAttempt = now;
				return SetWindowPos(window, IntPtr.Zero, 0, 0, raw.right - raw.left, raw.bottom - raw.top + gap, ResizeFlags);
			}
			return false;
		}

		public void Stop()
		{
			_settle.Stop();
			if (_move != IntPtr.Zero) UnhookWinEvent(_move);
			if (_location != IntPtr.Zero) UnhookWinEvent(_location);
			_pending.Clear();
			_move = _location = _lastWindow = IntPtr.Zero;
		}

		public void Dispose()
		{
			Stop();
			_settle.Dispose();
		}

		delegate void WinEvent(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time);
		[DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint pid, uint tid, uint flags);
		[DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
		[DllImport("user32.dll")] static extern bool IsWindowArranged(IntPtr window);
		[DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
		[DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
		[DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
		[DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr window);
		[DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect rect, int size);
		[DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
	}
}
