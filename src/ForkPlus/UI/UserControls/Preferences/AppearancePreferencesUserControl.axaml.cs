using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Dialogs;

namespace ForkPlus.UI.UserControls.Preferences
{
	public partial class AppearancePreferencesUserControl : UserControl, ILocalizableControl
	{
		private bool _refreshing;

		public AppearancePreferencesUserControl()
		{
			InitializeComponent();
			Loaded += (_, _) =>
			{
				NotificationCenter.Current.ApplicationThemeChanged += ThemeChanged;
				RefreshSelection();
			};
			Unloaded += (_, _) => NotificationCenter.Current.ApplicationThemeChanged -= ThemeChanged;
			var settings = ForkPlusSettings.Default;
			BindSize(MenuSizeBox, settings.MenuFontSize, size => settings.MenuFontSize = size);
			BindSize(SidebarSizeBox, settings.SidebarFontSize, size => settings.SidebarFontSize = size);
			BindSize(RevisionSizeBox, settings.RevisionListFontSize, size => settings.RevisionListFontSize = size);
		}

		private static void BindSize(ComboBox box, int initial, Action<int> update)
		{
			for (int size = ForkPlusSettings.MinInterfaceFontSize; size <= ForkPlusSettings.MaxInterfaceFontSize; size++)
				box.Items.Add(size);
			box.SelectedItem = initial;
			box.SelectionChanged += (_, _) =>
			{
				if (box.SelectedItem is int value)
				{
					update(value);
					Application.Current?.RefreshInterfaceFonts();
				}
			};
		}

		private void ResetInterfaceFonts(object sender, RoutedEventArgs e)
		{
			MenuSizeBox.SelectedItem = ForkPlusSettings.DefaultMenuFontSize;
			SidebarSizeBox.SelectedItem = ForkPlusSettings.DefaultSidebarFontSize;
			RevisionSizeBox.SelectedItem = ForkPlusSettings.DefaultRevisionListFontSize;
		}

		public void ApplyLocalization()
		{
			_refreshing = true;
			try
			{
				ThemeBox.ItemsSource = ThemeTypeExtensions.AllThemes.Select(t => PreferencesLocalization.Current(t.SkinName())).ToArray();
				AutomationProperties.SetName(ThemeBox, PreferencesLocalization.Current("Color scheme"));
			}
			finally { _refreshing = false; }
			RefreshSelection();
		}

		private void ThemeChanged(object sender, EventArgs<ThemeType> e) => RefreshSelection();

		private void RefreshSelection()
		{
			_refreshing = true;
			try
			{
				var settings = ForkPlusSettings.Default;
				ThemeBox.SelectedIndex = Array.IndexOf(ThemeTypeExtensions.AllThemes.ToArray(), settings.Theme);
				SetChoice(LightChoice, "Light", !settings.FollowSystemTheme && settings.Theme == ThemeType.Light);
				SetChoice(DarkChoice, "Dark", !settings.FollowSystemTheme && settings.Theme == ThemeType.Dark);
				SetChoice(SystemChoice, "Follow system", settings.FollowSystemTheme);
			}
			finally { _refreshing = false; }
		}

		private static void SetChoice(Button button, string key, bool selected)
		{
			button.Classes.Set("active", selected);
			AutomationProperties.SetName(button, PreferencesLocalization.Current(key));
		}

		private void ChooseTheme(object sender, RoutedEventArgs e)
		{
			bool follow = sender == SystemChoice;
			ApplyTheme(follow ? App.SystemThemeType() : sender == DarkChoice ? ThemeType.Dark : ThemeType.Light, follow);
		}

		private void ThemeSelected(object sender, SelectionChangedEventArgs e)
		{
			if (!_refreshing && e.Source == ThemeBox && ThemeBox.SelectedIndex >= 0)
				ApplyTheme(ThemeTypeExtensions.AllThemes[ThemeBox.SelectedIndex], false);
		}

		private void ApplyTheme(ThemeType theme, bool follow)
		{
			new SwitchApplicationThemeCommand().Execute(theme, follow);
		}

		private async void EditColors(object sender, RoutedEventArgs e)
		{
			if (TopLevel.GetTopLevel(this) is Window owner)
				await new CustomColorsDialog().ShowDialog(owner);
		}

		private async void EditBackground(object sender, RoutedEventArgs e)
		{
			if (TopLevel.GetTopLevel(this) is Window owner)
				await new WorkspaceBackgroundDialog().ShowDialog(owner);
		}
	}
}
