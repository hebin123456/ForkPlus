using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Automation;
using System.Linq;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class PreferencesWindow : ForkPlusDialogWindow, ForkPlus.UI.ILocalizableControl
	{
		private bool _initialised;
		private string _appliedLanguage;
		private readonly Dictionary<TabItem, string> _searchIndex = new();
		private readonly Dictionary<TabItem, Vector> _offsets = new();
		private readonly Dictionary<TabItem, string> _localizedTabLanguages = new Dictionary<TabItem, string>();

		protected override bool ApplyAutomaticLocalization => false;

		public PreferencesWindow()
		{
			base.ShowLogo = false;
			// Migration note：WPF 原版靠首行 RowDefinition Height=0 隐藏 AddDialogHeader 的占位标题；
			// Avalonia 里 0 高度行的子控件仍溢出渲染（与 [Dialog Title] 与 Tab 行重叠），
			// 直接关掉 Header 生成（与 RepositoryStatisticsWindow 等 5 处同模式）。
			base.ShowHeader = false;
			InitializeComponent();
			base.ShowCancelButton = false;
			base.SubmitButtonTitle = PreferencesLocalization.Current("Close");
			base.SizeToContent = SizeToContent.Manual;
			AddHandler(KeyDownEvent, HandleNavigationKeys, RoutingStrategies.Tunnel);
			GeneralUserControl.Initialize(this);
			ApplyLocalization();
			_initialised = true;
		}

		private void HandleNavigationKeys(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.F && e.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
			{
				SettingsSearch.Focus();
				SettingsSearch.SelectAll();
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && !string.IsNullOrEmpty(SettingsSearch.Text))
			{
				ClearSearch_Click(this, e);
				e.Handled = true;
			}
			else if (SettingsSearch.IsKeyboardFocusWithin && e.Key is Key.Enter or Key.Down)
			{
				if (PreferencesTabControl.Items.OfType<TabItem>().FirstOrDefault(tab => tab.IsVisible) is { } tab)
				{
					PreferencesTabControl.SelectedItem = tab;
					tab.Focus();
				}
				e.Handled = true;
			}
		}

		private void ClearSearch_Click(object sender, RoutedEventArgs e)
		{
			SettingsSearch.Text = string.Empty;
			SettingsSearch.Focus();
		}

		private void SearchChanged(object sender, TextChangedEventArgs e)
		{
			if (_initialised)
				FilterCategories();
		}

		private void FilterCategories()
		{
			var words = (SettingsSearch.Text ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
			ClearSearch.IsVisible = !string.IsNullOrEmpty(SettingsSearch.Text);
			bool any = false;
			foreach (TabItem tab in PreferencesTabControl.Items)
			{
				if (words.Length == 0)
					tab.IsVisible = true;
				else
				{
					if (!_searchIndex.TryGetValue(tab, out string index))
						_searchIndex[tab] = index = BuildIndex(tab);
					tab.IsVisible = words.All(word => index.Contains(word, StringComparison.OrdinalIgnoreCase));
				}
				any |= tab.IsVisible;
			}
			NoMatches.IsVisible = !any;
		}

		// Keep the index independent of live pages. Searching must never construct
		// a Git client, enumerate plugins or include user-entered secrets.
		private string BuildIndex(TabItem tab)
		{
			string keys = tab.Name switch
			{
				nameof(GeneralTabItem) => "General|Source Code Folder|Diff View|Preview diff|Show -+ marks|Font size:|Disable syntax highlighting|Sort commits:|Fetch remotes automatically|Always include tags into fetch|Tab indicator for uncommitted changes|Update submodules automatically on checkout|Space character in branch names:|Push automatically on commit|Compact branch labels|Undo|Redo|Pull with rebase by default|Language:|Latest version URL:|Disable update check|Dangerous operations|Show Delete Repository in tab menus",
				nameof(AppearanceTabItem) => "Appearance|Theme|Dark|Light|Follow system|Custom Colors|Background image|Interface font sizes|Menus|Sidebar|Commit list",
				nameof(CommitTabItem) => "Commit|Commit Message|Spell checking:|Length indicator:|Page guide at column:|Commit message regex:|Sign commits by default:|GPG",
				nameof(AiReviewTabItem) => "AI Enhancement|AI Review|Test connection|Refresh models|Inference service URL:|API Key:|Model:|Skills|Retry count:|Max timeout (seconds):",
				nameof(GitTabItem) => "Git|Git Instance:|Enable verbose Git output|git-mm|git-ai|Enable AI attribution (git-ai)|Global User Information|User name|Email|Check Git environment",
				nameof(CredentialsTabItem) => "Credentials|Add credential|Password|User name|Host|Token|Saved credentials|Ask Again for All Hosts",
				nameof(IntegrationTabItem) => "Integration|Issue Tracker Integration|External Merge Tools|External Diff Tools|Shell|Arguments:",
				nameof(CustomCommandsTab) => "Custom Commands|Target:|Action|Arguments:|Open In|Shared",
				nameof(ImportExportTab) => "Import/Export|Import|Export|Include accounts (contains tokens/credentials)|ZIP",
				nameof(PluginsTabItem) => "Plugins|Diff View Plugins|Install from ZIP...|Custom extensions|Reload plugins|Download plugins|Uninstall selected",
				_ => string.Empty
			};
			var labels = keys.Split('|');
			return string.Join(" ", labels.Concat(labels.Select(k => PreferencesLocalization.Translate(k, _appliedLanguage))).Prepend(tab.Header?.ToString()));
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				OnCancel();
				e.Handled = true;
			}
			else
			{
				base.OnKeyDown(e);
			}
		}

		protected override void OnSubmit()
		{
			base.OnSubmit();
			(IntegrationTabItem.Content as IntegrationUserControl)?.Save();
			(AiReviewTabItem.Content as AiReviewPreferencesUserControl)?.Save();
			(CustomCommandsTab.Content as CustomCommandsUserControl)?.Save();
			ForkPlusSettings.Default.Save();
		}

		// Only the General tab is part of the initial visual tree. Keep visited
		// pages on their TabItem so switching tabs preserves unsaved edits.
		private UserControl CreatePage(TabItem tab)
		{
			return tab.Name switch
			{
				nameof(AppearanceTabItem) => new AppearancePreferencesUserControl(),
				nameof(CommitTabItem) => Create<CommitPreferencesUserControl>(page => page.Initialize()),
				nameof(AiReviewTabItem) => Create<AiReviewPreferencesUserControl>(page => page.Initialize()),
				nameof(GitTabItem) => Create<GitUserControl>(page => page.Initialize(this)),
				nameof(CredentialsTabItem) => Create<CredentialsUserControl>(page => page.Initialize(this)),
				nameof(IntegrationTabItem) => Create<IntegrationUserControl>(page => page.Initialize(this)),
				nameof(CustomCommandsTab) => Create<CustomCommandsUserControl>(page => page.InitializeGlobal(this)),
				nameof(ImportExportTab) => Create<ImportExportUserControl>(page => page.Initialize(this)),
				nameof(PluginsTabItem) => Create<PluginsUserControl>(page => page.Initialize(this)),
				_ => throw new InvalidOperationException($"Unexpected preferences tab {tab.Name}")
			};

			static T Create<T>(Action<T> initialize) where T : UserControl, new()
			{
				var page = new T();
				initialize(page);
				return page;
			}
		}

		public void ApplyLocalization()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			if (_appliedLanguage == language)
			{
				ApplySelectedTabLocalization(language);
				return;
			}
			_appliedLanguage = language;
			_localizedTabLanguages.Clear();
			Title = PreferencesLocalization.Translate("Preferences", language);
			base.SubmitButtonTitle = PreferencesLocalization.Translate("Close", language);
			_searchIndex.Clear();
			SettingsSearch.Placeholder = PreferencesLocalization.Translate("Search settings", language);
			AutomationProperties.SetName(SettingsSearch, SettingsSearch.Placeholder);
			AutomationProperties.SetName(ClearSearch, PreferencesLocalization.Translate("Clear search", language));
			ToolTip.SetTip(ClearSearch, AutomationProperties.GetName(ClearSearch));
			NoMatches.Text = PreferencesLocalization.Translate("No matching settings", language);
			AppearanceTabItem.Header = PreferencesLocalization.Translate("Appearance", language);
			GeneralTabItem.Header = PreferencesLocalization.Translate("General", language);
			CommitTabItem.Header = PreferencesLocalization.Translate("Commit", language);
			AiReviewTabItem.Header = PreferencesLocalization.Translate("AI Enhancement", language);
			GitTabItem.Header = PreferencesLocalization.Translate("Git", language);
			CredentialsTabItem.Header = PreferencesLocalization.Translate("Credentials", language);
			IntegrationTabItem.Header = PreferencesLocalization.Translate("Integration", language);
			CustomCommandsTab.Header = PreferencesLocalization.Translate("Custom Commands", language);
			ImportExportTab.Header = PreferencesLocalization.Translate("Import/Export", language);
			PluginsTabItem.Header = PreferencesLocalization.Translate("Plugins", language);
			FilterCategories();
			ApplySelectedTabLocalization(language);
		}

		private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_initialised && e.Source == PreferencesTabControl && e.AddedItems.Count > 0)
			{
				if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is TabItem previous &&
					previous.Content is UserControl { Content: ScrollViewer oldScroll })
					_offsets[previous] = oldScroll.Offset;
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				ApplySelectedTabLocalization(ForkPlusSettings.Default.UiLanguage);
				if (e.AddedItems[0] is TabItem current && _offsets.TryGetValue(current, out var position) &&
					current.Content is UserControl { Content: ScrollViewer scroll })
					scroll.Offset = position;
			}
		}

		private void ApplySelectedTabLocalization(string language)
		{
			if (!(PreferencesTabControl.SelectedItem is TabItem selectedTab))
			{
				return;
			}
			PageHeading.Text = selectedTab.Header?.ToString();
			if (_localizedTabLanguages.TryGetValue(selectedTab, out string appliedLanguage) && appliedLanguage == language)
			{
				return;
			}
			bool firstVisit = selectedTab.Content == null;
			selectedTab.Content ??= CreatePage(selectedTab);
			if (selectedTab.Content is UserControl page)
			{
				PreferencesLocalization.Apply(page, language);
				// Dynamic rows are already populated in Initialize.
				if (page is ILocalizableControl localizable &&
					(!firstVisit || page is not (PluginsUserControl or CredentialsUserControl)))
					localizable.ApplyLocalization();
				_localizedTabLanguages[selectedTab] = language;
			}
		}
	}
}
