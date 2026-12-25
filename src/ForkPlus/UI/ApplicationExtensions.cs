using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI
{
	public static class ApplicationExtensions
	{
		[DebuggerStepThrough]
		public static TabManager TabManager(this Application application)
		{
			return (WpfApp.MainWindow as MainWindow)?.TabManager;
		}

		[DebuggerStepThrough]
		public static RepositoryUserControl ActiveRepositoryUserControl(this Application application)
		{
			return (WpfApp.MainWindow as MainWindow)?.TabManager.ActiveRepositoryUserControl;
		}

		public static void RefreshInterfaceFonts(this Application application)
		{
			var settings = ForkPlusSettings.Default;
			var resources = application.Resources;
			resources["InterfaceMenuFontSize"] = (double)settings.MenuFontSize;
			resources["InterfaceSidebarFontSize"] = (double)settings.SidebarFontSize;
			resources["SidebarRowHeight"] = System.Math.Max(22.0, settings.SidebarFontSize * 1.6);
			resources["InterfaceRevisionFontSize"] = (double)settings.RevisionListFontSize;
			resources["RevisionTitleFontSize"] = settings.RevisionListFontSize + 1.5;
			// The graph and its containing row must always have the same height.
			int extra = System.Math.Max(0, settings.RevisionListFontSize - 12);
			resources["SingleRevisionHeight"] = 23.0 + 2 * extra;
			resources["DoubleRevisionHeight"] = 42.0 + 4 * extra;
		}

		public static void RefreshLayoutScaling(this Application application)
		{
			double num = (double)ForkPlusSettings.Default.LayoutScaling * 0.01;
			application.Resources["LayoutScaleTransform"] = new ScaleTransform(num, num);
		}
	}
}
