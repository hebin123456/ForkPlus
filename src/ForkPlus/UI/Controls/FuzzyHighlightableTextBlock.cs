using Avalonia;
using Avalonia.Controls;

namespace ForkPlus.UI.Controls
{
	internal class FuzzyHighlightableTextBlock : TextBlock
	{
		public static readonly StyledProperty<string> SourceTextProperty =
			AvaloniaProperty.Register<FuzzyHighlightableTextBlock, string>(nameof(SourceText));

		public static readonly StyledProperty<string> FuzzySearchStringProperty =
			AvaloniaProperty.Register<FuzzyHighlightableTextBlock, string>(nameof(FuzzySearchString));

		public string SourceText
		{
			get => GetValue(SourceTextProperty);
			set => SetValue(SourceTextProperty, value);
		}

		public string FuzzySearchString
		{
			get => GetValue(FuzzySearchStringProperty);
			set => SetValue(FuzzySearchStringProperty, value);
		}

		protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
		{
			base.OnPropertyChanged(change);
			if (change.Property != SourceTextProperty && change.Property != FuzzySearchStringProperty)
				return;

			// Text is cleared by Avalonia when styled runs are present. Keep the
			// binding on SourceText so recycling a search row never loses its text.
			Inlines.Clear();
			Text = SourceText ?? string.Empty;
			if (!string.IsNullOrEmpty(FuzzySearchString))
				this.ApplyFuzzyHighlighting(FuzzySearchString);
		}
	}
}
