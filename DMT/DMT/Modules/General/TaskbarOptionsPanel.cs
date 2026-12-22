// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Drawing;
	using System.Linq;
	using System.Windows.Forms;

	sealed class TaskbarOptionsPanel : SettingsPage
	{
		readonly MultiTray _tray;
		readonly TaskbarSizing _settings;
		TaskbarDraft _draft = new TaskbarDraft();
		readonly Label _feedback = Caption("");
		readonly Button _save = new Button { Name = "saveTaskbar", Text = "Save changes" };
		readonly Func<Form, IWin32Window, DialogResult> _showCalibration;
		readonly CheckBox _master = Toggle("enableSizing", "Apply taskbar sizes (experimental)");
		readonly ComboBox _display = Choice("barDisplay");
		readonly ComboBox _mode = Choice("barPreset");
		readonly Label _metrics = Caption("");
		readonly Label _comparison = Caption("");
		readonly Button _visual = new Button { Name = "calibrateVisually", Text = "Calibrate visually…" };
		readonly Button _forget = new Button { Name = "forgetVisualMatch", Text = "Clear visual calibration" };
		readonly CheckBox _calibrate = Toggle("calibrateDisplay", "Use actual diagonal (inches)");
		readonly NumericUpDown _diagonal = Number("displayDiagonal", 1, 200);
		readonly Label _description = Caption("");
		readonly Label _status = Caption("");
		readonly Button _copy = new Button { Name = "copyTaskbarProfile" };
		readonly Button _reset = new Button { Name = "resetTaskbar", Text = "Reset all taskbar settings…" };
		readonly BarPreview _preview = new BarPreview();
		readonly NumericUpDown _height = Number("barHeight", 32, 96);
		readonly NumericUpDown _icon = Number("barIcon", 12, 64);
		readonly NumericUpDown _button = Number("barButton", 22, 128);
		readonly NumericUpDown _small = Number("barSmallIcon", 10, 64);
		readonly NumericUpDown _narrow = Number("barSmallButton", 18, 128);
		readonly NumericUpDown _scale = Number("trayScale", 65, 200);
		bool _loading;
		bool _saved;

		BarDisplay Current { get { return _display.SelectedItem as BarDisplay; } }

		public TaskbarOptionsPanel(MultiTray tray, Func<Form, IWin32Window, DialogResult> showCalibration)
		{
			_tray = tray;
			_showCalibration = showCalibration;
			_settings = tray.Sizing;
			Footer = new Panel();
			_feedback.Dock = DockStyle.Fill;
			_feedback.Font = OptionsStyle.Small;
			_save.Dock = DockStyle.Right;
			_save.Width = Px(152);
			_save.Click += delegate { SaveChanges(); };
			Footer.Controls.Add(_feedback);
			Footer.Controls.Add(_save);
			AddRow(_master);
			AddRow("Display", _display, 350);
			foreach (var label in new[] { _metrics, _status })
			{
				label.Font = OptionsStyle.Small;
				label.ForeColor = OptionsStyle.Muted;
			}
			AddRow(_metrics, null, 0, 30);
			_diagonal.DecimalPlaces = 1;
			_diagonal.Increment = 0.1m;
			AddRow("Size profile", _mode, 350);
			AddRow(_comparison, _visual, 224);
			AddRow(_preview, null, 0, 76);
			AddRow(_description, _copy, 224);
			AddRow(_status, _reset, 224, 48);
			Disclosure("Adjust sizes", delegate
			{
				AddRow(_calibrate, _diagonal, 110);
				AddRow(_forget);
				Hint("Editing a value creates a custom profile. Sizes use logical pixels.");
				AddRow("Taskbar height", _height, 110);
				AddRow("App icon size", _icon, 110);
				AddRow("Button width", _button, 110);
				AddRow("Small icon size", _small, 110);
				AddRow("Small button width", _narrow, 110);
				AddRow("Notification area (%)", _scale, 110);
				Hint("Includes tray icons, quick settings, the clock, date and notification bell.");
			});
			_master.CheckedChanged += delegate
			{
				if (_loading) return;
				_saved = false;
				_tray.EnableSizing(_master.Checked);
			};
			_display.SelectedIndexChanged += delegate { if (!_loading) ShowDisplay(); };
			_calibrate.CheckedChanged += Calibrate;
			_diagonal.ValueChanged += Calibrate;
			_visual.Click += delegate { CalibrateVisually(); };
			_reset.Click += delegate
			{
				if (MessageBox.Show(FindForm(),
					"Turn off taskbar sizing and clear all size profiles, diagonal overrides and visual calibrations?\n\n" +
					"This includes disconnected displays. Tray icon rules will be kept.",
					"Reset all taskbar settings", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
					MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
				_saved = false;
				_draft = new TaskbarDraft();
				_tray.ResetSizes();
				RefreshDisplays();
			};
			_forget.Click += delegate
			{
				if (Current == null) return;
				Current.Profile.Match = null;
				if (Current.Profile.Mode == BarMode.MatchVisual) Current.Profile.Mode = BarMode.MatchPixels;
				ShowDisplay();
			};
			_mode.SelectedIndexChanged += delegate
			{
				if (_loading || Current == null || _mode.SelectedIndex < 0) return;
				Current.Profile.Mode = (BarMode)(_mode.SelectedIndex + (Current.Primary && _mode.SelectedIndex > 0 ? 1 : 0));
				ShowDisplay();
			};
			_copy.Click += delegate
			{
				if (Current == null) return;
				_draft.CopyProfile(Current);
				ShowDisplay();
				_feedback.Text = _draft.Dirty ? "Profile copied   ·   Unsaved changes" : "Profiles already match";
			};
			foreach (var control in new[] { _height, _icon, _button, _small, _narrow, _scale })
				control.ValueChanged += Edit;
			_tray.Updated += ShowStatus;
			Disposed += delegate { _tray.Updated -= ShowStatus; };
			RefreshDisplays();
		}

		public void RefreshDisplays()
		{
			_loading = true;
			string id = Current == null ? null : Current.Display.Id;
			_display.Items.Clear();
			_draft.Refresh(_settings.Screens);
			var screens = _draft.Screens;
			_display.Items.AddRange(screens);
			_display.SelectedItem = screens.FirstOrDefault(d => d.Display.Id == id) ??
				screens.FirstOrDefault(d => !d.Primary) ?? screens.FirstOrDefault();
			_copy.Enabled = Current != null;
			_loading = false;
			ShowDisplay();
		}

		void SaveChanges()
		{
			_saved = _draft.Dirty;
			_tray.SaveSizes(_draft);
			ShowStatus();
		}

		public override bool ConfirmClose()
		{
			if (!_draft.Dirty) return true;
			var choice = MessageBox.Show(FindForm(), "Save taskbar changes for all displays before closing?",
				"Unsaved taskbar changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
			if (choice == DialogResult.Yes) SaveChanges();
			return choice != DialogResult.Cancel;
		}

		void ShowStatus()
		{
			_loading = true;
			_master.Checked = _settings.Enabled;
			bool dirty = _draft.Dirty;
			_reset.Enabled = _settings.CanReset || dirty;
			_save.Text = dirty || !_settings.Enabled ? "Save changes" : "Reapply sizes";
			_save.Enabled = !_tray.ApplyingSizes && (dirty || _settings.Enabled);
			_feedback.ForeColor = dirty ? OptionsStyle.Accent : OptionsStyle.Muted;
			_feedback.Text = dirty ? "Unsaved changes" :
				_tray.ApplyingSizes ? "Applying sizes…" :
				_saved ? (_settings.Enabled ? "Changes saved" : "Changes saved · Sizing is off") : "";
			_status.Text = !string.IsNullOrEmpty(_tray.Status) ? _tray.Status :
				!_settings.Enabled ? "Preview only. Enabling may restart Explorer." :
				Current != null && !_tray.IsAvailable(Current.Display.DeviceName) ? "No taskbar on this display." :
				Current == null ? "" : HeightStatus();
			_loading = false;
		}

		string HeightStatus()
		{
			int? actual = _tray.TaskbarHeight(Current.Display.DeviceName);
			var size = Current.Resolve(_draft.Primary);
			string result = actual.HasValue ? "Current bar " + actual + " px" : "";
			if (size != null && actual.HasValue)
			{
				int pixels = (size.Height * Current.Dpi + 48) / 96;
				if (pixels != actual.Value)
					return result + (_draft.Dirty ? "   ·   Preview " : "   ·   Requested ") + pixels + " px";
			}
			return _tray.PartialLayout ? "Windows kept some sizes or the original work area." : result;
		}

		void Calibrate(object sender, EventArgs args)
		{
			if (_loading || Current == null) return;
			Current.Profile.DiagonalTenths = _calibrate.Checked ? (int)Math.Round(_diagonal.Value * 10) : 0;
			if (_calibrate.Checked && Current.Mode == BarMode.MatchVisual) Current.Profile.Mode = BarMode.MatchPrimary;
			ShowDisplay();
		}

		void CalibrateVisually()
		{
			var primary = _draft.Primary;
			var target = Current;
			if (primary == null || target == null || target.Primary) return;
			var matches = _draft.Screens.Where(d => VisualMatch.SameModel(target, d)).ToArray();
			bool copy = matches.All(d => d.Mode == BarMode.MatchPrimary &&
				(d.Profile.Match == null || d.Profile.Match.NeedsVerification));
			using (var dialog = new CalibrationForm(primary, target, matches, copy))
			{
				if (_showCalibration(dialog, FindForm()) != DialogResult.OK || IsDisposed ||
					_draft.Primary != primary || Current != target) return;
				var match = new VisualMatch(primary, target, dialog.Squares.Reference.Width, dialog.Squares.Target.Width);
				target.Profile.Match = match;
				target.Profile.Mode = BarMode.MatchVisual;
				if (dialog.CopyToMatches)
				{
					foreach (var other in matches)
					{
						other.Profile.Match = match;
						other.Profile.Mode = BarMode.MatchVisual;
					}
				}
				ShowDisplay();
			}
		}

		void ShowDisplay()
		{
			BarDisplay d = Current;
			if (d == null) { ShowStatus(); return; }
			_loading = true;
			var size = d.Resolve(_draft.Primary) ?? BarSize.Standard;
			_mode.Items.Clear();
			_mode.Items.Add("Windows defaults");
			if (!d.Primary) _mode.Items.Add(d.Density == 0 || _draft.Primary == null || _draft.Primary.Density == 0
				? "Match primary (no physical data)" : "Match primary (physical size)");
			_mode.Items.AddRange(new[] { "Compact", "Standard", "Large", "Custom" });
			if (!d.Primary) _mode.Items.Add("Match primary (pixels only)");
			bool valid = d.HasMatch(_draft.Primary);
			if (!d.Primary && (valid || d.Mode == BarMode.MatchVisual))
				_mode.Items.Add(valid ? "Match primary (visual)" : "Recalibrate (pixels only)");
			_mode.SelectedIndex = (int)d.Mode - (d.Primary && d.Mode != BarMode.Windows ? 1 : 0);
			_visual.Enabled = !d.Primary && _draft.Primary != null;
			_forget.Enabled = d.Profile.Match != null;
			int count = _draft.CopyTargets(d).Count();
			_copy.Enabled = count > 0;
			_copy.Text = count == 0 ? "No compatible displays" :
				count == 1 ? "Copy to 1 secondary display" : "Copy to " + count + " secondary displays";
			double physical = d.PhysicalRatio(_draft.Primary);
			_comparison.Text = d.Primary ? "Reference for secondary displays" :
				valid ? string.Format("Visual {0:0.##}%", 100 * d.Profile.Match.Ratio) +
					(physical > 0 ? string.Format("   ·   Physical {0:0.##}%", 100 * physical) : "") :
				d.Profile.Match == null ? "Compare sizes without measuring" :
				d.Profile.Match.NeedsVerification ? "Previous 100% match needs verification." : "Display changed. Calibrate again.";
			_calibrate.Checked = _diagonal.Enabled = d.Profile.DiagonalTenths > 0;
			_diagonal.Value = _calibrate.Checked ? d.Profile.DiagonalTenths / 10m :
				Math.Min(200m, Math.Max(1m, d.Ppi > 0 ? (decimal)Math.Round(d.ReportedInches, 1) : 24m));
			string density = d.Mode == BarMode.MatchVisual && valid && size.SameSize(BarSize.Standard)
				? "Same size as Windows defaults" :
				d.Mode == BarMode.MatchVisual || d.Mode == BarMode.MatchPixels ? "Panel dimensions ignored" :
				(d.Ppi > 0 ? string.Format("Windows ~{0:F1}″", d.ReportedInches) : "Unknown diagonal") +
				(d.Density > 0 ? string.Format("   ·   {0:F1} PPI", d.Density) : "");
			_metrics.Text = string.Format("{0} × {1}   ·   {2}% scale   ·   {3} DPI   ·   {4}", d.Width, d.Height,
				Math.Round(d.Dpi * 100.0 / 96), d.Dpi, density);
			_description.Text = string.Format("Bar {0} px    ·    Icons ~{1:0.#} px    ·    Notification area {2}%",
				(size.Height * d.Dpi + 48) / 96, size.Icon * d.Dpi / 96.0, size.TrayScale);
			_preview.LayoutSize = size;
			_preview.AccessibleName = _description.Text;
			_preview.Invalidate();
			_height.Value = size.Height;
			_icon.Maximum = Math.Min(64, size.Height - 6);
			_button.Minimum = Math.Max(22, size.Icon + 4);
			_small.Maximum = size.Icon;
			_narrow.Minimum = Math.Max(18, size.SmallIcon + 4);
			_narrow.Maximum = size.Button;
			_scale.Maximum = (int)Math.Round(size.Height * 100.0 / 48);
			_icon.Value = size.Icon;
			_button.Value = size.Button;
			_small.Value = size.SmallIcon;
			_narrow.Value = size.SmallButton;
			_scale.Value = size.TrayScale;
			ShowStatus();
		}

		void Edit(object sender, EventArgs args)
		{
			if (_loading || Current == null) return;
			Current.Profile.Mode = BarMode.Custom;
			Current.Profile.Custom = new BarSize((int)_height.Value, (int)_icon.Value, (int)_button.Value,
				(int)_small.Value, (int)_narrow.Value, (int)_scale.Value);
			ShowDisplay();
		}

		// A lightweight illustration. Only draw while the settings page is visible.
		sealed class BarPreview : Control
		{
			public BarSize LayoutSize;
			public BarPreview() { DoubleBuffered = true; ResizeRedraw = true; TabStop = false; }
			protected override void OnPaint(PaintEventArgs e)
			{
				var bar = LayoutSize;
				if (bar == null) return;
				var g = e.Graphics;
				g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				double zoom = Math.Min(1, (Height - Px(6)) / (double)Px(bar.Height));
				Func<int, int> px = value => (int)Math.Round(Px(value) * zoom);
				int height = px(bar.Height), y = (Height - height) / 2;
				OptionsStyle.FillRound(g, new Rectangle(0, y, Width, height), OptionsStyle.Sidebar, Px(6));
				int icon = px(bar.Icon), step = px(bar.Button);
				var colors = new[] { OptionsStyle.Accent, Color.FromArgb(13, 137, 125), Color.FromArgb(197, 119, 20) };
				int tray = px((int)Math.Round(bar.TrayScale * 0.16));
				int right = Width - Px(10);
				using (var glyphs = new Font("Segoe MDL2 Assets", tray, GraphicsUnit.Pixel))
				using (var clock = new Font("Segoe UI", tray * 0.76f, GraphicsUnit.Pixel))
				{
					foreach (string text in new[] { "\uEA8F", "10:24\n22 Dec", "\uE83F", "\uE767", "\uE701", "ENG", "\uE753", "\uE70E" })
					{
						int w = text.Length > 1 ? tray * 3 : tray * 2;
						right -= w;
						var bounds = new Rectangle(right, y, w, height);
						if (text.Contains("\n"))
						{
							bounds.Y = Height / 2 - clock.Height;
							bounds.Height = clock.Height * 2;
						}
						TextRenderer.DrawText(g, text, text.Length > 1 ? clock : glyphs, bounds,
							OptionsStyle.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
					}
				}
				int center = Math.Min(Width / 2, right - step - icon / 2);
				using (var glyphs = new Font("Segoe MDL2 Assets", icon * 0.66f, GraphicsUnit.Pixel))
				for (int i = -1; i <= 1; i++)
				{
					int x = center + step * i - icon / 2;
					if (x < 0) continue;
					var bounds = new Rectangle(x, (Height - icon) / 2, icon, icon);
					OptionsStyle.FillRound(g, bounds, colors[i + 1], icon / 4);
					TextRenderer.DrawText(g, "\uE715\uE774\uE8B7"[i + 1].ToString(), glyphs, bounds, Color.White,
						TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
			}
		}
	}
}
