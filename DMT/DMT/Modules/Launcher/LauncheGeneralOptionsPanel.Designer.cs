namespace DMT.Modules.Launcher
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class LauncheGeneralOptionsPanel
	{
		CheckBox checkBoxMru;
		CheckBox checkBoxLoadWordsOnStartup;
		RadioButton radioButtonIconLargeIcon;
		RadioButton radioButtonIconList;
		RadioButton radioButtonIconDetails;
		NumericUpDown numericUpDownIcons;
		NumericUpDown numericUpDownTimeout;

		private void InitializeComponent()
		{
			Heading("Magic Words");
			AddRow(checkBoxLoadWordsOnStartup = Toggle("checkBoxLoadWordsOnStartup", "Load on startup"));
			AddRow(checkBoxMru = Toggle("checkBoxMru", "Suggest recent items first"));
			AddRow("Maximum icons", numericUpDownIcons = Number("numericUpDownIcons", 0, 100), 96);
			AddRow("Launch timeout (seconds)", numericUpDownTimeout = Number("numericUpDownTimeout", 1, 3600), 96);
			Heading("Icon layout");
			AddRow(radioButtonIconLargeIcon = new RadioButton { Text = "Grid" });
			AddRow(radioButtonIconList = new RadioButton { Text = "Multiple columns" });
			AddRow(radioButtonIconDetails = new RadioButton { Text = "List" });
			Load += LauncherImportOptionsPanel_Load;
		}

		void BindEvents()
		{
			checkBoxLoadWordsOnStartup.CheckedChanged += checkBoxLoadWordsOnStartup_CheckedChanged;
			checkBoxMru.CheckedChanged += checkBoxMru_CheckedChanged;
			numericUpDownIcons.ValueChanged += numericUpDownIcons_ValueChanged;
			numericUpDownTimeout.ValueChanged += numericUpDownTimeout_ValueChanged;
			radioButtonIconLargeIcon.CheckedChanged += radioButton_CheckedChanged;
			radioButtonIconList.CheckedChanged += radioButton_CheckedChanged;
			radioButtonIconDetails.CheckedChanged += radioButton_CheckedChanged;
		}
	}
}
