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

	// Windows may finish positioning the shared banner window while it is still cloaked.
	// Coalesce both visibility and geometry events outside the shell.
	sealed class NotificationWatcher : IDisposable
	{
		internal enum BannerEvent : uint
		{
			Show = 0x8002, Hide = 0x8003, LocationChange = 0x800B, Cloaked = 0x8017, Uncloaked = 0x8018
		}

		internal enum BannerAction { Ignore, Cancel, Read }
		const string CoreWindow = "Windows.UI.Core.CoreWindow";
		const uint MoveFlags = 0x4000 | 0x0200 | 0x0010 | 0x0004; // async, keep owner, activation and Z order
		readonly NotificationPlacement _placement;
		readonly ILogger _logger;
		readonly WinEvent _event;
		readonly StringBuilder _buffer = new StringBuilder(256);
		readonly System.Windows.Forms.Timer _settle = new System.Windows.Forms.Timer();
		readonly NotificationCover _cover = new NotificationCover();
		string _title;
		IntPtr _locationHook;
		IntPtr _visibilityHook;
		IntPtr _cloakHook;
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
			_event = OnBannerEvent;
			_settle.Tick += ReadSender;
		}

		public bool Running { get { return _locationHook != IntPtr.Zero; } }

		public void Start()
		{
			if (Running) return;
			string resource = @"@{" + Environment.GetFolderPath(Environment.SpecialFolder.Windows)
				+ @"\SystemResources\Windows.UI.ShellCommon\Windows.UI.ShellCommon.pri?ms-resource:///ActionCenter/AC_ToastCenter_Title}";
			_title = SHLoadIndirectString(resource, _buffer, (uint)_buffer.Capacity, IntPtr.Zero) == 0 ? _buffer.ToString() : "";
			// A previous process could have been terminated mid-placement.
			NativeMethods.EnumWindows(delegate(IntPtr window, uint unused)
			{
				if (IsBanner(window)) NotificationCover.Restore(window);
				return true;
			}, 0);
			// Separate ranges avoid subscribing to unrelated accessibility events.
			if (!Subscribe(out _locationHook, BannerEvent.LocationChange, BannerEvent.LocationChange) ||
				!Subscribe(out _visibilityHook, BannerEvent.Show, BannerEvent.Hide) ||
				!Subscribe(out _cloakHook, BannerEvent.Cloaked, BannerEvent.Uncloaked))
			{
				var error = new System.ComponentModel.Win32Exception();
				Stop();
				_logger.LogException("Notifications", error);
			}
		}

		bool Subscribe(out IntPtr hook, BannerEvent first, BannerEvent last)
		{
			hook = SetWinEventHook(first, last, IntPtr.Zero, _event, 0, 0, 2);
			return hook != IntPtr.Zero;
		}

		public void Stop()
		{
			if (!Running) return;
			UnhookWinEvent(_locationHook);
			if (_visibilityHook != IntPtr.Zero) UnhookWinEvent(_visibilityHook);
			if (_cloakHook != IntPtr.Zero) UnhookWinEvent(_cloakHook);
			_locationHook = _visibilityHook = _cloakHook = IntPtr.Zero;
			_settle.Stop();
			_cover.Reveal();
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

		static Rectangle Bounds(IntPtr window, bool includeCloaked = false)
		{
			NativeMethods.RECT r;
			if (!NativeMethods.GetWindowRect(window, out r) || r.right <= r.left || r.bottom <= r.top ||
				!NativeMethods.IsWindowVisible(window) || (!includeCloaked && NotificationSender.IsCloaked(window))) return Rectangle.Empty;
			return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
		}

		internal static BannerAction ActionFor(BannerEvent ev, Rectangle bounds, Rectangle requested)
		{
			// The same HWND and bounds can now belong to a different sender.
			if (ev == BannerEvent.Uncloaked || ev == BannerEvent.Show) return BannerAction.Read;
			if (ev == BannerEvent.Hide || ev == BannerEvent.Cloaked || bounds.IsEmpty) return BannerAction.Cancel;
			return bounds == requested ? BannerAction.Ignore : BannerAction.Read;
		}

		void OnBannerEvent(IntPtr hook, BannerEvent ev, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (!Running || window == IntPtr.Zero || obj != 0 || child != 0) return;
			if (hook != _locationHook && hook != _visibilityHook && hook != _cloakHook) return;
			if (ev == BannerEvent.Hide || ev == BannerEvent.Cloaked)
			{
				if (window != _host) return;
				_cover.Dismiss(window);
			}
			else if (!IsBanner(window)) return;
			// Some builds size the banner first, others uncloak it at zero height.
			// Never cover an existing visible stack on a routine location change.
			var bounds = ev == BannerEvent.LocationChange ? Bounds(window, true) : Rectangle.Empty;
			if (ev == BannerEvent.LocationChange && NotificationSender.IsCloaked(window))
			{
				_cover.HiddenLayout(window, !bounds.IsEmpty);
				bounds = Rectangle.Empty;
			}
			else if (ev == BannerEvent.Uncloaked || ev == BannerEvent.Show)
				_cover.Begin(window);
			var action = ActionFor(ev, bounds, window == _host ? _requested : Rectangle.Empty);
			if (action == BannerAction.Ignore)
			{
				// SetWindowPos is asynchronous. Wait for the actual destination.
				_cover.Reveal();
				return;
			}
			_revision++;
			_host = window;
			_requested = Rectangle.Empty;
			_settle.Stop();
			_pending = action == BannerAction.Read;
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
			_pending = false;
			if (!IsBanner(_host) || Bounds(_host).IsEmpty) return;
			_reading = true;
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
			if (bounds == next)
			{
				_cover.Reveal();
				return;
			}
			// Stop a race if another desktop utility repeatedly repositions the host.
			int now = Environment.TickCount;
			_rapidMoves = unchecked((uint)(now - _lastMove)) < 500 ? _rapidMoves + 1 : 1;
			_lastMove = now;
			if (_rapidMoves > 5)
			{
				_cover.Reveal();
				return;
			}
			_original = bounds;
			_requested = next;
			if (!Move(window, next))
			{
				_requested = Rectangle.Empty;
				_cover.Reveal();
			}
		}

		bool Move(IntPtr window, Rectangle bounds)
		{
			if (SetWindowPos(window, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, MoveFlags)) return true;
			_logger.LogException("Notifications", new System.ComponentModel.Win32Exception());
			return false;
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
			_cover.Dispose();
			_settle.Dispose();
		}

		delegate void WinEvent(IntPtr hook, BannerEvent ev, IntPtr window, int obj, int child, uint thread, uint time);
		[DllImport("user32.dll", SetLastError = true)]
		static extern IntPtr SetWinEventHook(BannerEvent min, BannerEvent max, IntPtr module, WinEvent proc, uint pid, uint tid, uint flags);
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
