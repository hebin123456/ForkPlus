using System;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	internal sealed class GetTagMessageGitCommand
	{
		// The graph's peeled commit ID cannot identify which annotated tag was clicked.
		// Read the tag object fields and message together from the exact ref.
		public GitCommandResult<AnnotatedTagDetails> Execute(GitModule gitModule, string tagName)
		{
			string reference = "refs/tags/" + tagName;
			var result = new GitRequest(gitModule).Command("for-each-ref", "--count=1",
				"--format=%(refname)%00%(objecttype)%00%(taggername)%00%(taggeremail:trim)%00%(taggerdate:unix)%00%(contents)",
				reference.EscapeQuotes().Quotify()).Execute(silent: true);
			if (!result.Success) return GitCommandResult<AnnotatedTagDetails>.Failure(result.ToGitCommandError());
			var fields = result.Stdout.Split('\0', 6);
			if (fields.Length != 6 || fields[0] != reference)
				return GitCommandResult<AnnotatedTagDetails>.Failure(new GitCommandError.NotFound());

			UserIdentity tagger = null;
			DateTime date = default;
			if (fields[1] == "tag")
			{
				tagger = new UserIdentity(fields[2], fields[3]);
				if (long.TryParse(fields[4], out var seconds) &&
					seconds >= DateTimeOffset.MinValue.ToUnixTimeSeconds() && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
					date = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
			}
			return GitCommandResult<AnnotatedTagDetails>.Success(new AnnotatedTagDetails(tagName, tagger, date, fields[5].TrimEnd('\r', '\n')));
		}
	}
}
