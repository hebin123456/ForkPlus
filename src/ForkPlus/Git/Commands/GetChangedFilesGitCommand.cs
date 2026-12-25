using System;
using System.Collections.Generic;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class GetChangedFilesGitCommand
	{
		public GitCommandResult<ChangedFilesCollection> Execute(GitModule gitModule, [Null] Submodule[] submodules = null, bool excludeUntrackedFiles = false, bool includeIgnoredFiles = false)
		{
			var command = CreateReliableStatusCommand("status", "--porcelain", "-z");
			command.Add(excludeUntrackedFiles ? "--untracked-files=no" : "--untracked-files=all");
			// Git rejects --ignored together with --untracked-files=no.
			if (includeIgnoredFiles && !excludeUntrackedFiles)
				command.Add("--ignored");
			return ReadStatus(gitModule, command, submodules);
		}

		public GitCommandResult<ChangedFilesCollection> Execute(GitModule gitModule, string[] paths, [Null] Submodule[] submodules, bool includeIgnoredFiles)
		{
			var command = CreateReliableStatusCommand("--literal-pathspecs", "status", "--porcelain", "--renames", "--untracked-files=all", "-z");
			if (includeIgnoredFiles)
				command.Add("--ignored");
			command.Add("--");
			foreach (var path in paths)
				command.Add(path.Quotify());
			return ReadStatus(gitModule, command, submodules);
		}

		private static GitCommandResult<ChangedFilesCollection> ReadStatus(GitModule gitModule, GitCommand command, Submodule[] submodules)
		{
			var response = new GitRequest(gitModule).Command(command).Execute();
			if (!response.Success)
				return GitCommandResult<ChangedFilesCollection>.Failure(response.ToGitCommandError());

			Dictionary<string, Submodule> byPath = null;
			if (submodules is { Length: > 0 })
			{
				byPath = new(StringComparer.Ordinal);
				foreach (var module in submodules)
					if (module.Path != null)
						byPath.TryAdd(module.Path, module);
			}

			var files = new List<ChangedFile>();
			var output = response.Stdout.AsSpan();
			var entries = output.Split('\0');
			while (entries.MoveNext())
			{
				var entry = output[entries.Current];
				if (entry.Length < 4 || entry[2] != ' ')
					continue;

				var index = StatusTypeHelper.Parse(entry[0]);
				var work = StatusTypeHelper.Parse(entry[1]);
				var path = entry[3..].ToString();
				bool indexPair = index is StatusType.Renamed or StatusType.Copied;
				bool workPair = work is StatusType.Renamed or StatusType.Copied;
				string source = null;
				if (indexPair || workPair)
				{
					// Porcelain -z emits the destination first. The next field is a raw filename.
					if (!entries.MoveNext() || output[entries.Current].IsEmpty)
					{
						Log.Warn("Truncated rename/copy in Git status");
						break;
					}
					source = output[entries.Current].ToString();
				}

				Submodule module = null;
				byPath?.TryGetValue(path, out module);
				if (index is StatusType.Untracked or StatusType.Ignored)
				{
					files.Add(new ChangedFile(path, index, work));
				}
				else if (index == StatusType.Unmerged || work == StatusType.Unmerged ||
					(index == work && index is StatusType.Added or StatusType.Deleted))
				{
					files.Add(module == null ? new ChangedFile(path, index, work)
						: new SubmoduleChangedFile(module, path, index, work));
				}
				else
				{
					if (work != StatusType.None)
						files.Add(module != null && work == StatusType.Modified
							? new SubmoduleChangedFile(module, path, StatusType.None, work)
							: new ChangedFile(path, StatusType.None, work, workPair ? source : null));
					if (index != StatusType.None)
						files.Add(module != null && index == StatusType.Modified
							? new SubmoduleChangedFile(module, path, index)
							: new ChangedFile(path, index, StatusType.None, indexPair ? source : null));
				}
			}
			files.Sort(ChangedFile.Comparer);
			return GitCommandResult<ChangedFilesCollection>.Success(ChangedFilesCollection.FromSorted(files));
		}

		private static GitCommand CreateReliableStatusCommand(params string[] args)
		{
			GitCommand command = new GitCommand(
				"-c", "core.fsmonitor=false",
				"-c", "core.untrackedCache=false",
				"-c", "core.checkStat=default",
				"--no-optional-locks");
			command.AddRange(args);
			return command;
		}

	}
}
