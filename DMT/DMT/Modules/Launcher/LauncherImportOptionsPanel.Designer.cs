namespace DMT.Modules.Launcher
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class LauncherImportOptionsPanel
	{
		Button buttonImportXml;
		Button buttonExportXml;
		Button buttonImportQrs;
		Button buttonDeleteAll;

		private void InitializeComponent()
		{
			Heading("Magic Words");
			AddRow("Load a DMT backup", buttonImportXml = new Button { Text = "Import XML" }, 140);
			AddRow("Save a DMT backup", buttonExportXml = new Button { Text = "Export XML" }, 140);
			AddRow("Import from SlickRun", buttonImportQrs = new Button { Text = "Import QRS" }, 140);
			Disclosure("Reset launcher", delegate
			{
				AddRow("Remove all Magic Words", buttonDeleteAll = new Button { Text = "Delete all" }, 140);
			});

			buttonImportXml.Click += buttonImportXml_Click;
			buttonExportXml.Click += buttonExportXml_Click;
			buttonImportQrs.Click += buttonImportQrs_Click;
			buttonDeleteAll.Click += buttonDeleteAll_Click;
		}
	}
}
