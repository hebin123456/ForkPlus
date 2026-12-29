using System;
using System.Linq;
using Avalonia.Headless;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class ToolbarGlyphTests
	{
		[Fact]
		public void CommandsStayReachableAtAllBreakpointsAndInEveryLanguage()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var language = ForkPlusSettings.Default.UiLanguage;
				var toolbar = new ToolbarUserControl();
				var window = new Window { Height = 155, Width = 650, Content = toolbar };
				var failures = new System.Collections.Generic.List<string>();
				try
				{
					window.Show();
					var langs = PreferencesLocalization.GetLanguages();
					Assert.True(langs.Length >= 8);
					foreach (var option in langs)
					{
						ForkPlusSettings.Default.UiLanguage = option.Code;
						toolbar.ApplyLocalization();
						foreach (var width in new[] { 324, 432, 564, 590, 650, 809, 828, 944, 1010, 1240, 1320, 1490, 1600, 1800 })
						{
							window.Width = width;
							Dispatcher.UIThread.RunJobs();
							window.UpdateLayout();
							var actions = toolbar.GetVisualDescendants().OfType<ContentControl>()
								.Where(btn => btn is ToolbarButton or ToolbarDropDownButton).ToList();
							Assert.Equal(14, actions.Count);
							var ai = toolbar.AiDevelopmentToolbarButton;
							Assert.Equal(toolbar.OpenInDropDownButton.Classes.Contains("compact"), ai.Classes.Contains("compact"));
							Assert.Equal(toolbar.OpenInConsoleToolbarButton.Classes.Contains("compact"), ai.Classes.Contains("compact"));
							Assert.Equal(ai.Title, ToolTip.GetTip(ai));
							Assert.Equal(ai.Title, Avalonia.Automation.AutomationProperties.GetName(ai));
							var network = new[] { toolbar.FetchToolbarButton, toolbar.PullToolbarButton, toolbar.PushToolbarButton };
							var history = new[] { toolbar.StashToolbarButton, toolbar.UndoToolbarButton, toolbar.RedoToolbarButton, toolbar.ReflogToolbarButton };
							foreach (var group in new[] { network, history })
							{
								foreach (var action in group)
								{
									var caption = UiClick.Find<TextBlock>(action, "Caption");
									Assert.Equal(!group[0].Classes.Contains("compact"), caption.IsVisible);
									Assert.Equal(11, caption.FontSize);
									Assert.Equal(FontWeight.Normal, caption.FontWeight);
									Assert.Equal(action.Title, Avalonia.Automation.AutomationProperties.GetName(action));
									if (width >= 1240) Assert.True(caption.IsVisible, $"{option.Code} {action.Title} at {width}");
								}
							}
							Assert.Contains("Ctrl+P", ToolTip.GetTip(toolbar.OpenQuicklyToolbarButton)?.ToString());
							Assert.Equal(PreferencesLocalization.Current("Reflog"), toolbar.ReflogToolbarButton.Title);
							foreach (var btn in actions)
							{
								var origin = btn.TranslatePoint(default, window)!.Value;
								if (!btn.IsEffectivelyVisible || btn.Bounds.Width < 28 || origin.X < 0 ||
									origin.X + btn.Bounds.Width > window.ClientSize.Width + 1 || origin.Y + btn.Bounds.Height > window.ClientSize.Height + 1)
									failures.Add($"{option.Code} at {width}: {btn.Name} {origin} {btn.Bounds.Size}");
								Assert.NotNull(ToolTip.GetTip(btn));
							}
							CheckActivityLayout(window, toolbar, option.Code, failures);
							if (toolbar.StatusUserControl.Bounds.Width < 150)
								failures.Add($"{option.Code} at {width}: status width {toolbar.StatusUserControl.Bounds.Width}");
						}
					}
					Assert.True(failures.Count == 0, string.Join("; ", failures));
				}
				finally
				{
					ForkPlusSettings.Default.UiLanguage = language;
					window.Close();
				}
			});
		}

		private static void CheckActivityLayout(Window window, ToolbarUserControl toolbar, string language,
			System.Collections.Generic.List<string> failures)
		{
			Rect Box(Control control) => new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);
			var activity = Box(toolbar.StatusUserControl);
			var name = $"{language} at {window.ClientSize.Width} × {window.RenderScaling}";
			if (Math.Abs(activity.Center.X - window.ClientSize.Width / 2) > 1)
				failures.Add($"{name}: activity center {activity.Center.X}");
			if (activity.Width >= 240 && Math.Abs(Box(toolbar.StatusUserControl.DetailDock).Center.X - activity.Center.X) > 1)
				failures.Add($"{name}: status details at {Box(toolbar.StatusUserControl.DetailDock).Center.X}, activity at {activity.Center.X}");
			foreach (var action in toolbar.GetVisualDescendants().OfType<Control>()
				.Where(x => x is ToolbarButton or ForkPlus.UI.Controls.DropDownButton))
			{
				if (action.IsEffectivelyVisible && activity.Intersects(Box(action)))
					failures.Add($"{name}: activity overlaps {action.Name}");
			}
		}

		[Fact]
		public void ActivityKeepsItsCenterAcrossDpiAndLayoutChanges()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var toolbar = new ToolbarUserControl();
				var window = new Window { Height = 115, Width = 1320, Content = toolbar };
				var failures = new System.Collections.Generic.List<string>();
				try
				{
					window.Show();
					toolbar.ApplyLocalization();
					foreach (var scale in new[] { 1.0, 1.25, 1.5, 2.0 })
					{
						window.SetRenderScaling(scale);
						foreach (var width in new[] { 1440, 1321, 1140, 912, 760, 1280, 1920 })
						{
							window.Width = width;
							Dispatcher.UIThread.RunJobs();
							window.UpdateLayout();
							CheckActivityLayout(window, toolbar, ForkPlusSettings.Default.UiLanguage, failures);
							if (width == 1321)
							{
								var status = toolbar.StatusUserControl;
								var start = status.DetailDock.TranslatePoint(default, window)!.Value;
								status.FilterButton.IsVisible = true;
								window.UpdateLayout();
								CheckActivityLayout(window, toolbar, ForkPlusSettings.Default.UiLanguage, failures);
								Assert.Equal(start, status.DetailDock.TranslatePoint(default, window)!.Value);
								status.FilterButton.IsVisible = false;
							}
						}
					}
					Assert.True(failures.Count == 0, string.Join("; ", failures));
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public void Toolbar_UsesTheOriginalThemeImagesAndUpdatesWithoutRecreatingButtons()
		{
			HeadlessAppBootstrap.EnsureStarted();
			HeadlessAppBootstrap.Run(() =>
			{
				var toolbar = new ToolbarUserControl();
				var window = new Window { Width = 1550, Height = 70, Content = toolbar };
				try
				{
					window.Show();
					Dispatcher.UIThread.RunJobs();
					var buttons = new ContentControl[]
					{
						toolbar.OpenQuicklyToolbarButton, toolbar.FetchToolbarButton, toolbar.PullToolbarButton,
						toolbar.PushToolbarButton, toolbar.StashToolbarButton, toolbar.UndoToolbarButton, toolbar.RedoToolbarButton,
						toolbar.ReflogToolbarButton, toolbar.BranchToolbarButton, toolbar.WorkspacesToolbarDropdownButton,
						toolbar.AppearanceToolbarDropdownButton, toolbar.OpenInConsoleToolbarButton, toolbar.AiDevelopmentToolbarButton,
						toolbar.OpenInDropDownButton
					};
					string[] keys = ["OpenQuickly", "Fetch", "Pull", "Push", "Stash", "Undo", "Redo",
						"RevisionList", "CreateBranch", "Workspace", "LayoutVertical", "Console", "Ai", "OpenIn"];
					for (var i = 0; i < buttons.Length; i++)
					{
						var icon = Assert.IsType<Image>(buttons[i].Content);
						var name = keys[i] + "Icon";
						Assert.True(buttons[i].TryFindResource(name, out var original));
						Assert.NotNull(icon.Source);
						Assert.Same(original, icon.Source);
						Assert.Equal(20, icon.Width);
						Assert.Equal(20, icon.Height);
						Assert.False(icon.IsHitTestVisible);
						using var replacement = new RenderTargetBitmap(new PixelSize(20, 20));
						toolbar.Resources[name] = replacement;
						Dispatcher.UIThread.RunJobs();
						Assert.Same(replacement, icon.Source);
						toolbar.Resources.Remove(name);
						Dispatcher.UIThread.RunJobs();
						Assert.Same(original, icon.Source);
					}
				}
				finally
				{
					window.Close();
				}
			});
		}

		[Fact]
		public void GitAndGitMm_UseTheSameOriginalPullAndPushArtworkAtFractionalScale()
		{
			string root = System.IO.Directory.CreateTempSubdirectory().FullName;
			try
			{
				HeadlessAppBootstrap.ExpectErrorDialogs(); // Git MM may not be installed on the test machine.
				HeadlessAppBootstrap.Run(() =>
				{
					var git = new ToolbarUserControl();
					var mm = new GitMmUserControl(root);
					var panel = new StackPanel { Children = { git, mm } };
					var window = new Window { Width = 1550, Height = 500, Content = panel };
					try
					{
						window.Show();
						Assert.True(UiClick.WaitFor(() => !mm.IsGitMmBusy));
						Dispatcher.UIThread.RunJobs();
						var commands = new[] { git.FetchToolbarButton, git.PullToolbarButton, git.PushToolbarButton,
							mm.StartButton, mm.SyncButton, mm.UploadButton };
						var keys = new[] { "Fetch", "Pull", "Push", "Branch", "Pull", "Push" };
						var masks = commands.Select((button, i) =>
						{
							var icon = Assert.IsType<Image>(button.Content);
							Assert.True(button.TryFindResource(keys[i] + "Icon", out var expected));
							Assert.Same(expected, icon.Source);
							return RenderMask(icon);
						}).ToArray();
						Assert.Equal(4, masks.Distinct().Count());
						Assert.Equal(masks[1], masks[4]);
						Assert.Equal(masks[2], masks[5]);
					}
					finally
					{
						window.Close();
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}

		// Compare alpha masks rather than platform-dependent golden screenshots.
		private static string RenderMask(Image icon)
		{
			using var bitmap = new RenderTargetBitmap(new PixelSize(25, 25), new Vector(120, 120));
			bitmap.Render(icon);
			using var copy = new WriteableBitmap(bitmap.PixelSize, bitmap.Dpi);
			using var pixels = copy.Lock();
			bitmap.CopyPixels(pixels);
			var mask = new char[25 * 25];
			for (int i = 0; i < mask.Length; i++)
			{
				int offset = i / 25 * pixels.RowBytes + i % 25 * 4 + 3;
				mask[i] = System.Runtime.InteropServices.Marshal.ReadByte(pixels.Address, offset) > 40 ? '#' : '.';
			}
			Assert.Contains('#', mask);
			return new string(mask);
		}
	}
}
