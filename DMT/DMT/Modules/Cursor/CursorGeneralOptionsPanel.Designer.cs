namespace DMT.Modules.Cursor
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class CursorGeneralOptionsPanel
	{
		HotKeyPanel hotKeyPanelCursorNextScreen;
		HotKeyPanel hotKeyPanelCursorPrevScreen;
		HotKeyPanel hotKeyPanelCursorToPrimaryScreen;
		HotKeyPanel hotKeyPanelLockCursorToMonitor;
		HotKeyPanel hotKeyPanelFreeCursor;
		HotKeyPanel hotKeyPanelStickyCursor;
		HotKeyPanel hotKeyPanelLockCursor;

		private void InitializeComponent()
		{
			Heading("Cursor modes");
			AddRow(hotKeyPanelFreeCursor = new HotKeyPanel());
			AddRow(hotKeyPanelStickyCursor = new HotKeyPanel());
			AddRow(hotKeyPanelLockCursor = new HotKeyPanel());
			Heading("Move between monitors");
			AddRow(hotKeyPanelCursorNextScreen = new HotKeyPanel());
			AddRow(hotKeyPanelCursorPrevScreen = new HotKeyPanel());
			AddRow(hotKeyPanelCursorToPrimaryScreen = new HotKeyPanel());
			AddRow(hotKeyPanelLockCursorToMonitor = new HotKeyPanel());
			Hint("Locking to the current monitor overrides Sticky settings and exceptions.");
		}
	}
}
