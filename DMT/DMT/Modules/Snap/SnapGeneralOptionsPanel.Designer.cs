namespace DMT.Modules.Snap
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class SnapGeneralOptionsPanel
	{
		HotKeyPanel hotKeyPanelTakeSnap;
		HotKeyPanel hotKeyPanelTakeWinSnap;
		HotKeyPanel hotKeyPanelShowSnap;
		CheckBox checkBoxShowSnap;
		CheckBox checkBoxExpandSnap;
		CheckBox checkBoxShrinkSnap;
		CheckBox checkBoxMaintainAspectRatio;
		NumericUpDown numericUpDownSnaps;
		NumericUpDown numericUpDownMonitor;

		private void InitializeComponent()
		{
			Heading("Capture shortcuts");
			AddRow(hotKeyPanelTakeSnap = new HotKeyPanel());
			AddRow(hotKeyPanelTakeWinSnap = new HotKeyPanel());
			AddRow(hotKeyPanelShowSnap = new HotKeyPanel());

			Heading("Preview");
			AddRow(checkBoxShowSnap = Toggle("checkBoxShowSnap", "Show after capture"));
			AddRow("Display on monitor", numericUpDownMonitor = Number("numericUpDownMonitor", 1, 100), 80);
			AddRow("Captures to keep", numericUpDownSnaps = Number("numericUpDownSnaps", 1, 100), 80);
			Disclosure("Image scaling", delegate
			{
				AddRow(checkBoxExpandSnap = Toggle("checkBoxExpandSnap", "Expand small captures"));
				AddRow(checkBoxShrinkSnap = Toggle("checkBoxShrinkSnap", "Shrink large captures"));
				AddRow(checkBoxMaintainAspectRatio = Toggle("checkBoxMaintainAspectRatio", "Keep aspect ratio"));
			});
			Load += SnapGeneralOptionsPanel_Load;
		}

		void BindEvents()
		{
			checkBoxShowSnap.CheckedChanged += checkBoxShowSnap_CheckedChanged;
			checkBoxExpandSnap.CheckedChanged += checkBoxExpandSnap_CheckedChanged;
			checkBoxShrinkSnap.CheckedChanged += checkBoxShrinkSnap_CheckedChanged;
			checkBoxMaintainAspectRatio.CheckedChanged += checkBoxMaintainAspectRatio_CheckedChanged;
			numericUpDownSnaps.ValueChanged += numericUpDownSnaps_ValueChanged;
			numericUpDownMonitor.ValueChanged += numericUpDownMonitor_ValueChanged;
		}
	}
}
