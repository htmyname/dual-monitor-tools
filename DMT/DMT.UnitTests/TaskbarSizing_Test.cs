// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.UnitTests
{
	using System;
	using System.IO;
	using DMT.Modules.General;
	using NUnit.Framework;

	[TestFixture]
	public class TaskbarSizing_Test
	{
		static BarDisplay Screen(int ppi, int dpi, bool primary = false)
		{
			return new BarDisplay { Ppi = ppi, Dpi = dpi, Primary = primary,
				Profile = new BarProfile { Mode = primary ? BarMode.Windows : BarMode.MatchPrimary } };
		}

		[TestCase(167, 144, 122, 144, "35/18/32/12/23/73")]
		[TestCase(167, 144, 122, 120, "42/21/39/14/28/88")]
		[TestCase(96, 96, 144, 144, "48/24/44/16/32/100")]
		[TestCase(0, 144, 122, 96, "72/36/66/24/48/150")]
		[TestCase(167, 96, 0, 96, "48/24/44/16/32/100")]
		[TestCase(120, 120, 120, 144, "40/20/37/13/27/83")]
		public void MatchUsesPhysicalDensityAndEffectiveDpi(int referencePpi, int referenceDpi,
			int targetPpi, int targetDpi, string expected)
		{
			var main = Screen(referencePpi, referenceDpi, true);
			var secondary = Screen(targetPpi, targetDpi);
			Assert.IsNull(main.Resolve(null));
			Assert.AreEqual(expected, secondary.Resolve(main).ToString());
		}

		[Test]
		public void ActualDiagonalsOverrideIncorrectPanelMetadata()
		{
			var main = Screen(167, 144, true);
			var side = Screen(122, 144);
			main.Width = side.Width = 2560;
			main.Height = 1600;
			side.Height = 1440;
			Assert.AreEqual(24.1, side.ReportedInches, 0.1);
			main.Profile.DiagonalTenths = 180;
			side.Profile.DiagonalTenths = 185;
			Assert.AreEqual(0.94665, side.Density / main.Density, 0.00001);
			Assert.AreEqual("45/23/42/15/30/94", side.Resolve(main).ToString());
			side.Ppi = 0;
			Assert.AreEqual(45, side.Resolve(main).Height);
			side.Profile.DiagonalTenths = 0;
			Assert.AreEqual(48, side.Resolve(main).Height);
		}

		[Test]
		public void PixelMatchIgnoresDensityAndStillAccountsForWindowsScaling()
		{
			var main = Screen(167, 144, true);
			var side = Screen(122, 144);
			side.Profile.Mode = BarMode.MatchPixels;
			Assert.AreEqual(BarSize.Standard.ToString(), side.Resolve(main).ToString());
			side.Dpi = 96;
			Assert.AreEqual(72, side.Resolve(main).Height);
			side.Primary = true;
			Assert.IsNull(side.Resolve(side));
		}

		[Test]
		public void CalibrationSurvivesSavingAlongsideOlderProfiles()
		{
			var a = new BarProfile { DiagonalTenths = 185, Mode = BarMode.MatchPrimary };
			var b = new BarProfile { Mode = BarMode.Windows };
			var loaded = BarProfile.Decode(a.Encode("a") + ";" + b.Encode("b") + ";" + b.Encode("c") + "|-1");
			Assert.AreEqual(185, loaded["a"].DiagonalTenths);
			Assert.AreEqual(0, loaded["b"].DiagonalTenths);
			Assert.AreEqual(0, loaded["c"].DiagonalTenths);
			Assert.AreEqual(BarMode.MatchPrimary, loaded["a"].Mode);
		}

		[Test]
		public void MatchFollowsCustomPrimaryIncludingNotificationArea()
		{
			var main = Screen(150, 120, true);
			var right = Screen(150, 120);
			main.Profile.Mode = BarMode.Custom;
			main.Profile.Custom = new BarSize(56, 30, 50, 17, 28, 112);
			Assert.AreEqual(main.Profile.Custom.ToString(), right.Resolve(main).ToString());
			main.Profile.Mode = BarMode.Compact;
			Assert.AreEqual(BarSize.Compact.ToString(), right.Resolve(main).ToString());
			right.Profile.Mode = BarMode.Large;
			Assert.AreEqual(BarSize.Large, right.Resolve(main));
		}

		[Test]
		public void NoRecursiveReferenceWhenPrimaryChangesOrIsUnplugged()
		{
			var display = Screen(167, 144);
			Assert.IsNull(display.Resolve(null));
			display.Primary = true;
			Assert.IsNull(display.Resolve(display));
			Assert.AreEqual(BarMode.MatchPrimary, display.Profile.Mode);
			display.Primary = false;
			Assert.IsNotNull(display.Resolve(Screen(190, 144, true)));
		}

		[Test]
		public void ProfilesKeepCustomDimensionsByScreenWhenOrderChanges()
		{
			var a = new BarProfile { Mode = BarMode.Custom, Custom = new BarSize(46, 24, 42, 14, 32, 90) };
			var b = new BarProfile { Mode = BarMode.MatchPrimary };
			var profiles = BarProfile.Decode("invalid;bad|Windows|0;missing|99|48/24/44/16/32/100;" +
				b.Encode("right") + ";" + a.Encode(@"left;|\"));
			Assert.AreEqual(2, profiles.Count);
			Assert.AreEqual(BarMode.MatchPrimary, profiles["right"].Mode);
			Assert.AreEqual(a.Custom.ToString(), profiles[@"LEFT;|\"].Custom.ToString());
		}

		[Test]
		public void ScaledProfilesAlwaysFitAndRoundTrip()
		{
			foreach (var profile in new[] { BarSize.Standard, BarSize.Compact, BarSize.Large })
			{
				for (int scale = 1; scale <= 350; scale++)
				{
					var bar = profile.Scale(scale / 100.0);
					Assert.GreaterOrEqual(bar.Height, bar.Icon + 6);
					Assert.GreaterOrEqual(bar.Button, bar.Icon + 4);
					Assert.GreaterOrEqual(bar.SmallButton, bar.SmallIcon + 4);
					Assert.LessOrEqual(bar.TrayScale * 0.48, bar.Height + 0.25);
					Assert.IsNotNull(BarSize.Parse(bar.ToString()));
				}
			}
		}

		[Test]
		public void ApplySizingWithAndWithoutVisibilityRules()
		{
			var snapshot = new TraySnapshot();
			snapshot.Windows.Add("left", 100);
			snapshot.Icons.Add(new TrayApp { Key = "editor.exe" });
			Assert.AreEqual("100:-::48/24/44/16/32/100", snapshot.Rule("left", null, false, BarSize.Standard));
			Assert.AreEqual("100:-:", snapshot.Rule("left", null, false));
			var profile = new TrayProfile { NewApps = true };
			Assert.AreEqual("100:0:1:34/16/28/12/24/71", snapshot.Rule("left", profile, false, BarSize.Compact));
		}

		[Test]
		public void SizingOnlyUsesBarScanAndReportsPartialLayout()
		{
			ExplorerTraySession session = null;
			bool? complete = null;
			using (var input = new StringReader("B\t0\n.\npartial\n"))
			using (var output = new StringWriter())
			{
				session = new ExplorerTraySession(snapshot => session.Apply("0:-::35/18/32/12/23/73"),
					ex => Assert.Fail(ex.Message), false, ok => { complete = ok; session.Dispose(); });
				session.RunProtocol(input, output);
				Assert.AreEqual(false, complete);
				Assert.AreEqual("bars\napply 0:-::35/18/32/12/23/73\n", output.ToString().Replace("\r", ""));
			}
		}
	}
}
