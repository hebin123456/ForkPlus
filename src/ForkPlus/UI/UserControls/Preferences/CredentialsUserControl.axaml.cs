using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Automation;
using Avalonia.Interactivity;
using ForkPlus.Git;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;

namespace ForkPlus.UI.UserControls.Preferences
{
	/// <summary>
	/// 偏好设置 &gt; Credentials：凭据记忆（Layer D）管理页。
	///
	/// 记忆语义（与凭据弹窗一致，见 SavedCredentialStore 头注释；2026-09-14 起
	/// "记住密码"即静默复用，不再每次弹窗确认）：
	/// 第一档记账号为默认行为（不可关）；本页支持：
	/// - 提前录入：host + 账号 + 密码 + "不再弹出"开关，Add 一次写入（Upsert）；
	/// - 单条编辑：行内账号/密码框 + Save；
	/// - "不再弹出"开关（ToggleSwitch）：即时生效——开=静默（凭据缺失快速失败）；
	///   关=忘掉该 host 密码并恢复弹窗（修复（2026-09-14，"关掉开关仍静默"：
	///   静默语义并入"记住密码"后，仅清标记不再恢复弹窗，必须连密码一起忘掉））；
	/// - 单条 Remove：整条删除（下次询问从零开始）；
	/// - "Ask Again for All Hosts"：忘掉全部密码、恢复弹窗（账号记忆保留）。
	/// 凭据操作即时落盘（弹窗提交/认证 erase 联动都直接写 store），无需整页 Save。
	/// </summary>
	public partial class CredentialsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private ForkPlusDialogWindow _parentWindow;

		public CredentialsUserControl()
		{
			InitializeComponent();
		}

		public void Initialize(ForkPlusDialogWindow parentWindow)
		{
			_parentWindow = parentWindow;
			ApplyLocalization();
		}

		public void ApplyLocalization()
		{
			TitleTextBlock.Text = PreferencesLocalization.Current("Credentials");
			AddHeading.Text = PreferencesLocalization.Current("Add credential");
			SavedHeading.Text = PreferencesLocalization.Current("Saved credentials");
			EmptyMessage.Text = PreferencesLocalization.Current("No saved credentials yet.");
			DescriptionTextBlock.Text = PreferencesLocalization.Current("Saved HTTP(S) credentials. User names are remembered automatically; 'Remember password' is reused silently without prompting. Add credentials in advance here — turn off a switch to forget its password and be asked again.");
			AddHostTextBox.Placeholder = PreferencesLocalization.Current("Host (e.g. github.com)");
			AddUsernameTextBox.Placeholder = PreferencesLocalization.Current("User name");
			AddPasswordTextBox.Placeholder = PreferencesLocalization.Current("Password");
			AddButton.Content = PreferencesLocalization.Current("Add");
			AskAllAgainButton.Content = PreferencesLocalization.Current("Ask Again for All Hosts");
			LabelFields(AddHostTextBox, AddUsernameTextBox, AddPasswordTextBox, AddNeverAskToggle);
			LoadCredentials();
		}

		private static void LabelFields(PlaceholderTextBox host, PlaceholderTextBox username, PlaceholderTextBox password, ToggleSwitch toggle)
		{
			AutomationProperties.SetName(host, PreferencesLocalization.Current("Host"));
			AutomationProperties.SetName(username, PreferencesLocalization.Current("User name"));
			AutomationProperties.SetName(password, PreferencesLocalization.Current("Password"));
			toggle.OnContent = PreferencesLocalization.Current("Never ask");
			toggle.OffContent = PreferencesLocalization.Current("Ask");
			ToolTip.SetTip(toggle, PreferencesLocalization.Current("When enabled, this credential is used silently without prompting; turn it off to forget the password and be asked again."));
		}

		private void LoadCredentials()
		{
			CredentialsListPanel.Children.Clear();
			List<SavedCredentialStore.SavedCredential> all = SavedCredentialStore.Current.GetAll();
			SavedCount.Text = all.Count.ToString("N0");
			EmptyState.IsVisible = all.Count == 0;
			AskAllAgainButton.IsEnabled = all.Count > 0;
			foreach (SavedCredentialStore.SavedCredential entry in all)
				CredentialsListPanel.Children.Add(BuildCredentialRow(entry));
		}

		// Keep the host readable when the editor cannot fit three inputs side by side.
		private void Fields_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			var grid = (Grid)sender;
			bool narrow = e.NewSize.Width < 510;
			Control account = grid.Children[1];
			Grid.SetColumnSpan(grid.Children[0], narrow ? 2 : 1);
			Grid.SetColumnSpan(account, narrow ? 2 : 1);
			Grid.SetColumn(account, narrow ? 0 : 1);
			Grid.SetRow(account, narrow ? 1 : 0);
			account.Margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
		}

		private Control BuildCredentialRow(SavedCredentialStore.SavedCredential entry)
		{
			var host = new PlaceholderTextBox
			{
				Classes = { "host" },
				Text = entry.Host,
				Placeholder = PreferencesLocalization.Current("Host (e.g. github.com)")
			};
			ToolTip.SetTip(host, entry.Host);
			var username = new PlaceholderTextBox
			{
				Text = entry.Username ?? "",
				Placeholder = PreferencesLocalization.Current("User name"),
				Margin = new Thickness(0, 0, 4, 0)
			};
			var password = new PlaceholderTextBox
			{
				Classes = { "password" },
				Placeholder = entry.HasPassword ? "●●●●●●●●" : PreferencesLocalization.Current("Password"),
				PasswordChar = '●',
				Margin = new Thickness(4, 0, 0, 0)
			};
			var account = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions("*,*"),
				Margin = new Thickness(8, 0, 0, 0),
				Children = { username, password }
			};
			Grid.SetColumn(password, 1);
			Grid.SetColumn(account, 1);
			var fields = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions("1.4*,2*"),
				RowDefinitions = new RowDefinitions("Auto,Auto"),
				Children = { host, account }
			};
			fields.SizeChanged += Fields_SizeChanged;

			// The switch applies immediately. Set its initial state before subscribing.
			var neverAsk = new ToggleSwitch
			{
				IsChecked = entry.HasPassword || entry.NeverAskAgain,
				Tag = entry.Host,
				HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left
			};
			LabelFields(host, username, password, neverAsk);
			neverAsk.IsCheckedChanged += (_, _) => NeverAskToggleChanged(neverAsk, password);
			var context = new RowContext(entry.Host, host, username, password, neverAsk);
			var save = new Button { Content = PreferencesLocalization.Current("Save"), Tag = context };
			save.Click += SaveButton_Click;
			var remove = new Button { Content = PreferencesLocalization.Current("Remove"), Tag = context };
			remove.Click += RemoveButton_Click;
			var actions = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Spacing = 8,
				Children = { save, remove }
			};
			Grid.SetColumn(actions, 1);
			var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { neverAsk, actions } };
			return new Border
			{
				Classes = { "entry" },
				Child = new StackPanel { Spacing = 9, Children = { fields, footer } }
			};
		}

		/// <summary>行上下文：Save/Remove 处理器从控件 Tag 回捞行内编辑值。</summary>
		private class RowContext
		{
			public readonly string OriginalHost;

			public readonly PlaceholderTextBox HostBox;

			public readonly PlaceholderTextBox UsernameBox;

			public readonly PlaceholderTextBox PasswordBox;

			public readonly ToggleSwitch NeverAskToggle;

			public RowContext(string originalHost, PlaceholderTextBox hostBox, PlaceholderTextBox usernameBox, PlaceholderTextBox passwordBox, ToggleSwitch neverAskToggle)
			{
				OriginalHost = originalHost;
				HostBox = hostBox;
				UsernameBox = usernameBox;
				PasswordBox = passwordBox;
				NeverAskToggle = neverAskToggle;
			}
		}

		// ============================ 交互 ============================

		private bool SaveCredential(string originalHost, string input, string user, string password, bool neverAsk)
		{
			string host = input?.Trim();
			if (string.IsNullOrEmpty(host) || host.IndexOfAny(new[] { '/', '@', '?', '#', '\\' }) >= 0 ||
				!Uri.TryCreate("https://" + host, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host) ||
				host.EndsWith(':') || (originalHost == null && string.IsNullOrEmpty(user) && string.IsNullOrEmpty(password) && !neverAsk))
			{
				_parentWindow?.SetStatus(ForkPlusDialogStatus.Warning,
					PreferencesLocalization.Current("Enter a host, optionally with a port, and a user name or password."));
				return false;
			}
			if (!SavedCredentialStore.Current.TrySaveEdit(originalHost, host, user, password, neverAsk))
			{
				_parentWindow?.SetStatus(ForkPlusDialogStatus.Warning,
					PreferencesLocalization.Current("Check for an existing host. Re-enter the password when changing hosts."));
				return false;
			}
			_parentWindow?.SetStatus(ForkPlusDialogStatus.None, "");
			LoadCredentials();
			return true;
		}

		private void AddButton_Click(object sender, RoutedEventArgs e)
		{
			if (!SaveCredential(null, AddHostTextBox.Text, AddUsernameTextBox.Text, AddPasswordTextBox.Text,
				AddNeverAskToggle.IsChecked.GetValueOrDefault()))
				return;
			AddHostTextBox.Text = "";
			AddUsernameTextBox.Text = "";
			AddPasswordTextBox.Text = "";
			AddNeverAskToggle.IsChecked = false;
		}

		private void NeverAskToggleChanged(ToggleSwitch toggle, PlaceholderTextBox password)
		{
			string host = (string)toggle.Tag;
			if (toggle.IsChecked == true)
			{
				SavedCredentialStore.Current.SetNeverAsk(host, true);
				return;
			}
			password.Text = "";
			password.Placeholder = PreferencesLocalization.Current("Password");
			SavedCredentialStore.Current.ForgetPassword(host, askAgain: true);
			if (SavedCredentialStore.Current.FindEntry(host) == null)
				LoadCredentials();
		}

		private void SaveButton_Click(object sender, RoutedEventArgs e)
		{
			if (sender is Button { Tag: RowContext row })
				SaveCredential(row.OriginalHost, row.HostBox.Text, row.UsernameBox.Text, row.PasswordBox.Text,
					row.NeverAskToggle.IsChecked.GetValueOrDefault());
		}

		private void RemoveButton_Click(object sender, RoutedEventArgs e)
		{
			if (sender is Button { Tag: RowContext row })
			{
				SavedCredentialStore.Current.Remove(row.OriginalHost);
				LoadCredentials();
			}
		}

		private void AskAllAgainButton_Click(object sender, RoutedEventArgs e)
		{
			// 修复（2026-09-14，"全局重开仍静默"）：忘掉全部密码（+清标记），保留账号
			// 记忆——仅清标记（ClearAllNeverAsk）在静默语义并入"记住密码"后不再恢复弹窗
			SavedCredentialStore.Current.ForgetAllPasswords();
			LoadCredentials();
		}
	}
}
