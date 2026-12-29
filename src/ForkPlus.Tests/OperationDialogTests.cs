using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class OperationDialogTests
	{
		private const string Workspace = "/projects/clients/ForkPlus";

		[Theory]
		[InlineData("git clone https://a:p%40ss@code.test/Org/R", "git clone https://***@code.test/Org/R")]
		[InlineData("git clone ssh://dev@code.test/org/r", "git clone ssh://***@code.test/org/r")]
		[InlineData("git clone git@code.test:org/r", "git clone git@code.test:org/r")]
		[InlineData("git clone https://host/r?access_token=opaque&branch=release&API_KEY=key#ref", "git clone https://host/r?access_token=***&branch=release&API_KEY=***#ref")]
		[InlineData("git -c 'http.extraHeader=Authorization: Bearer opaque' fetch", "git -c 'http.extraHeader=Authorization: Bearer ***' fetch")]
		[InlineData("git mm upload --token \"abc def\" --wip", "git mm upload --token *** --wip")]
		[InlineData("git mm upload --reviewer person@example.org", "git mm upload --reviewer person@example.org")]
		[InlineData("git switch feature/token-refresh", "git switch feature/token-refresh")]
		public void DisplayHidesCredentialsWithoutChangingOtherArguments(string raw, string safe)
		{
			Assert.Equal(safe, CommandPreviewRedaction.ForDisplay(raw));
			Assert.Equal(safe, CommandPreviewRedaction.ForDisplay(safe));
		}

		[Fact]
		public void GitFlowValidationWrapsBesideTheActionsAtMinimumWidth()
		{
			string repo = TestRepoFactory.CreateBasic();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					string previous = ForkPlusSettings.Default.UiLanguage;
					try
					{
						ForkPlusSettings.Default.UiLanguage = "de-DE";
						var dialog = new GitFlowInitWindow(control, control.GitModule);
						try
						{
							dialog.Width = dialog.MinWidth;
							dialog.Show();
							dialog.DevelopBranchTextBox.Text = dialog.MasterBranchTextBox.Text;
							Dispatcher.UIThread.RunJobs();
							var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
							var warning = footer.StatusMessageTextBlock;
							Assert.True(UiClick.WaitFor(() => warning.IsVisible && warning.Bounds.Height > 0));
							Assert.False(footer.SubmitButton.IsEnabled);
							Assert.True(warning.TextLayout.TextLines.Count > 1);
							Assert.DoesNotContain(warning.TextLayout.TextLines, line => line.HasCollapsed);
							Assert.True(warning.TextLayout.Height <= warning.Bounds.Height + 1);
							var messageEnd = warning.TranslatePoint(new Point(warning.Bounds.Width, 0), footer);
							var buttonStart = footer.SubmitButton.TranslatePoint(default, footer);
							Assert.True(messageEnd.Value.X <= buttonStart.Value.X);
							dialog.DevelopBranchTextBox.Text = "integration";
							Dispatcher.UIThread.RunJobs();
							Assert.False(warning.IsVisible);
							Assert.True(footer.SubmitButton.IsEnabled);
						}
						finally
						{
							dialog.Close();
						}
					}
					finally
					{
						ForkPlusSettings.Default.UiLanguage = previous;
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		[Fact]
		public void NetworkDialogsUseTheInvokingRepositoryEvenAfterAnotherTabBecomesActive()
		{
			string first = TestRepoFactory.CreateBasic();
			string second = TestRepoFactory.CreateBasic();
			try
			{
				TestRepoFactory.GitOutput(first, "remote add primary .");
				TestRepoFactory.GitOutput(second, "remote add secondary .");
				HeadlessAppBootstrap.Run(() =>
				{
					var source = E2eMainWindowHarness.OpenRepository(first, out var window);
					try
					{
						Assert.True(window.TabManager.OpenRepository(second));
						Assert.True(UiClick.WaitFor(() => MainWindow.ActiveRepositoryUserControl?.RepositoryData?.Remotes.Items
							.Any(r => r.Name == "secondary") == true));
						Assert.NotSame(source, MainWindow.ActiveRepositoryUserControl);
						var fetch = new FetchWindow(source, source.GitModule, null);
						var pull = new PullWindow(source, null);
						var lfs = new GitLfsPullWindow(source, source.GitModule);
						var stash = new SaveStashWindow(source, source.GitModule);
						var mismatched = new SaveStashWindow(MainWindow.ActiveRepositoryUserControl, source.GitModule);
						try
						{
							Assert.Equal("primary", Assert.IsType<Remote>(fetch.RemoteComboBox.SelectedItem).Name);
							Assert.Equal("primary", Assert.IsType<Remote>(pull.RemotesComboBox.SelectedItem).Name);
							Assert.Equal("primary", Assert.IsType<Remote>(lfs.RemotesComboBox.SelectedItem).Name);
							stash.Show();
							mismatched.Show();
							Dispatcher.UIThread.RunJobs();
							Assert.True(UiClick.Find<ForkPlusDialogFooter>(stash).SubmitButton.IsEnabled);
							Assert.False(UiClick.Find<ForkPlusDialogFooter>(mismatched).SubmitButton.IsEnabled);
							Assert.Equal("primary", Assert.IsType<Remote>(pull.RemotesComboBox.SelectedItem).Name);
						}
						finally
						{
							mismatched.Close();
							stash.Close();
							fetch.Close();
							pull.Close();
							lfs.Close();
						}
					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, second);
						E2eMainWindowHarness.CloseRepositoryTab(window, first);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(first);
				TestRepoFactory.Cleanup(second);
			}
		}

		[Fact]
		public void Upload_SafePreviewTooltipAndClipboardKeepOriginalInput()
		{
			Check(ThemeType.Light, () => new GitMmUploadWindow(Workspace, 23), dialog =>
			{
				Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), x => x.Text?.Contains("23") == true);
				var field = UiClick.Find<TextBox>(dialog, "TopicTextBox");
				const string raw = "https://user:secret@code.test/org?token=opaque";
				field.Text = raw;
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(raw, field.Text);
				var preview = UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock");
				Assert.Contains("https://***@code.test/org?token=***", preview.Text);
				Assert.DoesNotContain("secret", preview.Text);
				Assert.DoesNotContain("opaque", preview.Text);
				Assert.Equal(preview.Text, ToolTip.GetTip(preview));
				UiClick.Click(UiClick.Find<Button>(dialog, "CommandPreviewCopyButton"));
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(preview.Text, global::ForkPlus.Services.ServiceLocator.Clipboard.GetText());
				var copy = UiClick.Find<Button>(dialog, "CommandPreviewCopyButton");
				Assert.Contains(copy.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == E2eMainWindowHarness.Tr("Copied"));
				field.Text = "normal";
				Dispatcher.UIThread.RunJobs();
				Assert.DoesNotContain("***", preview.Text);
				Assert.Contains(copy.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == E2eMainWindowHarness.Tr("Copy"));
				Assert.Equal(preview.Text, ToolTip.GetTip(preview));
			});
		}

		[Fact]
		public void Start_ScopeIsAvailableWithoutExpanding()
		{
			Check(ThemeType.Light, () =>
			{
				var repo = new GitMmSubrepoItem(Workspace + "/desktop", Workspace, false);
				return new GitMmStartWindow(new[] { repo }, repo);
			}, dialog =>
			{
				var all = UiClick.Find<CheckBox>(dialog, "AllSubreposCheckBox");
				Assert.True(all.IsEffectivelyVisible);
				all.IsChecked = true;
				Assert.Contains("--all", Preview(dialog));
				all.IsChecked = false;
				Assert.True(UiClick.Find<Button>(dialog, "SubreposDropDownButton").IsVisible);
				Assert.Contains("desktop", Preview(dialog));
				Assert.DoesNotContain("--all", Preview(dialog));
				Expand(dialog);
				ScreenshotHelper.Snap(dialog, "start", "operation-dialogs");
			});
		}

		[Fact]
		public void Sync_ForceWarningSurvivesCollapse()
		{
			Check(ThemeType.Dark, () => new GitMmSyncWindow(Workspace, 17), dialog =>
			{
				var toggle = Expand(dialog);
				Assert.True(toggle.Bounds.Width >= dialog.Bounds.Width - 65, "Advanced options should span the form");
				var jobs = UiClick.Find<ComboBox>(dialog, "CheckoutJobsComboBox");
				var fetch = UiClick.Find<ComboBox>(dialog, "FetchJobsComboBox");
				Assert.InRange(Math.Abs(jobs.Bounds.Width - fetch.Bounds.Width), 0, 1);
				var checkout = UiClick.Find<CheckBox>(dialog, "ForceCheckoutCheckBox");
				checkout.IsChecked = true;
				Assert.Contains("--force-checkout", Preview(dialog));
				UiClick.Find<CheckBox>(dialog, "ForceSyncCheckBox").IsChecked = true;
				Assert.False(checkout.IsEnabled);
				Assert.DoesNotContain("--force-checkout", Preview(dialog));
				Assert.Contains("--force-sync", Preview(dialog));
				Dispatcher.UIThread.RunJobs();
				ScreenshotHelper.Snap(dialog, "sync", "operation-dialogs");
				toggle.IsChecked = false;
				Dispatcher.UIThread.RunJobs();
				Assert.True(UiClick.Find<Grid>(dialog, "ForceWarning").IsEffectivelyVisible);
				Assert.False(checkout.IsEffectivelyVisible);
				Assert.True(dialog.Classes.Contains("operationRisk"));
				UiClick.Find<CheckBox>(dialog, "ForceSyncCheckBox").IsChecked = false;
				checkout.IsChecked = false;
				Assert.False(dialog.Classes.Contains("operationRisk"));
			});
		}

		[Fact]
		public void Upload_NarrowFormKeepsOptionsInsideWindow()
		{
			Check(ThemeType.Light, () => new GitMmUploadWindow(Workspace), dialog =>
			{
				dialog.Width = dialog.MinWidth;
				Expand(dialog);
				var force = UiClick.Find<CheckBox>(dialog, "ForceUploadCheckBox");
				force.IsChecked = true;
				Assert.True(UiClick.Find<Grid>(dialog, "ForceWarning").IsVisible);
				force.IsChecked = false;
				Assert.False(UiClick.Find<Grid>(dialog, "ForceWarning").IsVisible);
				var ready = UiClick.Find<CheckBox>(dialog, "ReadyCheckBox");
				var wip = UiClick.Find<CheckBox>(dialog, "WipCheckBox");
				ready.IsChecked = true;
				wip.IsChecked = true;
				Assert.False(ready.IsChecked);
				Assert.DoesNotContain("--ready", Preview(dialog));
				Assert.Contains("--wip", Preview(dialog));
				ready.IsChecked = true;
				Assert.False(wip.IsChecked);
				Assert.Contains("--ready", Preview(dialog));
				Assert.DoesNotContain("--wip", Preview(dialog));
				Assert.NotNull(UiClick.Find<Expander>(dialog).Tag);
				UiClick.Find<TextBox>(dialog, "TopicTextBox").Text = "git-mm-dialogs";
				Dispatcher.UIThread.RunJobs();
				ScreenshotHelper.Snap(dialog, "upload", "operation-dialogs");
				foreach (var option in dialog.GetVisualDescendants().OfType<CheckBox>())
				{
					var start = option.TranslatePoint(new Point(), dialog);
					Assert.True(start.HasValue && start.Value.X + option.Bounds.Width <= dialog.Bounds.Width, option.Name);
				}
			});
		}

		[Fact]
		public void LongCommand_StaysScrollableAndCopiesInFull()
		{
			Check(ThemeType.Light, () => new GitMmUploadWindow(Workspace), dialog =>
			{
				dialog.Width = dialog.MinWidth;
				var reviewers = string.Join(";", Enumerable.Range(1, 100).Select(i => "reviewer" + i));
				UiClick.Find<TextBox>(dialog, "ReviewersTextBox").Text = reviewers;
				Dispatcher.UIThread.RunJobs();
				var preview = UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock");
				var viewer = preview.FindAncestorOfType<ScrollViewer>();
				Assert.True(viewer.Extent.Height > viewer.Viewport.Height);
				Assert.Contains("reviewer100", preview.Text);
				var copy = UiClick.Find<Button>(dialog, "CommandPreviewCopyButton");
				UiClick.Click(copy);
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(preview.Text, global::ForkPlus.Services.ServiceLocator.Clipboard.GetText());
				var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
				Assert.True(footer.TranslatePoint(new Point(0, footer.Bounds.Height), dialog)?.Y <= dialog.Bounds.Height);
			});
		}

		private static string Preview(Window dialog) => UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock").Text;

		private static ToggleButton Expand(Window dialog)
		{
			var expander = UiClick.Find<Expander>(dialog);
			var toggle = UiClick.Find<ToggleButton>(expander);
			Assert.InRange(expander.Bounds.Height - toggle.Bounds.Height, 0, 3);
			toggle.IsChecked = true;
			Dispatcher.UIThread.RunJobs();
			Assert.True(expander.IsExpanded);
			return toggle;
		}

		private static void Check(ThemeType theme, Func<Window> create, Action<Window> verify)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors, settings.UiLanguage);
				var switcher = new SwitchApplicationThemeCommand();
				Window dialog = null;
				try
				{
					switcher.Execute(theme);
					settings.UiLanguage = "zh-Hans";
					dialog = create();
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var logo = ((Grid)dialog.Content).Children.OfType<Image>().Single();
					Assert.NotNull(logo.Source);
					Assert.Equal(44, logo.Bounds.Width);
					Assert.Equal(44, logo.Bounds.Height);
					var surface = ((Grid)dialog.Content).Children.OfType<Border>().Single(x => x.Classes.Contains("operationSurface"));
					var form = ((Grid)dialog.Content).Children.Single(x => x.Classes.Contains("operationForm"));
					Assert.True(logo.Bounds.Bottom < surface.Bounds.Top);
					Assert.True(surface.Bounds.Contains(form.Bounds.TopLeft) && surface.Bounds.Contains(form.Bounds.BottomRight));
					Assert.True(form.Bounds.Width >= dialog.Bounds.Width - 65);
					verify(dialog);
				}
				finally
				{
					dialog?.Close();
					settings.UiLanguage = original.UiLanguage;
					switcher.Execute(original.Theme, original.FollowSystemTheme);
					settings.UseCustomColors = original.UseCustomColors;
				}
			});
		}
	}
}
