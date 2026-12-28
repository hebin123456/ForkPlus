using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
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
				var window = new Window { Height = 115, Width = 650, Content = toolbar };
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
						foreach (var width in new[] { 650, 809, 810, 944, 1010, 1240, 1490, 1800 })
						{
							window.Width = width;
							Dispatcher.UIThread.RunJobs();
							window.UpdateLayout();
							var actions = toolbar.GetVisualDescendants().OfType<ContentControl>()
								.Where(btn => btn is ToolbarButton or ToolbarDropDownButton).ToList();
							Assert.Equal(14, actions.Count);
							foreach (var btn in actions)
							{
								var origin = btn.TranslatePoint(default, window)!.Value;
								if (!btn.IsEffectivelyVisible || btn.Bounds.Width < 28 || origin.X < 0 ||
									origin.X + btn.Bounds.Width > window.ClientSize.Width + 1)
									failures.Add($"{option.Code} at {width}: {btn.Name} {origin} {btn.Bounds.Size}");
								Assert.NotNull(ToolTip.GetTip(btn));
							}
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

		[Fact]
		public void Toolbar_UsesSharedGridAndUpdatesInkWithoutRecreatingButtons()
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
					var icons = toolbar.GetVisualDescendants().OfType<ContentControl>()
						.Where(button => button is ToolbarButton or ToolbarDropDownButton)
						.Select(button => button.Content).OfType<Path>().ToArray();
					Assert.Equal(14, icons.Length);
					Assert.Equal(14, icons.Select(icon => icon.Data).Distinct().Count());
					foreach (var icon in icons)
					{
						Assert.NotNull(icon.Data);
						Assert.NotNull(icon.Stroke);
						Assert.Equal(20, icon.Width);
						Assert.Equal(20, icon.Height);
						Assert.Equal(Stretch.None, icon.Stretch);
						Assert.False(icon.IsHitTestVisible);
					}

					foreach (var brush in new[] { Brushes.Navy, Brushes.White })
					{
						toolbar.Resources["ToolbarForeground"] = brush;
						Dispatcher.UIThread.RunJobs();
						Assert.All(icons, icon => Assert.Same(brush, icon.Stroke));
					}
				}
				finally
				{
					window.Close();
				}
			});
		}

		[Fact]
		public void GitAndGitMm_CommandsRenderDistinctGlyphsAtFractionalScale()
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
						var keys = new[] { "Fetch", "Pull", "Push", "MmStart", "MmSync", "MmUpload" };
						var masks = commands.Select((button, i) =>
						{
							var icon = Assert.IsType<Path>(button.Content);
							Assert.True(button.TryFindResource("Toolbar." + keys[i], out var expected));
							Assert.Same(expected, icon.Data);
							return RenderMask(icon);
						}).ToArray();
						Assert.Equal(commands.Length, masks.Distinct().Count());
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
		private static string RenderMask(Path icon)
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
