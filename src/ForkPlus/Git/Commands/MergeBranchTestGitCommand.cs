using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class MergeBranchTestGitCommand
	{
		public enum TestResult { Success, Conflict, Unknown }

		internal record Preview(TestResult Result, string[] Paths, int Count);

		public GitCommandResult<TestResult> Execute(GitModule gitModule, Reference source, LocalBranch destination)
		{
			var preview = Task.Run(() => PreviewAsync(gitModule.Path, source.Sha.ToString(), destination.Sha.ToString(),
				CancellationToken.None)).GetAwaiter().GetResult();
			return GitCommandResult<TestResult>.Success(preview.Result);
		}

		// Exit status is authoritative even for conflicts with no textual markers or paths.
		internal static async Task<Preview> PreviewAsync(string path, string source, string destination, CancellationToken token)
		{
			try
			{
				var paths = new List<string>();
				bool first = true, messages = false, validTree = false;
				int count = 0;
				void Accept(ReadOnlySpan<char> field)
				{
					if (first)
					{
						first = false;
						validTree = field.Length is 40 or 64 && !field.ContainsAnyExcept("0123456789abcdef");
					}
					else if (field.IsEmpty) messages = true;
					else if (!messages && ++count <= 50) paths.Add(field.ToString());
				}
				var command = new GitCommand("merge-tree", "--write-tree", "--name-only", "-z", destination, source);
				int exit = await WorkspaceScanner.ReadAsync(path, command, Accept, token).ConfigureAwait(false);
				if (validTree && exit is 0 or 1)
					return new Preview(exit == 1 ? TestResult.Conflict : TestResult.Success, paths.ToArray(), count);
			}
			catch (Exception ex) when (!token.IsCancellationRequested)
			{
				Log.Warn("Merge preview unavailable: " + ex.Message);
			}
			// Old Git, missing objects, unrelated histories and timeouts are inconclusive.
			return new Preview(TestResult.Unknown, Array.Empty<string>(), 0);
		}

		internal static async Task<bool> StillCurrentAsync(string path, Reference source, LocalBranch destination, CancellationToken token)
		{
			try
			{
				var tips = new List<string>();
				var command = new GitCommand("rev-parse", "--revs-only", "--end-of-options", source.FullReference + "^{commit}",
					destination.FullReference + "^{commit}");
				int exit = await WorkspaceScanner.ReadAsync(path, command, x => tips.Add(x.ToString()), token, true);
				if (exit != 0 || tips.Count != 2 || tips[0] != source.Sha.ToString() || tips[1] != destination.Sha.ToString())
					return false;
				if (!destination.IsActive) return true;
				string head = null;
				return await WorkspaceScanner.ReadAsync(path, new GitCommand("symbolic-ref", "-q", "HEAD"),
					x => head = x.ToString(), token, true) == 0 && head == destination.FullReference;
			}
			catch (Exception ex) when (!token.IsCancellationRequested)
			{
				Log.Warn("Merge references unavailable: " + ex.Message);
				return false;
			}
		}
	}
}
