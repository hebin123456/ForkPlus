using System.ComponentModel;
using Avalonia.Media;
using ForkPlus.Settings;

namespace ForkPlus.UI
{
	public abstract class BranchViewModel : ReferenceViewModel
	{
		private static readonly PropertyChangedEventArgs BorderBrushChangedEventArgs;

		private static readonly PropertyChangedEventArgs BackgroundBrushChangedEventArgs;

		private static readonly SolidColorBrush[] _borderBrushesLight;

		private static readonly SolidColorBrush[] _borderBrushesDark;

		private static readonly SolidColorBrush[] _backgroundBrushesLight;

		private static readonly SolidColorBrush[] _backgroundBrushesDark;

		private SolidColorBrush _borderBrush;

		private SolidColorBrush _backgroundBrush;

		public SolidColorBrush BorderBrush
		{
			get
			{
				if (_borderBrush == null)
				{
					int num = ((base.ActiveGraphColumn >= 0) ? base.ActiveGraphColumn : 0);
					_borderBrush = (global::ForkPlus.App.DisplayTheme.IsDarkBase() ? (_borderBrush = _borderBrushesDark[num % _borderBrushesDark.Length]) : (_borderBrush = _borderBrushesLight[num % _borderBrushesLight.Length]));
				}
				return _borderBrush;
			}
			set
			{
				if (_borderBrush != value)
				{
					_borderBrush = value;
					RaisePropertyChanged(BorderBrushChangedEventArgs);
				}
			}
		}

		public SolidColorBrush BackgroundBrush
		{
			get
			{
				if (_backgroundBrush == null)
				{
					int num = ((base.ActiveGraphColumn >= 0) ? base.ActiveGraphColumn : 0);
					_backgroundBrush = (global::ForkPlus.App.DisplayTheme.IsDarkBase() ? (_backgroundBrush = _backgroundBrushesDark[num % _backgroundBrushesDark.Length]) : (_backgroundBrush = _backgroundBrushesLight[num % _backgroundBrushesLight.Length]));
				}
				return _backgroundBrush;
			}
			set
			{
				if (_backgroundBrush != value)
				{
					_backgroundBrush = value;
					RaisePropertyChanged(BackgroundBrushChangedEventArgs);
				}
			}
		}

		static BranchViewModel()
		{
			BorderBrushChangedEventArgs = new PropertyChangedEventArgs("BorderBrush");
			BackgroundBrushChangedEventArgs = new PropertyChangedEventArgs("BackgroundBrush");
			// References and graph lines share the same lane assignment.
			// Only the chip surfaces change for light and dark themes.
			_borderBrushesLight = Tints(Colors.White, 0.46);
			_borderBrushesDark = Tints(Color.FromRgb(23, 34, 52), 0.72);
			_backgroundBrushesLight = Tints(Colors.White, 0.11);
			_backgroundBrushesDark = Tints(Color.FromRgb(23, 34, 52), 0.28);
		}

		internal static readonly Color[] LaneColors =
		{
			Color.Parse("#3478E5"), Color.Parse("#0AAB85"), Color.Parse("#955BE0"),
			Color.Parse("#E58B21"), Color.Parse("#E45473"), Color.Parse("#1A9ACB"),
			Color.Parse("#CA62AE"), Color.Parse("#7E92B0"), Color.Parse("#608F36"),
			Color.Parse("#26ABA9"), Color.Parse("#666FE4"), Color.Parse("#C19122"), Color.Parse("#E47255")
		};

		private static SolidColorBrush[] Tints(Color surface, double amount)
			=> System.Array.ConvertAll(LaneColors, lane => new SolidColorBrush(ThemeContrast.Mix(surface, lane, amount)));

		public BranchViewModel(int graphColumn)
			: base(graphColumn)
		{
		}

		public void RefreshBrushes()
		{
			_borderBrush = null;
			_backgroundBrush = null;
		}
	}
}
