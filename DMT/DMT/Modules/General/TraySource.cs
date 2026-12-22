// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Drawing;
	using System.IO;
	using System.Linq;
	using System.Runtime.InteropServices;
	using System.Windows.Automation;
	using DMT.Library.PInvoke;
	using Microsoft.Win32;

	// Windows 11 caches past icons. Only include registrations the running shell
	// can still locate. A GUID identifies an icon independently of its owner.
	sealed class TrayIcon
	{
		public string App;
		public string Hint;
		public string InitialHint;
		public Identifier Key;
		public bool Promoted;

		[StructLayout(LayoutKind.Sequential)]
		public struct Identifier
		{
			public int Size;
			public IntPtr Owner;
			public uint Id;
			public Guid Guid;
		}

		public bool Locate(out Rectangle bounds)
		{
			NativeMethods.RECT rect;
			bool found = Shell_NotifyIconGetRect(ref Key, out rect) == 0;
			bounds = Rectangle.FromLTRB(rect.left, rect.top, rect.right, rect.bottom);
			return found && bounds.Width > 0 && bounds.Height > 0;
		}

		public static bool Registered(Identifier key)
		{
			NativeMethods.RECT rect;
			key.Size = Marshal.SizeOf(typeof(Identifier));
			return Shell_NotifyIconGetRect(ref key, out rect) >= 0;
		}

		[DllImport("shell32.dll")]
		static extern int Shell_NotifyIconGetRect(ref Identifier icon, out NativeMethods.RECT rect);
	}

	// All shell queries run on a worker. Never change the user's Explorer settings.
	sealed class TraySource
	{
		public const string RegistryPath = @"Control Panel\NotifyIconSettings";
		public readonly HashSet<string> Registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		public readonly List<TrayIcon> Icons = new List<TrayIcon>();

		// Opening an unrelated helper window can look like an icon change. Check
		// live registration identities before touching the native XAML lists.
		public bool Changed()
		{
			var next = new TraySource();
			next.ReadIcons(new List<AutomationElement>());
			return next.Icons.Count != Icons.Count ||
				next.Icons.Any(item => !Icons.Any(old => old.Key.Equals(item.Key) && old.Promoted == item.Promoted));
		}

		public static TraySource Read()
		{
			var result = new TraySource();
			IntPtr taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
			if (taskbar == IntPtr.Zero) return result;
			var buttons = Buttons(taskbar);
			var visible = buttons.Where(button => button.Current.AutomationId == "NotifyItemIcon").ToList();
			result.ReadIcons(visible);
			return result;
		}

		static List<AutomationElement> Buttons(IntPtr window)
		{
			var root = AutomationElement.FromHandle(window);
			return root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty,
				ControlType.Button)).Cast<AutomationElement>().ToList();
		}

		static Rectangle Bounds(AutomationElement element)
		{
			var r = element.Current.BoundingRectangle;
			if (r.IsEmpty) return Rectangle.Empty;
			return new Rectangle((int)r.Left, (int)r.Top, (int)r.Width, (int)r.Height);
		}

		internal static Dictionary<string, List<IntPtr>> WindowsByApp()
		{
			var apps = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
			var processes = new Dictionary<uint, string>();
			NativeMethods.EnumWindows(delegate(IntPtr window, uint unused)
			{
				uint id;
				NativeMethods.GetWindowThreadProcessId(window, out id);
				string name;
				if (!processes.TryGetValue(id, out name))
					processes[id] = name = Path.GetFileName(NotificationSender.ImagePath(id));
				if (string.IsNullOrEmpty(name)) return true;
				List<IntPtr> list;
				if (!apps.TryGetValue(name, out list)) apps.Add(name, list = new List<IntPtr>());
				list.Add(window);
				return true;
			}, 0);
			return apps;
		}

		void ReadIcons(List<AutomationElement> promoted)
		{
			var owners = WindowsByApp();
			var seen = new HashSet<TrayIcon.Identifier>();
			using (var root = Registry.CurrentUser.OpenSubKey(RegistryPath))
			{
				if (root == null) return;
				foreach (var entry in root.GetSubKeyNames())
				{
					try
					{
						using (var key = root.OpenSubKey(entry))
						{
							if (key == null) continue;
							string app = PersistentTray.ApplicationName(key);
							if (string.IsNullOrEmpty(app)) continue;
							Registered.Add(app);
							var icon = new TrayIcon { App = app };
							icon.Key.Size = Marshal.SizeOf(typeof(TrayIcon.Identifier));
							Rectangle bounds = Rectangle.Empty;
							if (Guid.TryParse(key.GetValue("IconGuid") as string, out icon.Key.Guid) && icon.Key.Guid != Guid.Empty)
							{
								if (!icon.Locate(out bounds)) continue;
							}
							else
							{
								List<IntPtr> windows;
								object uid = key.GetValue("UID");
								if (!(uid is int) || !owners.TryGetValue(app, out windows)) continue;
								icon.Key.Id = unchecked((uint)(int)uid);
								bool found = false;
								foreach (IntPtr window in windows)
								{
									icon.Key.Owner = window;
									if (icon.Locate(out bounds)) { found = true; break; }
								}
								if (!found) continue;
							}
							if (!seen.Add(icon.Key)) continue;
							bool shortcut = TrayShortcut.IsShortcut(icon.Key.Guid);
							icon.Hint = icon.InitialHint = shortcut ? TrayShortcut.Prefix + app : key.GetValue("InitialTooltip") as string;
							icon.Promoted = object.Equals(key.GetValue("IsPromoted"), 1);
							if (!shortcut)
							{
								var button = promoted.FirstOrDefault(b => Bounds(b).Contains(Center(bounds)));
								if (button != null && !button.Current.Name.StartsWith(TrayShortcut.Prefix, StringComparison.Ordinal))
									icon.Hint = button.Current.Name;
							}
							Icons.Add(icon);
						}
					}
					catch (IOException) { } // removed while being read
					catch (ArgumentException) { } // invalid path or registry value
					catch (UnauthorizedAccessException) { }
				}
			}
		}

		// Labels are used only to correlate the shell's XAML view with a registered
		// executable. Never store tooltip text in DmtSettings.xml.
		public TrayApp Match(string label, bool pinned)
		{
			bool shortcut = label.StartsWith(TrayShortcut.Prefix, StringComparison.Ordinal);
			if (shortcut)
			{
				string app = label.Substring(TrayShortcut.Prefix.Length);
				if (PersistentTray.Valid(app) && (Registered.Contains(app) ||
					TrayShortcut.OriginalApp(TrayShortcut.Identity(app), null) != null))
					return new TrayApp { Name = app, Key = app, Pinned = pinned, Shortcut = true };
			}
			// A filtered primary may have a different button at the old coordinates.
			var names = Icons.Where(i => !string.IsNullOrWhiteSpace(label) &&
				(string.Equals(i.InitialHint, label, StringComparison.OrdinalIgnoreCase) ||
				 string.Equals(Path.GetFileNameWithoutExtension(i.App), label, StringComparison.OrdinalIgnoreCase)))
				.Select(i => i.App).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if (names.Count != 1 && !string.IsNullOrWhiteSpace(label))
				names = Icons.Where(i => string.Equals(i.Hint, label, StringComparison.OrdinalIgnoreCase))
					.Select(i => i.App).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if (names.Count == 1) return new TrayApp { Name = names[0], Key = names[0], Pinned = pinned, Shortcut = shortcut };
			string title = label.Split(new[] { " - ", " – ", " — ", ": " }, StringSplitOptions.None)[0].Trim();
			if (title.Length > 65) title = title.Substring(0, 65);
			if (title.Length == 0) title = "Unnamed icon";
			ulong key = 14695981039346656037UL;
			foreach (char c in title.ToUpperInvariant()) key = unchecked((key ^ c) * 1099511628211UL);
			return new TrayApp { Name = title, Key = "label-" + key.ToString("x16"), Pinned = pinned };
		}

		static Point Center(Rectangle rect)
		{
			return new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
		}

	}
}
