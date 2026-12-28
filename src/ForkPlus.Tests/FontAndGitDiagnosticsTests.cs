using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;
using System.Linq;
using GraphCellView = ForkPlus.UI.Controls.GraphCellView;
using ForkPlus.UI.UserControls;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.UserControls.Preferences;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class FontAndGitDiagnosticsTests
	{
		[Fact]
		public void FontSettings_DefaultClampAndRoundTrip()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var settings = ForkPlusSettings.Decode(new JObject());
				Assert.Equal((12, 13, 12), (settings.MenuFontSize, settings.SidebarFontSize, settings.RevisionListFontSize));
				settings.MenuFontSize = 2;
				settings.SidebarFontSize = 16;
				settings.RevisionListFontSize = 100;
				var copy = ForkPlusSettings.Decode(ForkPlusSettings.Encode(settings));
				Assert.Equal((11, 16, 18), (copy.MenuFontSize, copy.SidebarFontSize, copy.RevisionListFontSize));
			});
		}

		[Fact]
		public void ChangingFontControls_UpdatesResourcesWithoutChangingEditorOrZoom()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.MenuFontSize, settings.SidebarFontSize, settings.RevisionListFontSize);
				var editor = (settings.CodeEditorFontSize, settings.LayoutScaling);
				try
				{
					var page = new AppearancePreferencesUserControl();
					page.MenuSizeBox.SelectedItem = 15;
					page.SidebarSizeBox.SelectedItem = 16;
					page.RevisionSizeBox.SelectedItem = 18;
					Dispatcher.UIThread.RunJobs();
					var resources = Application.Current.Resources;
					Assert.Equal(15.0, resources["InterfaceMenuFontSize"]);
					Assert.Equal(16.0, resources["InterfaceSidebarFontSize"]);
					Assert.Equal(18.0, resources["InterfaceRevisionFontSize"]);
					Assert.Equal(40.0, resources["SingleRevisionHeight"]);
					Assert.Equal(72.0, resources["DoubleRevisionHeight"]);
					Assert.Equal(editor, (settings.CodeEditorFontSize, settings.LayoutScaling));
				}
				finally
				{
					(settings.MenuFontSize, settings.SidebarFontSize, settings.RevisionListFontSize) = original;
					Application.Current.RefreshInterfaceFonts();
				}
			});
		}

		[Fact]
		public void MenuAndGraphTemplates_ResizeWhileVisible()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.MenuFontSize, settings.RevisionListFontSize);
				var window = new Window { Width = 900, Height = 250 };
				try
				{
					var list = new RevisionListViewUserControl();
					var menu = new Menu();
					var entry = new MenuItem { Header = "File" };
					menu.Items.Add(entry);
					var single = ((IDataTemplate)list.Resources["SingleRowRevisionTemplate"]).Build(null);
					var dual = ((IDataTemplate)list.Resources["DoubleRowRevisionTemplate"]).Build(null);
					window.Content = new StackPanel { Children = { menu, single, dual } };
					window.Show();
					foreach (int size in new[] { 12, 18, 11 })
					{
						settings.MenuFontSize = settings.RevisionListFontSize = size;
						Application.Current.RefreshInterfaceFonts();
						Dispatcher.UIThread.RunJobs();
						window.UpdateLayout();
						Assert.Equal(size, entry.FontSize);
						foreach (var row in new[] { single, dual })
						{
							var graph = row.GetVisualDescendants().OfType<GraphCellView>().Single();
							Assert.Equal(row.Height, graph.CellHeight);
							Assert.Equal(row.Height, graph.Bounds.Height);
						}
					}
				}
				finally
				{
					window.Close();
					(settings.MenuFontSize, settings.RevisionListFontSize) = original;
					Application.Current.RefreshInterfaceFonts();
				}
			});
		}

		[Fact]
		public void GitPreferences_ReportUsesActiveGitAndClearsOnDetach()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var page = new GitUserControl();
				var window = new Window { Content = page };
				try
				{
					window.Show();
					Assert.False(page.GitReport.IsVisible);
					page.CheckGitButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
					Assert.True(page.GitReport.IsVisible);
					var timer = System.Diagnostics.Stopwatch.StartNew();
					while (!page.CheckGitButton.IsEnabled && timer.Elapsed < TimeSpan.FromSeconds(20))
					{
						Dispatcher.UIThread.RunJobs();
						Thread.Sleep(10);
					}
					Assert.True(page.CopyReportButton.IsVisible, page.GitReport.Text);
					Assert.Contains(App.GitPath, page.GitReport.Text);
					Assert.Contains("Git LFS", page.GitReport.Text);
					Assert.Contains("git-mm", page.GitReport.Text);
					Assert.Contains("git-ai", page.GitReport.Text);
					window.Content = null;
					window.UpdateLayout();
					Assert.False(page.GitReport.IsVisible);
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public async Task Probe_HandlesMissingAndRealGitAndRejectsGitAiProxy()
		{
			var timeout = TimeSpan.FromSeconds(10);
			Assert.Null(await GitEnvironmentDiagnostics.ProbeAsync(null, false, null, timeout, default));
			Assert.Null(await GitEnvironmentDiagnostics.ProbeAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()), false, null, timeout, default));
			Assert.Matches(@"^\d+\.\d+", await GitEnvironmentDiagnostics.ProbeAsync("git", false, null, timeout, default));
			Assert.Null(await GitEnvironmentDiagnostics.ProbeAsync("git", false, null, timeout, default, gitAi: true));
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
				GitEnvironmentDiagnostics.ProbeAsync("git", false, null, timeout, new CancellationToken(true)));
		}

		[Fact]
		public async Task Probe_DrainsBothStreamsAndTimesOutStalledTools()
		{
			if (OperatingSystem.IsWindows())
				return;
			string script = Path.Combine(Path.GetTempPath(), "test tool-" + Guid.NewGuid());
			try
			{
				File.WriteAllText(script, "#!/bin/sh\necho 'git-mm 3.0.1 private-data'\nhead -c 100000 /dev/zero >&2\n");
				File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
				Assert.Equal("3.0.1", await GitEnvironmentDiagnostics.ProbeAsync(script, false, null, TimeSpan.FromSeconds(5), default));
				File.WriteAllText(script, "#!/bin/sh\nexec sleep 15\n");
				Assert.Equal("", await GitEnvironmentDiagnostics.ProbeAsync(script, false, null, TimeSpan.FromMilliseconds(250), default));
			}
			finally { File.Delete(script); }
		}

		[Fact]
		public void InvalidComponentVersion_DoesNotThrow()
		{
			const string bad = "9999999999999999999.2.3";
			Assert.Null(GitMmVersionChecker.ParseVersion(bad));
			Assert.Null(GitAiVersionChecker.ParseVersion(bad));
		}
	}
}
