using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
			Check(ThemeType.Dark, () => new GitMmSyncWindow(Workspace), dialog =>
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
				UiClick.Find<CheckBox>(dialog, "ReadyCheckBox").IsChecked = true;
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
					Assert.Equal(64, logo.Bounds.Width);
					Assert.Equal(64, logo.Bounds.Height);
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
