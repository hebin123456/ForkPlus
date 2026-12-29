using System;
using System.Diagnostics;
using System.IO;
using Avalonia.Threading;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Commands
{
	internal static class ExternalToolLauncher
	{
		public static void OpenTerminal(ShellTool shell, string directory)
		{
			var info = shell.CreateStartInfo(directory);
			// Unix can have no terminal installed. List the programs we looked for.
			if (shell is ShellTool.Default && string.IsNullOrEmpty(info.FileName) && !OperatingSystem.IsWindows())
			{
				Log.Error("No terminal emulator was found on PATH");
				Report(ErrorWindow.ForMissingTerminal);
				return;
			}
			if (CheckPath(info.FileName, null))
				Start(info);
		}

		// Check before queueing an expensive diff or exporting a pair of trees.
		public static bool CheckPath(string executable, string fallback, bool canConfigure = true)
		{
			if (File.Exists(executable)) return true;
			string target = string.IsNullOrWhiteSpace(executable) ? fallback : executable;
			Log.Error($"Cannot find external tool '{target}'");
			Report(() => ErrorWindow.ForExternalTool(target, canConfigure: canConfigure));
			return false;
		}

		public static void Start(ProcessStartInfo info, JobMonitor monitor = null, bool canConfigure = true)
		{
			if (monitor?.IsCanceled == true) return;
			try
			{
				using var process = Process.Start(info);
				monitor?.Success(null);
			}
			catch (Exception ex)
			{
				Log.Error($"Failed to start external tool '{info.FileName}'", ex);
				monitor?.Fail(PreferencesLocalization.Current("Could not start the external tool"));
				Report(() => ErrorWindow.ForExternalTool(info.FileName, ex, canConfigure), monitor);
			}
		}

		private static void Report(Func<ErrorWindow> create, JobMonitor monitor = null)
		{
			// File editors and comparison tools start on JobQueue workers. Create
			// the window on the UI thread, without keeping the job alive until Close.
			void Show()
			{
				if (monitor?.IsCanceled != true)
					create().ShowDialog();
			}
			if (Dispatcher.UIThread.CheckAccess())
				Show();
			else
				Dispatcher.UIThread.Post(Show);
		}
	}
}
