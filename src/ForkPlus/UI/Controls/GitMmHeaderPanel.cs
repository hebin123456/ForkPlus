using System;
using Avalonia;
using Avalonia.Controls;

namespace ForkPlus.UI.Controls
{
	// The three groups are commands, repository counts and workspace tools.
	// Measure their translated text instead of guessing a breakpoint from the window width.
	public sealed class GitMmHeaderPanel : Panel
	{
		private const double Gap = 12;
		private const double RowGap = 3;

		protected override Size MeasureOverride(Size availableSize)
		{
			foreach (var child in Children)
				child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
			return LayoutGroups(availableSize.Width, arrange: false);
		}

		protected override Size ArrangeOverride(Size finalSize)
		{
			LayoutGroups(finalSize.Width, arrange: true);
			return finalSize;
		}

		private Size LayoutGroups(double width, bool arrange)
		{
			if (Children.Count != 3) return default;
			var commands = Children[0].DesiredSize;
			var counts = Children[1].DesiredSize;
			var tools = Children[2].DesiredSize;
			double first = commands.Width + Gap + tools.Width;
			double all = first + Gap + counts.Width;
			bool splitTools = first > width;
			bool splitCounts = all > width;
			double top = splitTools ? commands.Height : Math.Max(commands.Height, tools.Height);
			if (!splitCounts) top = Math.Max(top, counts.Height);
			double toolsY = splitTools ? top + RowGap : (top - tools.Height) / 2;
			double bottom = splitTools ? toolsY + tools.Height : top;
			if (arrange)
			{
				Children[0].Arrange(new Rect(0, (top - commands.Height) / 2, commands.Width, commands.Height));
				Children[1].Arrange(splitCounts
					? new Rect(0, bottom + RowGap, width, counts.Height)
					: new Rect(commands.Width + Gap, (top - counts.Height) / 2, counts.Width, counts.Height));
				Children[2].Arrange(new Rect(splitTools ? 0 : width - tools.Width, toolsY, tools.Width, tools.Height));
			}
			return new Size(Math.Min(width, all), splitCounts ? bottom + RowGap + counts.Height : top);
		}
	}
}
