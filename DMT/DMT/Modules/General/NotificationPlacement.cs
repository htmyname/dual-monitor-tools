// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Drawing;
	using System.Windows.Forms;
	using DMT.Library.DisplayHandling;
	using DMT.Library.Environment;
	using DMT.Library.Logging;
	using DMT.Library.Settings;

	// Positions run from top left (0) to bottom right (8), in reading order.
	static class NotificationLayout
	{
		public const int MaxMargin = 500;

		public static Rectangle Place(Rectangle workArea, Size size, int sourceDpi, int targetDpi,
			int position, int horizontal, int vertical)
		{
			if (position < 0 || position > 8) position = 8;
			int width = Math.Min(workArea.Width, Scale(size.Width, sourceDpi, targetDpi));
			int height = Math.Min(workArea.Height, Scale(size.Height, sourceDpi, targetDpi));
			return new Rectangle(
				workArea.Left + Offset(workArea.Width - width, position % 3, horizontal, targetDpi),
				workArea.Top + Offset(workArea.Height - height, position / 3, vertical, targetDpi),
				width, height);
		}

		static int Scale(int value, int from, int to)
		{
			return (int)Math.Round((double)value * to / from, MidpointRounding.AwayFromZero);
		}

		static int Offset(int space, int alignment, int margin, int dpi)
		{
			if (alignment == 1) return space / 2;
			int inset = Math.Min(space, Scale(Math.Max(0, Math.Min(MaxMargin, margin)), 96, dpi));
			return alignment == 0 ? inset : space - inset;
		}
	}

	sealed class NotificationPlacement : IDisposable
	{
		public const string UseDefault = "default";
		public const string Primary = "primary";
		public const string UnderCursor = "cursor";
		readonly BoolSetting _enabled;
		readonly StringSetting _target;
		readonly IntSetting _position;
		readonly IntSetting _horizontal;
		readonly IntSetting _vertical;
		readonly NotificationWatcher _watcher;
		readonly ILogger _logger;
		readonly BoolSetting _follow;
		readonly StringSetting _appDefaults;
		List<NotificationRule> _rules;
		readonly List<string> _recent = new List<string>();
		List<Display> _displays;

		public NotificationPlacement(ISettingsService settings, ILogger logger)
		{
			_logger = logger;
			_enabled = new BoolSetting(settings, "Notifications", "Enabled");
			_follow = new BoolSetting(settings, "Notifications", "FollowWindow", true);
			_target = new StringSetting(settings, "Notifications", "Monitor", Primary);
			_position = new IntSetting(settings, "Notifications", "Position", 8);
			_horizontal = new IntSetting(settings, "Notifications", "HorizontalMargin");
			_vertical = new IntSetting(settings, "Notifications", "VerticalMargin");
			_appDefaults = new StringSetting(settings, "Notifications", "AppDefaults");
			_rules = new List<NotificationRule>(NotificationRule.Decode(_appDefaults.Value));
			_watcher = new NotificationWatcher(this, logger);
			if (_enabled.Value) _watcher.Start();
		}

		public bool Enabled { get { return _watcher.Running; } }
		public bool StartFailed { get { return _enabled.Value && !Enabled; } }

		public void Enable(bool enabled)
		{
			if (enabled) _watcher.Start();
			else _watcher.Stop();
			_enabled.Value = enabled;
		}

		public bool Follow
		{
			get { return _follow.Value; }
			set { _follow.Value = value; }
		}

		public string Target
		{
			get { return _target.Value; }
			set { _target.Value = value; }
		}

		public IEnumerable<string> Recent { get { return _recent; } }
		public IEnumerable<NotificationRule> Rules { get { return _rules; } }

		public NotificationRule RuleFor(string sender)
		{
			return _rules.Find(rule => string.Equals(rule.Sender, sender, StringComparison.OrdinalIgnoreCase));
		}

		public bool SaveRule(NotificationRule original, string sender, string process, string target)
		{
			sender = sender.Trim();
			if (sender.Length == 0 || string.IsNullOrEmpty(target)) return false;
			var existing = RuleFor(sender);
			if (existing != null && existing != original) return false;

			// A rename must replace its original row in a single settings write.
			var next = new List<NotificationRule>(_rules);
			var rule = new NotificationRule(sender, process, target);
			if (original == null) next.Add(rule);
			else
			{
				int index = next.IndexOf(original);
				if (index < 0) return false;
				next[index] = rule;
			}
			SaveRules(next);
			return true;
		}

		public void RemoveRule(NotificationRule rule)
		{
			var next = new List<NotificationRule>(_rules);
			if (next.Remove(rule)) SaveRules(next);
		}

		void SaveRules(List<NotificationRule> next)
		{
			_appDefaults.Value = string.Join(";", next.ConvertAll(rule => rule.Encode()));
			_rules = next;
		}

		public int Position
		{
			get { return _position.Value >= 0 && _position.Value <= 8 ? _position.Value : 8; }
			set { _position.Value = value; }
		}

		public int Horizontal
		{
			get { return Math.Max(0, Math.Min(NotificationLayout.MaxMargin, _horizontal.Value)); }
			set { _horizontal.Value = value; }
		}

		public int Vertical
		{
			get { return Math.Max(0, Math.Min(NotificationLayout.MaxMargin, _vertical.Value)); }
			set { _vertical.Value = value; }
		}

		// Display paths survive changes to the user's monitor order.
		public void InvalidateDisplays() { _displays = null; }

		public IEnumerable<Display> Displays
		{
			get { return _displays ?? (_displays = new List<Display>(GetDisplays())); }
		}

		public sealed class Display
		{
			public string Id;
			public string DeviceName;
			public string Label;
			public override string ToString() { return Label; }
		}

		IEnumerable<Display> GetDisplays()
		{
			DisplayDevices devices = null;
			try { devices = new DisplayDevices(false); }
			catch (Exception ex) { _logger.LogException("Notifications", ex); }

			int number = 0;
			foreach (Monitor monitor in Monitor.AllMonitors)
			{
				number++;
				var device = devices == null ? null : devices.FindMonitor(monitor.Bounds);
				string id = device == null ? null : device.GetMonitorId();
				string label = device == null ? null : device.GetMonitorName();
				if (string.IsNullOrEmpty(label) && device != null) label = device.FriendlyName;
				yield return new Display
				{
					Id = string.IsNullOrEmpty(id) ? monitor.Screen.DeviceName : id,
					DeviceName = monitor.Screen.DeviceName,
					Label = "Monitor " + number + "  ·  " + (string.IsNullOrEmpty(label) ?
						monitor.Bounds.Width + " × " + monitor.Bounds.Height : label)
				};
			}
		}

		string Resolve(string id)
		{
			if (string.IsNullOrEmpty(id) || id == UseDefault) return null;
			if (id == Primary) return Screen.PrimaryScreen.DeviceName;
			if (id == UnderCursor) return Screen.FromPoint(System.Windows.Forms.Cursor.Position).DeviceName;
			foreach (Display display in Displays)
				if (display.Id == id) return display.DeviceName;
			return null;
		}

		internal static string SelectMonitor(bool follow, string window, string app, string general,
			string primary, Func<string, string> resolve)
		{
			if (follow && !string.IsNullOrEmpty(window)) return window;
			return resolve(app) ?? resolve(general) ?? primary;
		}

		public Rectangle Place(Rectangle bounds, string sender, string windowDevice)
		{
			if (!string.IsNullOrEmpty(sender))
			{
				_recent.RemoveAll(item => string.Equals(item, sender, StringComparison.OrdinalIgnoreCase));
				_recent.Insert(0, sender);
				if (_recent.Count > 12) _recent.RemoveAt(_recent.Count - 1);
			}

			Screen source = Screen.FromRectangle(bounds);
			Screen[] screens = Screen.AllScreens;
			if (!Array.Exists(screens, screen => screen.DeviceName == windowDevice)) windowDevice = null;
			var rule = RuleFor(sender);
			string device = SelectMonitor(Follow, windowDevice, rule == null ? null : rule.Target,
				Target, Screen.PrimaryScreen.DeviceName, Resolve);
			Screen destination = Array.Find(screens, screen => screen.DeviceName == device) ?? Screen.PrimaryScreen;
			int dpi = NotificationWatcher.Dpi(destination);
			int sourceDpi = source.DeviceName == destination.DeviceName ? dpi : NotificationWatcher.Dpi(source);
			return NotificationLayout.Place(destination.WorkingArea, bounds.Size, sourceDpi, dpi,
				Position, Horizontal, Vertical);
		}

		public void Dispose() { _watcher.Dispose(); }
	}
}
