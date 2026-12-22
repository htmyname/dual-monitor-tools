namespace DMT.Modules.General
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class GeneralOptionsPanel
	{
		CheckBox checkBoxAutoStart;
		CheckBox checkBoxContextMenu;
		Label labelVersion;
		Label labelInstallType;
		Label labelDescription;
		Label labelCopyright;
		Label labelLicence;
		TextBox textBoxExecutable;
		TextBox textBoxSettings;
		TextBox textBoxMagicWords;
		TextBox textBoxWallpaperProviders;
		TextBox textBoxLog;
		Button buttonCheckUpdates;

		private void InitializeComponent()
		{
			Heading("Windows integration");
			checkBoxAutoStart = Toggle("checkBoxAutoStart", "Start with Windows");
			checkBoxContextMenu = Toggle("checkBoxContextMenu", "Show in the desktop context menu");
			AddRow(checkBoxAutoStart);
			AddRow(checkBoxContextMenu);

			Heading("Application");
			labelVersion = Caption("");
			labelInstallType = Caption("");
			buttonCheckUpdates = new Button { Name = "buttonCheckUpdates", Text = "Check for updates" };
			AddRow(labelVersion, buttonCheckUpdates, 160);
			AddRow(labelInstallType);

			Disclosure("File locations", delegate
			{
				textBoxExecutable = new TextBox { ReadOnly = true };
				textBoxSettings = new TextBox { ReadOnly = true };
				textBoxMagicWords = new TextBox { ReadOnly = true };
				textBoxWallpaperProviders = new TextBox { ReadOnly = true };
				textBoxLog = new TextBox { ReadOnly = true };
				AddRow("Application", textBoxExecutable, -165);
				AddRow("Settings", textBoxSettings, -165);
				AddRow("Magic Words", textBoxMagicWords, -165);
				AddRow("Wallpaper providers", textBoxWallpaperProviders, -165);
				AddRow("Log", textBoxLog, -165);
			});

			Disclosure("About and licence", delegate
			{
				labelDescription = Caption("");
				labelCopyright = Caption("");
				labelLicence = Caption("");
				AddRow(labelDescription);
				AddRow(labelCopyright);
				AddRow(labelLicence, null, 0, 104);
			});

			checkBoxAutoStart.CheckedChanged += checkBoxAutoStart_CheckedChanged;
			checkBoxContextMenu.CheckedChanged += checkBoxContextMenu_CheckedChanged;
			buttonCheckUpdates.Click += buttonCheckUpdates_Click;
		}
	}
}
