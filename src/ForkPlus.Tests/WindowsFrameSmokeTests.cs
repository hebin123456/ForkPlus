using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.UI;
using Xunit;
using Xunit.Abstractions;

namespace ForkPlus.Tests
{
	// Run separately from the ordinary headless test host. Use the actual Win32
	// frame and ForkPlus template without starting IPC, restoring tabs or reading a repo.
	public class WindowsFrameSmokeTests
	{
		private readonly ITestOutputHelper _output;
		public WindowsFrameSmokeTests(ITestOutputHelper output) => _output = output;

		[DllImport("user32.dll")]
		private static extern int GetWindowLongW(IntPtr window, int index);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool IsZoomed(IntPtr window);

		private sealed class WindowsDesktopFactAttribute : FactAttribute
		{
			public WindowsDesktopFactAttribute()
			{
				if (!HeadlessAppBootstrap.UseWindowsDesktop) Skip = "Requires the dedicated Win32 desktop test host";
			}
		}

		[WindowsDesktopFact]
		public async Task NativeFrame_ReservesWorkAreaWithOnlyOneCaption()
		{
			HeadlessAppBootstrap.EnsureStarted();
			await Dispatcher.UIThread.InvokeAsync(VerifyFrameAsync).WaitAsync(TimeSpan.FromSeconds(30));
		}

		private async Task VerifyFrameAsync()
		{
			var surface = new Border();
			var window = new CustomWindow
			{
				Width = 640, Height = 420, Content = surface, CanResize = true,
				Title = "ForkPlus", WindowStartupLocation = WindowStartupLocation.CenterScreen
			};
			window.EnableNativeWindowFrame();
			try
			{
				window.Show();
				var platform = window.TryGetPlatformHandle();
				Assert.Equal("HWND", platform?.HandleDescriptor);
				var handle = platform.Handle;
				Assert.NotEqual(IntPtr.Zero, handle);
				const int GwlStyle = -16, WsCaption = 0x00C00000, WsThickFrame = 0x00040000, WsMaximizeBox = 0x00010000;
				const int required = WsCaption | WsThickFrame | WsMaximizeBox;
				int style = GetWindowLongW(handle, GwlStyle);
				Assert.True((style & required) == required, $"Missing desktop snap flags in 0x{style:x8}");
				foreach (var state in new[] { WindowState.Normal, WindowState.Maximized, WindowState.Normal })
				{
					window.WindowState = state;
					bool maximized = state == WindowState.Maximized;
					// Let Win32 deliver WM_SIZE, recalculate non-client bounds and arrange the template.
					for (int i = 0; i < 50; i++)
					{
						await Task.Delay(60);
						if (window.WindowState == state && IsZoomed(handle) == maximized && surface.Bounds.Height > 0) break;
					}
					Assert.Equal(state, window.WindowState);
					Assert.Equal(maximized, IsZoomed(handle));
					var host = window.GetVisualParent() ?? window;
					var buttons = host.GetVisualDescendants().OfType<Button>().ToArray();
					foreach (var name in new[] { "PART_MinimizeButton", "PART_MaximizeButton", "PART_RestoreButton", "PART_CloseButton" })
					{
						var button = Assert.Single(buttons, x => x.Name == name);
						Assert.Contains(window, button.GetVisualAncestors());
					}
					Assert.DoesNotContain(buttons, button => button.Name == "PART_FullScreenButton");
					var work = window.Screens.ScreenFromWindow(window).WorkingArea;
					var bottom = surface.PointToScreen(new Point(0, surface.Bounds.Height)).Y;
					int hidden = (int)Math.Ceiling(window.OffScreenMargin.Bottom * window.RenderScaling);
					_output.WriteLine($"{state} {window.RenderScaling}x, work={work}, content bottom={bottom}, hidden={hidden}");
					if (maximized)
					{
						// Extended frames can include the hidden border. The taskbar area
						// must never be counted as extra visible client space.
						Assert.InRange(bottom - hidden, work.Bottom - hidden - 2, work.Bottom + 2);
					}
				}
			}
			finally { window.Close(); }
		}
	}
}
