// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Concurrent;
	using System.Collections.Generic;
	using System.Drawing;
	using System.IO;
	using System.Linq;
	using System.Runtime.InteropServices;
	using System.Windows.Forms;
	using DMT.Library.PInvoke;

	// A program may delete its own icon while its window is open. Only offer
	// a shortcut while there is a real window and no native registration.
	sealed class TrayShortcuts : IDisposable
	{
		readonly Dictionary<string, TrayShortcut> _active =
			new Dictionary<string, TrayShortcut>(StringComparer.OrdinalIgnoreCase);
		public bool Retire(IntPtr window)
		{
			string app = _active.FirstOrDefault(pair => pair.Value.Window == window).Key;
			return app != null && Remove(app);
		}

		// Cache only live registration owners, never promote the list of historical
		// apps from the registry into a list of shortcuts.
		readonly Dictionary<string, uint> _seen = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
		readonly Dictionary<string, Icon> _icons = new Dictionary<string, Icon>(StringComparer.OrdinalIgnoreCase);
		public bool Watches(string app) { return _seen.ContainsKey(app) || _active.ContainsKey(app); }

		public bool Update(PersistentTray rules, Func<string, bool> configured)
		{
			bool changed = false;
			if (!rules.Active || rules.Registrations.Count == 0)
			{
				changed = _active.Count > 0;
				// Keep the last observed PID across a settings toggle. UpdateApp
				// verifies it again before creating an unconfigured shortcut.
				ClearShortcuts();
				return changed;
			}
			var owners = TraySource.WindowsByApp();
			foreach (string app in _active.Keys.Concat(_seen.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
			{
				if (rules.Registrations.ContainsKey(app) && owners.ContainsKey(app)) continue;
				_seen.Remove(app);
				ForgetIcon(app);
				changed |= Remove(app);
			}
			foreach (var entry in rules.Registrations)
			{
				List<IntPtr> windows;
				if (!owners.TryGetValue(entry.Key, out windows) || Excluded(entry.Key)) continue;
				changed |= UpdateApp(entry.Key, entry.Value, windows, rules.Rule(entry.Key) == true || configured(entry.Key));
			}
			return changed;
		}

		static bool Excluded(string app)
		{
			return app.Equals("DMT.exe", StringComparison.OrdinalIgnoreCase) ||
				app.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);
		}

		// A hide/show event is the handover point. Do not wait for a full
		// registry scan or a taskbar refresh to retire the old shortcut.
		public bool WindowShown(PersistentTray rules, string app, uint pid, IntPtr window, bool configured)
		{
			List<TrayIcon.Identifier> keys;
			if (!rules.Active || Excluded(app) || !rules.Registrations.TryGetValue(app, out keys)) return false;
			if (!TrayShortcut.IsAppWindow(window)) return false;
			var windows = new List<IntPtr> { window };
			NativeMethods.EnumWindows(delegate(IntPtr h, uint unused)
			{
				uint owner;
				if (h != window && NativeMethods.GetWindowThreadProcessId(h, out owner) != 0 && owner == pid)
					windows.Add(h);
				return true;
			}, 0);
			return UpdateApp(app, keys, windows, rules.Rule(app) == true || configured);
		}

		bool UpdateApp(string app, List<TrayIcon.Identifier> keys, List<IntPtr> windows, bool configured)
		{
			if (!configured) ForgetIcon(app);
			IntPtr nativeOwner = IntPtr.Zero;
			bool native = HasNativeIcon(keys, windows, key =>
			{
				if (!TrayIcon.Registered(key)) return false;
				nativeOwner = key.Owner == IntPtr.Zero ? windows[0] : key.Owner;
				return true;
			});
			uint pid, seen;
			bool observed = _seen.TryGetValue(app, out seen);
			if (native)
			{
				bool changed = Remove(app);
				if (NativeMethods.GetWindowThreadProcessId(nativeOwner, out pid) != 0)
				{
					if (pid != seen) ForgetIcon(app);
					_seen[app] = pid;
					// Resolve the executable icon before a configured app withdraws
					// its own icon. Never preload the entire Windows icon history.
					if (configured && !_icons.ContainsKey(app)) _icons.Add(app, TrayShortcut.LoadIcon(pid));
				}
				return changed;
			}
			if (!configured && !observed) return Remove(app);
			IntPtr window = windows.FirstOrDefault(h => TrayShortcut.IsAppWindow(h) &&
				(configured || (NativeMethods.GetWindowThreadProcessId(h, out pid) != 0 && seen == pid)));
			if (window == IntPtr.Zero) return Remove(app);
			TrayShortcut shortcut;
			if (_active.TryGetValue(app, out shortcut) && shortcut.IsFor(window)) return false;
			bool removed = Remove(app);
			Icon icon = null;
			if (observed && NativeMethods.GetWindowThreadProcessId(window, out pid) != 0 && seen == pid)
				_icons.TryGetValue(app, out icon);
			shortcut = TrayShortcut.Create(app, window, icon);
			if (shortcut == null) return removed;
			_active.Add(app, shortcut);
			return true;
		}

		bool Remove(string app)
		{
			TrayShortcut shortcut;
			if (!_active.TryGetValue(app, out shortcut)) return false;
			_active.Remove(app);
			shortcut.Dispose();
			return true;
		}

		void ForgetIcon(string app)
		{
			Icon icon;
			if (!_icons.TryGetValue(app, out icon)) return;
			if (icon != null) icon.Dispose();
			_icons.Remove(app);
		}

		internal static bool HasNativeIcon(IEnumerable<TrayIcon.Identifier> keys, List<IntPtr> windows,
			Func<TrayIcon.Identifier, bool> registered)
		{
			foreach (var key in keys)
			{
				if (key.Guid != Guid.Empty)
				{
					if (registered(key)) return true;
					continue;
				}
				var candidate = key;
				foreach (IntPtr window in windows)
				{
					candidate.Owner = window;
					if (registered(candidate)) return true;
				}
			}
			return false;
		}

		void ClearShortcuts()
		{
			foreach (var app in _icons.Keys.ToArray()) ForgetIcon(app);
			foreach (var item in _active.Values) item.Dispose();
			_active.Clear();
		}

		public void Dispose()
		{
			ClearShortcuts();
			_seen.Clear();
		}
	}

	// Own the callback window. Never send guessed notification messages to the
	// application. Explorer delivers its normal menu when its own icon returns.
	sealed class TrayShortcut : NativeWindow, IDisposable
	{
		const int Callback = 0x8001;
		internal const string Prefix = "DMT · ";
		// Explorer does not store InitialTooltip for GUID registrations. The
		// tray reader runs on the connection thread, independently of WinForms.
		static readonly ConcurrentDictionary<Guid, string> Active = new ConcurrentDictionary<Guid, string>();
		readonly IntPtr _window;
		public IntPtr Window { get { return _window; } }
		readonly uint _pid;
		NotifyData _data;
		ContextMenuStrip _menu;

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		struct NotifyData
		{
			public int Size;
			public IntPtr Owner;
			public uint Id, Flags, Message;
			public IntPtr Icon;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
			public uint State, StateMask;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
			public uint Timeout;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
			public uint InfoFlags;
			public Guid Guid;
			public IntPtr Balloon;
		}

		[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
		static extern bool Shell_NotifyIcon(int action, ref NotifyData data);
		[DllImport("user32.dll")]
		static extern bool ShowWindowAsync(IntPtr window, int command);
		[DllImport("user32.dll")]
		static extern bool IsIconic(IntPtr window);

		// Reserve a stable GUID per rule so repeated open/close cycles do not
		// accumulate new icon registrations or inherit DMT.exe visibility rules.
		internal static Guid Identity(string app)
		{
			ulong value = 14695981039346656037UL;
			// Windows associates each icon GUID with the registering binary's path.
			foreach (char c in (Application.ExecutablePath + "|" + app).ToUpperInvariant())
				value = unchecked((value ^ c) * 1099511628211UL);
			return new Guid(0x544d4449, 0x5231, 0x462b, BitConverter.GetBytes(value));
		}

		internal static bool IsShortcut(Guid guid)
		{
			return guid.ToString("D").StartsWith("544d4449-5231-462b-", StringComparison.Ordinal);
		}

		internal static string OriginalApp(Guid guid, string previous)
		{
			string name;
			if (Active.TryGetValue(guid, out name)) return name;
			return previous != null && guid == Identity(previous) ? previous : null;
		}

		internal static bool IsAppWindow(IntPtr window)
		{
			int style = NativeMethods.GetWindowLong(window, NativeMethods.GWL_EXSTYLE);
			return NativeMethods.IsWindowVisible(window) && (style & NativeMethods.WS_EX_TOOLWINDOW) == 0 &&
				(NativeMethods.GetWindow(window, 4) == IntPtr.Zero || (style & NativeMethods.WS_EX_APPWINDOW) != 0) &&
				NativeMethods.GetWindowTextLength(window) > 0;
		}

		TrayShortcut(IntPtr window, uint pid)
		{
			_window = window;
			_pid = pid;
		}

		public bool IsFor(IntPtr window)
		{
			uint pid;
			return window == _window && NativeMethods.GetWindowThreadProcessId(window, out pid) != 0 && pid == _pid;
		}

		internal static Icon LoadIcon(uint pid)
		{
			string path = NotificationSender.ImagePath(pid);
			if (string.IsNullOrEmpty(path)) return null;
			try { return Icon.ExtractAssociatedIcon(path); }
			catch (Exception ex)
			{
				if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
					ex is ExternalException || ex is System.Security.SecurityException)) throw;
				return null;
			}
		}

		public static TrayShortcut Create(string app, IntPtr window, Icon cached)
		{
			uint pid;
			if (Prefix.Length + app.Length > 127 || NativeMethods.GetWindowThreadProcessId(window, out pid) == 0) return null;
			string path = NotificationSender.ImagePath(pid);
			if (!app.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) return null;
			var item = new TrayShortcut(window, pid);
			try
			{
				using (var icon = cached == null ? Icon.ExtractAssociatedIcon(path) : (Icon)cached.Clone())
				{
					if (icon == null) return null;
					item.CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
					item._data = new NotifyData
					{
						Size = Marshal.SizeOf(typeof(NotifyData)), Owner = item.Handle, Id = 1,
						Flags = 1 | 2 | 4 | 32, Message = Callback, Icon = icon.Handle,
						Tip = Prefix + app, Guid = Identity(app)
					};
					if (Shell_NotifyIcon(0, ref item._data))
					{
						Active[item._data.Guid] = app;
						return item;
					}
				}
			}
			catch (Exception ex)
			{
				if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
					ex is ExternalException || ex is System.Security.SecurityException)) throw;
			}
			if (item.Handle != IntPtr.Zero) item.DestroyHandle();
			return null;
		}

		void ActivateWindow()
		{
			if (!IsFor(_window)) return;
			if (IsIconic(_window)) ShowWindowAsync(_window, 9);
			NativeMethods.SetForegroundWindow(_window);
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == Callback)
			{
				if (m.LParam.ToInt32() == 0x202) ActivateWindow();
				if (m.LParam.ToInt32() == 0x205 && IsFor(_window))
				{
					if (_menu == null)
					{
						_menu = new ContextMenuStrip();
						_menu.Items.Add("Show window", null, delegate { ActivateWindow(); });
						_menu.Items.Add("Minimize", null, delegate { if (IsFor(_window)) ShowWindowAsync(_window, 6); });
					}
					NativeMethods.SetForegroundWindow(Handle);
					_menu.Show(Cursor.Position);
				}
				return;
			}
			base.WndProc(ref m);
		}

		public void Dispose()
		{
			if (Handle == IntPtr.Zero) return;
			_data.Flags = 32;
			Shell_NotifyIcon(2, ref _data);
			string ignored;
			Active.TryRemove(_data.Guid, out ignored);
			if (_menu != null) _menu.Dispose();
			DestroyHandle();
		}
	}
}
