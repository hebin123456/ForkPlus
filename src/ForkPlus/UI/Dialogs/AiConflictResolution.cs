using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>One operation per conflict view. Keep the exact file, index stages and editor revision until approval.</summary>
	internal sealed class AiConflictResolution
	{
		private JobMonitor _request;
		private AiActionButton _button;
		private static string T(string value) => PreferencesLocalization.Current(value);

		public void Cancel()
		{
			var request = _request;
			_request = null;
			_button?.SetBusy(false);
			_button = null;
			request?.Cancel();
		}

		public async void Start(RepositoryUserControl repository, ChangedFile file, AiActionButton button,
			Func<bool> editorUnchanged, Action<GitCommandResult> finished)
		{
			if (_request != null || !AiWindowService.EnsureAiConfigured()) return;
			var module = repository?.GitModule;
			if (module == null || file == null || TopLevel.GetTopLevel(button) is not Window owner)
			{
				Warn(T("Cannot resolve conflicts: file or repository is not ready."));
				return;
			}

			var monitor = _request = new JobMonitor();
			_button = button;
			button.SetBusy(true, T("AI is resolving conflicts..."), Cancel);
			bool Active() => _request == monitor && !monitor.IsCanceled && button.IsLoaded && repository.GitModule == module;
			void Report(string message) => Dispatcher.UIThread.Post(() =>
			{
				if (Active()) button.SetBusyStatus(message);
			});
			monitor.SetProgressAction(() => Report(monitor.ProgressMessage));
			try
			{
				string path = module.MakePath(file.Path);
				string stages = await Task.Run(() => ReadConflictStages(module, file.Path));
				if (!Active()) return;
				if (string.IsNullOrEmpty(stages) || IsLink(path))
				{
					Warn(T("No conflict markers found in the file."));
					return;
				}

				byte[] original = await File.ReadAllBytesAsync(path);
				if (!Active()) return;
				bool bom = original.AsSpan().StartsWith(Encoding.UTF8.Preamble);
				string content = new UTF8Encoding(false, true).GetString(original.AsSpan(bom ? Encoding.UTF8.Preamble.Length : 0));
				if (content.Contains('\0') || !content.Contains("<<<<<<<") || !content.Contains(">>>>>>>"))
				{
					Warn(T("No conflict markers found in the file."));
					return;
				}

				var service = OpenAiService.CreateFromAiReviewSettings();
				string prompt = OpenAiService.BuildResolveConflictsPrompt(Path.GetFileName(file.Path), content);
				long received = 0;
				long reported = 0;
				var result = await Task.Run(() => service.OpenAiRequestStreamingWithRetry(prompt, monitor, delta =>
				{
					received += delta?.Length ?? 0;
					if (received - reported < 200) return;
					reported = received;
					Report(PreferencesLocalization.FormatCurrent("Generating... ({0} chars)", received));
				}));
				if (!Active()) return;
				if (!result.Succeeded)
				{
					Warn(PreferencesLocalization.FormatCurrent("AI resolve failed: {0}", result.Error?.FriendlyMessage ?? T("Unknown error")));
					return;
				}

				if (result.Result?.IsComplete != true)
				{
					Warn(T("The AI response was incomplete. No files were changed. Please retry."));
					return;
				}
				string resolved = OpenAiService.StripCodeFences(result.Result.SourceText);
				if (string.IsNullOrWhiteSpace(resolved) || resolved.Contains('\0'))
				{
					Warn(T("AI returned empty content. Aborting."));
					return;
				}
				if (resolved.Contains("<<<<<<<") || resolved.Contains(">>>>>>>") || resolved.Contains("======="))
				{
					Warn(T("AI output still contains conflict markers. Please review and try again, or resolve manually."));
					return;
				}

				if (!Unchanged(stages)) return;
				resolved = resolved.ReplaceLineEndings(content.Contains("\r\n") ? "\r\n" : "\n");
				var preview = new AiSuggestionPreviewWindow(repository, file.Path,
					T("Review the full file. Applying will replace the working copy and stage this file."), content, resolved, stageConflict: true);
				preview.SetOwnerAndCenter(owner);
				if (!preview.ShowDialog().GetValueOrDefault() || !Active()) return;

				string currentStages = await Task.Run(() => ReadConflictStages(module, file.Path));
				if (!Active() || !Unchanged(currentStages)) return;
				var applied = new ResolveMergeConflictGitCommand().Execute(module, file, bom ? "\uFEFF" + resolved : resolved);
				finished(applied);

				bool Unchanged(string current)
				{
					if (current == stages && editorUnchanged() && File.Exists(path) && !IsLink(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
						return true;
					Warn(T("The conflict changed. Nothing was applied. Review it again."));
					return false;
				}
			}
			catch (Exception ex)
			{
				if (Active()) Warn(PreferencesLocalization.FormatCurrent("AI resolve failed: {0}", ex.Message));
			}
			finally
			{
				monitor.SetProgressAction(null);
				if (_request == monitor)
				{
					_request = null;
					_button = null;
					button.SetBusy(false);
				}
			}
		}

		private static bool IsLink(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);

		private static string ReadConflictStages(GitModule module, string path)
		{
			var command = new GitCommand("--literal-pathspecs", "ls-files", "--unmerged", "-z", "--", path.Quotify());
			var result = new GitRequest(module).Command(command).Execute();
			if (!result.Success) throw new IOException(result.ToGitCommandError().FriendlyDescription);
			return result.Stdout;
		}

		private static void Warn(string message)
		{
			new MessageBoxWindow(T("AI Resolve"), message, T("OK"), showCancelButton: false, showWarningIcon: true).ShowDialog();
		}
	}
}
