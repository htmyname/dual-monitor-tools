// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Runtime.InteropServices;
	using System.Threading;
	using System.Windows.Forms;
	using DMT.Library.Logging;
	using DMT.Library.PInvoke;
	using DMT.Library.Settings;
	using Microsoft.Win32;
	using Microsoft.Win32.SafeHandles;

	sealed class MultiTray : IDisposable
	{
		readonly BoolSetting _enabled;
		readonly StringSetting _profilesSetting;
		readonly Dictionary<string, TrayProfile> _profiles;
		readonly NotificationPlacement _displays;
		readonly AppForm _app;
		readonly ILogger _logger;
		readonly System.Windows.Forms.Timer _delay = new System.Windows.Forms.Timer { Interval = 400 };
		readonly System.Windows.Forms.Timer _resizeDelay = new System.Windows.Forms.Timer { Interval = 200 };
		TraySnapshot _snapshot = new TraySnapshot();
		ExplorerTraySession _session;
		RegistryKey _key;
		AutoResetEvent _changed;
		RegisteredWaitHandle _wait;
		bool _disposed;
		IntPtr _hook;
		IntPtr _locationHook;
		int _lastRepair;
		int _repairs;
		readonly Dictionary<IntPtr, int> _requestedHeights = new Dictionary<IntPtr, int>();
		readonly WinEvent _callback;
		readonly HashSet<IntPtr> _owners = new HashSet<IntPtr>();
		readonly QuickSettingsPlacement _quick = new QuickSettingsPlacement();
		bool _forceScan;

		public event Action Updated;
		public readonly TaskbarSizing Sizing;
		public bool PartialLayout { get; private set; }
		bool Active { get { return Enabled || Sizing.Enabled; } }
		public string Status { get; private set; }
		public bool Enabled { get { return _enabled.Value; } }
		public IEnumerable<TrayApp> Icons { get { return _snapshot.Icons; } }
		public IEnumerable<NotificationPlacement.Display> Displays { get { return _displays.Displays; } }
		public bool IsAvailable(string device) { return _snapshot.Windows.ContainsKey(device); }

		public MultiTray(AppForm app, NotificationPlacement displays, ISettingsService settings, ILogger logger)
		{
			_app = app;
			_displays = displays;
			_logger = logger;
			_callback = OnWindow;
			_enabled = new BoolSetting(settings, "MultiTray", "Enabled");
			_profilesSetting = new StringSetting(settings, "MultiTray", "Profiles");
			_profiles = TrayProfile.Decode(_profilesSetting.Value);
			Sizing = new TaskbarSizing(displays, settings);
			_resizeDelay.Tick += delegate
			{
				_resizeDelay.Stop();
				if (Sizing.Enabled) Apply();
			};
			_delay.Tick += delegate
			{
				_delay.Stop();
				if (_session != null && !_forceScan) _session.CheckForChanges();
				else Refresh();
				_forceScan = false;
			};
			_app.TaskbarCreated += ShellRestarted;
			if (Active) Start();
		}

		public TrayProfile Profile(string id)
		{
			TrayProfile value;
			if (!_profiles.TryGetValue(id, out value)) _profiles.Add(id, value = new TrayProfile());
			return value;
		}

		public void Save()
		{
			_profilesSetting.Value = string.Join(";", _profiles.Select(pair => pair.Value.Encode(pair.Key)));
			Apply();
		}

		public void Enable(bool enabled)
		{
			if (enabled == Enabled) return;
			_enabled.Value = enabled;
			if (enabled) Start();
			else
			{
				Stop(false);
				if (Sizing.Enabled) Refresh();
			}
			Notify();
		}

		public void EnableSizing(bool value)
		{
			if (Sizing.Enabled == value) return;
			Sizing.Enabled = value;
			PartialLayout = false;
			if (!Active) Stop(false);
			else if (_session == null || _snapshot.Windows.Count == 0) StartConnection();
			else Apply();
			Notify();
		}

		public void SaveSizes()
		{
			Sizing.Save();
			if (!Sizing.Enabled) return;
			_resizeDelay.Stop();
			_resizeDelay.Start();
		}

		void StartConnection()
		{
			Status = "Connecting to the Windows taskbar…";
			Schedule();
		}

		void ShellRestarted()
		{
			// Avoid an Explorer crash loop if the shell itself restarted.
			if (_session == null && !Active) return;
			Stop(true);
			_enabled.Value = false;
			Sizing.Enabled = false;
			Status = "Windows restarted the taskbar. Customization is off.";
			Notify();
		}

		public void Reset()
		{
			_profiles.Clear();
			Save();
			Notify();
		}

		void Notify()
		{
			if (Updated != null) Updated();
		}

		void Start()
		{
			StartConnection();
			if (!Enabled) return;
			_quick.Start();
			_hook = SetWinEventHook(0x8000, 0x8001, IntPtr.Zero, _callback, 0, 0, 2);
			try
			{
				_key = Registry.CurrentUser.OpenSubKey(TraySource.RegistryPath);
				if (_key != null)
				{
					_changed = new AutoResetEvent(false);
					ArmRegistry();
				}
			}
			catch (UnauthorizedAccessException) { }
		}

		// Reopening a known app may reuse an existing registry key unchanged.
		// Only watch the lifetime of windows belonging to registered tray apps.
		void OnWindow(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (hook == _locationHook && _locationHook != IntPtr.Zero)
			{
				int height;
				NativeMethods.RECT rect;
				if (obj != 0 || child != 0 || !Sizing.Enabled || !_requestedHeights.TryGetValue(window, out height)
					|| !NativeMethods.GetWindowRect(window, out rect) || rect.bottom - rect.top == height
					|| _resizeDelay.Enabled) return;
				// Explorer can restore its default size after a layout pass. Coalesce
				// duplicate events and stop if another shell tool is fighting us.
				int now = Environment.TickCount;
				if (unchecked((uint)(now - _lastRepair)) > 5000) _repairs = 0;
				_lastRepair = now;
				if (++_repairs > 4)
				{
					PartialLayout = true;
					Notify();
					return;
				}
				_resizeDelay.Start();
				return;
			}
			if (hook != _hook || obj != 0 || child != 0 || window == IntPtr.Zero || _snapshot.Source == null) return;
			if (ev == 0x8001)
			{
				if (_owners.Remove(window)) Schedule(false);
				return;
			}
			if (NativeMethods.GetParent(window) != IntPtr.Zero || NativeMethods.IsWindowVisible(window)) return;
			uint pid;
			NativeMethods.GetWindowThreadProcessId(window, out pid);
			string path = NotificationSender.ImagePath(pid);
			if (path == null || !_snapshot.Source.Registered.Contains(System.IO.Path.GetFileName(path))) return;
			_owners.Add(window);
			Schedule(false);
		}

		void ArmRegistry()
		{
			if (_key == null || RegNotifyChangeKeyValue(_key.Handle, true, 5, _changed.SafeWaitHandle, true) != 0) return;
			var current = _changed;
			_wait = ThreadPool.RegisterWaitForSingleObject(current, delegate
			{
				Post(delegate
				{
					if (_changed != current) return;
					ArmRegistry();
					Schedule(false);
				});
			}, null, Timeout.Infinite, true);
		}

		public void Schedule(bool force = true)
		{
			_forceScan |= force;
			if (Active && !_disposed && !_delay.Enabled) _delay.Start();
		}

		void Post(Action action)
		{
			try { _app.BeginInvoke(new Action(delegate { if (!_disposed) action(); })); }
			catch (InvalidOperationException) { } // Application is shutting down.
		}

		public void Refresh()
		{
			if (_disposed || !Active) return;
			if (_session != null)
			{
				_session.Scan(Enabled);
				return;
			}
			ExplorerTraySession session = null;
			session = new ExplorerTraySession(snapshot => Post(delegate
			{
				if (_session != session || !Active || snapshot.IncludesTray != Enabled) return;
				_snapshot = snapshot;
				foreach (var icon in snapshot.Source.Icons)
					if (icon.Key.Owner != IntPtr.Zero) _owners.Add(icon.Key.Owner);
				Status = "";
				Apply();
				Notify();
			}), error => Post(delegate
			{
				if (_session != session) return;
				_logger.LogException("MultiTray", error);
				Stop(true);
				_enabled.Value = false;
				Sizing.Enabled = false;
				Status = error is TrayAlreadyLoadedException ? "Tray already used this session. Sign out before reloading." :
					error is System.IO.FileNotFoundException ? "DmtTray.dll is missing." : "Couldn’t connect to the native Windows tray.";
				Notify();
			}), Enabled, complete => Post(delegate
			{
				if (_session != session || !Sizing.Enabled || PartialLayout == !complete) return;
				PartialLayout = !complete;
				Notify();
			}));
			_session = session;
			session.Start();
		}

		void Apply()
		{
			if (_session == null || !Active || _snapshot.Windows.Count == 0 || _snapshot.IncludesTray != Enabled) return;
			string primary = Screen.PrimaryScreen.DeviceName;
			_requestedHeights.Clear();
			var masks = new List<string>();
			foreach (var d in Displays)
			{
				long handle;
				if (!_snapshot.Windows.TryGetValue(d.DeviceName, out handle)) continue;
				var bar = Sizing.Enabled ? Sizing.Screens.FirstOrDefault(b => b.Display.DeviceName == d.DeviceName) : null;
				var size = bar == null ? null : bar.Resolve(Sizing.Primary);
				if (size != null) _requestedHeights[new IntPtr(handle)] = (size.Height * bar.Dpi + 48) / 96;
				masks.Add(_snapshot.Rule(d.DeviceName, Enabled ? Profile(d.Id) : null, d.DeviceName == primary, size));
			}
			if (_requestedHeights.Count == 0) StopWatchingBars();
			else if (_locationHook == IntPtr.Zero)
			{
				uint pid;
				NativeMethods.GetWindowThreadProcessId(_requestedHeights.Keys.First(), out pid);
				if (pid != 0) _locationHook = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _callback, pid, 0, 2);
			}
			_session.Apply(string.Join(",", masks));
		}

		void StopWatchingBars()
		{
			if (_locationHook != IntPtr.Zero) { UnhookWinEvent(_locationHook); _locationHook = IntPtr.Zero; }
			_requestedHeights.Clear();
			_repairs = 0;
		}

		void Stop(bool disconnect)
		{
			StopWatchingBars();
			_delay.Stop();
			_resizeDelay.Stop();
			if (_hook != IntPtr.Zero) { UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
			_owners.Clear();
			_quick.Stop();
			_snapshot = new TraySnapshot();
			if (_session != null)
			{
				if (disconnect) { _session.Dispose(); _session = null; }
				// A bars-only scan restores the icon lists without releasing
				// the work areas that the sizing profile still owns.
				else if (!Sizing.Enabled) _session.Pause();
			}
			Status = "";
			if (_wait != null) { _wait.Unregister(null); _wait = null; }
			if (_key != null) { _key.Dispose(); _key = null; }
			if (_changed != null) { _changed.Dispose(); _changed = null; }
		}

		public void Dispose()
		{
			_disposed = true;
			_app.TaskbarCreated -= ShellRestarted;
			Stop(true);
			_delay.Dispose();
			_resizeDelay.Dispose();
			_quick.Dispose();
		}

		delegate void WinEvent(IntPtr hook, uint ev, IntPtr window, int obj, int child, uint thread, uint time);
		[DllImport("user32.dll")]
		static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint pid, uint tid, uint flags);
		[DllImport("user32.dll")]
		static extern bool UnhookWinEvent(IntPtr hook);
		[DllImport("advapi32.dll")]
		static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, int filter, SafeWaitHandle changed, bool async);
	}
}
