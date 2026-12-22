namespace DMT.Modules.Launcher
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class LauncherHotKeysOptionsPanel
	{
		HotKeyPanel hotKeyPanelActivate;
		HotKeyPanel hotKeyPanelAddMagicWord;

		private void InitializeComponent()
		{
			Heading("Launcher shortcuts");
			AddRow(hotKeyPanelActivate = new HotKeyPanel());
			AddRow(hotKeyPanelAddMagicWord = new HotKeyPanel());
		}
	}
}
