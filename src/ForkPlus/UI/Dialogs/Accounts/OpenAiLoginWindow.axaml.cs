using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Accounts;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Utils.Http;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs.Accounts
{
	public partial class OpenAiLoginWindow : ForkPlusDialogWindow
	{
		private readonly JobQueue _jobQueue = new JobQueue();

		private Job _login;
		protected override bool IsSubmitAllowed => _login == null && !string.IsNullOrWhiteSpace(TokenTextBox?.Text);

		public OpenAiLoginWindow()
		{
			base.ShowLogo = false;
			base.ShowHeader = false;
			InitializeComponent();
			base.SubmitButtonTitle = PreferencesLocalization.Current("Sign In");
			TokenTextBox.TextChanged += delegate
			{
				SetStatus(ForkPlusDialogStatus.None, "");
				UpdateSubmitButton();
			};
			Closed += (_, _) =>
			{
				_login?.Monitor.Cancel();
				_login = null;
			};
			UpdateSubmitButton();
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			const string server = "https://api.openai.com";
			var authentication = new PrivateAccessTokenAuthentication(server, "generic", TokenTextBox.Text.Trim());
			var service = new OpenAiService(new Connection(server, authentication));
			TokenTextBox.IsEnabled = false;
			string label = PreferencesLocalization.Current("Signing in...");
			SetStatus(ForkPlusDialogStatus.InProgress, label);
			_login = _jobQueue.Add(label, monitor =>
			{
				bool valid = false;
				try
				{
					var response = service.Test(monitor);
					valid = response.Succeeded && !string.IsNullOrWhiteSpace(response.Result?.Message);
				}
				catch (Exception ex)
				{
					Log.Warn("OpenAI login test failed: " + ex.GetType().Name);
				}
				Dispatcher.Post(() =>
				{
					if (_login?.Monitor != monitor || monitor.IsCanceled || !IsVisible) return;
					_login = null;
					TokenTextBox.IsEnabled = true;
					bool saved = false;
					try { saved = valid && authentication.Save(); }
					catch (Exception ex) { Log.Warn("Cannot save OpenAI credentials: " + ex.GetType().Name); }
					if (saved)
					{
						ForkPlusSettings.Default.OpenAiLoggedIn = true;
						CloseWithOk();
						return;
					}
					SetStatus(ForkPlusDialogStatus.Error, PreferencesLocalization.Current(valid
						? "Cannot save authentication"
						: "Connection failed. Check the address, API key and model."));
					UpdateSubmitButton();
				});
			}, JobFlags.Hidden, showMessageWhenDone: false);
			UpdateSubmitButton();
		}

		private void TokenConfigurationUrlButton_Click(object sender, RoutedEventArgs e)
		{
			new Uri("https://platform.openai.com/api-keys").OpenInBrowser();
		}

	}
}
