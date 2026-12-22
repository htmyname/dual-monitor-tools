namespace DMT.Modules.SwapScreen
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class SwapScreenSdaOptionsPanel
	{
		CheckBox checkBoxEnable;
		CheckBox checkBoxBorderOutside;
		Label labelNumLock;
		ListBox listBoxModifiers;
		ListBox listBoxRegistrationErrors;
		Button buttonUp;
		Button buttonDown;

		private void InitializeComponent()
		{
			AddRow(checkBoxEnable = Toggle("checkBoxEnable", "Enable system areas"));
			AddRow(checkBoxBorderOutside = Toggle("checkBoxBorderOutside", "Place borders outside the area"));
			labelNumLock = Caption("Turn on Num Lock to use keypad shortcuts.");
			AddRow(labelNumLock);

			Heading("Monitor shortcuts");
			listBoxModifiers = new ListBox { AllowDrop = true, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false,
				ItemHeight = Px(24), AccessibleName = "Monitor modifier keys" };
			listBoxModifiers.DrawItem += listBoxModifiers_DrawItem;
			listBoxModifiers.SelectedIndexChanged += listBoxModifiers_SelectedIndexChanged;
			listBoxModifiers.DragDrop += listBoxModifiers_DragDrop;
			listBoxModifiers.DragOver += listBoxModifiers_DragOver;
			listBoxModifiers.MouseDown += listBoxModifiers_MouseDown;
			var actions = new Panel();
			buttonUp = new Button { Text = "Move up", Dock = DockStyle.Top, Height = Px(35) };
			buttonDown = new Button { Text = "Move down", Dock = DockStyle.Bottom, Height = Px(35) };
			actions.Controls.AddRange(new Control[] { buttonUp, buttonDown });
			AddRow(listBoxModifiers, actions, 145, 105);
			Disclosure("How keypad shortcuts work", delegate
			{
				var pad = new PictureBox { Image = Properties.Resources.NumPad1, SizeMode = PictureBoxSizeMode.Zoom };
				AddRow(Caption("Hold the monitor's modifier keys and press a keypad number to position the active window. Reorder the keys by dragging or using the buttons."), pad, 98, 102);
			});
			listBoxRegistrationErrors = new ListBox { IntegralHeight = false, AccessibleName = "Unavailable shortcuts" };
			AddRow(Caption("Unavailable shortcuts"), listBoxRegistrationErrors, -185, 84);
			Load += SwapScreenSdaOptionsPanel_Load;

			checkBoxEnable.CheckedChanged += checkBoxEnable_CheckedChanged;
			checkBoxBorderOutside.CheckedChanged += checkBoxBorderOutside_CheckedChanged;
			buttonUp.Click += buttonUp_Click;
			buttonDown.Click += buttonDown_Click;
		}
	}
}
