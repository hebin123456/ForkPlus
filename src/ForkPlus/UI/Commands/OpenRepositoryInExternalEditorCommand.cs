using System;
using System.Diagnostics;
using Avalonia.Input;
using ForkPlus.Git;

namespace ForkPlus.UI.Commands
{
	public class OpenRepositoryInExternalEditorCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Open In External Editor";

		public KeyGesture Shortcut { get; }

		public KeyGesture SecondaryShortcut => null;

		public void Execute([Null] GitModule gitModule, [Null] ExternalRepositoryEditor editor)
		{
			if (gitModule != null && editor != null)
			{
				ExecuteInternal(gitModule.Path, editor);
			}
		}

		public void Execute([Null] string path, [Null] ExternalRepositoryEditor editor)
		{
			if (path != null && editor != null)
			{
				ExecuteInternal(path, editor);
			}
		}

		private void ExecuteInternal(string path, ExternalRepositoryEditor editor)
		{
			string text = Environment.ExpandEnvironmentVariables(editor.ApplicationPath ?? string.Empty);
			if (!ExternalToolLauncher.CheckPath(text, editor.Name, canConfigure: false))
				return;
			var info = CreateProcessStartInfo(path, editor, text);
			Log.Info("Running '" + info.FileName + " " + info.Arguments + "'");
			ExternalToolLauncher.Start(info, canConfigure: false);
		}

		private static ProcessStartInfo CreateProcessStartInfo(string path, ExternalRepositoryEditor editor, string applicationPath)
		{
			if (editor is ExternalRepositoryEditor.OpenCode)
			{
				return new ProcessStartInfo
				{
					FileName = applicationPath,
					Arguments = path.Quotify(),
					WorkingDirectory = path,
					UseShellExecute = true
				};
			}
			return new ProcessStartInfo
			{
				FileName = applicationPath,
				Arguments = path.Quotify()
			};
		}
	}
}
