// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.UnitTests
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using DMT.Library.Settings;
	using DMT.Modules.General;
	using Microsoft.Win32;
	using NUnit.Framework;

	[TestFixture]
	public class PersistentTray_Test
	{
		// The tests use an isolated registry subtree and an in-memory profile.
		sealed class Settings : ISettingsService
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
			public int GetSettingAsInt(string m, string k, int d = 0) { throw new NotSupportedException(); }
			public uint GetSettingAsUInt(string m, string k, uint d = 0) { throw new NotSupportedException(); }
			public void SetSetting(string m, string k, string v) { _values[m + k] = v; }
			public void SetSetting(string m, string k, bool v) { SetSetting(m, k, v.ToString()); }
			public void SetSetting(string m, string k, int v) { throw new NotSupportedException(); }
			public void SetSetting(string m, string k, uint v) { throw new NotSupportedException(); }
			public void SaveSettings() { Saves++; }
		}

		string _path;
		Settings _settings;
		PersistentTray _tray;

		[SetUp]
		public void Setup()
		{
			_path = @"Software\DMT-Test-" + Guid.NewGuid().ToString("N");
			_settings = new Settings();
			_tray = new PersistentTray(_settings, _path);
			Register("10", "Chat.exe", null);
			Register("11", "CHAT.EXE", 1);
			Register("12", "Reader.exe", 0);
		}

		[TearDown]
		public void Cleanup()
		{
			Registry.CurrentUser.DeleteSubKeyTree(_path, false);
		}

		void Register(string id, string app, int? state)
		{
			using (var key = Registry.CurrentUser.CreateSubKey(_path + "\\" + id))
			{
				key.SetValue("ExecutablePath", @"C:\Apps\" + app);
				if (state.HasValue) key.SetValue("IsPromoted", state.Value);
				else key.DeleteValue("IsPromoted", false);
			}
		}

		object Read(string id)
		{
			using (var key = Registry.CurrentUser.OpenSubKey(_path + "\\" + id))
				return key.GetValue("IsPromoted");
		}

		[TestCase(true)]
		[TestCase(false)]
		public void TaskbarResetLeavesVisibilityAndCursorPreferencesAlone(bool enabled)
		{
			_tray.Set("Chat.exe", true);
			_settings.SetSetting("MultiTray", "Profiles", "primary|1|1|0Reader.exe");
			_settings.SetSetting("Cursor", "DelayLockingOnPrimaryReturn", true);
			_settings.SetSetting("Taskbar", "Enabled", enabled);
			_settings.SetSetting("Taskbar", "Profiles",
				"main|Custom|52/32/44/20/36/108|180;offline|MatchVisual|48/24/44/16/32/100|185|main,2560,1600,2560,1440,1000,947");
			var sizing = new TaskbarSizing(null, _settings);
			Assert.IsTrue(sizing.CanReset);
			sizing.Reset();
			Assert.IsFalse(sizing.Enabled);
			Assert.IsFalse(sizing.CanReset);
			sizing.Save();
			Assert.IsEmpty(_settings.GetSetting("Taskbar", "Profiles"));
			Assert.IsFalse(new TaskbarSizing(null, _settings).CanReset);
			Assert.AreEqual(true, new PersistentTray(_settings, _path).Rule("Chat.exe"));
			Assert.AreEqual("primary|1|1|0Reader.exe", _settings.GetSetting("MultiTray", "Profiles"));
			Assert.IsTrue(_settings.GetSettingAsBool("Cursor", "DelayLockingOnPrimaryReturn"));
		}

		[Test]
		public void DisabledRulesAndMalformedNamesDoNotTouchWindows()
		{
			foreach (string input in new[] { @"folder\chat.exe", "reader", "*.exe", "abc/def.exe", "", " x.exe" })
				_tray.Set(input, true);
			Assert.IsEmpty(_tray.Apps);
			_tray.Set("chat.exe", true);
			_tray.Reconcile();
			Assert.IsNull(Read("10"));
			Assert.AreEqual(2, _tray.KnownApps().Count());
			Assert.IsNull(_tray.Override("chat.exe", true));
		}

		[Test]
		public void IndependentDefaultsSurviveSwitchingAndRestart()
		{
			_tray.Enable(true);
			_tray.Set("chat.exe", true);
			_tray.Reconcile();
			Assert.AreEqual(1, Read("10"));
			int saves = _settings.Saves;
			_tray.Reconcile();
			Assert.AreEqual(saves, _settings.Saves);
			_tray.Set("Chat.exe", false);
			_tray.Reconcile();
			Assert.AreEqual(0, Read("10"));
			Assert.AreEqual(0, Read("11"));
			_tray = new PersistentTray(_settings, _path);
			Assert.AreEqual(false, _tray.Rule("CHAT.EXE"));
			_tray.Set("chat.exe", null);
			_tray.Reconcile();
			Assert.IsNull(Read("10"));
			Assert.AreEqual(1, Read("11"));
			Assert.AreEqual(0, Read("12"));
			Assert.IsEmpty(_settings.GetSetting("PersistentTray", "Originals"));
		}

		[Test]
		public void NewRegistrationsAndExternalChangesRespectExistingRules()
		{
			_tray.Set("Player;Music.exe", true);
			_tray.Enable(true);
			_tray.Reconcile();
			Register("14", "Player;Music.exe", 1);
			_tray.Reconcile();
			Register("14", "Player;Music.exe", 0);
			_tray = new PersistentTray(_settings, _path);
			_tray.Reconcile();
			Assert.AreEqual(1, Read("14"));
			_tray.Enable(false);
			_tray.Reconcile();
			Assert.AreEqual(1, Read("14"));
			Assert.AreEqual(true, _tray.Rule("PLAYER;music.exe"));
		}

		[Test]
		public void ReusedRegistrationCannotRestoreAnUnrelatedApp()
		{
			_tray.Set("chat.exe", false);
			_tray.Enable(true);
			_tray.Reconcile();
			Register("11", "New.exe", 0);
			Registry.CurrentUser.DeleteSubKey(_path + @"\10");
			_tray.Reconcile(true);
			Assert.AreEqual(0, Read("11"));
			Assert.IsEmpty(_settings.GetSetting("PersistentTray", "Originals"));
		}

		[Test]
		public void ExitRestoresOriginalsButKeepsRulesForNextStart()
		{
			_tray.Set("reader.exe", true);
			_tray.Enable(true);
			_tray.Reconcile();
			Assert.AreEqual(1, Read("12"));
			_tray.Reconcile(true);
			Assert.AreEqual(0, Read("12"));
			new PersistentTray(_settings, _path).Reconcile();
			Assert.AreEqual(1, Read("12"));
		}

		[Test]
		public void HiddenAppsAndStaleShortcutsCannotGenerateShortcuts()
		{
			using (var key = Registry.CurrentUser.OpenSubKey(_path + @"\10", true)) key.SetValue("UID", 1);
			using (var key = Registry.CurrentUser.OpenSubKey(_path + @"\11", true)) key.SetValue("UID", 1);
			using (var key = Registry.CurrentUser.OpenSubKey(_path + @"\12", true)) key.SetValue("UID", 2);
			Register("13", "DMT.exe", 0);
			using (var key = Registry.CurrentUser.OpenSubKey(_path + @"\13", true))
				key.SetValue("IconGuid", TrayShortcut.Identity("Chat.exe").ToString("B"));
			_tray.Set("Chat.exe", true);
			_tray.Set("Reader.exe", false);
			_tray.Set("DMT.exe", true);
			_tray.Enable(true);
			_tray.Reconcile();
			Assert.AreEqual(1, _tray.Registrations.Count);
			Assert.AreEqual(1, _tray.Registrations["CHAT.exe"].Single().Id);
			Assert.AreEqual(0, Read("13"));
			_tray.Enable(false);
			_tray.Reconcile();
			Assert.IsEmpty(_tray.Registrations);
		}

		[Test]
		public void WindowsDefaultLeavesTheNativePreferenceAndAllowsIndependentPins()
		{
			using (var key = Registry.CurrentUser.OpenSubKey(_path + @"\10", true)) key.SetValue("UID", 1);
			var original = Read("10");
			_tray.Enable(true);
			_tray.Reconcile();
			Assert.AreEqual(original, Read("10"));
			Assert.AreEqual(1, _tray.Registrations["CHAT.exe"].Single().Id);
			var src = new TraySource();
			src.Registered.Add("Chat.exe");
			var state = new TraySnapshot();
			state.Windows.Add("screen", 4);
			state.Icons.Add(src.Match(TrayShortcut.Prefix + "Chat.exe", false));
			var profile = new TrayProfile();
			Assert.AreEqual("4:1:0", state.Rule("screen", profile, true, null, _tray));
			Assert.AreEqual("4:0:0", state.Rule("screen", profile, false, null, _tray));
			profile.Rules["chat.exe"] = true;
			Assert.AreEqual("4:0:1", state.Rule("screen", profile, false, null, _tray));
			state.Icons.Add(new TrayApp { Key = "chat.exe" });
			state.Icons.Add(new TrayApp { Key = "chat.exe" });
			Assert.AreEqual("4:0:011", state.Rule("screen", profile, false, null, _tray));
		}

		[Test]
		public void OriginalTooltipWinsOverReorderedPrimaryButtons()
		{
			var src = new TraySource();
			src.Icons.Add(new TrayIcon { App = "Chat.exe", InitialHint = "Messenger", Hint = "Books" });
			src.Icons.Add(new TrayIcon { App = "Reader.exe", InitialHint = "Books", Hint = "Messenger" });
			Assert.AreEqual("Chat.exe", src.Match("Messenger", true).Key);
		}

		[Test]
		public void DetectNativeIconReusingTheSameOwnerOrGuid()
		{
			var owners = new List<IntPtr> { new IntPtr(21), new IntPtr(24) };
			var guid = Guid.NewGuid();
			var keys = new[] { new TrayIcon.Identifier { Guid = guid }, new TrayIcon.Identifier { Id = 1 } };
			bool visible = true;
			Func<TrayIcon.Identifier, bool> callback = id => visible && id.Id == 1 && id.Owner == owners[1];
			Assert.IsTrue(TrayShortcuts.HasNativeIcon(keys, owners, callback));
			visible = false;
			Assert.IsFalse(TrayShortcuts.HasNativeIcon(keys, owners, callback));
			visible = true;
			Assert.IsTrue(TrayShortcuts.HasNativeIcon(keys, owners, callback));
			Assert.IsTrue(TrayShortcuts.HasNativeIcon(keys, owners, id => id.Guid == guid));
		}

		[Test]
		public void OriginalAndTemporaryIconsUseTheSameDisplayRules()
		{
			var guid = TrayShortcut.Identity("Chat.exe");
			Assert.AreEqual(guid, TrayShortcut.Identity("CHAT.exe"));
			Assert.AreNotEqual(guid, TrayShortcut.Identity("Reader.exe"));
			Assert.IsNull(TrayShortcut.OriginalApp(guid, "Reader.exe"));
			Assert.AreEqual("Chat.exe", TrayShortcut.OriginalApp(guid, "Chat.exe"));
			_tray.Set("Chat.exe", true);
			_tray.Enable(true);
			var left = new TrayProfile { NewApps = false };
			left.Rules["chat.exe"] = true;
			var right = new TrayProfile { NewApps = false };
			foreach (string label in new[] { "Chat", TrayShortcut.Prefix + "Chat.exe", "Chat" })
			{
				var source = new TraySource();
				source.Icons.Add(new TrayIcon { App = "Chat.exe", Hint = label });
				var snapshot = new TraySnapshot();
				snapshot.Icons.Add(source.Match(label, true));
				snapshot.Windows.Add("primary", 17);
				snapshot.Windows.Add("left", 18);
				snapshot.Windows.Add("right", 19);
				Assert.AreEqual("17:1:1", snapshot.Rule("primary", right, true, null, _tray));
				Assert.AreEqual("18:0:1", snapshot.Rule("left", left, false, null, _tray));
				Assert.AreEqual("19:0:0", snapshot.Rule("right", right, false, null, _tray));
			}
		}

		[Test]
		public void VisiblePinsPrimaryAndHiddenAlwaysWinsOverAllApps()
		{
			_tray.Set("chat.exe", true);
			_tray.Set("reader.exe", false);
			_tray.Enable(true);
			var state = new TraySnapshot();
			state.Windows.Add("screen", 7);
			state.Icons.Add(new TrayApp { Key = "Chat.exe" });
			state.Icons.Add(new TrayApp { Key = "Reader.exe", Pinned = true });
			var profile = new TrayProfile();
			profile.SetAll(false);
			Assert.AreEqual("7:1:10", state.Rule("screen", profile, true, null, _tray));
			Assert.AreEqual("7:0:00", state.Rule("screen", profile, false, null, _tray));
			profile.SetAll(true);
			Assert.AreEqual("7:0:10", state.Rule("screen", profile, false, null, _tray));
			_tray.Enable(false);
			Assert.AreEqual("7:0:11", state.Rule("screen", profile, false, null, _tray));
		}
	}
}
