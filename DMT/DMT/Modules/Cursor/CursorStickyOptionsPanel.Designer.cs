namespace DMT.Modules.Cursor
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class CursorStickyOptionsPanel
	{
		CheckBox checkBoxControlUnhindersCursor;
		CheckBox checkBoxAllowButton;
		CheckBox checkBoxPrimaryReturnUnhindered;
		CheckBox checkBoxDelayLockingOnPrimaryReturn;
		ComboBox comboBoxFreeMovementKey;
		ComboBox comboBoxFreeMovementButton;
		ComboBox comboBoxCursorMode;
		NumericUpDown numericPrimaryReturnDelay;
		TrackBar scrollBarSticky;

		private void InitializeComponent()
		{
			Heading("Movement");
			comboBoxCursorMode = Choice("comboBoxCursorMode");
			AddRow("Startup mode", comboBoxCursorMode, 220);
			scrollBarSticky = new TrackBar { Name = "scrollBarSticky", AutoSize = false, Maximum = 3000,
				SmallChange = 10, LargeChange = 100, TickStyle = TickStyle.None };
			AddRow("Sticky resistance", scrollBarSticky, 224);

			Heading("Primary working area");
			checkBoxPrimaryReturnUnhindered = Toggle("checkBoxPrimaryReturnUnhindered", "Move freely into and within the primary area");
			AddRow(checkBoxPrimaryReturnUnhindered);
			checkBoxDelayLockingOnPrimaryReturn = new CheckBox { Name = "checkBoxDelayLockingOnPrimaryReturn",
				Text = "Delay locking when returning to primary working area" };
			numericPrimaryReturnDelay = Number("numericPrimaryReturnDelay", 1, 300);
			numericPrimaryReturnDelay.AccessibleName = "Locking delay in seconds";
			var duration = new Panel();
			duration.Controls.Add(numericPrimaryReturnDelay);
			var seconds = Caption("seconds");
			duration.Controls.Add(seconds);
			duration.Resize += delegate
			{
				numericPrimaryReturnDelay.SetBounds(0, (duration.Height - numericPrimaryReturnDelay.Height) / 2, Px(66), numericPrimaryReturnDelay.Height);
				seconds.SetBounds(Px(72), 0, Px(70), duration.Height);
			};
			AddRow(checkBoxDelayLockingOnPrimaryReturn, duration, 139);

			Disclosure("Free movement exceptions", delegate
			{
				checkBoxControlUnhindersCursor = new CheckBox { Name = "checkBoxControlUnhindersCursor", Text = "While holding a key" };
				checkBoxAllowButton = new CheckBox { Name = "checkBoxAllowButton", Text = "While holding a mouse button" };
				comboBoxFreeMovementKey = Choice("comboBoxFreeMovementKey");
				comboBoxFreeMovementButton = Choice("comboBoxFreeMovementButton");
				AddRow(checkBoxControlUnhindersCursor, comboBoxFreeMovementKey, 200);
				AddRow(checkBoxAllowButton, comboBoxFreeMovementButton, 200);
			});
			Disclosure("How do cursor modes work?", delegate
			{
				Hint("Free allows crossing. Sticky adds resistance. Locked blocks crossing.", 40);
				Hint("In Sticky or Locked mode, returning starts the delay. Leaving cancels it.", 40);
			});
		}
	}
}
