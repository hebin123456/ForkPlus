using System;
using System.IO;
using Avalonia;
using ForkPlus.UI;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus
{
	public class OpenRepositoryCliCommand : CliCommand
	{
		private string _pathArgument;

		public static CliCommand Parse(string[] args)
		{
			if (args.Length == 2)
			{
				return new OpenRepositoryCliCommand(args[1]);
			}
			return null;
		}

		public OpenRepositoryCliCommand(string pathArgument)
		{
			_pathArgument = pathArgument;
		}

		public override void Run(string workingDirectory)
		{
			try
			{
				string path;
				if (Path.IsPathRooted(_pathArgument))
				{
					path = _pathArgument;
				}
				else
				{
					workingDirectory = workingDirectory ?? Directory.GetCurrentDirectory();
					path = Path.Combine(workingDirectory, _pathArgument);
				}
				path = Path.GetFullPath(path);
				UI.Commands.OpenRepositoryCommand.OpenDirectory(Application.Current.TabManager(), path);
			}
			catch (Exception arg)
			{
				Log.Error($"Cannot open '{_pathArgument}'. {arg}");
			}
		}
	}
}
