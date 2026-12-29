using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls.RepositorySettings
{
	public partial class GeneralUserControl : UserControl
	{
		public class LocalBranchItem : INotifyPropertyChanged
		{
			public LocalBranch LocalBranch { get; }

			public LocalBranchItemType ItemType { get; }

			public string Title { get; }

			public event PropertyChangedEventHandler PropertyChanged;

			public static LocalBranchItem CreateLocalBranchItem(LocalBranch localBranch)
			{
				return new LocalBranchItem(localBranch.Name, LocalBranchItemType.Branch, localBranch);
			}

			public static LocalBranchItem CreateDefaultItem(string title)
			{
				return new LocalBranchItem(title, LocalBranchItemType.Default);
			}

			public static LocalBranchItem CreateSeparator()
			{
				return new LocalBranchItem("", LocalBranchItemType.Separator);
			}

			private LocalBranchItem(string title, LocalBranchItemType type, [Null] LocalBranch localBranch = null)
			{
				Title = title;
				ItemType = type;
				LocalBranch = localBranch;
			}
		}

		public enum LocalBranchItemType
		{
			Default,
			Separator,
			Branch
		}

		private GitModule _gitModule;

		private bool _updateInProgress;

		private LocalBranch[] _localBranches;
		private string _loadedName;
		private string _loadedEmail;

		private DelayedAction<UserIdentity> _updateAvatarAction;

		public GeneralUserControl()
		{
			InitializeComponent();
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			_updateAvatarAction = new DelayedAction<UserIdentity>(UpdateAvatar, 0.3);
		}

		public void Initialize(GitModule gitModule, RepositoryData repositoryData)
		{
			_gitModule = gitModule;
			_localBranches = repositoryData?.References?.LocalBranches ?? Array.Empty<LocalBranch>();
			Refresh();
		}

		public void Save()
		{
			if (UseGlobalGitCredentialsCheckBox.IsChecked != true &&
				(UserNameTextBox.Text != _loadedName || EmailTextBox.Text != _loadedEmail))
				SaveLocalIdentity();
			_gitModule.Settings.Save();
		}

		private void UseGlobalGitCredentialsCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (!_updateInProgress)
			{
				SaveLocalIdentity();
				Refresh();
			}
		}

		private void NoFastForwardCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (!_updateInProgress)
			{
				_gitModule.Settings.LeanBranchingNoFastForward = NoFastForwardCheckBox.IsChecked.GetValueOrDefault();
				_gitModule.Settings.Save();
			}
		}

		private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			e.Uri.OpenInBrowser();
			e.Handled = true;
		}

		private void SaveLocalIdentity()
		{
			UserIdentity identity = (UseGlobalGitCredentialsCheckBox.IsChecked.GetValueOrDefault() ? null : new UserIdentity(UserNameTextBox.Text?.Trim() ?? "", EmailTextBox.Text?.Trim() ?? ""));
			new SetRepositoryLocalUserIdentityGitCommand().Execute(_gitModule, identity);
			_loadedName = UserNameTextBox.Text;
			_loadedEmail = EmailTextBox.Text;
		}

		private void UserNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_updateInProgress)
			{
				_updateAvatarAction.InvokeWithDelay(new UserIdentity(UserNameTextBox.Text, EmailTextBox.Text));
			}
		}

		private void EmailTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_updateInProgress)
			{
				_updateAvatarAction.InvokeWithDelay(new UserIdentity(UserNameTextBox.Text, EmailTextBox.Text));
			}
		}

		private void UpdateAvatar(UserIdentity userIdentity)
		{
			AuthorAvatarImage.ShowAvatarNoCache(userIdentity);
		}

		private void MainBranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (!_updateInProgress)
			{
				if (MainBranchComboBox.SelectedItem is not LocalBranchItem localBranchItem) return;
				_gitModule.Settings.LeanBranchingMainBranch = localBranchItem.LocalBranch?.Name;
				_gitModule.Settings.Save();
			}
		}

		private void TabWidthTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_updateInProgress)
			{
				if (_gitModule == null || !int.TryParse(TabWidthTextBox.Text, out var result)
					|| result <= 0 || result == _gitModule.Settings.TabWidth) return;
				_gitModule.Settings.TabWidth = result;
				_gitModule.Settings.Save();
			}
		}

		private void TabWidthTextBox_LostFocus(object sender, RoutedEventArgs e)
		{
			if (_gitModule != null) TabWidthTextBox.Text = _gitModule.Settings.TabWidth.ToString();
		}

		// WS2.4：受保护分支编辑。每行一个分支名：去空白、去空行、忽略大小写去重后
		// 持久化到 RepositorySettings.ProtectedBranches（同 TabWidth 的即存即走链路）。
		private void ProtectedBranchesTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_updateInProgress && _gitModule != null)
			{
				var branches = ParseProtectedBranches(ProtectedBranchesTextBox.Text);
				if (System.Linq.Enumerable.SequenceEqual(branches, _gitModule.Settings.ProtectedBranches ?? Array.Empty<string>())) return;
				_gitModule.Settings.ProtectedBranches = branches;
				_gitModule.Settings.Save();
			}
		}

		/// <summary>按行拆分受保护分支输入：去首尾空白、去空行、忽略大小写去重（保持首次出现顺序）。</summary>
		internal static string[] ParseProtectedBranches(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return new string[0];
			}
			string[] lines = text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			List<string> result = new List<string>(lines.Length);
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string[] array = lines;
			foreach (string line in array)
			{
				string trimmed = line.Trim();
				if (trimmed.Length > 0 && seen.Add(trimmed))
				{
					result.Add(trimmed);
				}
			}
			return result.ToArray();
		}

		private void Refresh()
		{
			_updateInProgress = true;
			GitCommandResult<UserIdentity> gitCommandResult = new GetRepositoryIdentityGitCommand().Execute(_gitModule, GitConfigFileOption.Local);
			if (gitCommandResult.Succeeded)
			{
				UseGlobalGitCredentialsCheckBox.IsChecked = false;
				UserNameTextBox.Text = gitCommandResult.Result.Name;
				EmailTextBox.Text = gitCommandResult.Result.Email;
				UserNameTextBox.IsEnabled = true;
				EmailTextBox.IsEnabled = true;
				_updateAvatarAction.InvokeNow(new UserIdentity(UserNameTextBox.Text, EmailTextBox.Text));
			}
			else
			{
				GitCommandResult<UserIdentity> gitCommandResult2 = new GetRepositoryIdentityGitCommand().Execute(_gitModule, GitConfigFileOption.Global);
				UseGlobalGitCredentialsCheckBox.IsChecked = true;
				UserNameTextBox.Text = gitCommandResult2.Result?.Name ?? "";
				EmailTextBox.Text = gitCommandResult2.Result?.Email ?? "";
				UserNameTextBox.IsEnabled = false;
				EmailTextBox.IsEnabled = false;
				_updateAvatarAction.InvokeNow(new UserIdentity(UserNameTextBox.Text, EmailTextBox.Text));
			}
			_loadedName = UserNameTextBox.Text;
			_loadedEmail = EmailTextBox.Text;
			LocalBranch[] localBranches = _localBranches;
			LocalBranch localBranch = IReadOnlyListExtensions.FirstItem(localBranches, (LocalBranch x) => x.Name == "develop") ?? IReadOnlyListExtensions.FirstItem(localBranches, (LocalBranch x) => x.Name == "main") ?? IReadOnlyListExtensions.FirstItem(localBranches, (LocalBranch x) => x.Name == "master");
			string title = Translate("default (develop, main or master)");
			if (localBranch != null)
			{
				title = string.Format(Translate("default ({0})"), localBranch.Name);
			}
			List<LocalBranchItem> list = new List<LocalBranchItem>(localBranches.Length + 2);
			LocalBranchItem localBranchItem = LocalBranchItem.CreateDefaultItem(title);
			list.Add(localBranchItem);
			list.Add(LocalBranchItem.CreateSeparator());
			LocalBranchItem selectedItem = localBranchItem;
			string mainBranchName = _gitModule.Settings.LeanBranchingMainBranch;
			LocalBranch localBranch2 = IReadOnlyListExtensions.FirstItem(localBranches, (LocalBranch x) => x.Name == mainBranchName);
			LocalBranchItem[] array = localBranches.Map((LocalBranch x) => LocalBranchItem.CreateLocalBranchItem(x));
			foreach (LocalBranchItem localBranchItem2 in array)
			{
				list.Add(localBranchItem2);
				if (localBranchItem2.LocalBranch == localBranch2)
				{
					selectedItem = localBranchItem2;
				}
			}
		MainBranchComboBox.ItemsSource = list;
		MainBranchComboBox.SelectedItem = selectedItem;
		NoFastForwardCheckBox.IsChecked = _gitModule.Settings.LeanBranchingNoFastForward;
		TabWidthTextBox.Text = _gitModule.Settings.TabWidth.ToString();
		// WS2.4：受保护分支回填（每行一个）
		ProtectedBranchesTextBox.Text = string.Join(Environment.NewLine, _gitModule.Settings.ProtectedBranches ?? new string[0]);
		_updateInProgress = false;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
