// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.UnitTests
{
	using System;
	using System.Collections.Generic;
	using DMT.Library.Settings;

	sealed class TestSettings : ISettingsService
	{
		readonly Dictionary<string, string> _values = new Dictionary<string, string>();
		public int Saves;
		public bool SettingExists(string m, string k) { return _values.ContainsKey(m + k); }
		public string GetSetting(string m, string k) { return GetSettingAsString(m, k); }
		public string GetSettingAsString(string m, string k, string d = "")
		{
			return SettingExists(m, k) ? _values[m + k] : d;
		}
		public bool GetSettingAsBool(string m, string k, bool d = false) { return bool.Parse(GetSettingAsString(m, k, d.ToString())); }
		public int GetSettingAsInt(string m, string k, int d = 0) { return int.Parse(GetSettingAsString(m, k, d.ToString())); }
		public uint GetSettingAsUInt(string m, string k, uint d = 0) { throw new NotSupportedException(); }
		public void SetSetting(string m, string k, string v) { _values[m + k] = v; }
		public void SetSetting(string m, string k, bool v) { SetSetting(m, k, v.ToString()); }
		public void SetSetting(string m, string k, int v) { SetSetting(m, k, v.ToString()); }
		public void SetSetting(string m, string k, uint v) { throw new NotSupportedException(); }
		public void SaveSettings() { Saves++; }
	}
}
