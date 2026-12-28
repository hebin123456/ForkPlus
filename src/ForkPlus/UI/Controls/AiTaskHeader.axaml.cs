using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Controls
{
	public partial class AiTaskHeader : UserControl
	{
		private bool _canRetry;

		public AiTaskHeader()
		{
			InitializeComponent();
			SizeChanged += HeaderSizeChanged;
			ApplyLocalization();
		}

		private void HeaderSizeChanged(object sender, SizeChangedEventArgs e)
		{
			bool compact = e.NewSize.Width < 810;
			if ((Grid.GetRow(Actions) == 1) == compact) return;
			Grid.SetRow(Actions, compact ? 1 : 0);
			Grid.SetColumn(Actions, compact ? 0 : 1);
			Grid.SetColumnSpan(Actions, compact ? 2 : 1);
			Actions.Margin = compact ? new Thickness(0, 8, 0, 0) : default;
			ModelComboBox.MaxWidth = compact ? double.PositiveInfinity : 284;
		}

		internal void Configure(EventHandler<RoutedEventArgs> stop, EventHandler<RoutedEventArgs> retry = null)
		{
			StopButton.Click += stop;
			_canRetry = retry != null;
			if (_canRetry)
			{
				RetryButton.Click += retry;
			}
			SetBusy(false);
		}

		internal void ApplyLocalization()
		{
			RetryButton.Content = PreferencesLocalization.Current("Retry");
			StopButton.Content = PreferencesLocalization.Current("Stop");
			CopyButton.Content = PreferencesLocalization.Current("Copy");
			AutomationProperties.SetName(ModelComboBox, PreferencesLocalization.Current("Select AI model"));
			ToolTip.SetTip(ModelComboBox, PreferencesLocalization.Current("Select AI model"));
			ToolTip.SetTip(CopyButton, PreferencesLocalization.Current("Copy result to clipboard"));
			ToolTip.SetTip(StopButton, PreferencesLocalization.Current("Stop the current AI task and abort its request"));
		}

		internal void SetBusy(bool busy, bool canStop = true)
		{
			ModelComboBox.IsEnabled = !busy;
			StatusProgressBar.IsVisible = busy;
			StopButton.IsVisible = busy && canStop;
			RetryButton.IsEnabled = !busy && _canRetry;
			RetryButton.IsVisible = _canRetry && !StopButton.IsVisible;
		}
	}
}
