namespace DMT.Modules.Cursor
{
	using System.Windows.Forms;
	using DMT.Library.GuiUtils;

	partial class CursorPrimaryOptionsPanel
	{
		MonitorPreview picPreview;
		RadioButton radioButtonClick;
		RadioButton radioButtonNames;
		Button buttonNames;
		TextBox textBoxNames;

		private void InitializeComponent()
		{
			Heading("Primary working area");
			radioButtonClick = new RadioButton { Text = "Select monitors in the diagram", Name = "radioButtonClick" };
			AddRow(radioButtonClick);
			picPreview = new MonitorPreview { Name = "picPreview",
				Size = new System.Drawing.Size(Px(540), Px(158)), Cursor = Cursors.Hand };
			AddRow(picPreview, null, 0, 162);
			Hint("Select one or more monitors. Leave all unselected to use the Windows primary display.", 50);
			radioButtonNames = new RadioButton { Text = "Use monitor names", Name = "radioButtonNames" };
			buttonNames = new Button { Text = "Select names", Name = "buttonNames" };
			textBoxNames = new TextBox { ReadOnly = true, AccessibleName = "Selected monitors" };
			AddRow(radioButtonNames, buttonNames, 135);
			AddRow(textBoxNames);
			picPreview.MouseClick += picPreview_MouseClick;
			buttonNames.Click += buttonNames_Click;
		}
	}
}
