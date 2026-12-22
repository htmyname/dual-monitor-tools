// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.IO;
	using System.Linq;
	using System.Security;
	using DMT.Library.Settings;
	using Microsoft.Win32;

	// Explorer owns the icon, its lifetime and its callbacks. DMT only overrides
	// the promotion preference of registrations belonging to selected executables.
	sealed class PersistentTray
	{
		const string Promotion = "IsPromoted";
		readonly BoolSetting _enabled;
		readonly StringSetting _rules;
		readonly StringSetting _originals;
		readonly Dictionary<string, bool> _apps = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
		readonly Dictionary<string, string> _saved = new Dictionary<string, string>();
		readonly string _path;
		internal readonly Dictionary<string, List<TrayIcon.Identifier>> Registrations =
			new Dictionary<string, List<TrayIcon.Identifier>>(StringComparer.OrdinalIgnoreCase);

		public bool Enabled { get { return _enabled.Value; } }
		// Windows default can still keep a withdrawn icon in the overflow.
		public bool Active { get { return Enabled; } }
		public bool Failed { get; private set; }
		public IEnumerable<string> Apps { get { return _apps.Keys; } }

		public PersistentTray(ISettingsService settings, string path = TraySource.RegistryPath)
		{
			_path = path;
			_enabled = new BoolSetting(settings, "PersistentTray", "Enabled");
			_rules = new StringSetting(settings, "PersistentTray", "Rules");
			_originals = new StringSetting(settings, "PersistentTray", "Originals");
			foreach (string rule in _rules.Value.Split(';'))
			{
				if (rule.Length < 2 || rule.Length > 4096 || (rule[0] != '0' && rule[0] != '1')) continue;
				string app = Uri.UnescapeDataString(rule.Substring(1));
				if (Valid(app)) _apps[app] = rule[0] == '1';
			}
			foreach (string item in _originals.Value.Split(';'))
			{
				string[] fields = item.Split('|');
				ulong id;
				if (fields.Length != 2 || !ulong.TryParse(fields[0], out id) || fields[1].Length < 2 ||
					fields[1].Length > 4096 || "-01".IndexOf(fields[1][0]) < 0) continue;
				string entry = Uri.UnescapeDataString(fields[1]);
				if (Valid(entry.Substring(1))) _saved[fields[0]] = entry;
			}
		}

		public static bool Valid(string name)
		{
			return !string.IsNullOrWhiteSpace(name) && name.Length > 4 && name.Length <= 255 &&
				name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
				name.IndexOfAny(Path.GetInvalidFileNameChars()) == -1 && name == name.Trim();
		}

		public bool? Rule(string name)
		{
			bool show;
			return _apps.TryGetValue(name, out show) ? (bool?)show : null;
		}

		public bool? Override(string app, bool primary)
		{
			if (!Active) return null;
			var rule = Rule(app);
			return primary || rule == false ? rule : null;
		}

		public void Enable(bool enabled)
		{
			if (_enabled.Value != enabled) _enabled.Value = enabled;
		}

		public void Set(string app, bool? visible)
		{
			if (!Valid(app) || Rule(app) == visible) return;
			if (visible.HasValue) _apps[app] = visible.Value;
			else _apps.Remove(app);
			_rules.Value = string.Join(";", _apps.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
				.Select(pair => (pair.Value ? "1" : "0") + Uri.EscapeDataString(pair.Key)));
		}

		internal static string ApplicationName(RegistryKey key, string previous = null)
		{
			if (key == null) return null;
			string path = key.GetValue("ExecutablePath") as string;
			if (string.IsNullOrEmpty(path)) return null;
			string name = path.Substring(path.LastIndexOf('\\') + 1);
			if (!Valid(name)) return null;
			Guid guid;
			return Guid.TryParse(key.GetValue("IconGuid") as string, out guid) && TrayShortcut.IsShortcut(guid)
				? TrayShortcut.OriginalApp(guid, previous) : name;
		}

		static bool Unavailable(Exception e)
		{
			return e is IOException || e is SecurityException || e is UnauthorizedAccessException;
		}

		public IEnumerable<string> KnownApps()
		{
			var names = new HashSet<string>(_apps.Keys, StringComparer.OrdinalIgnoreCase);
			try
			{
				using (var root = Registry.CurrentUser.OpenSubKey(_path))
				if (root != null)
				foreach (string id in root.GetSubKeyNames())
				using (var entry = root.OpenSubKey(id))
				{
					string name = ApplicationName(entry);
					if (name != null) names.Add(name);
				}
			}
			catch (Exception e) { if (!Unavailable(e)) throw; }
			return names.OrderByDescending(app => _apps.ContainsKey(app)).ThenBy(app => app, StringComparer.OrdinalIgnoreCase);
		}

		void SaveOriginals()
		{
			string text = string.Join(";", _saved.OrderBy(pair => pair.Key, StringComparer.Ordinal)
				.Select(pair => pair.Key + "|" + Uri.EscapeDataString(pair.Value)));
			if (_originals.Value != text) _originals.Value = text;
		}

		// Save each registration separately. One executable can own several icons,
		// with different defaults. Missing values must be removed again on restore.
		public void Reconcile(bool restore = false)
		{
			Failed = false;
			Registrations.Clear();
			if ((restore || !Active) && _saved.Count == 0) return;
			try
			{
				using (var root = Registry.CurrentUser.OpenSubKey(_path))
				{
					if (root == null) { Failed = true; return; }
					var ids = new HashSet<string>(root.GetSubKeyNames());
					foreach (var stale in _saved.Keys.Where(k => !ids.Contains(k)).ToArray()) _saved.Remove(stale);
					var updates = new List<Action>();
					foreach (string id in ids)
					{
						ulong number;
						if (!ulong.TryParse(id, out number)) continue;
						try
						{
							using (var key = root.OpenSubKey(id))
							{
								string saved;
								_saved.TryGetValue(id, out saved);
								string app = ApplicationName(key, saved == null ? null : saved.Substring(1));
								if (app == null) continue;
								if (saved != null &&
									!string.Equals(saved.Substring(1), app, StringComparison.OrdinalIgnoreCase))
								{
									_saved.Remove(id);
									saved = null;
								}
								bool? rule = restore || !Active ? null : Rule(app);
								if (!restore && Active && rule != false)
								{
									bool shortcut = RememberIcon(app, key);
									// Only promote DMT's window shortcut when explicitly requested.
									// Windows retains the native application's own preference.
									if (shortcut && !rule.HasValue) rule = false;
								}
								if (!rule.HasValue && saved == null) continue;
								object raw = key.GetValue(Promotion);
								if (raw != null && !object.Equals(raw, 0) && !object.Equals(raw, 1)) { Failed = true; continue; }
								string current = raw == null ? "-" : raw.ToString();
								string target = rule.HasValue ? (rule.Value ? "1" : "0") : saved.Substring(0, 1);
								if (saved == null) _saved[id] = current + app;
								if (current == target)
								{
									if (!rule.HasValue) _saved.Remove(id);
									continue;
								}
								updates.Add(() => Write(root, id, app, target, !rule.HasValue));
							}
						}
						catch (Exception e) { if (!Unavailable(e)) throw; Failed = true; }
					}
					// Journal originals before modifying any of the user's Windows settings.
					SaveOriginals();
					foreach (var apply in updates) apply();
					if (updates.Count > 0) SaveOriginals();
				}
			}
			catch (Exception e) { if (!Unavailable(e)) throw; Failed = true; }
		}

		bool RememberIcon(string app, RegistryKey key)
		{
			var icon = new TrayIcon.Identifier();
			if (!Guid.TryParse(key.GetValue("IconGuid") as string, out icon.Guid) || icon.Guid == Guid.Empty)
			{
				object id = key.GetValue("UID");
				if (!(id is int)) return false;
				icon.Id = unchecked((uint)(int)id);
			}
			if (TrayShortcut.IsShortcut(icon.Guid)) return true;
			List<TrayIcon.Identifier> list;
			if (!Registrations.TryGetValue(app, out list)) Registrations.Add(app, list = new List<TrayIcon.Identifier>());
			if (!list.Contains(icon)) list.Add(icon);
			return false;
		}

		void Write(RegistryKey root, string id, string app, string target, bool restoring)
		{
			try
			{
				using (var entry = root.OpenSubKey(id, true))
				{
					if (!string.Equals(app, ApplicationName(entry, app), StringComparison.OrdinalIgnoreCase)) return;
					if (target == "-") entry.DeleteValue(Promotion, false);
					else entry.SetValue(Promotion, target == "1" ? 1 : 0, RegistryValueKind.DWord);
					if (restoring) _saved.Remove(id);
				}
			}
			catch (Exception e) { if (!Unavailable(e)) throw; Failed = true; }
		}
	}
}
