using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class PreferencesWindow : ForkPlusDialogWindow, ForkPlus.UI.ILocalizableControl
	{
		private bool _initialised;
		private string _appliedLanguage;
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
			base.SizeToContent = global::Avalonia.Controls.SizeToContent.WidthAndHeight;
			GeneralUserControl.Initialize(this);
			ApplyLocalization();
			_initialised = true;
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
				var page = new T { Margin = new Thickness(0, 10, 0, 0) };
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
			GeneralTabItem.Header = PreferencesLocalization.Translate("General", language);
			CommitTabItem.Header = PreferencesLocalization.Translate("Commit", language);
			AiReviewTabItem.Header = PreferencesLocalization.Translate("AI Enhancement", language);
			GitTabItem.Header = PreferencesLocalization.Translate("Git", language);
			CredentialsTabItem.Header = PreferencesLocalization.Translate("Credentials", language);
			IntegrationTabItem.Header = PreferencesLocalization.Translate("Integration", language);
			CustomCommandsTab.Header = PreferencesLocalization.Translate("Custom Commands", language);
			ImportExportTab.Header = PreferencesLocalization.Translate("Import/Export", language);
			PluginsTabItem.Header = PreferencesLocalization.Translate("Plugins", language);
			ApplySelectedTabLocalization(language);
		}

		private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_initialised && e.Source == PreferencesTabControl && e.AddedItems.Count > 0)
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				ApplySelectedTabLocalization(ForkPlusSettings.Default.UiLanguage);
			}
		}

		private void ApplySelectedTabLocalization(string language)
		{
			if (!(PreferencesTabControl.SelectedItem is TabItem selectedTab))
			{
				return;
			}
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
