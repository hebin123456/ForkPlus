using System;
using System.Collections.Generic;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class GetRevisionsInRangeGitCommand
	{
		public class Result
		{
			public Revision[] Revisions { get; }

			public Sha Src { get; }

			public Sha? Dst { get; }

			internal bool StartsAtRoot { get; }

			public Result(List<Revision> revisions, Sha src, Sha? dst, bool startsAtRoot = false)
			{
				Revisions = revisions.ToArray();
				Src = src;
				Dst = dst;
				StartsAtRoot = startsAtRoot;
			}
		}

		public GitCommandResult<Result> Execute(GitModule gitModule, Sha one, Sha? other)
		{
			var range = ExportPatchGitCommand.Resolve(gitModule, one, other);
			if (!range.Succeeded) return GitCommandResult<Result>.Failure(range.Error);
			var (tip, start, root) = range.Result;
			var command = new GitCommand("log", "--no-show-signature", "--no-merges", "--format=%H%x00%s", "-z");
			command.AddRange(ExportPatchGitCommand.Arguments(tip, start, root));
			var output = new GitRequest(gitModule).Command(command).Execute();
			if (!output.Success) return GitCommandResult<Result>.Failure(output.ToGitCommandError());
			if (output.Stdout.Length == 0) return GitCommandResult<Result>.Failure(new GitCommandError.NotFound());

			// Delimit with NUL so punctuation in the subject cannot drop a commit.
			var fields = output.Stdout.Split('\0');
			var revisions = new List<Revision>(fields.Length / 2);
			for (int i = 0; i < fields.Length - 1; i += 2)
			{
				if (!Sha.TryParse(fields[i], out var sha))
					return GitCommandResult<Result>.Failure(new GitCommandError.ParseError("Invalid patch commit ID"));
				revisions.Add(new Revision(sha, new RevisionHeader(UserIdentity.Dummy, DateTime.Now, fields[i + 1], false)));
			}
			return GitCommandResult<Result>.Success(new Result(revisions, tip, start, root));
		}
	}
}
