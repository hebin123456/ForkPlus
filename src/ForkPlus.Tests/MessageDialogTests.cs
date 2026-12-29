using System;
using System.Linq;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using ForkPlus.UI.WpfCompat;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Commands;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Services;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class MessageDialogTests
	{
		private sealed class ExternalComparison : RunExternalDiffToolCommand.DiffTarget
		{
			public JobMonitor Monitor { get; private set; }
			public bool Cancel { get; init; }

			public ExternalComparison() : base(null) { }

			public override GitCommandResult<(string, string)> DumpChanges(GitModule module, TempFileManager files, JobMonitor monitor)
			{
				Monitor = monitor;
				if (Cancel) monitor.Cancel();
				return GitCommandResult<(string, string)>.Success(("first", "second"));
			}
		}

		[Fact]
		public void ExternalDiff_LaunchFailureReachesTheUiOnceUnlessCanceled()
		{
			string path = TestRepoFactory.CreateBasic();
			try
			{
				string program = Path.Combine(path, ".git", "Broken tool {0}.exe");
				File.WriteAllText(program, "");
				var tool = new ExternalTool(ToolType.Custom, "Test", program, true, Array.Empty<string>(), true, false, true, true);
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(path, out var window);
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
					try
					{
						int shown = 0;
						string output = null;
						using var handler = Window.WindowOpenedEvent.AddClassHandler<ErrorWindow>((error, _) =>
						{
							shown++;
							output = error.MessageTextBox.Text;
							Dispatcher.UIThread.Post(() => error.Close());
						});
						var diff = new ExternalComparison();
						var command = new RunExternalDiffToolCommand();
						command.Execute(control, diff, tool);
						Assert.True(UiClick.WaitFor(() => control.JobQueue.IsIdle));
						Dispatcher.UIThread.RunJobs();
						Assert.NotNull(diff.Monitor);
						Assert.Equal(1, shown);
						Assert.Contains(program, output);
						Assert.Equal(JobMonitorState.Failed, diff.Monitor.State);
						var canceled = new ExternalComparison { Cancel = true };
						command.Execute(control, canceled, tool);
						Assert.True(UiClick.WaitFor(() => control.JobQueue.IsIdle));
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(JobMonitorState.Canceled, canceled.Monitor.State);
						Assert.Equal(1, shown);
					}
					finally
					{
						HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
						E2eMainWindowHarness.CloseRepositoryTab(window, path);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}

		[Fact]
		public void ExternalToolErrors_OfferIntegrationOnlyForConfigurableTools()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				const string path = "C:/Tools/Compare {0}/diff.exe";
				const string reason = "Cannot execute " + path;
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				try
				{
					var dialog = ErrorWindow.ForExternalTool(path, new IOException(reason));
					try
					{
						dialog.Width = dialog.MinWidth;
						dialog.Height = dialog.MinHeight;
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(reason, dialog.MessageTextBox.Text);
						Assert.Equal(E2eMainWindowHarness.Tr("Details"), dialog.OutputTitle.Text);
						Assert.Equal(E2eMainWindowHarness.Tr("Open Preferences"), UiClick.ContentText(dialog.FirstButton));
						bool integration = false;
						Dispatcher.UIThread.Post(() =>
						{
							var prefs = WpfApp.Windows.OfType<PreferencesWindow>().FirstOrDefault(w => w.IsVisible);
							if (prefs == null) return;
							try
							{
								integration = prefs.Owner == dialog &&
									prefs.PreferencesTabControl.SelectedItem == prefs.IntegrationTabItem &&
									prefs.IntegrationTabItem.Content is IntegrationUserControl;
							}
							finally { prefs.Close(); }
						}, DispatcherPriority.Background);
						dialog.FirstButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
						Assert.True(integration);
						Assert.True(dialog.IsVisible);
					}
					finally { if (dialog.IsVisible) dialog.Close(); }

					var editor = ErrorWindow.ForExternalTool(path, canConfigure: false);
					try
					{
						editor.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.False(editor.FirstButton.IsEffectivelyVisible);
						Assert.True(editor.CopyErrorButton.IsEffectivelyVisible);
						UiClick.Click(editor.CopyErrorButton);
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(path, ServiceLocator.Clipboard.GetText());
					}
					finally { if (editor.IsVisible) editor.Close(); }
				}
				finally { HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false); }
			});
		}

		[Fact]
		public void ExternalToolErrors_KeepBothLinesVisibleBelowWrappedHeadings()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = Settings.ForkPlusSettings.Default;
				string language = settings.UiLanguage;
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				try
				{
					foreach (string locale in new[] { "de-DE", "es-ES" })
					foreach (bool configurable in new[] { true, false })
					{
						settings.UiLanguage = locale;
						var dialog = ErrorWindow.ForExternalTool("D:/Apps/Compare.exe", new IOException("Access denied."), configurable);
						try
						{
							dialog.Width = dialog.MinWidth;
							dialog.Height = dialog.MinHeight;
							dialog.Show();
							Dispatcher.UIThread.RunJobs();
							dialog.UpdateLayout();
							Assert.True(dialog.MessageTextBox.Bounds.Height >= 44, locale);
							Assert.Equal(configurable, dialog.FirstButton.IsEffectivelyVisible);
						}
						finally { if (dialog.IsVisible) dialog.Close(); }
					}
				}
				finally
				{
					settings.UiLanguage = language;
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
				}
			});
		}

		[Fact]
		public void DetachedErrors_KeepReadableOutputWithoutOfferingInapplicableRepairs()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				try
				{
					foreach (var error in new GitCommandError[]
					{
						new GitCommandError.RepositoryIsLocked("lock exists", null),
						new GitCommandError.CommitFailed("message", false, false, "hook error"),
						new GitCommandError.LineEndingSafetyRejected("unsafe line endings", null, Array.Empty<ChangedFile>()),
						new GitCommandError.GitError("stdout only", null),
						new GitCommandError.UnsafeRepository("unavailable", null, null, null),
						new GitCommandError.GitError("", null),
						null
					})
					{
						var dialog = new ErrorWindow(null, error);
						try
						{
							dialog.Show();
							Dispatcher.UIThread.RunJobs();
							Assert.False(dialog.FirstButton.IsVisible);
							Assert.True(dialog.CopyErrorButton.IsEffectivelyVisible);
							Assert.False(string.IsNullOrWhiteSpace(dialog.MessageTextBox.Text));
						}
						finally { if (dialog.IsVisible) dialog.Close(); }
					}
				}
				finally { HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false); }
			});
		}

		[Theory]
		[InlineData("fatal: Authentication failed for 'https://example.invalid/repo'", "Authentication failed")]
		[InlineData("remote: Repository not found.\nfatal: repository 'https://github.com/example/missing' not found", "Repository not found")]
		public void AuthenticationError_OpensTheCredentialsPageAsAnOwnedDialog(string reason, string expectedTitle)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				var dialog = new ErrorWindow(null, new GitCommandError.GitError(reason));
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == E2eMainWindowHarness.Tr(expectedTitle));
					Assert.Equal(E2eMainWindowHarness.Tr("Credentials"), UiClick.ContentText(dialog.FirstButton));
					Assert.Equal(reason, dialog.MessageTextBox.Text);
					bool onCredentialsPage = false;
					Dispatcher.UIThread.Post(() =>
					{
						var prefs = WpfApp.Windows.OfType<PreferencesWindow>().FirstOrDefault(w => w.IsVisible);
						if (prefs == null) return;
						try
						{
							onCredentialsPage = prefs.Owner == dialog &&
								prefs.PreferencesTabControl.SelectedItem == prefs.CredentialsTabItem &&
								prefs.CredentialsTabItem.Content is CredentialsUserControl;
						}
						finally { prefs.Close(); }
					}, DispatcherPriority.Background);
					dialog.FirstButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
					Assert.True(onCredentialsPage);
					Assert.True(dialog.IsVisible);
				}
				finally
				{
					if (dialog.IsVisible) dialog.Close();
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
				}
			});
		}

		[Fact]
		public void CommitRecovery_RequiresSkippableHooksAndFitsAtMinimumWidth()
		{
			var path = TestRepoFactory.CreateBasic();
			try
			{
				var hooks = Directory.CreateDirectory(Path.Combine(path, ".git", "hooks")).FullName;
				File.WriteAllText(Path.Combine(hooks, "post-commit"), "# not affected by --no-verify");
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(path, out var window);
					var settings = ForkPlus.Settings.ForkPlusSettings.Default;
					var original = settings.UiLanguage;
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
					try
					{
						Assert.True(UiClick.WaitFor(() => control.RepositoryData?.GitConfig != null));
						var error = new GitCommandError.CommitFailed("subject", false, false, "hook failed");
						foreach (string language in new[] { original, "de-DE", "fr-FR" })
						{
							settings.UiLanguage = language;
							bool skippable = File.Exists(Path.Combine(hooks, "pre-commit"));
							var dialog = new ErrorWindow(control, error);
							try
							{
								dialog.Width = dialog.MinWidth;
								dialog.Height = dialog.MinHeight;
								dialog.Show();
								Dispatcher.UIThread.RunJobs();
								dialog.UpdateLayout();
								Assert.Equal(skippable, dialog.FirstButton.IsEffectivelyVisible);
								Assert.True(dialog.MessageTextBox.Bounds.Height >= 41);
								Assert.Equal("hook failed", dialog.MessageTextBox.Text);
							}
							finally { if (dialog.IsVisible) dialog.Close(); }
							File.WriteAllText(Path.Combine(hooks, "pre-commit"), "# pre-commit");
						}
					}
					finally
					{
						settings.UiLanguage = original;
						HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
						E2eMainWindowHarness.CloseRepositoryTab(window, path);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}

		private sealed class RecordedCommand : CustomCommandAction
		{
			internal int Runs;
			internal CustomCommandEnvironment Arguments;
			public override void Execute(RepositoryUserControl repository, string name, CustomCommandEnvironment env)
			{
				Runs++;
				Arguments = env;
			}
		}

		[Theory]
		[InlineData("escape")]
		[InlineData("primary")]
		[InlineData("secondary")]
		public void CustomCommand_LongFormsKeepExplicitActionsAndEscapeNeverRunsACommand(string action)
		{
			var path = TestRepoFactory.CreateBasic();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var primary = new RecordedCommand();
					var secondary = new RecordedCommand();
					var fields = Enumerable.Range(1, 16).Select(i =>
						(CustomCommandUI.Control)new CustomCommandUI.Control.GenericTextBox($"Parameter {i}", $"value{i}"))
						.Append(new CustomCommandUI.Control.CheckBox("Include changes", true, "--include", "--exclude")).ToArray();
					var config = new CustomCommandUI("Workspace", "Choose an action", fields, new[]
					{
						new CustomCommandUI.Button("Apply the changes to this repository", primary),
						new CustomCommandUI.Button("Apply the changes to all repositories", secondary)
					});
					var module = new GitModule(path, System.IO.Path.Combine(path, ".git"), null, null);
					var dialog = new CustomCommandUIWindow(null, "Example", config, new CustomCommandEnvironment(module));
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						dialog.UpdateLayout();
						var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
						var scroll = dialog.FieldsScrollViewer;
						Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
						var position = footer.SubmitButton.TranslatePoint(default, dialog).Value;
						Assert.True(position.Y + footer.SubmitButton.Bounds.Height <= dialog.Bounds.Height);
						Assert.True(position.X >= 0);
						Assert.True(footer.CancelButton.TranslatePoint(default, dialog).Value.X + footer.CancelButton.Bounds.Width <= dialog.Bounds.Width);
						Assert.True(footer.SubmitButton.Bounds.Height > 34);
						scroll.ScrollToEnd();
						Dispatcher.UIThread.RunJobs();
						Assert.True(scroll.Offset.Y > 0);
						var check = Assert.Single(dialog.ControlsContainer.Children.OfType<CustomCommandCheckBox>());
						Assert.True(UiClick.Find<Border>(check, "CheckBoxBorder").Bounds.Width > 0);
						var mark = UiClick.Find<Avalonia.Controls.Shapes.Path>(check, "OptionMark");
						Assert.True(mark.Opacity > 0);
						UiClick.Toggle(check, false);
						Assert.Equal(0, mark.Opacity);
						UiClick.Toggle(check, true);
						Assert.True(mark.Opacity > 0);
						Assert.Equal(position, footer.SubmitButton.TranslatePoint(default, dialog).Value);
						if (action == "escape")
							dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
						else
							UiClick.Click(action == "primary" ? footer.SubmitButton : footer.CancelButton);
						Assert.False(dialog.IsVisible);
						Assert.Equal(action == "primary" ? 1 : 0, primary.Runs);
						Assert.Equal(action == "secondary" ? 1 : 0, secondary.Runs);
						if (action != "escape")
						{
							var args = (primary.Arguments ?? secondary.Arguments).Parameters;
							Assert.Equal("value1", Assert.IsType<CustomCommandEnvironment.TextParameter>(args[1]).Text);
							Assert.Equal("value16", Assert.IsType<CustomCommandEnvironment.TextParameter>(args[16]).Text);
							Assert.Equal("--include", Assert.IsType<CustomCommandEnvironment.OptionalTextParameter>(args[17]).Value);
						}
					}
					finally { if (dialog.IsVisible) dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}

		[Fact]
		public void AbortCherryPick_CancelKeepsConflictsAndConfirmRestoresTheStartOfTheSequence()
		{
			string path = TestRepoFactory.CreateBranches();
			try
			{
				string Git(string args) => TestRepoFactory.GitOutput(path, args).Trim();
				var start = Git("rev-parse HEAD");
				Git("checkout -q feature/one");
				System.IO.File.WriteAllText(System.IO.Path.Combine(path, "main.txt"), "conflicting change\n");
				Git("commit -qam conflict");
				Git("checkout -q main");
				Assert.Null(TestRepoFactory.GitOutputOrNull(path, "cherry-pick feature/one~1 feature/one"));
				string applied = Git("rev-parse HEAD");
				Assert.NotEqual(start, applied);
				Assert.NotEmpty(Git("rev-parse --verify CHERRY_PICK_HEAD"));

				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(path, out var window);
					try
					{
						Assert.True(UiClick.WaitFor(() => control.RepositoryStatus?.RepositoryState is RepositoryState.CherryPickInProgress));
						var command = new ForkPlus.UI.Commands.ShowAbortConflictWindowCommand();
						void Answer(bool confirm)
						{
							string caption = null;
							Dispatcher.UIThread.Post(() =>
							{
								var prompt = WpfApp.Windows.OfType<MessageBoxWindow>().FirstOrDefault(w => w.IsVisible);
								if (prompt == null) return;
								try
								{
									var footer = UiClick.Find<ForkPlusDialogFooter>(prompt);
									caption = UiClick.ContentText(footer.SubmitButton);
									UiClick.Click(confirm ? footer.SubmitButton : footer.CancelButton);
								}
								finally { if (prompt.IsVisible) prompt.Close(); }
							}, DispatcherPriority.Background);
							command.Execute(control);
							Assert.Equal(E2eMainWindowHarness.Tr("Abort cherry-pick"), caption);
						}

						Answer(false);
						Assert.Equal(applied, Git("rev-parse HEAD"));
						Assert.NotEmpty(Git("ls-files -u"));
						Answer(true);
						Assert.Equal(start, Git("rev-parse HEAD"));
						Assert.Empty(Git("status --porcelain"));
						Assert.Null(TestRepoFactory.GitOutputOrNull(path, "rev-parse --verify CHERRY_PICK_HEAD"));
						Assert.False(System.IO.Directory.Exists(System.IO.Path.Combine(path, ".git", "sequencer")));
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, path); }
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}

		[Fact]
		public void CommandResults_EmptyOutputIsExplicitAndCopyPreservesFullOutput()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string output = string.Join("\n", Enumerable.Range(1, 80).Select(i => $"item {i}"));
				foreach (string value in new[] { null, output })
				{
					var dialog = new CustomActionResultWindow("Example", value);
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.True(dialog.OutputTextBox.IsReadOnly);
						Assert.Equal(value != null, dialog.CopyOutputButton.IsEnabled);
						Assert.Equal(value ?? E2eMainWindowHarness.Tr("No command output"), dialog.OutputTextBox.Text);
						if (value != null)
						{
							UiClick.Click(dialog.CopyOutputButton);
							Assert.Equal(value, ServiceLocator.Clipboard.GetText());
							Assert.True(dialog.IsVisible);
						}
						UiClick.Click(UiClick.Find<ForkPlusDialogFooter>(dialog).CancelButton);
						Assert.False(dialog.IsVisible);
					}
					finally { if (dialog.IsVisible) dialog.Close(); }
				}
			});
		}

		[Fact]
		public void SingleActionPromptIsCompactAndEscapeDismissesIt()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new MessageBoxWindow("Workspace", "Ready", "OK", showCancelButton: false);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.False(dialog.DetailsPanel.IsVisible);
					Assert.False(dialog.CopyDetailsButton.IsVisible);
					Assert.True(dialog.Bounds.Width < 600);
					var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
					Assert.False(footer.CancelButton.IsVisible);
					Assert.True(footer.SubmitButton.IsDefault);
					dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		[Theory]
		[InlineData("escape", true, false)]
		[InlineData("close", true, false)]
		[InlineData("cancel", false, false)]
		[InlineData("submit", false, true)]
		[InlineData("submit", true, true)]
		public void PushedUndo_RequiresExplicitSubmissionAndRemoteOptIn(string action, bool remote, bool expected)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var owner = new Window();
				var dialog = MessageBoxWindow.ForPushedUndo("Undo");
				try
				{
					owner.Show();
					dialog.SetOwnerCompat(owner);
					Assert.False(dialog.OptionSelected);
					string initial = null, final = null;
					bool risk = false;
					Dispatcher.UIThread.Post(() =>
					{
						try
						{
							var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
							initial = UiClick.ContentText(footer.SubmitButton);
							if (remote) UiClick.Toggle(dialog.ExplicitOption, true);
							final = UiClick.ContentText(footer.SubmitButton);
							risk = dialog.Classes.Contains("operationRisk");
							switch (action)
							{
								case "escape":
									dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
									break;
								case "cancel": UiClick.Click(footer.CancelButton); break;
								case "submit": UiClick.Click(footer.SubmitButton); break;
								case "close": dialog.Close(); break;
							}
						}
						finally { if (dialog.IsVisible) dialog.Close(); }
					}, DispatcherPriority.Background);
					bool approved = dialog.ShowDialog() == true;
					Assert.Equal(expected, approved);
					Assert.Equal(E2eMainWindowHarness.Tr("Local only"), initial);
					Assert.Equal(E2eMainWindowHarness.Tr(remote ? "Force push" : "Local only"), final);
					Assert.Equal(remote, risk);
					Assert.Equal(remote, dialog.OptionSelected);
				}
				finally
				{
					if (dialog.IsVisible) dialog.Close();
					owner.Close();
				}
			});
		}

		[Fact]
		public void LongMessageScrollsToTheLastLineWithoutMovingTitleOrActions()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string body = string.Join("\n", Enumerable.Range(1, 28).Select(i => $"src/Workspace{i:00}.axaml"));
				var dialog = new MessageBoxWindow("Workspace", body, "Continue", width: 460, showWarningIcon: true);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();

					var title = UiClick.Find<ScrollViewer>(dialog, "MessageTitleScrollViewer");
					var viewport = UiClick.Find<ScrollViewer>(dialog, "MessageScrollViewer");
					var text = Assert.IsType<SelectableTextBlock>(viewport.Content);
					Assert.Equal(body, text.Text);
					Assert.True(dialog.CopyDetailsButton.IsVisible);
					Assert.Equal(E2eMainWindowHarness.Tr("Copy"), UiClick.ContentText(dialog.CopyDetailsButton));
					UiClick.Click(dialog.CopyDetailsButton);
					Assert.Equal(body, ServiceLocator.Clipboard.GetText());
					Assert.True(dialog.IsVisible);
					Assert.True(viewport.Extent.Height > viewport.Viewport.Height);
					Assert.Null(UiClick.TryFind<Button>(dialog, "CommandPreviewCopyButton"));
					var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
					var titlePosition = title.TranslatePoint(default, dialog).Value;
					var submitPosition = footer.SubmitButton.TranslatePoint(default, dialog).Value;
					Assert.True(submitPosition.Y + footer.SubmitButton.Bounds.Height <= dialog.Bounds.Height);
					Assert.True(footer.CancelButton.IsVisible && footer.SubmitButton.IsDefault);

					viewport.Offset = new Vector(0, viewport.Extent.Height);
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					Assert.True(viewport.Offset.Y > 0);
					Assert.True(text.TranslatePoint(new Point(0, text.Bounds.Height), viewport).Value.Y <= viewport.Bounds.Height + 1);
					Assert.Equal(titlePosition, title.TranslatePoint(default, dialog).Value);
					Assert.Equal(submitPosition, footer.SubmitButton.TranslatePoint(default, dialog).Value);
					UiClick.Click(footer.CancelButton);
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		[Fact]
		public void ANameMatchingAnInterfaceLabelStaysLiteralAfterLocalization()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				const string name = "Branch name";
				var dialog = new MessageBoxWindow("Remove", "You can't undo this action", "Remove")
					.WithTargets(name).AsDestructive();
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					PreferencesLocalization.Apply(dialog, "zh-Hans");
					var targets = UiClick.Find<ScrollViewer>(dialog, "MessageTargetsScrollViewer");
					Assert.NotEqual(name, PreferencesLocalization.Translate(name, "zh-Hans"));
					Assert.Equal(name, Assert.IsType<SelectableTextBlock>(targets.Content).Text);
					UiClick.Click(dialog.CopyDetailsButton);
					Assert.Equal(name, ServiceLocator.Clipboard.GetText());
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		[Fact]
		public void AffectedNamesScrollIndependentlyAndCopyExactlyWithoutTranslatingThem()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var names = Enumerable.Range(1, 31).Select(i => $"feature/desktop/{i}").ToArray();
				names[0] = "Delete";
				names[1] = "tabs_&_spaces/路径 with spaces.cs";
				names[2] = "a\nb";
				string warning = E2eMainWindowHarness.Tr("You can't undo this action");
				var dialog = new MessageBoxWindow("Delete Branches", warning, "Delete", width: 460)
					.WithTargets(names).AsDestructive();
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					var targets = UiClick.Find<ScrollViewer>(dialog, "MessageTargetsScrollViewer");
					var body = UiClick.Find<ScrollViewer>(dialog, "MessageScrollViewer");
					var text = Assert.IsType<SelectableTextBlock>(targets.Content);
					Assert.Equal(warning, Assert.IsType<SelectableTextBlock>(body.Content).Text);
					Assert.StartsWith("Delete" + Environment.NewLine + names[1] + Environment.NewLine + "a\\nb", text.Text);
					Assert.EndsWith(names[^1], text.Text);
					var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
					var bodyPosition = body.TranslatePoint(default, dialog).Value;
					var submitPosition = footer.SubmitButton.TranslatePoint(default, dialog).Value;
					Assert.True(bodyPosition.Y + body.Bounds.Height <= targets.TranslatePoint(default, dialog).Value.Y);
					Assert.True(targets.TranslatePoint(default, dialog).Value.Y + targets.Bounds.Height < submitPosition.Y);
					targets.Offset = new Vector(0, targets.Extent.Height);
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					Assert.True(targets.Offset.Y > 0);
					Assert.True(text.TranslatePoint(new Point(0, text.Bounds.Height), targets).Value.Y <= targets.Bounds.Height + 1);
					Assert.Equal(bodyPosition, body.TranslatePoint(default, dialog).Value);
					Assert.Equal(submitPosition, footer.SubmitButton.TranslatePoint(default, dialog).Value);
					UiClick.Click(dialog.CopyDetailsButton);
					Assert.Equal(string.Join(Environment.NewLine, names), ServiceLocator.Clipboard.GetText());
					Assert.True(dialog.IsVisible);
					UiClick.Click(footer.CancelButton);
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		[Fact]
		public void ErrorCopyUsesTheDisplayedTextAndKeepsTheWindowOpen()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				const string output = "error: unable to merge\n    src/Workspace.cs\nAborting";
				var dialog = new ErrorWindow(output);
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.MessageTextBox.IsReadOnly);
					Assert.Equal(output, dialog.MessageTextBox.Text);
					Assert.True(dialog.MessageTextBox.Bounds.Height >= 48);
					Assert.Equal(E2eMainWindowHarness.Tr("Copy"), UiClick.ContentText(dialog.CopyErrorButton));
					UiClick.Click(dialog.CopyErrorButton);
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(output, ServiceLocator.Clipboard.GetText());
					Assert.Equal(E2eMainWindowHarness.Tr("Copied"), UiClick.ContentText(dialog.CopyErrorButton));
					Assert.True(dialog.IsVisible);
					Assert.False(dialog.FirstButton.IsVisible);
				}
				finally
				{
					dialog.Close();
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
				}
			});
		}

		[Fact]
		public void SharedCommandDoesNotOptInToTrustAndLongTitlesRemainReachable()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new RunSharedCustomCommandConfirmationWindow(string.Concat(Enumerable.Repeat("workspace/", 80)));
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					var title = UiClick.Find<ScrollViewer>(dialog, "MessageTitleScrollViewer");
					Assert.True(title.Extent.Height > title.Viewport.Height);
					Assert.False(dialog.TrustThisRepository);
					Assert.True(dialog.TrustThisRepositoryCheckBox.IsVisible);
					Assert.True(UiClick.Find<ForkPlusDialogFooter>(dialog).SubmitButton.IsEnabled);
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void GitMmGuidanceKeepsTheWorkspaceDefaultAndRespectsSingleRepositoryChoice()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var pull = new MmSubrepoPullGuidanceWindow("/projects/atlas");
				var push = new MmSubrepoPushGuidanceWindow("/projects/atlas");
				try
				{
					pull.Show();
					push.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(pull.UseMmSync);
					Assert.True(push.UseMmUpload);
					pull.SinglePullRadioButton.IsChecked = true;
					push.SinglePushRadioButton.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					Assert.False(pull.UseMmSync);
					Assert.False(push.UseMmUpload);
				}
				finally
				{
					push.Close();
					pull.Close();
				}
			});
		}

		[Fact]
		public void DestructiveConfirmationsPreserveTheirCommandPreview()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new DeleteSubmoduleWindow(null, new Submodule("lib/shared code", true));
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var preview = UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock");
					Assert.Contains("git submodule deinit", preview.Text);
					Assert.Contains("\"lib/shared code\"", preview.Text);
					Assert.True(UiClick.Find<Button>(dialog, "CommandPreviewCopyButton").IsVisible);
					UiClick.Click(UiClick.Find<ForkPlusDialogFooter>(dialog).CancelButton);
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}
	}
}
