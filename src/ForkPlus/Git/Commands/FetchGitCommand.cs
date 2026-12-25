using System;
using System.Threading;
using System.Text.RegularExpressions;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.Git.Commands
{
	public class FetchGitCommand
	{
		private static readonly Regex UpdatedRegEx = new Regex("^ [ =\\*\\+-] (\\[.*\\]|.*?)\\s+.+ -> .+", RegexOptions.Multiline);

		private static readonly Regex NoWiFiRegEx = new Regex(" Could not resolve host: (.+)", RegexOptions.Multiline);

		public GitCommandResult Execute(GitModule gitModule, Remote remote, bool fetchAllRemotes, JobMonitor monitor, bool noPrompt, bool allTags = false, bool force = false)
		{
			using var waiting = new CancellationTokenSource();
			monitor.SetCancellationAction(waiting.Cancel);
			FetchGate gate;
			try
			{
				if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
				gate = FetchGate.EnterAsync(gitModule.CommonGitDir ?? gitModule.GitDir(), waiting.Token).GetAwaiter().GetResult();
			}
			catch (OperationCanceledException) { return GitCommandResult.Failure(new GitCommandError.Cancelled()); }
			finally { monitor.SetCancellationAction(null); }
			using var lease = gate;
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			GitCommand gitCommand = new GitCommand(App.OverrideCredentialHelper);
			gitCommand.Add("fetch");
			gitCommand.Add("--prune");
			if (force)
			{
				gitCommand.Add("--force");
			}
			if (fetchAllRemotes)
			{
				gitCommand.Add("--all");
			}
			else
			{
				gitCommand.Add(remote.Name.Quotify());
			}
			if (allTags)
			{
				gitCommand.Add("--tags");
			}
			gitCommand.Add("--progress");
			monitor.Update(0.0, PreferencesLocalization.Current("Fetching..."));
			(string, string)[] env = new(string, string)[1] { (Consts.Env.NoPrompt, noPrompt ? "1" : "0") };
			ProcessOutputHandler processOutputHandler = new ProcessOutputHandler(monitor, isBt: false);
			ExecuteWithCallbackResponse executeWithCallbackResponse = new GitRequest(gitModule).Command(gitCommand).Env(env).ExecuteWithCallback(processOutputHandler.StdoutHandler, processOutputHandler.StderrHandler, monitor);
			if (monitor.IsCanceled)
			{
				return GitCommandResult.Failure(new GitCommandError.Cancelled());
			}
			ISpawnError error = executeWithCallbackResponse.Error;
			if (error != null)
			{
				return GitCommandResult.Failure(error.ToGitCommandError());
			}
			string text = processOutputHandler.Stderr();
			if (!executeWithCallbackResponse.Result.Success)
			{
				if (GitCommandError.TagMismatch.Match(text))
				{
					return GitCommandResult.Failure(new GitCommandError.TagMismatch(new GitRequestResult(executeWithCallbackResponse.Result.ExitCode, "", text), remote));
				}
				Match match = NoWiFiRegEx.FirstMatch(text);
				if (match != null)
				{
					string text2 = match.Groups[1].Value.TrimEnd();
					monitor.Fail(PreferencesLocalization.FormatCurrent("Could not resolve host '{0}'", text2));
				}
				else
				{
					monitor.Fail(text);
				}
				return GitCommandResult.Failure(new GitCommandError.CallbackUnknownError(processOutputHandler.FullOutput()));
			}
			MatchCollection matchCollection = UpdatedRegEx.Matches(text);
			int num = 0;
			for (int i = 0; i < matchCollection.Count; i++)
			{
				if (!matchCollection[i].Groups[1].Value.StartsWith("[up to date]"))
				{
					num++;
				}
			}
			if (num > 0)
			{
				string resultMessage = ((num == 1) ? PreferencesLocalization.FormatCurrent("Fetched {0} branch", num) : PreferencesLocalization.FormatCurrent("Fetched {0} branches", num));
				monitor.Success(resultMessage);
			}
			else
			{
				string message = PreferencesLocalization.Current("Already up to date");
				monitor.AppendOutputLine(message);
				monitor.Success(message);
			}
			return GitCommandResult.Success();
		}
	}
}
