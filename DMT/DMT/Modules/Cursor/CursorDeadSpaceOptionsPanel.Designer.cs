namespace DMT.Modules.Cursor
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class CursorDeadSpaceOptionsPanel
	{
		CheckBox checkBoxDeadSpaceXJump;
		CheckBox checkBoxDeadSpaceYJump;

		private void InitializeComponent()
		{
			Heading("Jump across gaps between monitors");
			AddRow(checkBoxDeadSpaceXJump = Toggle("checkBoxDeadSpaceXJump", "Horizontal movement"));
			AddRow(checkBoxDeadSpaceYJump = Toggle("checkBoxDeadSpaceYJump", "Vertical movement"));
			Disclosure("When should I use this?", delegate
			{
				Hint("If your displays have different heights, horizontal jumps let the cursor cross an unaligned edge. Use vertical jumps for displays stacked above one another.", 72);
				Hint("Enable only the direction you need to avoid unexpected jumps.");
			});
		}

		void BindEvents()
		{
			checkBoxDeadSpaceXJump.CheckedChanged += checkBoxDeadSpaceXJump_CheckedChanged;
			checkBoxDeadSpaceYJump.CheckedChanged += checkBoxDeadSpaceYJump_CheckedChanged;
		}
	}
}
