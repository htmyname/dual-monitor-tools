namespace DMT.Modules.WallpaperChanger
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class WallpaperChangerGeneralOptionsPanel
	{
		Label labelNextChange;
		Button buttonChangeWallpaper;
		Button pictureBoxBackgroundColour;
		ComboBox comboBoxMultiMonitor;
		ComboBox comboBoxFormat;
		CheckBox checkBoxChangeOnStart;
		CheckBox checkBoxChangeOnResolutionChange;
		CheckBox checkBoxChangePeriodically;
		CheckBox checkBoxDontChangeIfBusy;
		CheckBox checkBoxFade;
		CheckBox checkBoxFitAspectRatio;
		CheckBox checkBoxFitClip;
		CheckBox checkBoxFitShrink;
		CheckBox checkBoxFitEnlarge;
		NumericUpDown numericUpDownHours;
		NumericUpDown numericUpDownMinutes;
		NumericUpDown numericUpDownQuality;
		HotKeyPanel hotKeyPanelChangeWallpaper;

		private void InitializeComponent()
		{
			labelNextChange = Caption("");
			buttonChangeWallpaper = new Button { Text = "Change now" };
			AddRow(labelNextChange, buttonChangeWallpaper, 130, 52);

			Heading("Change wallpaper");
			AddRow(checkBoxChangeOnStart = Toggle("checkBoxChangeOnStart", "On startup"));
			AddRow(checkBoxChangePeriodically = Toggle("checkBoxChangePeriodically", "On a schedule"));
			numericUpDownHours = Number("numericUpDownHours", 0, 24);
			numericUpDownMinutes = Number("numericUpDownMinutes", 0, 59);
			numericUpDownHours.AccessibleName = "Hours";
			numericUpDownMinutes.AccessibleName = "Minutes";
			var interval = new Panel();
			var hours = Caption("h");
			var minutes = Caption("min");
			interval.Controls.AddRange(new Control[] { numericUpDownHours, hours, numericUpDownMinutes, minutes });
			interval.Resize += delegate
			{
				int y = (interval.Height - numericUpDownHours.Height) / 2;
				numericUpDownHours.SetBounds(0, y, Px(60), numericUpDownHours.Height);
				hours.SetBounds(Px(64), 0, Px(26), interval.Height);
				numericUpDownMinutes.SetBounds(Px(92), y, Px(60), numericUpDownMinutes.Height);
				minutes.SetBounds(Px(156), 0, Px(36), interval.Height);
			};
			AddRow("Interval", interval, 192);
			AddRow(checkBoxDontChangeIfBusy = Toggle("checkBoxDontChangeIfBusy", "Pause during full-screen apps"));
			AddRow("Monitor layout", comboBoxMultiMonitor = Choice("comboBoxMultiMonitor"), 365);
			Disclosure("Image fit and output", delegate
			{
				AddRow(checkBoxFitAspectRatio = Toggle("checkBoxFitAspectRatio", "Keep aspect ratio"));
				AddRow(checkBoxFitClip = Toggle("checkBoxFitClip", "Crop to fill"));
				AddRow(checkBoxFitEnlarge = Toggle("checkBoxFitEnlarge", "Enlarge small images"));
				AddRow(checkBoxFitShrink = Toggle("checkBoxFitShrink", "Shrink large images"));
				pictureBoxBackgroundColour = new Button { AccessibleName = "Choose background colour" };
				AddRow("Background colour", pictureBoxBackgroundColour, 100);
				AddRow("File format", comboBoxFormat = Choice("comboBoxFormat"), 160);
				AddRow("JPEG quality", numericUpDownQuality = Number("numericUpDownQuality", 0, 100), 96);
			});
			Disclosure("More options", delegate
			{
				AddRow(checkBoxChangeOnResolutionChange = Toggle("checkBoxChangeOnResolutionChange", "Change when the display layout changes"));
				AddRow(checkBoxFade = Toggle("checkBoxFade", "Fade between wallpapers"));
				AddRow(hotKeyPanelChangeWallpaper = new HotKeyPanel());
			});
			Load += WallpaperChangerGeneralOptionsPanel_Load;
		}

		void BindEvents()
		{
			buttonChangeWallpaper.Click += buttonChangeWallpaper_Click;
			pictureBoxBackgroundColour.Click += pictureBoxBackgroundColour_Click;
			comboBoxFormat.SelectedIndexChanged += comboBoxFormat_SelectedIndexChanged;
			comboBoxMultiMonitor.SelectedIndexChanged += comboBoxMultiMonitor_SelectedIndexChanged;
			checkBoxChangeOnStart.CheckedChanged += checkBoxChangeOnStart_CheckedChanged;
			checkBoxChangeOnResolutionChange.CheckedChanged += checkBoxChangeOnResolutionChange_CheckedChanged;
			checkBoxChangePeriodically.CheckedChanged += checkBoxChangePeriodically_CheckedChanged;
			checkBoxDontChangeIfBusy.CheckedChanged += checkBoxDontChangeIfBusy_CheckedChanged;
			checkBoxFade.CheckedChanged += checkBoxFade_CheckedChanged;
			checkBoxFitAspectRatio.CheckedChanged += UpdateFitMode;
			checkBoxFitClip.CheckedChanged += UpdateFitMode;
			checkBoxFitShrink.CheckedChanged += UpdateFitMode;
			checkBoxFitEnlarge.CheckedChanged += UpdateFitMode;
			numericUpDownHours.ValueChanged += numericUpDownHours_ValueChanged;
			numericUpDownMinutes.ValueChanged += numericUpDownMinutes_ValueChanged;
			numericUpDownQuality.ValueChanged += numericUpDownQuality_ValueChanged;
		}
	}
}
