// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Diagnostics;
	using System.IO;
	using System.IO.Pipes;
	using System.Runtime.InteropServices;
	using System.Security.Principal;
	using System.Text;
	using System.Threading;
	using System.Windows.Forms;
	using Microsoft.Win32.SafeHandles;

	sealed class TrayAlreadyLoadedException : InvalidOperationException { }

	sealed class TraySnapshot
	{
		public TraySource Source;
		public bool IncludesTray;
		public readonly List<TrayApp> Icons = new List<TrayApp>();
		public readonly Dictionary<string, long> Windows = new Dictionary<string, long>();

		public string Rule(string device, TrayProfile profile, bool primary, BarSize size = null, PersistentTray persistent = null)
		{
			long handle;
			if (!Windows.TryGetValue(device, out handle)) return null;
			var value = new StringBuilder();
			value.Append(handle).Append(':');
			if (profile == null) value.Append("-:");
			else
			{
				value.Append((profile.QuickSettings ?? primary) ? '1' : '0').Append(':');
				foreach (var icon in Icons)
				{
					// Prefer native callbacks during a handover. An app can have
					// several legitimate native icons, so only suppress shortcuts.
					if (icon.Shortcut && Icons.Exists(other => !other.Shortcut &&
						string.Equals(other.Key, icon.Key, StringComparison.OrdinalIgnoreCase)))
					{
						value.Append('0');
						continue;
					}
					bool? forced = persistent == null ? null : persistent.Override(icon.Key, primary);
					value.Append((forced ?? profile.Shows(icon, primary)) ? '1' : '0');
				}
			}
			if (size != null) value.Append(':').Append(size);
			return value.ToString();
		}
	}

	// This session is tied to the current user's Windows taskbar. The extension
	// restores Explorer's original item sources when the connection closes.
	sealed class ExplorerTraySession : IDisposable
	{
		readonly AutoResetEvent _signal = new AutoResetEvent(false);
		readonly Action<TraySnapshot> _update;
		readonly Action<Exception> _failure;
		readonly Action<bool> _layoutResult;
		volatile bool _includeTray;
		volatile bool _stop;
		volatile bool _scan = true;
		volatile bool _paused;
		volatile bool _check;
		int _restoreBeforeScan;
		string _command;

		public ExplorerTraySession(Action<TraySnapshot> update, Action<Exception> failure,
			bool includeTray = true, Action<bool> layoutResult = null)
		{
			_update = update;
			_failure = failure;
			_includeTray = includeTray;
			_layoutResult = layoutResult;
		}

		public void Start()
		{
			new Thread(Worker) { IsBackground = true, Name = "DMT tray connection" }.Start();
		}

		public void CheckForChanges()
		{
			_check = true;
			Wake();
		}

		// XAML Diagnostics must be initialized only once per Explorer process.
		// Reset the native sources on disable and reuse the same connection on enable.
		public void Pause()
		{
			_paused = true;
			Interlocked.Exchange(ref _command, null);
			Wake();
		}

		public void Scan()
		{
			_paused = false;
			_scan = true;
			Wake();
		}

		public void Scan(bool includeTray, bool restoreSizes = false)
		{
			_includeTray = includeTray;
			if (restoreSizes) Interlocked.Exchange(ref _restoreBeforeScan, 1);
			Scan();
		}

		public void Apply(string command)
		{
			Interlocked.Exchange(ref _command, command);
			Wake();
		}

		public void Dispose()
		{
			_stop = true;
			Wake();
		}

		void Wake()
		{
			try { _signal.Set(); } catch (ObjectDisposedException) { }
		}

		void Worker()
		{
			try
			{
				int id = Shell();
				var access = new PipeSecurity();
				access.SetAccessRuleProtection(true, false);
				using (var user = WindowsIdentity.GetCurrent())
					access.AddAccessRule(new PipeAccessRule(user.User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
				using (var pipe = new NamedPipeServerStream("Dmt.NativeTray." + id, PipeDirection.InOut, 1,
					PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, access))
				{
					var wait = pipe.BeginWaitForConnection(null, null);
					if (_stop) return;
					Marshal.ThrowExceptionForHR(Connect(id));
					if (!wait.AsyncWaitHandle.WaitOne(6000)) throw new TimeoutException("Explorer did not open the tray connection.");
					pipe.EndWaitForConnection(wait);
					int actual;
					if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out actual) || actual != id)
						throw new InvalidOperationException("Unexpected tray connection.");

					var output = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
					var input = new StreamReader(pipe, Encoding.UTF8);
					RunProtocol(input, output);
				}
			}
			catch (Exception ex) { if (!_stop) _failure(ex); }
			finally { _signal.Dispose(); }
		}

		static void Restore(TextReader input, TextWriter output)
		{
			output.WriteLine("reset");
			if (input.ReadLine() != "ok") throw new IOException("Could not restore the Windows tray.");
		}

		internal void RunProtocol(TextReader input, TextWriter output)
		{
			TraySnapshot last = null;
			while (!_stop)
			{
				if (_paused)
				{
					Interlocked.Exchange(ref _restoreBeforeScan, 0);
					Restore(input, output);
					last = null;
					if (!_stop) _signal.WaitOne();
					continue;
				}
				if (_check)
				{
					_check = false;
					if (!_scan && last != null && last.IncludesTray && last.Source.Changed()) _scan = true;
				}
				if (_scan)
				{
					_scan = false;
					Interlocked.Exchange(ref _command, null);
					if (Interlocked.Exchange(ref _restoreBeforeScan, 0) != 0) Restore(input, output);
					bool includeTray = _includeTray;
					output.WriteLine(includeTray ? "scan" : "bars");
					last = ReadSnapshot(input);
					last.IncludesTray = includeTray;
					if (!_paused && !_stop && !_scan) _update(last);
				}
				else
				{
					string command = Interlocked.Exchange(ref _command, null);
					if (!string.IsNullOrEmpty(command))
					{
						output.WriteLine("apply " + command);
						string result = input.ReadLine();
						if (result != "ok" && result != "partial") throw new IOException("Explorer could not apply the tray layout.");
						if (_layoutResult != null) _layoutResult(result == "ok");
					}
				}
				if (!_stop) _signal.WaitOne();
			}
		}

		static TraySnapshot ReadSnapshot(TextReader input)
		{
			var snapshot = new TraySnapshot();
			var labels = new List<string>();
			for (int count = 0; count < 600; count++)
			{
				string line = input.ReadLine();
				if (line == null) break;
				if (line == "." && snapshot.Windows.Count > 0)
				{
					// Correlate the captured models with Explorer's live registrations.
					snapshot.Source = labels.Count == 0 ? new TraySource() : TraySource.Read();
					foreach (string label in labels) snapshot.Icons.Add(snapshot.Source.Match(label.Substring(2), label[0] == 'P'));
					return snapshot;
				}
				if (line.Length < 2 || line[1] != '\t') break;
				if (line[0] == 'B')
				{
					long handle = long.Parse(line.Substring(2));
					snapshot.Windows[Screen.FromHandle(new IntPtr(handle)).DeviceName] = handle;
				}
				else if (line[0] == 'P' || line[0] == 'H')
					labels.Add(line);
				else break;
			}
			throw new IOException("The Windows tray layout is unavailable.");
		}

		[DllImport("kernel32.dll")]
		static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out int processId);
		[DllImport("user32.dll")]
		static extern IntPtr GetShellWindow();
		[DllImport("user32.dll")]
		static extern IntPtr FindWindow(string name, string title);
		[DllImport("user32.dll")]
		static extern uint GetWindowThreadProcessId(IntPtr window, out int id);
		[DllImport("Windows.UI.Xaml.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
		static extern int InitializeXamlDiagnosticsEx(string endpoint, int process, string diagnostics,
			string extension, Guid cls, string data);

		static int Shell()
		{
			int shell, tray;
			GetWindowThreadProcessId(GetShellWindow(), out shell);
			GetWindowThreadProcessId(FindWindow("Shell_TrayWnd", null), out tray);
			if (shell == 0 || tray != shell || !Environment.Is64BitProcess) throw new InvalidOperationException();
			using (var app = Process.GetProcessById(shell))
			{
				// A new DMT process may encounter a previous extension still mapped
				// in Explorer. Reattaching XAML Diagnostics can crash the taskbar.
				foreach (ProcessModule module in app.Modules)
					if (string.Equals(module.ModuleName, "DmtTray.dll", StringComparison.OrdinalIgnoreCase))
						throw new TrayAlreadyLoadedException();
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
				if (!string.Equals(app.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
					throw new InvalidOperationException();
			}
			return shell;
		}

		static int Connect(int shell)
		{
			string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DmtTray.dll");
			if (!File.Exists(path)) throw new FileNotFoundException("DmtTray.dll is missing.");
			var cls = new Guid("27be436e-efc1-4a57-868e-58ad25c9bc64");
			string xaml = Path.Combine(Environment.SystemDirectory, "Windows.UI.Xaml.dll");
			int result = 0;
			for (int i = 1; i <= 16; i++)
			{
				result = InitializeXamlDiagnosticsEx("VisualDiagConnection" + i, shell, xaml, path, cls, "DMT.Tray");
				if (result != unchecked((int)0x80070490)) break; // HRESULT_FROM_WIN32(ERROR_NOT_FOUND)
			}
			return result;
		}
	}
}
