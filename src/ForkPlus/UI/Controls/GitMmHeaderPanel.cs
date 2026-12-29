using System;
using Avalonia;
using Avalonia.Controls;

namespace ForkPlus.UI.Controls
{
	// Keep commands, tabs, status filters and tools together while there is useful
	// space for the tab strip. At smaller widths the tabs get their own full row.
	public sealed class GitMmHeaderPanel : Panel
	{
		private const double Gap = 8;
		private const double RowGap = 2;

		protected override Size MeasureOverride(Size availableSize)
		{
			var constraint = new Size(availableSize.Width, double.PositiveInfinity);
			foreach (var child in Children)
			{
				if (child is not TabControl) child.Measure(constraint);
			}
			return LayoutGroups(availableSize.Width, arrange: false);
		}

		protected override Size ArrangeOverride(Size finalSize)
		{
			LayoutGroups(finalSize.Width, arrange: true);
			return finalSize;
		}

		private Size LayoutGroups(double width, bool arrange)
		{
			if (Children.Count != 4 || Children[1] is not TabControl tabs) return default;
			var commands = Children[0].DesiredSize;
			var counts = Children[2].DesiredSize;
			var tools = Children[3].DesiredSize;
			bool hasTabs = tabs.ItemCount > 0;
			// Reserve room for short names, but let long workspaces scroll. Measuring
			// the scroll viewer's extent here would make the arrows change the wrap point.
			double tabSpace = hasTabs ? Math.Clamp(tabs.ItemCount * 65.0, 220, 740) : 0;
			double fixedWidth = commands.Width + tools.Width + Gap + (counts.Width > 0 ? counts.Width + Gap : 0);
			bool splitTools = commands.Width + Gap + tools.Width > width;
			bool splitCounts = counts.Height > 0 && fixedWidth > width;
			bool splitTabs = hasTabs && fixedWidth + Gap + tabSpace > width;
			double inlineSpace = Math.Max(0, width - fixedWidth - Gap);
			double tabWidth = hasTabs ? (splitTabs ? width : inlineSpace) : 0;
			if (!arrange)
				tabs.Measure(new Size(tabWidth, double.PositiveInfinity));
			double tabHeight = hasTabs ? tabs.DesiredSize.Height : 0;
			double top = splitTools ? commands.Height : Math.Max(commands.Height, tools.Height);
			if (!splitCounts) top = Math.Max(top, counts.Height);
			if (!splitTabs) top = Math.Max(top, tabHeight);
			double toolsY = splitTools ? top + RowGap : (top - tools.Height) / 2;
			double nextY = splitTools ? toolsY + tools.Height : top;
			double countsY = splitCounts ? nextY + RowGap : (top - counts.Height) / 2;
			if (splitCounts) nextY = countsY + counts.Height;
			double tabsY = splitTabs ? nextY + RowGap : (top - tabHeight) / 2;
			if (arrange)
			{
				Children[0].Arrange(new Rect(0, (top - commands.Height) / 2, commands.Width, commands.Height));
				tabs.Arrange(new Rect(splitTabs ? 0 : commands.Width + Gap, tabsY, tabWidth, tabHeight));
				Children[2].Arrange(new Rect(splitCounts ? 0 : width - tools.Width - Gap - counts.Width,
					countsY, splitCounts ? width : counts.Width, counts.Height));
				Children[3].Arrange(new Rect(splitTools ? 0 : width - tools.Width, toolsY, tools.Width, tools.Height));
			}
			return new Size(Math.Min(width, fixedWidth + Gap + tabSpace), splitTabs ? tabsY + tabHeight : nextY);
		}
	}
}
