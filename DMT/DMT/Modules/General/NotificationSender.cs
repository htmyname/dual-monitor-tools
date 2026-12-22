// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Diagnostics;
	using System.IO;
	using System.Runtime.InteropServices;
	using System.Text;
	using System.Windows.Automation;
	using System.Windows.Forms;
	using DMT.Library.PInvoke;

	sealed class NotificationRule
	{
		public readonly string Sender;
		public readonly string ProcessName;
		public readonly string Target;

		public NotificationRule(string sender, string processName, string target)
		{
			Sender = sender.Trim();
			ProcessName = processName.Trim();
			Target = target;
		}

		public string Encode()
		{
			return Uri.EscapeDataString(Sender) + "|" + Uri.EscapeDataString(ProcessName) + "|" + Uri.EscapeDataString(Target);
		}

		public static IEnumerable<NotificationRule> Decode(string text)
		{
			foreach (string record in text.Split(';'))
			{
				string[] fields = record.Split('|');
				if (fields.Length != 3 || Array.Exists(fields, field => field.Length > 2048)) continue;
				var rule = new NotificationRule(Uri.UnescapeDataString(fields[0]), Uri.UnescapeDataString(fields[1]),
					Uri.UnescapeDataString(fields[2]));
				if (rule.Sender.Length != 0 && rule.Target.Length != 0) yield return rule;
			}
		}
	}

	// Runs on a worker thread. A toast belongs to the shell, not the originating app.
	// Only read the visible SenderName field. Never request the title or message.
	static class NotificationSender
	{
		public static string Read(IntPtr window)
		{
			AutomationElement host = AutomationElement.FromHandle(window);
			if (host == null) return "";
			var senders = host.FindAll(TreeScope.Descendants,
				new PropertyCondition(AutomationElement.AutomationIdProperty, "SenderName"));
			string sender = "";
			double lowest = double.MinValue;
			// Windows shares one host between stacked banners. The newest is at the bottom.
			foreach (AutomationElement element in senders)
			{
				var info = element.Current;
				if (info.IsOffscreen || info.BoundingRectangle.Bottom < lowest) continue;
				lowest = info.BoundingRectangle.Bottom;
				sender = info.Name.Trim();
			}
			return sender;
		}

		static string Key(string name)
		{
			return WithoutExtension(name).Replace(" ", "").Replace("-", "").ToUpperInvariant();
		}

		public static bool Matches(string sender, string processName, string executable, string product, string description)
		{
			if (!string.IsNullOrEmpty(processName))
				return string.Equals(WithoutExtension(processName), WithoutExtension(executable), StringComparison.OrdinalIgnoreCase);
			string key = Key(sender);
			return key.Length > 0 && (Key(executable) == key || Key(product ?? "") == key || Key(description ?? "") == key);
		}

		static string WithoutExtension(string name)
		{
			return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
		}

		public static string WindowDisplay(string sender, string processName)
		{
			if (string.IsNullOrEmpty(sender)) return null;
			string result = null;
			var seen = new HashSet<uint>();
			// EnumWindows visits the foreground window first. Ignore tray helpers,
			// minimised windows and windows on other virtual desktops.
			NativeMethods.EnumWindows(delegate(IntPtr hwnd, uint unused)
			{
				if (!NativeMethods.IsWindowVisible(hwnd) || IsIconic(hwnd) || IsCloaked(hwnd)) return true;
				int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
				if ((style & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;
				NativeMethods.RECT r;
				if (!NativeMethods.GetWindowRect(hwnd, out r) || r.right <= r.left + 1 || r.bottom <= r.top + 1) return true;
				uint pid;
				NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
				if (!seen.Add(pid)) return true;
				string path = ImagePath(pid);
				if (string.IsNullOrEmpty(path)) return true;
				string exe = Path.GetFileName(path);
				if (!Matches(sender, processName, exe, null, null))
				{
					if (!string.IsNullOrEmpty(processName) || path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
					try
					{
						var version = FileVersionInfo.GetVersionInfo(path);
						if (!Matches(sender, null, exe, version.ProductName, version.FileDescription)) return true;
					}
					catch (IOException) { return true; }
					catch (ArgumentException) { return true; }
					catch (System.Security.SecurityException) { return true; }
					catch (UnauthorizedAccessException) { return true; }
					catch (System.ComponentModel.Win32Exception) { return true; }
				}
				result = Screen.FromHandle(hwnd).DeviceName;
				return false;
			}, 0);
			return result;
		}

		public static bool IsCloaked(IntPtr hwnd)
		{
			int cloaked;
			return DwmGetWindowAttribute(hwnd, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0;
		}

		public static string ImagePath(uint pid)
		{
			const int QueryLimitedInformation = 0x1000;
			IntPtr process = OpenProcess(QueryLimitedInformation, false, pid);
			if (process == IntPtr.Zero) return null;
			try
			{
				int length = 1024;
				var path = new StringBuilder(length);
				return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
			}
			finally { CloseHandle(process); }
		}

		[DllImport("user32.dll")]
		static extern bool IsIconic(IntPtr hwnd);
		[DllImport("dwmapi.dll")]
		static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
		[DllImport("kernel32.dll")]
		static extern IntPtr OpenProcess(int access, bool inherit, uint id);
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder buffer, ref int size);
		[DllImport("kernel32.dll")]
		static extern bool CloseHandle(IntPtr handle);
	}
}
