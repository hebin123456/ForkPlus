using System;
using System.IO;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class ExportPatchGitCommand
	{
		internal static GitCommandResult<(Sha Tip, Sha? Start, bool Root)> Resolve(GitModule module, Sha one, Sha? other)
		{
			if (!other.HasValue || one == other.Value)
				return GitCommandResult<(Sha, Sha?, bool)>.Success((one, null, true));

			// The selection can arrive in either order. Never silently export an
			// entire unrelated branch when neither endpoint contains the other.
			var git = new GitRequest(module);
			var common = git.Command("merge-base", one.ToString(), other.Value.ToString()).Execute();
			if (!common.Success) return GitCommandResult<(Sha, Sha?, bool)>.Failure(common.ToGitCommandError());
			if (!Sha.TryParse(common.Stdout.Trim(), out var start) || (start != one && start != other.Value))
				return GitCommandResult<(Sha, Sha?, bool)>.Failure(new GitCommandError.GenericError("Select two commits on the same line of history."));
			var tip = start == one ? other.Value : one;
			var parents = git.Command("rev-list", "--parents", "--max-count=1", start.ToString()).Execute();
			if (!parents.Success) return GitCommandResult<(Sha, Sha?, bool)>.Failure(parents.ToGitCommandError());
			return GitCommandResult<(Sha, Sha?, bool)>.Success((tip, start, parents.Stdout.Trim() == start.ToString()));
		}

		internal static string[] Arguments(Sha tip, Sha? start, bool root, bool preview = false)
		{
			string Id(Sha sha) => preview ? sha.ToAbbreviatedString() : sha.ToString();
			// An exact revision set avoids falling back to an earlier commit for a merge.
			if (!start.HasValue) return ["--root", Id(tip) + "^!"];
			return root ? ["--root", Id(tip)] : [Id(start.Value) + "~.." + Id(tip)];
		}

		public GitCommandResult Execute(GitModule gitModule, Sha dst, Sha? src, string filePath)
		{
			var range = Resolve(gitModule, dst, src);
			if (!range.Succeeded) return range.ToGitCommandResult();
			var (tip, start, root) = range.Result;
			var gitCommand = new GitCommand("format-patch", "--stdout");
			gitCommand.AddRange(Arguments(tip, start, root));
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).Execute();
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			if (string.IsNullOrEmpty(gitRequestResult.Stdout))
				return GitCommandResult.Failure(new GitCommandError.NotFound());
			try
			{
				File.WriteAllText(filePath, gitRequestResult.Stdout);
				return GitCommandResult.Success();
			}
			catch (Exception ex)
			{
				Log.Error($"Cannot create patch. Error: '{ex}'");
				return GitCommandResult.Failure(new GitCommandError.UnknownException(ex));
			}
		}
	}
}
