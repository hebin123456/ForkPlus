using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;
using ForkPlus.UI.UserControls;

namespace ForkPlus
{
	internal static class RepositoryTrash
	{
		internal static string Validate(string path, bool workspace)
		{
			if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.Any(char.IsControl))
				throw new IOException("Invalid repository path");
			string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
			var directory = new DirectoryInfo(root);
			if (directory.Parent == null || !directory.Exists ||
				RepositoryUse.Contains(root, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) ||
				RepositoryUse.Contains(root, AppContext.BaseDirectory) ||
				RepositoryUse.Contains(root, Environment.CurrentDirectory) ||
				RepositoryUse.Contains(root, Environment.SystemDirectory) ||
				RepositoryUse.Contains(root, Path.GetTempPath()) ||
				(OperatingSystem.IsWindows() && (root.StartsWith(@"\\") ||
					new DriveInfo(directory.Root.FullName).DriveType != DriveType.Fixed)))
				throw new IOException("Unsafe repository location");

			for (var ancestor = directory; ancestor != null; ancestor = ancestor.Parent)
				if ((ancestor.Attributes & FileAttributes.ReparsePoint) != 0)
					throw new IOException("The repository path contains a symbolic link or junction");

			if (workspace != GitMmUserControl.IsGitMmWorkspace(root) ||
				(!workspace && !Path.Exists(Path.Combine(root, ".git"))))
				throw new IOException("The repository is missing or its type has changed");
			return root;
		}

		internal static async Task MoveAsync(string path, bool workspace, Func<bool> idle, Action<string> move)
		{
			string root = Validate(path, workspace);
			long start = Stopwatch.GetTimestamp();
			while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(8))
			{
				if (idle())
				{
					using var reservation = RepositoryUse.TryEnter(root, exclusive: true);
					if (reservation != null)
					{
						await Task.Run(() =>
						{
							move(Validate(root, workspace));
							if (Path.Exists(root)) throw new IOException("The folder was not moved");
						});
						return;
					}
				}
				await Task.Delay(100);
			}
			throw new IOException("The repository is busy");
		}

		// No permanent-delete fallback. Never pass a path through a shell or script source.
		internal static void MoveToTrash(string path)
		{
			if (OperatingSystem.IsWindows())
			{
				Exception failure = null;
				var thread = new Thread(() =>
				{
					try { WindowsTrash.Move(path); }
					catch (Exception e) { failure = e; }
				});
				thread.SetApartmentState(ApartmentState.STA);
				thread.Start();
				thread.Join();
				if (failure != null) throw new IOException(failure.Message, failure);
				return;
			}
			var start = new ProcessStartInfo { UseShellExecute = false, RedirectStandardError = true };
			if (OperatingSystem.IsMacOS())
			{
				start.FileName = "/usr/bin/osascript";
				start.ArgumentList.Add("-l");
				start.ArgumentList.Add("JavaScript");
				start.ArgumentList.Add("-e");
				start.ArgumentList.Add("ObjC.import('Foundation'); function run(args) { " +
					"if (!$.NSFileManager.defaultManager.trashItemAtURLResultingItemURLError(" +
					"$.NSURL.fileURLWithPath(args[0]), null, null)) throw Error('Trash unavailable'); }");
			}
			else if (OperatingSystem.IsLinux())
			{
				start.FileName = "/usr/bin/gio";
				start.ArgumentList.Add("trash");
				start.ArgumentList.Add("--");
			}
			else throw new PlatformNotSupportedException();
			start.ArgumentList.Add(path);
			using var process = Process.Start(start) ?? throw new IOException("Trash unavailable");
			string error = process.StandardError.ReadToEnd();
			process.WaitForExit();
			if (process.ExitCode != 0) throw new IOException(error.Trim());
		}
	}
}
