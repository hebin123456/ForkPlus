using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI
{
	public class MainWindowMenuManager
	{
		private readonly Menu _mainMenu;
		private readonly ToggleButton _toggle;
		private readonly StackPanel _strip;
		private readonly Grid _area;
		private ContextMenu _overflow;
		private bool _compact;
		private bool _tooNarrow;
		private bool _expanded;

		private MenuItem _fileMenuItem;

		private MenuItem _repositoryMenuItem;

		private MenuItem _viewMenuItem;

		private MenuItem _windowMenuItem;

		private MenuItem _aboutMenuItem;

		public MainWindowMenuManager(Menu mainMenu, ToggleButton toggle = null, StackPanel strip = null, Grid area = null)
		{
			_mainMenu = mainMenu;
			_toggle = toggle;
			_strip = strip;
			_area = area;
			_fileMenuItem = AddRootMenuItem("_File");
			_viewMenuItem = AddRootMenuItem("_View");
			_repositoryMenuItem = AddRootMenuItem("_Repository");
			_windowMenuItem = AddRootMenuItem("_Window");
			_aboutMenuItem = AddRootMenuItem("_Help");
			RefreshRepositoryItemState();
			if (_toggle == null) return;

			_toggle.Click += (_, _) =>
			{
				if (_expanded) Dismiss();
				else ShowSections(null, keyboard: false);
			};
			_mainMenu.Closed += (_, _) =>
			{
				// Clicking the toggle while a submenu is open closes the popup
				// before the button gets Click. Let that click finish the collapse.
				if (_expanded && !_toggle.IsPointerOver) SetExpanded(false);
			};
			_mainMenu.SizeChanged += (_, _) => UpdateAvailableSpace();
			_area.SizeChanged += (_, _) => UpdateAvailableSpace();
			LocalizeToggle();
			ApplyMenuLayout();
		}

		private void LocalizeToggle()
		{
			if (_toggle == null) return;
			string label = MenuHeaderTextConverter.StripAccessKeyMarkers(PreferencesLocalization.Current("_Menu"));
			ToolTip.SetTip(_toggle, label + "  (F10)");
			global::Avalonia.Automation.AutomationProperties.SetName(_toggle, label);
		}

		internal void ApplyMenuLayout()
		{
			if (_toggle == null) return;
			Dismiss();
			_compact = ForkPlusSettings.Default.CompactMenu;
			UpdateAvailableSpace(force: true);
		}

		private void UpdateAvailableSpace(bool force = false)
		{
			// A horizontal StackPanel measures the menu at its natural width even
			// while closed. Always leave a drag target next to the window buttons.
			var width = _area.Bounds.Width;
			var required = _mainMenu.DesiredSize.Width + 48 + (_compact ? _toggle.Width + _toggle.Margin.Left + _toggle.Margin.Right : 0);
			bool narrow = width > 0 && width < required;
			if (!force && narrow == _tooNarrow && (!_expanded || _tooNarrow)) return;
			if (narrow != _tooNarrow) Dismiss();
			_tooNarrow = narrow;
			_toggle.IsVisible = _compact || narrow;
			SetExpanded(_expanded, animate: false);
		}

		private void SetExpanded(bool expanded, bool animate = true)
		{
			if (_toggle == null) return;
			_expanded = expanded && _toggle.IsVisible;
			_toggle.IsChecked = _expanded;
			bool visible = !_toggle.IsVisible || (_expanded && !_tooNarrow);
			_strip.IsHitTestVisible = visible;
			_strip.IsEnabled = visible;
			if (!animate || !_compact || _tooNarrow || !AllowMenuAnimation())
			{
				_strip.Transitions = null;
			}
			else
			{
				_strip.Transitions ??= new Transitions
				{
					new DoubleTransition { Property = Control.WidthProperty, Duration = TimeSpan.FromMilliseconds(140), Easing = new CubicEaseOut() },
					new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(110) }
				};
			}
			_strip.Width = !visible ? 0 : _compact ? _mainMenu.DesiredSize.Width : double.NaN;
			_strip.Opacity = visible ? 1 : 0;
		}

		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
		private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint flags);

		private static bool AllowMenuAnimation()
		{
			const uint getClientAreaAnimation = 0x1042;
			return !OperatingSystem.IsWindows() || !SystemParametersInfo(getClientAreaAnimation, 0, out var enabled, 0) || enabled != 0;
		}

		internal void DismissIfOutside(Visual source)
		{
			if (!_expanded || source == null || source == _toggle || _toggle.IsVisualAncestorOf(source) ||
				source == _mainMenu || _mainMenu.IsVisualAncestorOf(source)) return;
			// A submenu is rendered in a separate popup host. Its logical owner
			// still receives the press, and the item needs the release to execute.
			if (_mainMenu.IsLogicalAncestorOf(source) || (_overflow != null &&
				(source == _overflow || _overflow.IsVisualAncestorOf(source) || _overflow.IsLogicalAncestorOf(source)))) return;
			Dismiss();
		}

		internal void Dismiss()
		{
			if (!_expanded) return;
			_overflow?.Close();
			_mainMenu.Close();
			SetExpanded(false);
		}

		private void ShowSections(MenuItem section, bool keyboard)
		{
			// Keyboard commands need the final popup anchor immediately.
			SetExpanded(true, animate: !keyboard);
			if (_tooNarrow)
			{
				// Give very large fonts and narrow windows a vertical fallback.
				// Never move a live header between top-level and submenu templates.
				_overflow?.Close();
				var popup = new ContextMenu { Placement = PlacementMode.RightEdgeAlignedTop };
				_overflow = popup;
				MenuItem target = null;
				foreach (MenuItem root in _mainMenu.Items)
				{
					if (!root.IsVisible) continue;
					var item = new MenuItem { Header = root.Header, Tag = root };
					item.Items.Add(new MenuItem());
					item.SubmenuOpened += RootMenuItem_SubmenuOpened;
					popup.Items.Add(item);
					if (root == section) target = item;
				}
				popup.Closed += (_, _) =>
				{
					if (_overflow != popup) return;
					_overflow = null;
					SetExpanded(false, animate: false);
				};
				popup.Open(_toggle);
				if (target != null)
				{
					target.Focus();
					target.IsSubMenuOpen = true;
				}
				return;
			}
			if (!keyboard) return;
			_area.UpdateLayout();
			_mainMenu.Open();
			(section ?? _fileMenuItem).Focus();
			if (section != null) section.IsSubMenuOpen = true;
		}

		internal bool OpenCompactMenu(KeyEventArgs e)
		{
			if (_toggle?.IsVisible != true || e.Handled) return false;
			MenuItem section = null;
			if (e.KeyModifiers == KeyModifiers.Alt)
			{
				section = e.Key switch
				{
					Key.F => _fileMenuItem,
					Key.V => _viewMenuItem,
					Key.R => _repositoryMenuItem,
					Key.W => _windowMenuItem,
					Key.H => _aboutMenuItem,
					_ => null
				};
				if (section == null && e.Key != Key.M) return false;
				if (section?.IsVisible == false) return false;
			}
			else if (e.KeyModifiers != KeyModifiers.None || (e.Key != Key.F10 && !(e.Key == Key.Escape && _expanded))) return false;
			if (section == null && _expanded)
			{
				Dismiss();
				_toggle.Focus();
			}
			else ShowSections(section, keyboard: true);
			return true;
		}

		public void Initialize()
		{
			WeakEventManager<NotificationCenter, EventArgs<ClosableTabItem>>.AddHandler(NotificationCenter.Current, "ActiveTabChanged", ActiveTabChanged);
			RefreshRepositoryItemState();
		}

		public void ApplyLocalization()
		{
			Dismiss();
			LocalizeToggle();
			_fileMenuItem.Header = PreferencesLocalization.Translate("_File", ForkPlusSettings.Default.UiLanguage);
			_viewMenuItem.Header = PreferencesLocalization.Translate("_View", ForkPlusSettings.Default.UiLanguage);
			_repositoryMenuItem.Header = PreferencesLocalization.Translate("_Repository", ForkPlusSettings.Default.UiLanguage);
			_windowMenuItem.Header = PreferencesLocalization.Translate("_Window", ForkPlusSettings.Default.UiLanguage);
			_aboutMenuItem.Header = PreferencesLocalization.Translate("_Help", ForkPlusSettings.Default.UiLanguage);
		}

		private void ActiveTabChanged(object sender, EventArgs<ClosableTabItem> args)
		{
			RefreshRepositoryItemState();
		}

		private void RefreshRepositoryItemState()
		{
			// Git MM can finish rebuilding tabs after their owner has closed.
			bool visible = Application.Current?.TabManager()?.ActiveRepositoryUserControl != null;
			_viewMenuItem.IsVisible = visible;
			_repositoryMenuItem.IsVisible = visible;
		}

		private MenuItem AddRootMenuItem(string header)
		{
			MenuItem menuItem = new MenuItem
			{
				Header = PreferencesLocalization.Translate(header, ForkPlusSettings.Default.UiLanguage)
			};
			menuItem.Items.Add(new MenuItem());
			menuItem.SubmenuOpened += RootMenuItem_SubmenuOpened;
			_mainMenu.Items.Add(menuItem);
			return menuItem;
		}

		private void RootMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
		{
			if (!(e.Source is MenuItem menuItem))
			{
				return;
			}
			var root = menuItem.Tag as MenuItem ?? menuItem;
			if (root == _fileMenuItem)
			{
				menuItem.SetItems(CreateFileMenuItems());
			}
			else if (root == _viewMenuItem)
			{
				RepositoryUserControl activeRepositoryUserControl = MainWindow.ActiveRepositoryUserControl;
				GitModule gitModule = activeRepositoryUserControl?.GitModule;
				if (gitModule != null)
				{
					menuItem.SetItems(CreateViewMenuItems(activeRepositoryUserControl, gitModule));
				}
			}
			else if (root == _repositoryMenuItem)
			{
				RepositoryUserControl activeRepositoryUserControl = MainWindow.ActiveRepositoryUserControl;
				GitModule gitModule = activeRepositoryUserControl?.GitModule;
				RepositoryData repositoryData = activeRepositoryUserControl?.RepositoryData;
				if (gitModule != null && repositoryData != null)
				{
					menuItem.SetItems(CreateRepositoryMenuItems(activeRepositoryUserControl, gitModule, repositoryData));
				}
			}
			else if (root == _windowMenuItem)
			{
				menuItem.SetItems(CreateWindowMenuItems());
			}
			else if (root == _aboutMenuItem)
			{
				menuItem.SetItems(CreateAboutMenuItems());
			}
		}

		private static IEnumerable<Control> CreateFileMenuItems()
		{
			MainWindowCommands commands = MainWindow.Commands;
			yield return commands.ShowCreateRepositoryWindow.CreateMenuItem(delegate { commands.ShowCreateRepositoryWindow.Execute(); });
			yield return commands.ShowCloneWindow.CreateMenuItem(delegate { commands.ShowCloneWindow.Execute(); });
			yield return commands.ShowInitGitMmRepositoryWindow.CreateMenuItem(delegate { commands.ShowInitGitMmRepositoryWindow.Execute(); });
			yield return new Separator();
			yield return commands.NewTab.CreateMenuItem(delegate { commands.NewTab.Execute(); });
			yield return commands.OpenRepository.CreateMenuItem(delegate { commands.OpenRepository.Execute(); });
			yield return commands.ShowQuickLaunchWindow.CreateMenuItem(delegate { commands.ShowQuickLaunchWindow.Execute(); });
			yield return commands.CloseActiveTab.CreateMenuItem(delegate { commands.CloseActiveTab.Execute(); });
			yield return new Separator();
			yield return commands.ShowConfigureSSHKeysWindow.CreateMenuItem(delegate { commands.ShowConfigureSSHKeysWindow.Execute(); });
			yield return commands.ShowAccountsWindow.CreateMenuItem(delegate { commands.ShowAccountsWindow.Execute(); });
			yield return new Separator();
			yield return commands.ShowPreferencesWindow.CreateMenuItem(delegate { commands.ShowPreferencesWindow.Execute(); });
			yield return new Separator();
			yield return commands.ExitApplication.CreateMenuItem(delegate { commands.ExitApplication.Execute(); });
		}

		private static IEnumerable<Control> CreateViewMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule)
		{
			MainWindowCommands commands = MainWindow.Commands;
			yield return commands.ActivateCommitView.CreateMenuItem(delegate { commands.ActivateCommitView.Execute(); });
			yield return commands.ActivateRevisionList.CreateMenuItem(delegate { commands.ActivateRevisionList.Execute(); });
			yield return new Separator();
			yield return commands.ShowHead.CreateMenuItem(delegate { commands.ShowHead.Execute(); });
			yield return new Separator();

			MenuItem hideTagsMenuItem = commands.ToggleHideTags.CreateMenuItem(delegate { commands.ToggleHideTags.Execute(); });
			hideTagsMenuItem.IsChecked = gitModule.Settings.HideTags;
			yield return hideTagsMenuItem;

			MenuItem hideStashesMenuItem = commands.ToggleHideStashesInRevisionList.CreateMenuItem(delegate { commands.ToggleHideStashesInRevisionList.Execute(); });
			hideStashesMenuItem.IsChecked = gitModule.Settings.HideStashesInRevisionList;
			yield return hideStashesMenuItem;

			bool commitViewMode = repositoryUserControl.ViewMode == RepositoryViewMode.CommitViewMode;
			string reflogHeader = commitViewMode ? "Show Ignored Files" : "Show Lost Commits (Reflog)";
			MenuItem reflogMenuItem = commands.ToggleShowReflogInRevisionList.CreateMenuItem(reflogHeader, delegate { commands.ToggleShowReflogInRevisionList.Execute(); });
			reflogMenuItem.IsChecked = commitViewMode ? repositoryUserControl.Content.CommitUserControl.ShowIgnoredFiles : repositoryUserControl.ShowReflogInRevisionList;
			yield return reflogMenuItem;

			MenuItem collapseMergeMenuItem = commands.ToggleCollapseAllMergeRevisions.CreateMenuItem(delegate { commands.ToggleCollapseAllMergeRevisions.Execute(); });
			collapseMergeMenuItem.IsChecked = gitModule.Settings.CollapseAllMergeRevisions;
			yield return collapseMergeMenuItem;

			string filterHeader = gitModule.Settings.FilterReferences.Length != 0 ? "Clear Branch Filter" : "Filter by Active Branch";
			yield return commands.ToggleReferenceFilter.CreateMenuItem(filterHeader, delegate { commands.ToggleReferenceFilter.Execute(); });
		}

		private static IEnumerable<Control> CreateRepositoryMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData)
		{
			MainWindowCommands commands = MainWindow.Commands;
			repositoryUserControl.SubmodulesToUpdate();

			yield return commands.RefreshRepositoryData.CreateMenuItem(delegate { commands.RefreshRepositoryData.Execute(); });

			if (!File.Exists(gitModule.MakePath(".gitignore")))
			{
				yield return new Separator();
				yield return RepositoryUserControl.Commands.ShowAddGitignoreTemplateWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowAddGitignoreTemplateWindow.Execute(repositoryUserControl);
				});
			}

			yield return new Separator();
			yield return commands.ShowFetchWindow.CreateMenuItem(delegate { commands.ShowFetchWindow.Execute(repositoryUserControl, gitModule); });
			yield return commands.ShowPullWindow.CreateMenuItem(delegate { commands.ShowPullWindow.Execute(repositoryUserControl); });
			yield return commands.ShowPushWindow.CreateMenuItem(delegate { commands.ShowPushWindow.Execute(repositoryUserControl); });
			yield return new Separator();
			yield return commands.ShowSaveStashWindow.CreateMenuItem(delegate { commands.ShowSaveStashWindow.Execute(repositoryUserControl, gitModule); });
			yield return new Separator();
			yield return commands.ShowCreateBranchWindow.CreateMenuItem(delegate { commands.ShowCreateBranchWindow.Execute(repositoryUserControl, null); });
			yield return commands.ShowCreateTagWindow.CreateMenuItem(delegate { commands.ShowCreateTagWindow.Execute(repositoryUserControl, null); });
			yield return commands.ShowCreateWorktreeWindow.CreateMenuItem(delegate { commands.ShowCreateWorktreeWindow.Execute(repositoryUserControl); });
			var directories = new MenuItem { Header = PreferencesLocalization.MenuHeader("Worktree directories") };
			directories.Click += async (_, _) => await GitWorkflowWindow.ShowDirectories(repositoryUserControl);
			yield return directories;
			bool modern = GitWorkflowCommands.Supported;
			var sparse = new MenuItem { Header = PreferencesLocalization.MenuHeader("Sparse checkout"), IsEnabled = modern };
			if (!modern) ToolTip.SetTip(sparse, PreferencesLocalization.Current("Requires Git 2.56 or later"));
			sparse.Click += (_, _) =>
			{
				if (gitModule != repositoryUserControl.GitModule) return;
				var dialog = new SparseCheckoutWindow(gitModule.Path);
				dialog.ShowDialog();
				if (dialog.Modified && gitModule == repositoryUserControl.GitModule)
					repositoryUserControl.InvalidateAndRefresh(SubDomain.All);
			};
			yield return sparse;
			var merged = new MenuItem { Header = PreferencesLocalization.MenuHeader("Preview merged branches"), IsEnabled = modern };
			if (!modern) ToolTip.SetTip(merged, PreferencesLocalization.Current("Requires Git 2.56 or later"));
			merged.Click += async (_, _) => await GitWorkflowWindow.ShowMerged(repositoryUserControl);
			yield return merged;
			yield return new Separator();
			yield return CreateGitFlowMenuItem(repositoryUserControl, gitModule, repositoryData);
			yield return CreateGitLfsMenuItem(repositoryUserControl, gitModule, repositoryData.GitLfsInitialized);
			yield return new Separator();
			yield return RepositoryUserControl.Commands.ApplyPatch.CreateMenuItem(delegate { RepositoryUserControl.Commands.ApplyPatch.Execute(repositoryUserControl); });
			yield return new Separator();
			var bisect = RepositoryUserControl.Commands.Bisect;
			if (!modern)
				yield return bisect.CreateMenuItem((_, _) => bisect.Execute(repositoryUserControl, BisectGitCommand.BisectCommand.Start));
			else
			{
				var menu = new MenuItem { Header = PreferencesLocalization.MenuHeader("Bisect") };
				foreach (var (key, mode) in new[] { ("Start bisect", (string)null), ("Return to starting point when found", "original"), ("Stay on first bad commit when found", "found") })
				{
					var option = new MenuItem { Header = PreferencesLocalization.MenuHeader(key) };
					option.Click += (_, _) => bisect.Execute(repositoryUserControl, BisectGitCommand.BisectCommand.Start, mode);
					menu.Items.Add(option);
				}
				yield return menu;
			}
			yield return new Separator();
			yield return commands.OpenRepositoryInFileExplorer.CreateMenuItem(delegate { commands.OpenRepositoryInFileExplorer.Execute(gitModule); });
			yield return commands.OpenRepositoryInShellTool.CreateMenuItem(delegate { commands.OpenRepositoryInShellTool.Execute(gitModule); });
			yield return new Separator();
			yield return RepositoryUserControl.Commands.ShowRepositoryStatisticsWindow.CreateMenuItem(delegate { RepositoryUserControl.Commands.ShowRepositoryStatisticsWindow.Execute(gitModule); });
			yield return RepositoryUserControl.Commands.ShowRepositoryOverviewWindow.CreateMenuItem(delegate { RepositoryUserControl.Commands.ShowRepositoryOverviewWindow.Execute(repositoryUserControl, gitModule); });
			yield return commands.ShowRepositoryHealthWindow.CreateMenuItem(delegate { commands.ShowRepositoryHealthWindow.Execute(repositoryUserControl); });
			yield return commands.ShowBenchmarkWindow.CreateMenuItem(delegate { commands.ShowBenchmarkWindow.Execute(repositoryUserControl); });
			yield return new Separator();
			yield return RepositoryUserControl.Commands.ShowRepositorySettingsWindow.CreateMenuItem(delegate { RepositoryUserControl.Commands.ShowRepositorySettingsWindow.Execute(gitModule, repositoryData); });

			CustomCommand[] repositoryCustomCommands = CustomCommandManager.Current.GetCustomCommands(repositoryData, CustomCommandTarget.Repository);
			if (repositoryCustomCommands.Length == 0)
			{
				yield break;
			}

			yield return new Separator();
			List<MenuItem> customCommandMenuItems = new List<MenuItem>();
			foreach (CustomCommand customCommand in repositoryCustomCommands)
			{
				if (customCommand.OS.IsSupported())
				{
					CustomCommandEnvironment env = new CustomCommandEnvironment(gitModule);
					customCommand.AddCustomCommandItem(repositoryUserControl, env, customCommand.Name.Split(Consts.Chars.Slash), 0, customCommandMenuItems);
				}
			}
			foreach (MenuItem menuItem in customCommandMenuItems)
			{
				yield return menuItem;
			}
		}

		private static IEnumerable<Control> CreateWindowMenuItems()
		{
			MainWindowCommands commands = MainWindow.Commands;
			yield return commands.ShowWorkspaceOverview.CreateMenuItem(delegate { commands.ShowWorkspaceOverview.Execute(); });
			yield return new Separator();
			yield return commands.SelectPreviousTab.CreateMenuItem(delegate { commands.SelectPreviousTab.Execute(); });
			yield return commands.SelectNextTab.CreateMenuItem(delegate { commands.SelectNextTab.Execute(); });
			yield return new Separator();
			// v3.6.4：原"切换主题"单项只能在 Light/Dark 间 toggle，现改成与工具栏 Appearance 下拉
			// 一致的二级菜单——非纯色主题直列、"Solid Colors"三级菜单装纯色主题、"Custom Colors..."
			// 单项打开自定义颜色对话框。用户在菜单栏也能选到全部 22 套预设皮肤 + 自定义颜色。
			yield return CreateThemeMenuItem();
			// v4.x：切换主题下方新增"标签布局"二级菜单（顶部/左侧/右侧），与工具栏 Appearance
			// 下拉的"Tab Layout"组控制同一设置（ForkPlusSettings.TabBarLayout）。
			yield return CreateTabLayoutMenuItem();
			yield return new Separator();
			yield return commands.IncreaseLayoutScale.CreateMenuItem(delegate { commands.IncreaseLayoutScale.Execute(); });
			yield return commands.DecreaseLayoutScale.CreateMenuItem(delegate { commands.DecreaseLayoutScale.Execute(); });
		}

		/// <summary>构建"切换主题"二级菜单，结构与工具栏 Appearance 下拉一致。</summary>
		private static MenuItem CreateThemeMenuItem()
		{
			MainWindowCommands commands = MainWindow.Commands;
			string language = ForkPlusSettings.Default.UiLanguage;
			// 启用自定义颜色时所有主题项都不勾选（互斥语义），勾选自定义颜色项。
			bool useCustom = ForkPlusSettings.Default.UseCustomColors;
			ThemeType currentTheme = ForkPlusSettings.Default.Theme;

			MenuItem themeParent = new MenuItem
			{
				Header = PreferencesLocalization.Translate("Switch Theme", language)
			};
			// 非纯色主题直接列在二级菜单
			foreach (ThemeType theme in ThemeTypeExtensions.AllThemes)
			{
				if (theme.IsSolidColor()) continue;
				ThemeType themeCopy = theme;
				MenuItem item = commands.SwitchApplicationTheme.CreateMenuItem(
					PreferencesLocalization.Translate(theme.SkinName(), language), delegate
				{
					commands.SwitchApplicationTheme.Execute(themeCopy);
				});
				item.IsChecked = !useCustom && currentTheme == theme;
				item.ToggleType= global::Avalonia.Controls.MenuItemToggleType.CheckBox;
				themeParent.Items.Add(item);
			}
			// "Solid Colors"三级菜单：纯色主题按 SolidColorThemes 顺序（彩虹色）排列
			MenuItem solidColorsParent = new MenuItem
			{
				Header = PreferencesLocalization.Translate("Solid Colors", language)
			};
			foreach (ThemeType solidTheme in ThemeTypeExtensions.SolidColorThemes)
			{
				ThemeType solidCopy = solidTheme;
				MenuItem subItem = commands.SwitchApplicationTheme.CreateMenuItem(
					PreferencesLocalization.Translate(solidTheme.SkinName(), language), delegate
				{
					commands.SwitchApplicationTheme.Execute(solidCopy);
				});
				subItem.IsChecked = !useCustom && currentTheme == solidTheme;
				subItem.ToggleType= global::Avalonia.Controls.MenuItemToggleType.CheckBox;
				solidColorsParent.Items.Add(subItem);
			}
			themeParent.Items.Add(solidColorsParent);
			// "Custom Colors..."单项：点击打开编辑对话框，IsChecked 反映是否已启用自定义颜色覆盖
			MenuItem customColorsItem = new MenuItem
			{
				Header = PreferencesLocalization.Translate("Custom Colors...", language),
				ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox,
				IsChecked = useCustom
			};
			customColorsItem.Click += delegate
			{
				var dialog = new ForkPlus.UI.Dialogs.CustomColorsDialog();
				dialog.ShowDialog();
			};
			themeParent.Items.Add(customColorsItem);
			var background = new MenuItem { Header = PreferencesLocalization.Translate("Background image", language) + "…" };
			background.Click += (_, _) => new ForkPlus.UI.Dialogs.WorkspaceBackgroundDialog().ShowDialog();
			themeParent.Items.Add(background);
			return themeParent;
		}

		/// <summary>构建"标签布局"二级菜单（顶部/左侧/右侧），结构与工具栏 Appearance 下拉一致。</summary>
		private static MenuItem CreateTabLayoutMenuItem()
		{
			MainWindowCommands commands = MainWindow.Commands;
			string language = ForkPlusSettings.Default.UiLanguage;
			MenuItem tabLayoutParent = new MenuItem
			{
				Header = PreferencesLocalization.Translate("Tab Layout", language)
			};
			foreach (TabBarLayout tabLayout in new TabBarLayout[] { TabBarLayout.Top, TabBarLayout.Left, TabBarLayout.Right })
			{
				TabBarLayout layoutCopy = tabLayout;
				MenuItem item = commands.SwitchTabBarLayout.CreateMenuItem(
					PreferencesLocalization.Translate(layoutCopy.LocalizeKey(), language), delegate
				{
					commands.SwitchTabBarLayout.Execute(layoutCopy);
				});
				item.IsChecked = ForkPlusSettings.Default.TabBarLayout == layoutCopy;
				item.ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox;
				tabLayoutParent.Items.Add(item);
			}
			return tabLayoutParent;
		}

		private static IEnumerable<Control> CreateDevelopMenuItems()
		{
			MainWindowCommands commands = MainWindow.Commands;
			MenuItem refreshMenuItem = commands.ToggleRefreshOnActivate.CreateMenuItem(delegate { commands.ToggleRefreshOnActivate.Execute(); });
			refreshMenuItem.IsChecked = ForkPlusSettings.Default.DisableRefreshOnAppActivation;
			yield return refreshMenuItem;

			MenuItem traceMenuItem = commands.ToggleTraceElapsedTime.CreateMenuItem(delegate { commands.ToggleTraceElapsedTime.Execute(); });
			traceMenuItem.IsChecked = ForkPlusSettings.Default.LogElapsedTime;
			yield return traceMenuItem;

			yield return new Separator();
			yield return commands.OpenApplicationDataDirectory.CreateMenuItem(delegate { commands.OpenApplicationDataDirectory.Execute(); });
		}

		private static IEnumerable<Control> CreateAboutMenuItems()
		{
			MainWindowCommands commands = MainWindow.Commands;
			// v5.7.1：禁用更新时，"检查更新"菜单项置灰不可用。
			yield return commands.UpdateApplication.CreateMenuItem(delegate { commands.UpdateApplication.Execute(); }, isEnabled: !ForkPlusSettings.Default.DisableUpdateCheck);
			yield return new Separator();
			// 新手引导：首启自动弹过一次后，用户可从这里随时重看
			yield return commands.ShowOnboardingTour.CreateMenuItem(delegate { commands.ShowOnboardingTour.Execute(); });
			yield return commands.OpenKeyboardShortcuts.CreateMenuItem(delegate { commands.OpenKeyboardShortcuts.Execute(); });
			yield return commands.ShowPerformanceDiagnosticsWindow.CreateMenuItem(delegate { commands.ShowPerformanceDiagnosticsWindow.Execute(); });
			// v4.0.6：诊断包一键导出（crash/freeze/dump 日志目录打包）——"UI 卡着卡着崩溃"
			// 排障闭环的最后一步：现场已全部落盘，用户一键收集反馈。
			yield return commands.ExportDiagnostics.CreateMenuItem(delegate { commands.ExportDiagnostics.Execute(); });
			yield return new Separator();
			yield return commands.ShowAboutWindow.CreateMenuItem(delegate { commands.ShowAboutWindow.Execute(); });
		}

		private static Control CreateGitLfsMenuItem(RepositoryUserControl repositoryUserControl, GitModule gitModule, bool gitLfsInitialized)
		{
			MenuItem menuItem = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader("Git LFS")
			};
			if (!gitLfsInitialized)
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.InitGitLfs.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.InitGitLfs.Execute(repositoryUserControl, gitModule);
				}));
				return menuItem;
			}

			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitLfsTrackWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitLfsTrackWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(new Separator());
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitLfsStatusWindow.CreateMenuItem("Status (Locks)...", delegate
			{
				RepositoryUserControl.Commands.ShowGitLfsStatusWindow.Execute(repositoryUserControl);
			}));
			menuItem.Items.Add(new Separator());
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitLfsFetchWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitLfsFetchWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitLfsPullWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitLfsPullWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(new Separator());
			menuItem.Items.Add(RepositoryUserControl.Commands.GitLfsPrune.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.GitLfsPrune.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(new Separator());
			menuItem.Items.Add(RepositoryUserControl.Commands.DeinitializeGitLfs.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.DeinitializeGitLfs.Execute(repositoryUserControl, gitModule);
			}));
			return menuItem;
		}

		private static Control CreateGitFlowMenuItem(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData)
		{
			LocalBranch activeLocalBranch = repositoryData.References.ActiveBranch;
			MenuItem menuItem = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader("Git Flow")
			};
			if (repositoryData.GitFlowSettings == null)
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowInitWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowInitWindow.Execute(repositoryUserControl, gitModule);
				}));
				return menuItem;
			}

			if (activeLocalBranch != null && activeLocalBranch.IsFeatureBranch(repositoryData.GitFlowSettings))
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.CreateMenuItem("Finish '" + activeLocalBranch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeLocalBranch);
				}));
			}
			else if (activeLocalBranch != null && activeLocalBranch.IsReleaseBranch(repositoryData.GitFlowSettings))
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.CreateMenuItem("Finish '" + activeLocalBranch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeLocalBranch);
				}));
			}
			else if (activeLocalBranch != null && activeLocalBranch.IsHotfixBranch(repositoryData.GitFlowSettings))
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.CreateMenuItem("Finish '" + activeLocalBranch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeLocalBranch);
				}));
			}
			if (menuItem.Items.Count > 0)
			{
				menuItem.Items.Add(new Separator());
			}
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(new Separator());
			menuItem.Items.Add(RepositoryUserControl.Commands.DeinitializeGitFlow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.DeinitializeGitFlow.Execute(repositoryUserControl, gitModule);
			}));
			return menuItem;
		}
	}
}
