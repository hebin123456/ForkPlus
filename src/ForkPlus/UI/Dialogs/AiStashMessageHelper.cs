using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	internal static class AiStashMessageHelper
	{
		// 仅在用户没有继续输入时替换草稿，避免提交半截回复或请求失败丢失原文。
		internal static void Generate(Window owner, GitModule module, AiActionButton button, TextBox message, List<string> paths = null)
		{
			if (!button.IsEnabled || button.IsBusy || !AiWindowService.EnsureAiConfigured())
			{
				return;
			}
			string title = PreferencesLocalization.Current("AI Generate Stash Name");
			if (paths?.Count == 0)
			{
				Inform("No files selected. Nothing to generate a stash message for.");
				return;
			}
			var repository = MainWindow.ActiveRepositoryUserControl;
			if (repository == null)
			{
				Inform("No active repository.");
				return;
			}

			var args = new List<string>
			{
				"-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false", "-c", "core.checkStat=default",
				"--no-optional-locks", "--literal-pathspecs", "diff", "--find-renames", "--no-ext-diff", "--no-color", "--submodule=short", "--unified=50", "HEAD"
			};
			if (paths != null)
			{
				args.Add("--");
				args.AddRange(paths);
			}

			string draft = message.Text;
			bool pending = true;
			Job job = null;
			job = repository.JobQueue.Add(title, monitor =>
			{
				string error = null;
				string suggestion = null;
				try
				{
					var diff = new GitRequest(module).Command(new GitCommand(args.ToArray())).Execute();
					if (!diff.Success)
					{
						error = diff.ToGitCommandError().FriendlyDescription;
					}
					else if (!monitor.IsCanceled && !string.IsNullOrWhiteSpace(diff.Stdout))
					{
						var response = OpenAiService.CreateFromAiReviewSettings().GenerateStashName(diff.Stdout, monitor);
						if (response.Succeeded)
						{
							suggestion = OpenAiService.StripCodeFences(response.Result.Message);
							if (string.IsNullOrWhiteSpace(suggestion))
							{
								error = PreferencesLocalization.Current("AI request failed.");
							}
						}
						else
						{
							error = response.Error.FriendlyMessage;
						}
					}
				}
				catch (Exception ex)
				{
					error = ex.Message;
				}

				Dispatcher.UIThread.Post(delegate
				{
					owner.Closed -= Cancel;
					if (!pending) return;
					pending = false;
					button.SetBusy(false);
					if (monitor.IsCanceled || !owner.IsVisible) return;
					if (error != null)
					{
						new ErrorWindow(error).ShowDialog();
					}
					else if (suggestion == null)
					{
						Inform(paths == null
							? "No working directory changes detected. Nothing to generate a stash message for."
							: "No working directory changes detected for selected files. Nothing to generate a stash message for.");
					}
					else if (message.Text == draft)
					{
						message.Text = string.Join(" ", suggestion.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
					}
				});
			}, JobFlags.SaveToLog);
			owner.Closed += Cancel;
			button.SetBusy(true, PreferencesLocalization.Current("AI is generating..."), Stop);

			void Cancel(object sender, EventArgs e) => Stop();

			void Stop()
			{
				owner.Closed -= Cancel;
				pending = false;
				job.Monitor.Cancel();
				button.SetBusy(false);
			}

			void Inform(string text) => new MessageBoxWindow(title, PreferencesLocalization.Current(text), "OK", showCancelButton: false).ShowDialog();
		}
	}
}
