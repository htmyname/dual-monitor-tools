namespace DMT.Modules.General
{
	using System.Windows.Forms;
	using DMT.Library.GuiUtils;

	partial class GeneralMonitorNamesOptionsPanel
	{
		MonitorPreview picPreview;
		Button buttonChangeName;
		TextBox textBoxName;
		Label labelBrand;
		Label labelGpu;
		Label labelSize;

		private void InitializeComponent()
		{
			Heading("Select a monitor to rename");
			picPreview = new MonitorPreview { Name = "picPreview",
				Size = new System.Drawing.Size(Px(540), Px(145)), Cursor = Cursors.Hand };
			picPreview.MouseClick += picPreview_MouseClick;
			AddRow(picPreview, null, 0, 155);
			textBoxName = new TextBox { ReadOnly = true, AccessibleName = "Monitor name" };
			buttonChangeName = new Button { Text = "Rename" };
			AddRow(textBoxName, buttonChangeName, 125);
			AddRow("Model", labelBrand = Caption(""), -128);
			AddRow("Resolution", labelSize = Caption(""), -128);
			AddRow("Graphics", labelGpu = Caption(""), -128);
			buttonChangeName.Click += buttonChangeName_Click;
		}
	}
}
