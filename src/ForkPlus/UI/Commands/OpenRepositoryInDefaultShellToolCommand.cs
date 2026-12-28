using System;
using System.Diagnostics;
using System.IO;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.UI.Dialogs;

namespace ForkPlus.UI.Commands
{
	public class OpenRepositoryInDefaultShellToolCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Open Git Bash";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public void Execute([Null] GitModule gitModule)
		{
			if (gitModule != null)
			{
				Execute(gitModule.Path);
			}
		}

		public void Execute(string path)
		{
			var startInfo = new ShellTool.Default().CreateStartInfo(path);
			string applicationPath = startInfo.FileName;
			// Unix 上可能为 null（无终端模拟器）；与 OpenRepositoryInShellToolCommand 同口径。
			string notFoundDisplay = !string.IsNullOrEmpty(applicationPath) ? applicationPath : string.Join("/", global::ForkPlus.UI.ShellTool.UnixTerminalEmulatorCandidates);
			if (string.IsNullOrEmpty(applicationPath) || !File.Exists(applicationPath))
			{
				Log.Error("Cannot find shellToolPath at '" + notFoundDisplay + "'");
				return;
			}
			try
			{
				using var process = Process.Start(startInfo);
			}
			catch (Exception ex)
			{
				Log.Error("Cannot start '" + applicationPath + "'", ex);
				new ErrorWindow(ex.Message).ShowDialog();
			}
		}
	}
}
