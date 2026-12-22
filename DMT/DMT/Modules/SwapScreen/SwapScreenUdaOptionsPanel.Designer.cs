namespace DMT.Modules.SwapScreen
{
	partial class SwapScreenUdaOptionsPanel
	{
		ScrollableUdasPanel scrollableUdasPanel;

		private void InitializeComponent()
		{
			AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
			AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
			Name = "SwapScreenUdaOptionsPanel";
			Size = new System.Drawing.Size(500, 296);
			scrollableUdasPanel = new ScrollableUdasPanel { Name = "scrollableUdasPanel" };
			Controls.Add(scrollableUdasPanel);
		}
	}
}
