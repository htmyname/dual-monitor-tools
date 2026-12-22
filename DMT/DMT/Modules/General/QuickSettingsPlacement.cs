// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.IO;
	using System.Runtime.InteropServices;
	using System.Windows.Forms;
	using DMT.Library.PInvoke;

	// Windows may open the native Quick Settings flyout on the primary display
	// even when the user activates the button on a secondary taskbar.
	sealed class QuickSettingsPlacement : IDisposable
	{
		readonly Timer _settle = new Timer { Interval = 180 };
		readonly WinEvent _callback;
		IntPtr _hook;
		string _destination;

		public QuickSettingsPlacement()
		{
			_callback = OnForeground;
			_settle.Tick += delegate { _settle.Stop(); PositionQuickSettings(); };
		}

		public void Start()
		{
			if (_hook == IntPtr.Zero) _hook = SetWinEventHook(3, 3, IntPtr.Zero, _callback, 0, 0, 2);
		}

		public void Stop()
		{
			_settle.Stop();
			if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
			_hook = IntPtr.Zero;
		}

		public void Dispose() { Stop(); _settle.Dispose(); }

		void OnForeground(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (hook != _hook || window == IntPtr.Zero) return;
			var point = System.Windows.Forms.Cursor.Position;
			var screen = Screen.FromPoint(point);
			if (screen.Primary) return;
			IntPtr bar = GetAncestor(NativeMethods.WindowFromPoint(new NativeMethods.POINT { x = point.X, y = point.Y }), 2);
			var name = new System.Text.StringBuilder(64);
			NativeMethods.GetClassName(bar, name, name.Capacity);
			if (name.ToString() != "Shell_SecondaryTrayWnd") return;
			_destination = screen.DeviceName;
			_settle.Start();
		}

		void PositionQuickSettings()
		{
			IntPtr window = NativeMethods.GetForegroundWindow();
			if (window == IntPtr.Zero || _hook == IntPtr.Zero) return;
			var name = new System.Text.StringBuilder(64);
			NativeMethods.GetClassName(window, name, name.Capacity);
			if (name.ToString() != "ControlCenterWindow") return;
			uint pid;
			NativeMethods.GetWindowThreadProcessId(window, out pid);
			if (!string.Equals(Path.GetFileName(NotificationSender.ImagePath(pid)), "ShellHost.exe",
				StringComparison.OrdinalIgnoreCase)) return;

			Screen source = Screen.FromHandle(window);
			Screen target = Array.Find(Screen.AllScreens, screen => screen.DeviceName == _destination);
			NativeMethods.RECT rect;
			if (target == null || source.DeviceName == target.DeviceName || !NativeMethods.GetWindowRect(window, out rect)) return;
			var area = target.WorkingArea;
			int width = Math.Min(area.Width, (rect.right - rect.left) * NotificationWatcher.Dpi(target) / NotificationWatcher.Dpi(source));
			if (width > 0 && window == NativeMethods.GetForegroundWindow())
				SetWindowPos(window, IntPtr.Zero, area.Right - width, area.Top, width, area.Height, 0x4214);
		}

		[DllImport("user32.dll")]
		static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
		[DllImport("user32.dll")]
		static extern IntPtr GetAncestor(IntPtr window, int flags);
		delegate void WinEvent(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time);
		[DllImport("user32.dll")]
		static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint pid, uint tid, uint flags);
		[DllImport("user32.dll")]
		static extern bool UnhookWinEvent(IntPtr hook);
	}
}
