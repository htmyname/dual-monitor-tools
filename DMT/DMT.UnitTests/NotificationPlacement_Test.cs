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
