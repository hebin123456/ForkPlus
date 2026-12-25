using System;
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
			ApplyLocalization();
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
