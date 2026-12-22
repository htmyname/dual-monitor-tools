using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using DMT.Modules;
using NUnit.Framework;

namespace DMT.UnitTests
{
	[TestFixture, Apartment(ApartmentState.STA)]
	public class Options_Test
	{
		// Invoke OnPaint with a previously used surface, as happens with WinForms
		// double buffering. DrawToBitmap alone starts with a fresh background.
		class PaintHost : Control
		{
			public void PaintControl(Control control, PaintEventArgs args)
			{
				InvokePaint(control, args);
			}
		}

		[Test]
		public void ButtonsAndSwitchesErasePreviousContentBeforePainting()
		{
			using (var host = new PaintHost())
			using (var image = new Bitmap(240, 44))
			using (var graphics = Graphics.FromImage(image))
			using (var args = new PaintEventArgs(graphics, new Rectangle(Point.Empty, image.Size)))
			{
				foreach (ButtonKind kind in System.Enum.GetValues(typeof(ButtonKind)))
				{
					using (var button = new OptionsButton("Test", kind))
						CheckPaint(host, button, image, args);
				}
				using (var toggle = new OptionSwitch { Text = "Test" })
					CheckPaint(host, toggle, image, args);
			}
		}

		static void CheckPaint(PaintHost host, Control control, Bitmap image, PaintEventArgs args)
		{
			control.Size = image.Size;
			control.BackColor = Color.White;
			args.Graphics.Clear(Color.Magenta);
			host.PaintControl(control, args);
			Assert.AreEqual(control.BackColor.ToArgb(), image.GetPixel(0, 0).ToArgb(),
				"Stale pixels in " + control.GetType().Name);
		}

		class TestPage : SettingsPage
		{
			public readonly CheckBox Option = Toggle("option", "An option");
			public readonly NumericUpDown Value = Number("value", 1, 300);

			public TestPage()
			{
				Disclosure("Details", delegate { AddRow(Option, Value, 80); });
				ArrangeRows();
			}
		}

		class TestModule : Module
		{
			public TestPage ActivePage;

			public TestModule() : base(null) { }

			public override ModuleOptionNode GetOptionNodes()
			{
				var group = new ModuleOptionNodeBranch("Test", null);
				group.Nodes.Add(new ModuleOptionNodeLeaf("First",
					() => TrackPanel(new TestPage(), page => ActivePage = page)));
				return group;
			}
		}

		[Test]
		public void PagesAreCreatedOnDemandAndReusedWithinOneWindow()
		{
			int created = 0;
			var leaf = new ModuleOptionNodeLeaf("Details", delegate
			{
				created++;
				return new TestPage();
			}, advanced: true);
			Assert.IsTrue(leaf.Advanced);
			Assert.AreEqual(0, created);
			using (var page = leaf.OptionPanel)
			{
				Assert.AreSame(page, leaf.OptionPanel);
				Assert.AreEqual(1, created);
			}
		}

		[Test]
		public void ClosingReleasesTheModuleReferenceAndReopeningCreatesANewPage()
		{
			var module = new TestModule();
			var first = (ModuleOptionNodeBranch)module.GetOptionNodes();
			Assert.IsNull(module.ActivePage);
			var page = first.Nodes[0].OptionPanel;
			Assert.AreSame(page, module.ActivePage);
			page.Dispose();
			Assert.IsNull(module.ActivePage);
			var second = (ModuleOptionNodeBranch)module.GetOptionNodes();
			using (var reopened = second.Nodes[0].OptionPanel)
			{
				Assert.AreNotSame(page, reopened);
			}
		}

		[Test]
		public void SwitchOnlyOccupiesItsVisibleTrackAcrossWidths()
		{
			using (var page = new TestPage())
			{
				page.Controls.OfType<OptionsButton>().Single().PerformClick();
				foreach (int width in new[] { 600, 900, 555 })
				{
					page.Width = OptionsStyle.Px(width);
					var toggle = page.Option;
					int y = toggle.Top + toggle.Height / 2;
					Assert.AreNotSame(toggle, page.GetChildAtPoint(new Point(OptionsStyle.Px(28), y)), "label");
					Assert.AreNotSame(toggle, page.GetChildAtPoint(new Point(page.Width / 2, y)), "empty row");
					Assert.AreSame(toggle, page.GetChildAtPoint(new Point(toggle.Right - toggle.Width / 2, y)));
					Assert.LessOrEqual(toggle.Width, OptionsStyle.Px(38));
					Assert.LessOrEqual(toggle.Height, OptionsStyle.Px(20));
					Assert.AreEqual("An option", toggle.AccessibleName);
					Assert.IsTrue(toggle.TabStop);
				}
			}
		}

		[Test]
		public void CollapsingHidesBothControlsAndRetainsEditedValues()
		{
			using (var page = new TestPage())
			{
				var button = page.Controls.OfType<OptionsButton>().Single();
				int height = page.Height;
				Assert.IsFalse(page.Option.Visible);
				Assert.IsFalse(page.Value.Visible);
				button.PerformClick();
				Assert.IsTrue(page.Option.Visible);
				Assert.IsTrue(page.Value.Visible);
				Assert.Greater(page.Height, height);
				Assert.LessOrEqual(page.Option.Right, page.Value.Left);
				page.Option.Checked = true;
				page.Value.Value = 17;
				button.PerformClick();
				Assert.IsFalse(page.Option.Visible);
				Assert.IsFalse(page.Value.Visible);
				Assert.AreEqual(height, page.Height);
				button.PerformClick();
				Assert.IsTrue(page.Option.Checked);
				Assert.AreEqual(17, page.Value.Value);
			}
		}
	}
}
