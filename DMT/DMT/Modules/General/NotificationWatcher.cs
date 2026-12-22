// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Drawing;
	using System.IO;
	using System.Runtime.InteropServices;
	using System.Text;
	using System.Threading;
	using System.Windows.Forms;
	using DMT.Library.Logging;
	using DMT.Library.PInvoke;

	// The shell resizes a shared, usually cloaked window as banners arrive and leave.
	// Watch geometry events outside the shell. Coalesce bursts, including our own move.
	sealed class NotificationWatcher : IDisposable
	{
		const uint LocationChange = 0x800B;
		const string CoreWindow = "Windows.UI.Core.CoreWindow";
		const uint MoveFlags = 0x4000 | 0x0200 | 0x0010 | 0x0004; // async, keep owner, activation and Z order
		readonly NotificationPlacement _placement;
		readonly ILogger _logger;
		readonly WinEvent _event;
		readonly StringBuilder _buffer = new StringBuilder(256);
		readonly System.Windows.Forms.Timer _settle = new System.Windows.Forms.Timer();
		string _title;
		IntPtr _hook;
		IntPtr _host;
		int _revision;
		int _lastMove;
		int _rapidMoves;
		bool _reading;
		bool _pending;
		Rectangle _requested;
		Rectangle _original;

		public NotificationWatcher(NotificationPlacement placement, ILogger logger)
		{
			_placement = placement;
			_logger = logger;
			_event = OnLocation;
			_settle.Tick += ReadSender;
		}

		public bool Running { get { return _hook != IntPtr.Zero; } }

		public void Start()
		{
			if (Running) return;
			string resource = @"@{" + Environment.GetFolderPath(Environment.SpecialFolder.Windows)
				+ @"\SystemResources\Windows.UI.ShellCommon\Windows.UI.ShellCommon.pri?ms-resource:///ActionCenter/AC_ToastCenter_Title}";
			_title = SHLoadIndirectString(resource, _buffer, (uint)_buffer.Capacity, IntPtr.Zero) == 0 ? _buffer.ToString() : "";
			_hook = SetWinEventHook(LocationChange, LocationChange, IntPtr.Zero, _event, 0, 0, 2);
			if (!Running) _logger.LogException("Notifications", new System.ComponentModel.Win32Exception());
		}

		public void Stop()
		{
			if (!Running) return;
			UnhookWinEvent(_hook);
			_hook = IntPtr.Zero;
			_settle.Stop();
			_pending = false;
			_revision++;
			if (!_requested.IsEmpty && IsBanner(_host) && Bounds(_host) == _requested &&
				Screen.FromRectangle(_original).Bounds.IntersectsWith(_original)) Move(_host, _original);
			_host = IntPtr.Zero;
			_requested = Rectangle.Empty;
		}

		bool IsBanner(IntPtr window)
		{
			if (NativeMethods.GetClassName(window, _buffer, _buffer.Capacity) != CoreWindow.Length ||
				_buffer.ToString() != CoreWindow) return false;
			uint pid;
			NativeMethods.GetWindowThreadProcessId(window, out pid);
			if (!string.Equals(Path.GetFileName(NotificationSender.ImagePath(pid)), "ShellExperienceHost.exe",
				StringComparison.OrdinalIgnoreCase)) return false;
			if (GetWindowText(window, _buffer, _buffer.Capacity) == 0) return false;
			string title = _buffer.ToString();
			return title == _title || title == "New notification" || title == "Notificación nueva" || title == "Nueva notificación";
		}

		static Rectangle Bounds(IntPtr window)
		{
			NativeMethods.RECT r;
			if (!NativeMethods.GetWindowRect(window, out r) || r.right <= r.left || r.bottom <= r.top ||
				!NativeMethods.IsWindowVisible(window) || NotificationSender.IsCloaked(window)) return Rectangle.Empty;
			return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
		}

		void OnLocation(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (!Running || hook != _hook || window == IntPtr.Zero || obj != 0 || child != 0) return;
			if (!IsBanner(window)) return;
			Rectangle bounds = Bounds(window);
			if (window == _host && bounds == _requested && !bounds.IsEmpty) return;
			_revision++;
			_host = window;
			_requested = Rectangle.Empty;
			_settle.Stop();
			_pending = !bounds.IsEmpty;
			if (_pending && !_reading) Schedule(35);
		}

		void Schedule(int milliseconds)
		{
			_settle.Interval = milliseconds;
			_settle.Start();
		}

		void ReadSender(object sender, EventArgs args)
		{
			_settle.Stop();
			if (!Running || !_pending || _reading) return;
			_reading = true;
			_pending = false;
			int revision = _revision;
			IntPtr window = _host;
			bool follow = _placement.Follow;
			var rules = new List<NotificationRule>(_placement.Rules);
			var ui = SynchronizationContext.Current;
			ThreadPool.QueueUserWorkItem(delegate
			{
				string name = "";
				string device = null;
				try
				{
					name = NotificationSender.Read(window);
					if (follow && !string.IsNullOrEmpty(name))
					{
						var rule = rules.Find(r => string.Equals(r.Sender, name, StringComparison.OrdinalIgnoreCase));
						device = NotificationSender.WindowDisplay(name, rule == null ? null : rule.ProcessName);
					}
				}
				catch (Exception)
				{
					// The banner or the app can disappear during UI Automation. Use the fallback.
				}
				try { ui.Post(delegate { Apply(window, revision, name, device); }, null); }
				catch (InvalidOperationException) { } // UI has shut down
			});
		}

		void Apply(IntPtr window, int revision, string sender, string device)
		{
			_reading = false;
			if (!Running) return;
			if (_pending) { Schedule(35); return; }
			if (revision != _revision || window != _host || !IsBanner(window)) return;
			Rectangle bounds = Bounds(window);
			if (bounds.IsEmpty) return;
			Rectangle next = _placement.Place(bounds, sender, device);
			if (bounds == next) return;
			// Stop a race if another desktop utility repeatedly repositions the host.
			int now = Environment.TickCount;
			_rapidMoves = unchecked((uint)(now - _lastMove)) < 500 ? _rapidMoves + 1 : 1;
			_lastMove = now;
			if (_rapidMoves > 5) return;
			_original = bounds;
			_requested = next;
			Move(window, next);
		}

		void Move(IntPtr window, Rectangle bounds)
		{
			if (!SetWindowPos(window, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, MoveFlags))
				_logger.LogException("Notifications", new System.ComponentModel.Win32Exception());
		}

		public static int Dpi(Screen screen)
		{
			uint x, y;
			return TryDpi(screen, 0, out x, out y) && x > 0 ? (int)x : 96;
		}

		internal static bool TryDpi(Screen screen, int type, out uint x, out uint y)
		{
			var point = new NativeMethods.POINT { x = screen.Bounds.Left, y = screen.Bounds.Top };
			return GetDpiForMonitor(MonitorFromPoint(point, 2), type, out x, out y) == 0;
		}

		public void Dispose()
		{
			Stop();
			_settle.Dispose();
		}

		delegate void WinEvent(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time);
		[DllImport("user32.dll", SetLastError = true)]
		static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint pid, uint tid, uint flags);
		[DllImport("user32.dll")]
		static extern bool UnhookWinEvent(IntPtr hook);
		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
		[DllImport("user32.dll", SetLastError = true)]
		static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
		[DllImport("user32.dll")]
		static extern IntPtr MonitorFromPoint(NativeMethods.POINT point, uint flags);
		[DllImport("shcore.dll")]
		static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
		[DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
		static extern int SHLoadIndirectString(string source, StringBuilder output, uint size, IntPtr reserved);
	}
}
