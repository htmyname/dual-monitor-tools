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
		readonly CheckBox _master = Toggle("enableSizing", "Apply taskbar sizes (experimental)");
		readonly ComboBox _display = Choice("barDisplay");
		readonly ComboBox _mode = Choice("barPreset");
		readonly Label _metrics = Caption("");
		readonly CheckBox _calibrate = Toggle("calibrateDisplay", "Use actual diagonal (inches)");
		readonly NumericUpDown _diagonal = Number("displayDiagonal", 1, 200);
		readonly Label _description = Caption("");
		readonly Label _status = Caption("");
		readonly Button _match = new Button { Name = "matchAll", Text = "Match all secondary displays" };
		readonly BarPreview _preview = new BarPreview();
		readonly NumericUpDown _height = Number("barHeight", 32, 96);
		readonly NumericUpDown _icon = Number("barIcon", 12, 64);
		readonly NumericUpDown _button = Number("barButton", 22, 128);
		readonly NumericUpDown _small = Number("barSmallIcon", 10, 64);
		readonly NumericUpDown _narrow = Number("barSmallButton", 18, 128);
		readonly NumericUpDown _scale = Number("trayScale", 65, 200);
		bool _loading;

		BarDisplay Current { get { return _display.SelectedItem as BarDisplay; } }

		public TaskbarOptionsPanel(MultiTray tray)
		{
			_tray = tray;
			_settings = tray.Sizing;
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
			AddRow(_calibrate, _diagonal, 110);
			AddRow("Size profile", _mode, 350);
			AddRow(_preview, null, 0, 76);
			AddRow(_description, null, 0, 32);
			AddRow(_status, _match, 224, 48);
			Disclosure("Adjust sizes", delegate
			{
				Hint("Editing a value creates a custom profile. Sizes use logical pixels.");
				AddRow("Taskbar height", _height, 110);
				AddRow("App icon size", _icon, 110);
				AddRow("Button width", _button, 110);
				AddRow("Small icon size", _small, 110);
				AddRow("Small button width", _narrow, 110);
				AddRow("Notification area (%)", _scale, 110);
				Hint("Includes tray icons, quick settings, the clock, date and notification bell.");
			});
			_master.CheckedChanged += delegate { if (!_loading) _tray.EnableSizing(_master.Checked); };
			_display.SelectedIndexChanged += delegate { if (!_loading) ShowDisplay(); };
			_calibrate.CheckedChanged += Calibrate;
			_diagonal.ValueChanged += Calibrate;
			_mode.SelectedIndexChanged += delegate
			{
				if (_loading || Current == null || _mode.SelectedIndex < 0) return;
				Current.Profile.Mode = (BarMode)(_mode.SelectedIndex + (Current.Primary && _mode.SelectedIndex > 0 ? 1 : 0));
				_tray.SaveSizes();
				ShowDisplay();
			};
			_match.Click += delegate
			{
				foreach (var bar in _settings.Screens.Where(d => !d.Primary)) bar.Profile.Mode = BarMode.MatchPrimary;
				_tray.SaveSizes();
				if (Current != null && Current.Primary) _display.SelectedItem = _settings.Screens.First(d => !d.Primary);
				ShowDisplay();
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
			var screens = _settings.Screens.ToArray();
			_display.Items.AddRange(screens);
			_display.SelectedItem = screens.FirstOrDefault(d => d.Display.Id == id) ??
				screens.FirstOrDefault(d => !d.Primary) ?? screens.FirstOrDefault();
			_match.Enabled = screens.Any(d => !d.Primary) && _settings.Primary != null;
			_loading = false;
			ShowDisplay();
		}

		void ShowStatus()
		{
			_loading = true;
			_master.Checked = _settings.Enabled;
			_status.Text = !string.IsNullOrEmpty(_tray.Status) ? _tray.Status :
				!_settings.Enabled ? "Preview only. Enabling may restart Explorer." :
				Current != null && !_tray.IsAvailable(Current.Display.DeviceName) ? "No taskbar on this display." :
				_tray.PartialLayout ? "Windows kept some sizes or the original work area." : "";
			_loading = false;
		}

		void Calibrate(object sender, EventArgs args)
		{
			if (_loading || Current == null) return;
			Current.Profile.DiagonalTenths = _calibrate.Checked ? (int)Math.Round(_diagonal.Value * 10) : 0;
			_tray.SaveSizes();
			ShowDisplay();
		}

		void ShowDisplay()
		{
			BarDisplay d = Current;
			if (d == null) return;
			_loading = true;
			var size = d.Resolve(_settings.Primary) ?? BarSize.Standard;
			_mode.Items.Clear();
			_mode.Items.Add("Windows defaults");
			if (!d.Primary) _mode.Items.Add(d.Density == 0 || _settings.Primary == null || _settings.Primary.Density == 0
				? "Match primary (no physical data)" : "Match primary (physical size)");
			_mode.Items.AddRange(new[] { "Compact", "Standard", "Large", "Custom" });
			if (!d.Primary) _mode.Items.Add("Match primary (pixels only)");
			_mode.SelectedIndex = (int)d.Mode - (d.Primary && d.Mode != BarMode.Windows ? 1 : 0);
			_calibrate.Checked = _diagonal.Enabled = d.Profile.DiagonalTenths > 0;
			_diagonal.Value = _calibrate.Checked ? d.Profile.DiagonalTenths / 10m :
				Math.Min(200m, Math.Max(1m, d.Ppi > 0 ? (decimal)Math.Round(d.ReportedInches, 1) : 24m));
			_metrics.Text = string.Format("{0} × {1}   ·   {2}% scale   ·   {3} DPI   ·   {4}   ·   {5}", d.Width, d.Height,
				Math.Round(d.Dpi * 100.0 / 96), d.Dpi, d.Ppi > 0 ? string.Format("Windows ~{0:F1}″", d.ReportedInches) :
				"Unknown diagonal", d.Density > 0 ? string.Format("{0:F1} PPI", d.Density) : "Pixels only");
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
			_tray.SaveSizes();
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
