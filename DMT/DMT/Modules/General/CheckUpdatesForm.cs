#region copyright
// This file is part of Dual Monitor Tools which is a set of tools to assist
// users with multiple monitor setups.
// Copyright (C) 2016  Gerald Evans
// 
// Dual Monitor Tools is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.
#endregion

namespace DMT.Modules.General
{
	using System;
	using System.Diagnostics;
	using System.IO;
	using System.Net;
	using System.Threading.Tasks;
	using System.Windows.Forms;

	using DMT.Library.GuiUtils;
	using DMT.Library.Utils;

	partial class CheckUpdatesForm : Form
	{
		readonly GeneralModule _generalModule;
		LatestVersion _latestVersion;
		HttpWebRequest _request;

		public CheckUpdatesForm(GeneralModule generalModule)
		{
			_generalModule = generalModule;
			InitializeComponent();
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Fetch<LatestVersion>(ProjectLinks.LatestReleaseApi, GitHubReleases.ReadLatest, ShowRelease);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			var pending = _request;
			_request = null;
			if (pending != null) pending.Abort();
			base.OnFormClosed(e);
		}

		void Fetch<T>(string url, Func<Stream, T> read, Action<T> done)
		{
			var request = GitHubReleases.CreateRequest(url);
			_request = request;
			buttonInstall.Enabled = false;
			buttonCancel.Text = "Cancel";
			Task.Factory.StartNew(() =>
			{
				using (var response = request.GetResponse())
				using (var stream = response.GetResponseStream())
					return read(stream);
			}).ContinueWith(task =>
			{
				var error = task.Exception == null ? null : task.Exception.GetBaseException();
				var webError = error as WebException;
				if (webError != null && webError.Response != null) webError.Response.Close();
				// A cancelled download must never launch an installer after the dialog closes.
				if (_request != request || IsDisposed || Disposing) return;
				_request = null;
				buttonCancel.Text = Resources.GeneralStrings.CloseButtonText;
				buttonInstall.Enabled = true;
				if (error == null) done(task.Result);
				else labelStatus.Text = string.Format(Resources.GeneralStrings.LatestVersionUnavailable, error.Message);
			}, TaskScheduler.FromCurrentSynchronizationContext());
		}

		void ShowRelease(LatestVersion release)
		{
			_latestVersion = release;
			bool newer = release.IsNewerThan(_generalModule.Version);
			labelStatus.Text = newer
				? string.Format(Resources.GeneralStrings.LatestVersionAvailable, release.Version)
				: Resources.GeneralStrings.LatestVersionHave;
			buttonOpenDownload.Text = "View release";
			buttonInstall.Visible = newer && _generalModule.IsMsiInstall && release.MsiInstaller != null;
		}

		void buttonOpenDownload_Click(object sender, EventArgs e)
		{
			try { Process.Start(_latestVersion == null ? ProjectLinks.Releases : _latestVersion.DownloadPage); }
			catch (Exception ex) { MsgDlg.Error(ex.Message); }
		}

		void buttonInstall_Click(object sender, EventArgs e)
		{
			if (_request != null || _latestVersion == null || _latestVersion.MsiInstaller == null ||
				!_generalModule.IsMsiInstall || !_latestVersion.IsNewerThan(_generalModule.Version)) return;
			labelStatus.Text = "Downloading and verifying the installer from GitHub…";
			Fetch<byte[]>(_latestVersion.MsiInstaller, _latestVersion.ReadInstaller, StartInstaller);
		}

		void StartInstaller(byte[] bytes)
		{
			try
			{
				string path = Path.Combine(Path.GetTempPath(), "DualMonitorTools-" + _latestVersion.Version +
					"-" + Guid.NewGuid().ToString("N") + ".msi");
				using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					file.Write(bytes, 0, bytes.Length);
				Process.Start(path);
			}
			catch (Exception ex)
			{
				labelStatus.Text = "Could not start the installer. " + ex.Message;
				return;
			}
			_generalModule.StartShutdown();
		}
	}
}
