using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class ToolbarGlyphTests
	{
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
