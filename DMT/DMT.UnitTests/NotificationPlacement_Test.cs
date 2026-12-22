using System;
using System.Drawing;
using System.Linq;
using DMT.Modules.General;
using NUnit.Framework;

namespace DMT.UnitTests
{
	[TestFixture]
	public class NotificationPlacement_Test
	{
		[TestCase(0, -990, 40)]
		[TestCase(1, -600, 40)]
		[TestCase(2, -210, 40)]
		[TestCase(3, -990, 370)]
		[TestCase(4, -600, 370)]
		[TestCase(5, -210, 370)]
		[TestCase(6, -990, 700)]
		[TestCase(7, -600, 700)]
		[TestCase(8, -210, 700)]
		[TestCase(99, -210, 700)]
		public void AlignsInsideWorkingArea(int alignment, int x, int y)
		{
			var result = NotificationLayout.Place(new Rectangle(-1000, 20, 1000, 800),
				new Size(200, 100), 96, 96, alignment, 10, 20);
			Assert.AreEqual(new Rectangle(x, y, 200, 100), result);
		}

		[Test]
		public void ScalesBetweenDifferentMonitorDpis()
		{
			var result = NotificationLayout.Place(new Rectangle(2560, 0, 2560, 1380),
				new Size(594, 255), 144, 120, 0, 48, 64);
			Assert.AreEqual(new Rectangle(2620, 80, 495, 213), result);
		}

		[Test]
		public void FitsSmallScreensWithOversizedMarginsAndStack()
		{
			var result = NotificationLayout.Place(new Rectangle(0, -240, 320, 240),
				new Size(300, 500), 96, 96, 0, 600, 500);
			Assert.AreEqual(new Rectangle(20, -240, 300, 240), result);
		}

		[TestCase(true, "window", "app", "general", "window")]
		[TestCase(true, null, "app", "general", "app")]
		[TestCase(false, "window", "app", "general", "app")]
		[TestCase(false, "window", null, "general", "general")]
		[TestCase(true, null, "unplugged", "general", "general")]
		[TestCase(true, null, null, "unplugged", "primary")]
		public void PrefersVisibleAppThenRuleThenGlobalThenPrimary(bool follow, string window,
			string app, string general, string expected)
		{
			Assert.AreEqual(expected, NotificationPlacement.SelectMonitor(follow, window, app, general,
				"primary", id => id == "unplugged" ? null : id));
		}

		[Test]
		public void KeepsUnicodeAndDelimitersAcrossReload()
		{
			var rule = new NotificationRule("Chat | % ; ✉", "my app.exe", @"\\?\DISPLAY#1;a");
			var decoded = NotificationRule.Decode("bad;||;" + rule.Encode() + ";broken|record").Single();
			Assert.AreEqual(rule.Sender, decoded.Sender);
			Assert.AreEqual(rule.ProcessName, decoded.ProcessName);
			Assert.AreEqual(rule.Target, decoded.Target);
		}

		[Test]
		public void EditingAnExistingProfileKeepsItsOtherAppsAndDisconnectedDisplays()
		{
			var profile = new TestSettings();
			const string missing = @"\\?\DISPLAY#lost;1";
			var offline = new NotificationRule("Chat", "Chat.exe", missing);
			profile.SetSetting("Notifications", "AppDefaults", offline.Encode());
			using (var placement = new NotificationPlacement(profile, null))
			{
				Assert.IsTrue(placement.SaveRule(null, "Music", "", NotificationPlacement.UnderCursor));
				Assert.IsTrue(placement.SaveRule(placement.RuleFor("chat"), " Mail ", " Mail.exe ", missing));
				Assert.AreEqual(2, profile.Saves);
				placement.InvalidateDisplays();
				placement.Enable(false);
			}
			using (var reopened = new NotificationPlacement(profile, null))
			{
				CollectionAssert.AreEqual(new[] { "Mail", "Music" }, reopened.Rules.Select(rule => rule.Sender));
				Assert.AreEqual(missing, reopened.RuleFor("MAIL").Target);
				Assert.AreEqual("Mail.exe", reopened.RuleFor("Mail").ProcessName);
				Assert.AreEqual(NotificationPlacement.UnderCursor, reopened.RuleFor("Music").Target);
				reopened.RemoveRule(reopened.RuleFor("Mail"));
			}
			using (var reopened = new NotificationPlacement(profile, null))
				Assert.AreEqual("Music", reopened.Rules.Single().Sender);
		}

		[Test]
		public void BlankNamesConflictsAndStaleEditsCannotOverwriteSavedApps()
		{
			var profile = new TestSettings();
			using (var placement = new NotificationPlacement(profile, null))
			{
				const string target = NotificationPlacement.Primary;
				Assert.IsTrue(placement.SaveRule(null, "Chat", "", target));
				Assert.IsTrue(placement.SaveRule(null, "Mail", "", target));
				var first = placement.RuleFor("Chat");
				Assert.IsFalse(placement.SaveRule(first, "   ", "", target));
				Assert.IsFalse(placement.SaveRule(first, " mail ", "", target));
				Assert.IsFalse(placement.SaveRule(null, "CHAT", "", target));
				Assert.IsTrue(placement.SaveRule(first, "CHAT", "Chat.exe", NotificationPlacement.UseDefault));
				Assert.IsFalse(placement.SaveRule(first, "Stale", "", target));
				placement.RemoveRule(first);
				Assert.AreEqual(3, profile.Saves);
			}
			using (var reopened = new NotificationPlacement(profile, null))
			{
				Assert.AreEqual("Chat.exe", reopened.RuleFor("Chat").ProcessName);
				Assert.AreEqual(NotificationPlacement.UseDefault, reopened.RuleFor("Chat").Target);
				Assert.AreEqual(NotificationPlacement.Primary, reopened.RuleFor("Mail").Target);
			}
		}

		[TestCase("My App", "", "my-app.exe", "", "", true)]
		[TestCase("My App", "", "background.exe", "My App", "", true)]
		[TestCase("My App", "", "background.exe", "", "My app", true)]
		[TestCase("My App", "alias", "Alias.exe", "", "", true)]
		[TestCase("My App", "alias.exe", "my-app.exe", "My App", "", false)]
		[TestCase("Chat", "", "chat-client.exe", "", "", false)]
		public void MatchesSpecificApps(string sender, string alias, string exe, string product, string description, bool expected)
		{
			Assert.AreEqual(expected, NotificationSender.Matches(sender, alias, exe, product, description));
		}
	}
}
