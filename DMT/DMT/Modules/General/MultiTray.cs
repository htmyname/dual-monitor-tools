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
		IntPtr _minimizeHook;
		IntPtr _locationHook;
		int _lastRepair;
		int _repairs;
		readonly Dictionary<IntPtr, int> _requestedHeights = new Dictionary<IntPtr, int>();
		readonly SnapAlignment _snap;
		readonly WinEvent _callback;
		readonly HashSet<IntPtr> _owners = new HashSet<IntPtr>();
		readonly QuickSettingsPlacement _quick = new QuickSettingsPlacement();
		readonly TrayShortcuts _shortcuts = new TrayShortcuts();
		bool _forceScan;

		public event Action Updated;
		public readonly TaskbarSizing Sizing;
		public readonly PersistentTray Persistent;
		public bool PartialLayout { get; private set; }
		public bool ApplyingSizes { get; private set; }
		bool Active { get { return Enabled || Sizing.Enabled; } }
		public string Status { get; private set; }
		public bool Enabled { get { return _enabled.Value; } }
		public bool WatchingRegistry { get { return _wait != null; } }
		public IEnumerable<TrayApp> Icons { get { return _snapshot.Icons; } }
		public IEnumerable<NotificationPlacement.Display> Displays { get { return _displays.Displays; } }
		public bool IsAvailable(string device) { return _snapshot.Windows.ContainsKey(device); }

		public int? TaskbarHeight(string device)
		{
			long handle;
			return _snapshot.Windows.TryGetValue(device, out handle) ? Height(new IntPtr(handle)) : null;
		}

		static int? Height(IntPtr handle)
		{
			NativeMethods.RECT rect;
			if (!NativeMethods.GetWindowRect(handle, out rect)) return null;
			return rect.bottom - rect.top;
		}

		bool HeightsMatch() { return _requestedHeights.All(p => Height(p.Key) == p.Value); }

		public MultiTray(AppForm app, NotificationPlacement displays, ISettingsService settings, ILogger logger)
		{
			_app = app;
			_displays = displays;
			_logger = logger;
			_callback = OnWindow;
			_snap = new SnapAlignment(_requestedHeights);
			_enabled = new BoolSetting(settings, "MultiTray", "Enabled");
			_profilesSetting = new StringSetting(settings, "MultiTray", "Profiles");
			_profiles = TrayProfile.Decode(_profilesSetting.Value);
			Sizing = new TaskbarSizing(displays, settings);
			Persistent = new PersistentTray(settings);
			_resizeDelay.Tick += delegate
			{
				_resizeDelay.Stop();
				if (Sizing.Enabled) Apply();
			};
			_delay.Tick += delegate
			{
				_delay.Stop();
				bool handover = _delay.Interval == 32;
				if (Persistent.Active)
				{
					bool failed = Persistent.Failed;
					Persistent.Reconcile();
					if (_shortcuts.Update(Persistent, HasDisplayRule))
					{
						Persistent.Reconcile();
						_forceScan |= Enabled;
					}
					if (Persistent.Failed != failed) Notify();
				}
				if (Active && (_forceScan || Enabled))
				{
					if (_session != null && !_forceScan) _session.CheckForChanges();
					else Refresh();
				}
				_forceScan = false;
				// Some apps restore the icon after the hide event has returned.
				// Check once more after Explorer has finished its transition.
				if (handover) Schedule(false);
			};
			_app.TaskbarCreated += ShellRestarted;
			if (Persistent.Active) WatchRegistry();
			Persistent.Reconcile();
			if (Persistent.Active)
			{
				WatchWindows();
				Schedule(false);
			}
			if (Active) Start();
		}

		public void SavePersistent()
		{
			if (Persistent.Active) WatchRegistry();
			else if (!Enabled) StopRegistry();
			Persistent.Reconcile();
			WatchWindows();
			if (_shortcuts.Update(Persistent, HasDisplayRule)) Persistent.Reconcile();
			if (Enabled) Schedule();
			Notify();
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

		bool HasDisplayRule(string app)
		{
			return Enabled && _profiles.Values.Any(p => p.Rules.ContainsKey(app));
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
			UpdateSizing();
		}

		public void ResetSizes()
		{
			bool wasEnabled = Sizing.Enabled;
			Sizing.Reset();
			if (wasEnabled) UpdateSizing();
			else Notify();
		}

		void UpdateSizing()
		{
			_resizeDelay.Stop();
			ApplyingSizes = false;
			PartialLayout = false;
			if (!Active) Stop(false);
			else if (_session == null || _snapshot.Windows.Count == 0) StartConnection();
			else Apply();
			Notify();
		}

		public void SaveSizes(TaskbarDraft draft)
		{
			bool changed = draft.Dirty;
			if (changed)
			{
				draft.Apply();
				Sizing.Save();
			}
			if (!Sizing.Enabled) return;
			bool retry = !changed || PartialLayout || !HeightsMatch();
			_resizeDelay.Stop();
			StopWatchingBars();
			PartialLayout = false;
			ApplyingSizes = true;
			if (_session == null) StartConnection();
			// Retry from the original layout if Windows kept a previous height.
			// Reuse the session and include any active tray rules in the new scan.
			else if (retry || _snapshot.Windows.Count == 0 || _snapshot.IncludesTray != Enabled)
				_session.Scan(Enabled, retry);
			else Apply();
			Notify();
		}

		void StartConnection()
		{
			Status = "Connecting to the Windows taskbar…";
			Schedule();
		}

		void ShellRestarted()
		{
			_shortcuts.Dispose();
			// Avoid an Explorer crash loop if the shell itself restarted.
			if (_session != null || Active)
			{
				Stop(true);
				_enabled.Value = false;
				Sizing.Enabled = false;
				WatchWindows();
				Status = "Windows restarted the taskbar. Experimental features are off.";
				Notify();
			}
			// Windows promotion rules do not need the Explorer extension.
			if (Persistent.Active)
			{
				StopRegistry();
				WatchRegistry();
				Schedule(false);
			}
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
			WatchWindows();
			WatchRegistry();
		}

		void WatchWindows()
		{
			bool needed = !_disposed && (Enabled || Persistent.Active);
			if (needed && _minimizeHook == IntPtr.Zero)
				_minimizeHook = SetWinEventHook(0x0016, 0x0017, IntPtr.Zero, _callback, 0, 0, 2);
			else if (!needed && _minimizeHook != IntPtr.Zero)
			{
				UnhookWinEvent(_minimizeHook);
				_minimizeHook = IntPtr.Zero;
			}
			if (needed && _hook == IntPtr.Zero)
				_hook = SetWinEventHook(0x8000, 0x8003, IntPtr.Zero, _callback, 0, 0, 2);
			else if (!needed && _hook != IntPtr.Zero)
			{
				UnhookWinEvent(_hook);
				_hook = IntPtr.Zero;
				_owners.Clear();
			}
		}

		void WatchRegistry()
		{
			if (WatchingRegistry) return;
			StopRegistry();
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
			catch (System.Security.SecurityException) { }
			catch (System.IO.IOException) { }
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
			if ((hook != _hook && hook != _minimizeHook) || obj != 0 || child != 0 || window == IntPtr.Zero) return;
			if (ev == 0x8001)
			{
				bool tracked = _owners.Remove(window);
				if (_shortcuts.Retire(window)) Schedule(Enabled, true);
				else if (tracked) Schedule(false);
				return;
			}
			if (ev == 0x8003 && _shortcuts.Retire(window))
			{
				Schedule(Enabled, true);
				return;
			}
			if (NativeMethods.GetParent(window) != IntPtr.Zero ||
				(NativeMethods.GetWindowLong(window, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOOLWINDOW) != 0) return;
			uint pid;
			NativeMethods.GetWindowThreadProcessId(window, out pid);
			string path = NotificationSender.ImagePath(pid);
			if (path == null) return;
			string app = System.IO.Path.GetFileName(path);
			bool configured = HasDisplayRule(app);
			bool persistent = Persistent.Active && (Persistent.Rule(app) == true || configured || _shortcuts.Watches(app));
			if (!persistent && (_snapshot.Source == null || !_snapshot.Source.Registered.Contains(app))) return;
			_owners.Add(window);
			// Hide/show can delete and recreate a native icon with the same
			// HWND and UID. A cached identity cannot prove the XAML item survived.
			bool visibility = ev == 0x8002 || ev == 0x8003 || hook == _minimizeHook;
			if (visibility && (persistent || configured))
			{
				bool shown = ev == 0x8002 || ev == 0x0017;
				bool changed = shown && _shortcuts.WindowShown(Persistent, app, pid, window, configured);
				Schedule(Enabled && (changed || configured), true);
				return;
			}
			Schedule(false);
		}

		void ArmRegistry()
		{
			_wait = null;
			if (_key == null || RegNotifyChangeKeyValue(_key.Handle, true, 5, _changed.SafeWaitHandle, true) != 0) return;
			var current = _changed;
			_wait = ThreadPool.RegisterWaitForSingleObject(current, delegate
			{
				Post(delegate
				{
					if (_changed != current) return;
					ArmRegistry();
					if (!WatchingRegistry && Persistent.Active) Notify();
					Schedule(false);
				});
			}, null, Timeout.Infinite, true);
		}

		public void Schedule(bool force = true, bool immediate = false)
		{
			_forceScan |= force;
			if ((!Active && !Persistent.Active) || _disposed) return;
			int delay = immediate ? 32 : 400;
			if (_delay.Enabled && _delay.Interval <= delay) return;
			_delay.Interval = delay;
			_delay.Start();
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
				WatchWindows();
				Status = error is TrayAlreadyLoadedException ? "Tray already used this session. Sign out before reloading." :
					error is System.IO.FileNotFoundException ? "DmtTray.dll is missing." : "Couldn’t connect to the native Windows tray.";
				Notify();
			}), Enabled, complete => Post(delegate
			{
				if (_session != session || !Sizing.Enabled) return;
				bool partial = !complete || !HeightsMatch();
				if (!ApplyingSizes && PartialLayout == partial) return;
				ApplyingSizes = false;
				PartialLayout = partial;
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
				masks.Add(_snapshot.Rule(d.DeviceName, Enabled ? Profile(d.Id) : null, d.DeviceName == primary, size, Persistent));
			}
			if (_requestedHeights.Count == 0) StopWatchingBars();
			else if (_locationHook == IntPtr.Zero)
			{
				_snap.Start();
				uint pid;
				NativeMethods.GetWindowThreadProcessId(_requestedHeights.Keys.First(), out pid);
				if (pid != 0) _locationHook = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _callback, pid, 0, 2);
			}
			_session.Apply(string.Join(",", masks));
		}

		void StopWatchingBars()
		{
			_snap.Stop();
			if (_locationHook != IntPtr.Zero) { UnhookWinEvent(_locationHook); _locationHook = IntPtr.Zero; }
			_requestedHeights.Clear();
			_repairs = 0;
		}

		void Stop(bool disconnect)
		{
			ApplyingSizes = false;
			StopWatchingBars();
			_delay.Stop();
			_resizeDelay.Stop();
			WatchWindows();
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
			if (_disposed || !Persistent.Active) StopRegistry();
			else Schedule(false);
		}

		void StopRegistry()
		{
			if (_wait != null) { _wait.Unregister(null); _wait = null; }
			if (_key != null) { _key.Dispose(); _key = null; }
			if (_changed != null) { _changed.Dispose(); _changed = null; }
		}

		public void Dispose()
		{
			_disposed = true;
			_app.TaskbarCreated -= ShellRestarted;
			Stop(true);
			_shortcuts.Dispose();
			Persistent.Reconcile(true);
			_delay.Dispose();
			_resizeDelay.Dispose();
			_snap.Dispose();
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
