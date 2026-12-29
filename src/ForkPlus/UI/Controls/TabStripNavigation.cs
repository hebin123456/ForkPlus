using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Controls
{
	// The main strip and Git MM use the same horizontal navigation. All handlers
	// belong to the current template so switching layouts leaves no old bindings.
	internal static class TabStripNavigation
	{
		private static void Label(Button button, string key)
		{
			string label = PreferencesLocalization.Current(key);
			ToolTip.SetTip(button, label);
			AutomationProperties.SetName(button, label);
		}

		internal static void LabelFoldButton(Button button, bool collapsed)
			=> Label(button, collapsed ? "Expand tab bar" : "Collapse tab bar");

		internal static void ApplyLocalization(TemplatedControl tabs)
		{
			// Only visit this template, never a nested repository or its contents.
			foreach (var child in tabs.GetTemplateChildren())
			{
				if (child is not Button button) continue;
				if (button.Name == "PART_ScrollLeft") Label(button, "Scroll tabs left");
				if (button.Name == "PART_ScrollRight") Label(button, "Scroll tabs right");
				if (button.Name == "PART_TabStripToggle") LabelFoldButton(button, tabs.Classes.Contains("tabbar-collapsed"));
			}
		}

		internal static void Attach(TemplateAppliedEventArgs template, Action revealSelection)
		{
			var names = template.NameScope;
			if (names.Find("PART_TabScroll") is not ScrollViewer scroll ||
				names.Find("PART_TabNavigation") is not StackPanel navigation ||
				names.Find("PART_ScrollLeft") is not Button left ||
				names.Find("PART_ScrollRight") is not Button right)
				return;

			Label(left, "Scroll tabs left");
			Label(right, "Scroll tabs right");

			void Move(double delta) => scroll.Offset = new Vector(scroll.Offset.X + delta, 0);
			left.Click += (_, _) => Move(-Math.Max(134, scroll.Viewport.Width * 0.75));
			right.Click += (_, _) => Move(Math.Max(134, scroll.Viewport.Width * 0.75));
			scroll.ScrollChanged += (_, _) =>
			{
				double remaining = scroll.Extent.Width - scroll.Viewport.Width;
				// When the arrows are visible they take up part of the viewport.
				navigation.IsVisible = remaining > (navigation.IsVisible ? navigation.Bounds.Width : 0) + 0.5;
				left.IsEnabled = scroll.Offset.X > 0.5;
				right.IsEnabled = remaining - scroll.Offset.X > 0.5;
			};
			scroll.AddHandler(InputElement.PointerWheelChangedEvent, (_, args) =>
			{
				if (args.Delta.X != 0 || args.KeyModifiers != 0 || !navigation.IsVisible) return;
				Move(-args.Delta.Y * 100);
				args.Handled = true;
			}, RoutingStrategies.Tunnel);
			scroll.SizeChanged += (_, _) => revealSelection();
		}
	}
}
