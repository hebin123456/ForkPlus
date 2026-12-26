using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace ForkPlus.UI.Controls
{
	// Paint only ambiguous spaces. The original text and the presenter's caret,
	// selection, clipboard and IME handling stay entirely under TextBox control.
	public sealed class CommitSpaceMarkers : Control
	{
		private TextPresenter _presenter;

		internal void Connect(TextPresenter presenter, ScrollViewer viewer)
		{
			_presenter = presenter;
			// The three controls belong to the same template instance.
			presenter.PropertyChanged += (_, e) =>
			{
				if (e.Property == TextPresenter.TextProperty || e.Property == TextPresenter.PreeditTextProperty
					|| e.Property == BoundsProperty || e.Property == TextElement.FontSizeProperty
					|| e.Property == TextElement.ForegroundProperty)
					InvalidateVisual();
			};
			viewer.ScrollChanged += (_, _) => InvalidateVisual();
		}

		internal static bool NeedsMarker(string text, int index) =>
			text[index] == ' ' && (index == 0 || index + 1 == text.Length ||
				char.IsWhiteSpace(text[index - 1]) || char.IsWhiteSpace(text[index + 1]));

		public override void Render(DrawingContext context)
		{
			var presenter = _presenter;
			if (presenter?.Text is not { Length: > 0 } text || !string.IsNullOrEmpty(presenter.PreeditText)
				|| presenter.PasswordChar != default || presenter.Foreground is not IBrush brush
				|| presenter.TranslatePoint(default, this) is not Point origin)
				return;

			double y = origin.Y;
			foreach (var line in presenter.TextLayout.TextLines)
			{
				if (y >= Bounds.Height) break;
				y += line.Height;
				if (y <= 0) continue;
				int end = Math.Min(text.Length, line.FirstTextSourceIndex + line.Length);
				for (int i = line.FirstTextSourceIndex; i < end; i++)
				{
					if (!NeedsMarker(text, i)) continue;
					double left = line.GetDistanceFromCharacterHit(new CharacterHit(i));
					double right = line.GetDistanceFromCharacterHit(new CharacterHit(i, 1));
					double x = origin.X + (left + right) / 2;
					double width = Math.Abs(right - left);
					if (x < 0 || x >= Bounds.Width || width < 1) continue;
					// CJK fallback spaces can be less than 3 DIPs wide.
					double radius = Math.Min(1, width / 4);
					context.DrawEllipse(brush, null, new Point(x, y - line.Height / 2), radius, radius);
				}
			}
		}
	}
}
