namespace DMT.Modules.General
{
	using System.Windows.Forms;
	using DMT.Library.GuiUtils;

	partial class GeneralMonitorOrderingOptionsPanel
	{
		MonitorPreview picPreview;
		RadioButton radioButtonLeftRight;
		RadioButton radioButtonTopDown;
		RadioButton radioButtonNames;
		RadioButton radioButtonDotNet;
		Button buttonNames;
		TextBox textBoxNames;

		private void InitializeComponent()
		{
			Heading("Monitor order in DMT");
			picPreview = new MonitorPreview { Name = "picPreview",
				Size = new System.Drawing.Size(Px(540), Px(130)) };
			AddRow(picPreview, null, 0, 138);
			AddRow(radioButtonLeftRight = new RadioButton { Text = "Left to right, then top to bottom" });
			AddRow(radioButtonTopDown = new RadioButton { Text = "Top to bottom, then left to right" });
			AddRow(radioButtonDotNet = new RadioButton { Text = "System order (.NET)" });
			AddRow(radioButtonNames = new RadioButton { Text = "By monitor name" }, buttonNames = new Button { Text = "Edit order" }, 125);
			AddRow(textBoxNames = new TextBox { ReadOnly = true, AccessibleName = "Monitor name order" });
			radioButtonLeftRight.CheckedChanged += radioButtonLeftRight_CheckedChanged;
			radioButtonTopDown.CheckedChanged += radioButtonTopDown_CheckedChanged;
			radioButtonDotNet.CheckedChanged += radioButtonDotNet_CheckedChanged;
			radioButtonNames.CheckedChanged += radioButtonNames_CheckedChanged;
			buttonNames.Click += buttonNames_Click;
		}
	}
}
