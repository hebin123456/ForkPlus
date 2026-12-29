using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ForkPlus.UI
{
	// Only override rendered brushes. The palette remains editable/exportable as entered.
	internal static class ThemeContrast
	{
		private static double Channel(byte value)
		{
			double c = value / 255d;
			return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
		}

		private static double Luminance(Color color) =>
			0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);

		internal static double Ratio(Color a, Color b)
		{
			double x = Luminance(a), y = Luminance(b);
			return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
		}

		internal static Color Mix(Color from, Color to, double amount)
		{
			byte Blend(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
			return Color.FromRgb(Blend(from.R, to.R), Blend(from.G, to.G), Blend(from.B, to.B));
		}

		internal static Color Readable(Color requested, params Color[] surfaces)
		{
			bool Passes(Color color) => surfaces.All(bg => Ratio(color, bg) >= 4.5);
			if (Passes(requested)) return requested;
			Color target = surfaces.Min(bg => Ratio(Colors.White, bg)) > surfaces.Min(bg => Ratio(Colors.Black, bg))
				? Colors.White : Colors.Black;
			// Contradictory custom surfaces can make it impossible to satisfy both.
			if (!Passes(target))
				return Ratio(Colors.White, surfaces[0]) > Ratio(Colors.Black, surfaces[0]) ? Colors.White : Colors.Black;

			double low = 0, high = 1;
			for (int i = 0; i < 10; i++)
			{
				double mid = (low + high) / 2;
				if (Passes(Mix(requested, target, mid))) high = mid;
				else low = mid;
			}
			return Mix(requested, target, high);
		}

		// TextBox, ListBox, menu and dialog surfaces inherit the base skin.
		// A single foreground cannot meet contrast on white and near-black at
		// once. Pick the matching base before overlaying the user's own colors.
		internal static ThemeType SelectBase(ThemeType preferred)
		{
			var settings = Settings.ForkPlusSettings.Default;
			if (!settings.UseCustomColors || settings.CustomColors == null ||
				!settings.CustomColors.TryGetValue("BackgroundColor", out var hex) || string.IsNullOrEmpty(hex) ||
				!Color.TryParse(hex.StartsWith('#') ? hex : "#" + hex, out Color background) || background.A != 255)
				return preferred;

			bool dark = Ratio(Colors.White, background) > Ratio(Colors.Black, background);
			if (dark == preferred.IsDarkBase()) return preferred;
			string name = preferred.SkinName();
			string other = dark ? name.Replace("Light", "Dark") : name.Replace("Dark", "Light");
			return other != name && Enum.TryParse(other, out ThemeType paired)
				? paired : dark ? ThemeType.Dark : ThemeType.Light;
		}

		internal static void AddBrushes(ResourceDictionary overrides)
		{
			var app = Application.Current;
			Color? Read(string key) => app.TryGetResource(key, app.ActualThemeVariant, out var value) && value is Color c ? c : null;
			if (Read("BackgroundColor") is not Color background) return;
			Color Surface(string key) => Read(key) is Color c ? Mix(background, c, c.A / 255d) : background;
			void Add(string brush, string color, params Color[] surfaces)
			{
				if (Read(color) is not Color raw) return;
				Color text = Mix(surfaces[0], raw, raw.A / 255d);
				var safe = Readable(text, surfaces);
				if (safe != text || brush == "LinkTextBrush") overrides[brush] = new SolidColorBrush(safe);
			}

			// Include the worst-case photo (white on dark / black on light).
			// Only the workspace brushes are shared with these transparent surfaces.
			var settings = Settings.ForkPlusSettings.Default;
			Color workspace = settings.WorkspaceImageEnabled
				? Mix(background, Luminance(background) < 0.179 ? Colors.White : Colors.Black, settings.WorkspaceImageOpacity / 100d)
				: background;
			var common = new[] { background, workspace, Surface("PanelBackgroundColor"), Surface("SecondaryBackgroundColor"),
				Surface("Sidebar.Static.BackgroundColor"), Surface("ListBox.Static.BackgroundColor"), Surface("Window.Dialog.BackgroundColor") };
			// Use the palette's accent for compact navigation, selected rows and
			// primary actions. Keep badges legible even with a very light custom accent.
			Color accent = Surface("AccentColor");
			bool dark = Luminance(background) < 0.179;
			Color soft = Mix(background, accent, dark ? 0.23 : 0.105);
			Color ink = Surface("ForegroundColor");
			Color primary = Readable(accent, background, Surface("PanelBackgroundColor"));
			Color onPrimary = Ratio(Colors.White, primary) >= 4.5 ? Colors.White : Colors.Black;
			void Brush(string name, Color color) => overrides[name] = new SolidColorBrush(color);
			var rail = Surface("PanelBackgroundColor");
			Brush("WorkspaceCanvas", Surface("ClosableTabItem.Static.BackgroundColor"));
			Brush("RailBackground", rail);
			Brush("RailForeground", Readable(ink, rail));
			Brush("RailActive", Mix(rail, primary, dark ? 0.28 : 0.17));
			Brush("RailHover", Mix(rail, primary, dark ? 0.17 : 0.09));
			Brush("WorkspaceAccent", primary);
			Brush("WorkspaceOnAccent", onPrimary);
			Brush("WorkspaceTint", soft);
			Brush("WorkspaceTintText", Readable(accent, soft));
			Brush("WorkspaceSelectionText", Readable(ink, soft));
			Brush("WorkspaceHover", Mix(background, accent, dark ? 0.13 : 0.055));
			Brush("WorkspaceStroke", Mix(background, accent, dark ? 0.54 : 0.3));
			Brush("WorkspacePositive", Readable(dark ? Color.FromRgb(97, 215, 169) : Color.FromRgb(8, 126, 90), background));
			Color negative = dark ? Color.FromRgb(255, 142, 149) : Color.FromRgb(191, 53, 80);
			Color negativeTint = Mix(background, negative, dark ? 0.15 : 0.08);
			Brush("WorkspaceNegativeTint", negativeTint);
			Brush("WorkspaceNegative", Readable(negative, background, negativeTint));
			Add("ForegroundBrush", "ForegroundColor", common);
			Add("LabelBrush", "LabelColor", common);
			Add("SecondaryLabelBrush", "SecondaryLabelColor", common);
			Add("ForegroundBrush.Gray", "ForegroundColor.Gray", common);
			Add("ForegroundBrush.DimGray", "ForegroundColor.DimGray", common);
			Add("LinkTextBrush", "AccentColor", common);
			Add("Item.SelectedActive.Foreground", "ForegroundColor.Light", Surface("Item.SelectedActive.BackgroundColor"));
			Add("TreeViewItem.SelectedActive.Foreground", "ForegroundColor.Light", Surface("TreeViewItem.SelectedActive.BackgroundColor"));
			Add("ReferenceBrush", "ReferenceColor", common);
			Add("TabItem.Static.Foreground", "TabItem.Static.ForegroundColor", Surface("ClosableTabItem.Static.BackgroundColor"),
				Surface("ClosableTabItem.MouseOver.BackgroundColor"), Surface("TabItem.Static.BackgroundColor"));
			Add("TabItem.Selected.Foreground", "TabItem.Selected.ForegroundColor", Surface("ClosableTabItem.Selected.BackgroundColor"),
				Surface("TabItem.Selected.BackgroundColor"));
			Add("ToolbarForeground", "Toolbar.ForegroundColor", Surface("Toolbar.BackgroundColor"));
			Add("MainMenu.Static.Foreground", "MainMenu.Static.ForegroundColor", Surface("Window.TitleBar.BackgroundColor"));
			var menu = new[] { Surface("MenuItem.Static.BackgroundColor"), Surface("MenuItem.MouseOver.BackgroundColor") };
			Add("Menu.MenuItem.Static.Foreground", "ForegroundColor", menu);
			Add("Menu.MenuItem.Static.Gesture.Foreground", "ForegroundColor.Gray", menu);
			Add("Button.Foreground", "Button.ForegroundColor", Surface("Button.Static.BackgroundColor"), Surface("Button.MouseOver.BackgroundColor"));
			Add("LineNumberTextBrush", "LineNumber.ForegroundColor", Surface("CodeEditor.BackgroundColor"));
			Add("CodeEditorForeground", "CodeEditor.ForegroundColor", Surface("CodeEditor.BackgroundColor"));
		}
	}
}
