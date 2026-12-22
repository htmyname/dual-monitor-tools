// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Linq;

	sealed class TrayApp
	{
		public string Key;
		public string Name;
		public bool Pinned;
		public bool Shortcut;
	}

	// Null inherits the native arrangement for new apps. Explicit rules always
	// belong to a physical display, including when its primary role changes.
	sealed class TrayProfile
	{
		public bool? NewApps;
		public bool? QuickSettings;
		public readonly Dictionary<string, bool> Rules = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

		public bool Shows(TrayApp app, bool primary)
		{
			bool show;
			if (Rules.TryGetValue(app.Key, out show)) return show;
			return NewApps ?? (primary && app.Pinned);
		}

		public void SetAll(bool value)
		{
			NewApps = value;
			Rules.Clear();
		}

		static string Flag(bool? value)
		{
			return !value.HasValue ? "-" : value.Value ? "1" : "0";
		}

		static bool? Parse(string value) { return value == "-" ? (bool?)null : value == "1"; }

		public string Encode(string monitor)
		{
			var entries = Rules.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
				.Select(pair => Flag(pair.Value) + Uri.EscapeDataString(pair.Key));
			return Uri.EscapeDataString(monitor) + "|" + Flag(NewApps) + "|" + Flag(QuickSettings) + "|" + string.Join(",", entries);
		}

		public static Dictionary<string, TrayProfile> Decode(string value)
		{
			var result = new Dictionary<string, TrayProfile>(StringComparer.OrdinalIgnoreCase);
			foreach (string record in value.Split(';'))
			{
				string[] fields = record.Split('|');
				if (fields.Length != 4 || fields[0].Length == 0 || fields[0].Length > 2048 ||
					fields[1].Length != 1 || fields[2].Length != 1 || !"-01".Contains(fields[1]) || !"-01".Contains(fields[2])) continue;
				var profile = new TrayProfile { NewApps = Parse(fields[1]), QuickSettings = Parse(fields[2]) };
				foreach (string token in fields[3].Split(','))
					if (token.Length > 1 && token.Length <= 2048 && (token[0] == '1' || token[0] == '0'))
						profile.Rules[Uri.UnescapeDataString(token.Substring(1))] = token[0] == '1';
				result[Uri.UnescapeDataString(fields[0])] = profile;
			}
			return result;
		}
	}
}
