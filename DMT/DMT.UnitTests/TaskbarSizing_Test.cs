// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.UnitTests
{
	using System;
	using System.Drawing;
	using System.IO;
	using DMT.Modules.General;
	using Rect = DMT.Library.PInvoke.NativeMethods.RECT;
	using NUnit.Framework;

	[TestFixture]
	public class TaskbarSizing_Test
	{
		[TestCase(0, 1368, 69, 1371, 3)]
		[TestCase(685, 1368, 69, 1371, 3)]
		[TestCase(0, 1371, 69, 1371, 0)]
		[TestCase(0, 1372, 69, 1371, -1)]
		[TestCase(0, 685, 69, 1371, 0)]
		[TestCase(0, 1359, 69, 1371, 0)]
		[TestCase(0, 1368, 69, 1368, 0)]
		[TestCase(0, 1368, 51, 1389, 21)]
		[TestCase(0, 1368, 87, 1353, -15)]
		public void AlignOnlyBottomTilesWithAnAcceptedWorkArea(int top, int bottom, int height, int workBottom, int delta)
		{
			var monitor = new Rect(-2560, 0, 0, 1440);
			var work = new Rect(-2560, 0, 0, workBottom);
			var bar = new Rect(-2560, 1440 - height, 0, 1440);
			var tile = new Rect(-2560, top, -1280, bottom);
			Assert.AreEqual(delta, SnapAlignment.Correction(monitor, work, bar, height, tile, 144));
			Assert.AreEqual(0, SnapAlignment.Correction(monitor, work, bar, height + 1, tile, 144));
			Assert.AreEqual(0, SnapAlignment.Correction(monitor, work, bar, height, new Rect(0, top, 1280, bottom), 144));
		}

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
		public void PreviewUsesDraftPrimaryAndKeepsEditsAcrossDisplayChanges()
		{
			var main = Screen(167, 144, true);
			var side = Screen(122, 144);
			var draft = new TaskbarDraft();
			draft.Refresh(new[] { main, side });
			Assert.IsFalse(draft.Dirty);
			draft.Primary.Profile.Mode = BarMode.Large;
			draft.Screens[1].Profile.Mode = BarMode.MatchPixels;
			Assert.AreSame(BarSize.Large, draft.Primary.Resolve(null));
			Assert.AreEqual(52, draft.Screens[1].Resolve(draft.Primary).Height);
			Assert.AreEqual(35, side.Resolve(main).Height);
			Assert.IsTrue(draft.Dirty);

			draft.Refresh(new[] { main });
			draft.Refresh(new[] { side.WithProfile(side.Profile), main });
			Assert.AreEqual(BarMode.MatchPixels, draft.Screens[0].Mode);
			draft.Refresh(new[] { main });
			draft.Apply();
			Assert.IsFalse(draft.Dirty);
			Assert.AreEqual(52, side.Resolve(main).Height);
			draft.Primary.Profile.Mode = BarMode.Compact;
			Assert.AreEqual(52, side.Resolve(main).Height);
			draft.Primary.Profile.Mode = BarMode.Large;
			Assert.IsFalse(draft.Dirty);
		}

		[Test]
		public void CopyPhysicalProfileDoesNotSelectAnOlderVisualMatch()
		{
			var main = Screen(167, 144, true);
			var left = Screen(122, 144);
			var right = Screen(122, 144);
			var other = Screen(93, 96);
			main.Display = new NotificationPlacement.Display { Id = @"ABC1234\main" };
			left.Display = new NotificationPlacement.Display { Id = @"XYZ4321\left" };
			right.Display = new NotificationPlacement.Display { Id = @"XYZ4321\right" };
			other.Display = new NotificationPlacement.Display { Id = @"OTH1111\other" };
			main.Width = left.Width = right.Width = other.Width = 2560;
			main.Height = 1600;
			left.Height = right.Height = other.Height = 1440;
			main.Profile.DiagonalTenths = 181;
			left.Profile.DiagonalTenths = 185;
			other.Profile.DiagonalTenths = 270;
			left.Profile.Match = new VisualMatch(main, left, 1000, 1000);
			right.Profile.Match = new VisualMatch(main, right, 1000, 947);
			right.Profile.Mode = BarMode.MatchVisual;
			var draft = new TaskbarDraft();
			draft.Refresh(new[] { main, left, right, other });
			var source = draft.Screens[1];
			var target = draft.Screens[2];
			draft.CopyProfile(source);
			Assert.AreEqual(BarMode.MatchPrimary, source.Mode);
			Assert.AreEqual(BarMode.MatchPrimary, target.Mode);
			Assert.AreEqual(185, target.Profile.DiagonalTenths);
			Assert.AreEqual(0.951912, target.PhysicalRatio(draft.Primary), 0.000001);
			Assert.AreEqual(46, target.Resolve(draft.Primary).Height);
			Assert.AreEqual(0.947, target.Profile.Match.Ratio);
			Assert.AreEqual(270, draft.Screens[3].Profile.DiagonalTenths);
			Assert.AreEqual(BarMode.Windows, draft.Primary.Mode);
			Assert.AreEqual(BarMode.MatchVisual, right.Mode);
			Assert.AreEqual(0, right.Profile.DiagonalTenths);

			source.Profile.Mode = BarMode.MatchVisual;
			draft.CopyProfile(source);
			Assert.AreEqual(48, target.Resolve(draft.Primary).Height);
			Assert.AreEqual(BarMode.MatchVisual, target.Mode);
			Assert.AreEqual(BarMode.MatchPrimary, draft.Screens[3].Mode);
			source.Profile.Mode = BarMode.Custom;
			source.Profile.Custom = new BarSize(49, 21, 40, 14, 28, 92);
			draft.CopyProfile(source);
			draft.Apply();
			Assert.AreEqual("49/21/40/14/28/92", right.Resolve(main).ToString());
			Assert.AreEqual(BarMode.Windows, main.Mode);
			Assert.IsFalse(draft.Dirty);
		}

		[Test]
		public void VisualCalibrationIsRelativeToAParticularPrimaryAndResolution()
		{
			var main = Screen(167, 144, true);
			var side = Screen(122, 144);
			main.Display = new NotificationPlacement.Display { Id = @"ABC1234\main,;|" };
			side.Display = new NotificationPlacement.Display { Id = @"XYZ4321\left" };
			main.Width = side.Width = 2560;
			main.Height = 1600;
			side.Height = 1440;
			side.Profile.Mode = BarMode.MatchVisual;
			side.Profile.Match = new VisualMatch(main, side, 1000, 947);
			side.Profile.DiagonalTenths = 185;
			side.Profile = BarProfile.Decode(side.Profile.Encode(side.Display.Id))[side.Display.Id];
			Assert.AreEqual(185, side.Profile.DiagonalTenths);
			Assert.AreEqual("45/23/42/15/30/94", side.Resolve(main).ToString());
			main.Ppi = side.Ppi = 0;
			side.Dpi = 96;
			Assert.AreEqual(68, side.Resolve(main).Height);
			side.Width = 1920;
			Assert.IsFalse(side.HasMatch(main));
			Assert.AreEqual(72, side.Resolve(main).Height);
			side.Width = 2560;
			main.Display.Id = "other";
			Assert.IsFalse(side.HasMatch(main));
			side.Primary = true;
			Assert.IsNull(side.Resolve(null));
		}

		[TestCase("missing")]
		[TestCase("x,2560,1600,2560,1440,0,947")]
		[TestCase("x,2560,1600,2560,1440,1000,-1")]
		[TestCase("x,2560,1600,2560,1440,1000,2147483648")]
		public void InvalidVisualMatchDoesNotLoseCustomSizes(string data)
		{
			var bar = BarProfile.Decode("a|MatchVisual|46/24/42/14/32/90|0|" + data)["a"];
			Assert.IsNull(bar.Match);
			Assert.AreEqual(46, bar.Custom.Height);
		}

		[Test]
		public void ShareOnlyWithAnotherSecondaryOfTheSameModelAndResolution()
		{
			var a = Screen(120, 144);
			var b = Screen(120, 120);
			a.Display = new NotificationPlacement.Display { Id = @"ABC1234\first" };
			b.Display = new NotificationPlacement.Display { Id = @"abc1234\second" };
			a.Width = b.Width = 2560;
			a.Height = b.Height = 1440;
			Assert.IsTrue(VisualMatch.SameModel(a, b));
			Assert.IsFalse(VisualMatch.SameModel(a, a));
			b.Primary = true;
			Assert.IsFalse(VisualMatch.SameModel(a, b));
			b.Primary = false;
			b.Height = 1600;
			Assert.IsFalse(VisualMatch.SameModel(a, b));
			b.Height = 1440;
			b.Display.Id = @"XYZ4321\second";
			Assert.IsFalse(VisualMatch.SameModel(a, b));
			a.Display.Id = @"\\.\DISPLAY1";
			b.Display.Id = @"\\.\DISPLAY2";
			Assert.IsFalse(VisualMatch.SameModel(a, b));
		}

		[TestCase(-2560, -110)]
		[TestCase(2560, 0)]
		[TestCase(-2560, 93)]
		public void GuidedMeasurementKeepsAnchorWhileAdjustingTheOtherEdge(int x, int y)
		{
			var test = new VisualMeasurement(new Rectangle(0, 0, 2560, 1600), new Rectangle(x, y, 2560, 1440));
			var squares = test.Squares;
			Assert.AreEqual(1000, squares.Reference.Width);
			Assert.AreNotEqual(squares.Reference.Width, squares.Target.Width);
			test.Move(1, squares.Target.Location, 5);
			Assert.AreEqual(5, squares.Target.Top - squares.Reference.Top);
			int anchor = squares.Target.Top;
			test.Next();
			test.Next();
			Assert.AreEqual(MeasurementStep.Distance, test.Step);
			Assert.IsFalse(test.CanUse(true));
			test.Resize(65535);
			Assert.AreEqual(anchor, squares.Target.Top);
			test.Resize(947);
			test.Next();
			test.Adjust(25);
			Assert.AreEqual(anchor, squares.Target.Top);
			Assert.AreEqual(0.947, squares.Ratio);
			Assert.IsTrue(test.CanUse(false));
			test.Back();
			Assert.IsFalse(test.CanUse(true));
			test.Resize(1000);
			test.Next();
			Assert.IsFalse(test.CanUse(false));
			Assert.IsTrue(test.CanUse(true));
			test.Reset();
			Assert.IsFalse(test.CanUse(true));
			Assert.IsFalse(test.Adjusted);
		}

		[Test]
		public void GuidedSearchNarrowsOnReversalAndRespectsAStackedOffset()
		{
			var test = new VisualMeasurement(new Rectangle(0, 0, 2560, 1600), new Rectangle(0, 1600, 2560, 1440));
			var squares = test.Squares;
			test.Adjust(-22);
			Assert.AreEqual(-22, squares.Target.Left - squares.Reference.Left);
			test.Next();
			int initial = squares.Target.Width;
			test.Seek(1);
			int larger = squares.Target.Width;
			test.Seek(-1);
			Assert.Greater(squares.Target.Width, initial);
			Assert.Less(squares.Target.Width, larger);
			for (int i = 0; i < 30 && squares.Target.Width != 947; i++)
				test.Seek(squares.Target.Width < 947 ? 1 : -1);
			Assert.AreEqual(947, squares.Target.Width);
			Assert.AreEqual(-22, squares.Target.Left - squares.Reference.Left);
		}

		[Test]
		public void APreviousEqualPixelRecordNeedsExplicitVerification()
		{
			var main = Screen(167, 144, true);
			main.Display = new NotificationPlacement.Display { Id = "main" };
			var side = Screen(122, 144);
			main.Width = side.Width = 2560;
			main.Height = 1600;
			side.Height = 1440;
			const string old = "main,2560,1600,2560,1440,1000,1000";
			var previous = VisualMatch.Decode(old);
			Assert.IsTrue(previous.NeedsVerification);
			Assert.AreEqual(old, previous.Encode());
			Assert.IsFalse(previous.Applies(main, side));
			var verified = VisualMatch.Decode(new VisualMatch(main, side, 1000, 1000).Encode());
			Assert.IsTrue(verified.Applies(main, side));
			Assert.IsFalse(verified.NeedsVerification);
			Assert.IsNull(VisualMatch.Decode(old + ",unknown"));
		}

		[TestCase(-2560, -110)]
		[TestCase(2560, 0)]
		[TestCase(2560, 830)]
		public void SquaresCrossBothWaysAndCanMoveIndependently(int x, int y)
		{
			var a = new Rectangle(0, 0, 2560, 1600);
			var b = new Rectangle(x, y, 2560, 1440);
			var pair = new SquareLayout(a, b, 1);
			Assert.IsTrue(pair.SideBySide);
			Assert.AreEqual(pair.Reference.Top, pair.Target.Top);
			Assert.IsTrue(pair.Reference.IntersectsWith(b));
			Assert.IsTrue(pair.Target.IntersectsWith(a));
			Assert.AreEqual(pair.Reference.Width, pair.Target.Height);
			if (y == 830) Assert.Less(pair.Reference.Height, 1000);
			else Assert.AreEqual(1000, pair.Reference.Height);
			var fixedSquare = pair.Reference;
			var old = pair.Target;
			pair.Move(1, old.Location, 0, 61, true);
			Assert.AreEqual(fixedSquare, pair.Reference);
			Assert.AreEqual(old.Top + 61, pair.Target.Top);
			pair.Move(1, old.Location, 0, 6, true);
			Assert.AreEqual(old.Top, pair.Target.Top);
			pair.Move(1, old.Location, 0, 6, false);
			Assert.AreEqual(old.Top + 6, pair.Target.Top);
			pair.ResizeTarget(710);
			Assert.AreEqual(old.Top + 6, pair.Target.Top);
			Assert.AreEqual(x < 0 ? old.Right : old.Left, x < 0 ? pair.Target.Right : pair.Target.Left);
		}

		[TestCase(-1080)]
		[TestCase(1440)]
		public void StackedScreensAlignAtTheLeftAndResizeTowardsTheRight(int y)
		{
			var a = new Rectangle(0, 0, 2560, 1440);
			var b = new Rectangle(90, y, 1920, 1080);
			var pair = new SquareLayout(a, b, 0.92);
			Assert.IsFalse(pair.SideBySide);
			Assert.AreEqual(pair.Reference.Left, pair.Target.Left);
			Assert.IsTrue(pair.Reference.IntersectsWith(b));
			Assert.IsTrue(pair.Target.IntersectsWith(a));
			int start = pair.Target.Left;
			pair.ResizeTarget(500);
			Assert.AreEqual(start, pair.Target.Left);
			pair.ResizeTarget(99999);
			Assert.AreEqual(pair.Maximum, pair.Target.Width);
			pair.ResizeTarget(0);
			Assert.Greater(pair.Ratio, 0);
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
		[Timeout(3000)]
		[TestCase(true, "scan")]
		[TestCase(false, "bars")]
		public void RetryRestoresAndReappliesOnTheSameConnection(bool includeTray, string scan)
		{
			ExplorerTraySession session = null;
			int responses = 0;
			using (var input = new StringReader("B\t0\n.\npartial\nok\nB\t0\n.\nok\n"))
			using (var output = new StringWriter())
			{
				session = new ExplorerTraySession(snapshot =>
				{
					Assert.AreEqual(includeTray, snapshot.IncludesTray);
					session.Apply(snapshot.Rule(System.Windows.Forms.Screen.PrimaryScreen.DeviceName,
						includeTray ? new TrayProfile() : null, true, BarSize.Standard));
				}, ex => Assert.Fail(ex.Message), includeTray, ok =>
				{
					responses++;
					if (ok) session.Dispose();
					else session.Scan(includeTray, true);
				});
				session.RunProtocol(input, output);
				Assert.AreEqual(2, responses);
				string pass = scan + "\napply 0:" + (includeTray ? "1" : "-") + "::48/24/44/16/32/100\n";
				Assert.AreEqual(pass + "reset\n" + pass, output.ToString().Replace("\r", ""));
			}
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
