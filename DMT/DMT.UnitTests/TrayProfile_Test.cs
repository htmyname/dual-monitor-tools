using System;
using System.Linq;
using NUnit.Framework;
using DMT.Modules.General;

namespace DMT.UnitTests
{
	[TestFixture]
	public class TrayProfile_Test
	{
		static TrayApp App(string name, bool pinned = true)
		{
			return new TrayApp { Key = name, Name = name, Pinned = pinned };
		}

		static TraySnapshot Sample()
		{
			var model = new TraySnapshot();
			model.Windows["main"] = 101;
			model.Windows["left"] = 202;
			model.Windows["right"] = 303;
			model.Icons.AddRange(new[] { App("Chat.exe"), App("Work.exe"), App("Music.exe", false) });
			return model;
		}

		sealed class Loopback : System.IO.StringReader
		{
			public Action Resume;

			public Loopback(string script) : base(script) { }

			public override string ReadLine()
			{
				string value = base.ReadLine();
				if (value == "ok") Resume();
				return value;
			}
		}

		[Test, Timeout(5000)]
		public void TogglingTrayRestoresListsWithoutOpeningAnotherDiagnosticsSession()
		{
			const int cycles = 100;
			string script = string.Concat(Enumerable.Repeat("B\t0\n.\nok\n", cycles)) + "B\t0\n.\n";
			int scans = 0;
			ExplorerTraySession session = null;
			using (var input = new Loopback(script))
			using (var output = new System.IO.StringWriter())
			{
				session = new ExplorerTraySession(snapshot =>
				{
					if (++scans <= cycles) session.Pause();
					else session.Dispose();
				}, error => Assert.Fail(error.Message));
				input.Resume = session.Scan;
				session.RunProtocol(input, output);
				Assert.AreEqual(cycles + 1, scans);
				Assert.AreEqual(string.Concat(Enumerable.Repeat("scan\nreset\n", cycles)) + "scan\n",
					output.ToString().Replace("\r", ""));
			}
		}

		[Test]
		public void DefaultsPreserveNativePinnedAndHiddenIcons()
		{
			var state = Sample();
			var profile = new TrayProfile();
			Assert.AreEqual("101:1:110", state.Rule("main", profile, true));
			Assert.AreEqual("202:0:000", state.Rule("left", profile, false));
			Assert.IsNull(state.Rule("unplugged", profile, false));
		}

		[Test]
		public void ShowsEverythingOnPrimaryAndDifferentSubsetsElsewhere()
		{
			var state = Sample();
			var primary = new TrayProfile();
			primary.SetAll(true);
			var left = new TrayProfile();
			left.Rules["chat.exe"] = true;
			var right = new TrayProfile { QuickSettings = true };
			right.Rules["Work.exe"] = true;
			right.Rules["Music.exe"] = true;
			Assert.AreEqual("101:1:111", state.Rule("main", primary, true));
			Assert.AreEqual("202:0:100", state.Rule("left", left, false));
			Assert.AreEqual("303:1:011", state.Rule("right", right, false));
		}

		[TestCase(false, false, false)]
		[TestCase(false, false, true)]
		[TestCase(false, true, false)]
		[TestCase(false, true, true)]
		[TestCase(true, false, false)]
		[TestCase(true, false, true)]
		[TestCase(true, true, false)]
		[TestCase(true, true, true)]
		public void SupportsEverySubsetIncludingMoveAndCopyAfterReload(bool main, bool left, bool right)
		{
			var profiles = new[] { new TrayProfile(), new TrayProfile(), new TrayProfile() };
			string[] ids = { @"display\1", "display;|,2", "display–3" };
			string name = "Chat;|,☁.exe";
			bool[] choices = { main, left, right };
			for (int i = 0; i < 3; i++) profiles[i].Rules[name] = choices[i];
			string encoded = string.Join(";", profiles.Select((p, i) => p.Encode(ids[i])));
			var read = TrayProfile.Decode(encoded);
			foreach (int i in new[] { 2, 0, 1 }) Assert.AreEqual(choices[i], read[ids[i]].Shows(App(name), i == 0));
		}

		[Test]
		public void AllWithExceptionsHandlesNewAppsAndMultipleIconsPerApp()
		{
			var profile = new TrayProfile { QuickSettings = false };
			profile.SetAll(true);
			profile.Rules["Chat.exe"] = false;
			var state = Sample();
			state.Icons.Add(App("chat.exe", false));
			state.Icons.Add(App("New.exe", false));
			Assert.AreEqual("101:0:01101", state.Rule("main", profile, true));
			profile.SetAll(false);
			Assert.AreEqual("101:0:00000", state.Rule("main", profile, true));
			Assert.IsEmpty(profile.Rules);
		}

		[Test]
		public void RejectsMalformedProfilesWithoutDiscardingValidRecords()
		{
			var parsed = TrayProfile.Decode("bad;P|1|z|;R|0|-|1Chat.exe,?ignored");
			Assert.AreEqual(1, parsed.Count);
			Assert.IsTrue(parsed["R"].Shows(App("CHAT.EXE"), false));
			Assert.IsFalse(parsed["R"].Shows(App("Other.exe"), true));
		}

		[Test]
		public void MatchesExecutableAndDoesNotPersistRawTooltip()
		{
			var source = new TraySource();
			source.Icons.Add(new TrayIcon { App = "TeamChat.exe", Hint = "Chat" });
			Assert.AreEqual("TeamChat.exe", source.Match("Chat", true).Key);
			Assert.AreEqual("TeamChat.exe", source.Match("TeamChat", false).Key);
			var unknown = source.Match("Client - active meeting", false);
			Assert.AreEqual(unknown.Key, source.Match("Client - offline", false).Key);
			Assert.IsFalse(unknown.Key.Contains("Client"));
		}
	}
}
