using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Interactivity;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.Plugins;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.UI.UserControls.Preferences
{
	/// <summary>
	/// 偏好设置 &gt; 插件（Plugins）：对比视图插件管理页（v5.0.1 起，v5.0.3 增安装/卸载）。
	///
	/// 契约：插件由 <see cref="DiffViewPluginLoader"/> 在启动期从可执行文件旁的 plugins/
	/// 目录动态加载；本页只做展示、状态切换与安装/卸载，不参与插件实例化。
	///
	/// 能力：
	/// - 列出已注册插件（按优先级）与加载失败/不兼容的条目，展示名称、插件版本、最低支持主软件版本、描述、匹配扩展名与优先级；
	/// - 启用/禁用开关：即时写入注册表并持久化（<see cref="DiffViewPluginLoader.SetPluginEnabled"/>），
	///   禁用仅退出路由，条目保留、可随时恢复；
	/// - 「安装插件...」：选择插件压缩包（zip，合集包或单插件包），由 <see cref="PluginPackageInstaller"/>
	///   解压并按 plugins/&lt;AssemblyName&gt;/ 整目录安装后重新加载；
	/// - 「卸载选中」：勾选若干插件批量卸载（<see cref="PluginUninstaller"/> 递归删除其插件目录），
	///   内置插件自 v5.1.0 起同样可卸载（卸载后可从插件仓重装）；
	/// - 「重新加载插件」：重建注册表并重扫描 plugins/ 目录，无需重启 ForkPlus；
	/// - 「打开插件目录」「下载最新插件」：定位插件目录 / 直达插件发布页；
	/// - 「全部启用/禁用」总开关（v5.3.1）：位于页眉右侧，作用于全部插件，
	///   开 = 一键启用全部可切换插件，关 = 一键禁用；部分启用时显示「部分启用」，
	///   点击一键全部启用。
	/// - v5.6.4：自定义后缀绑定、手动优先级调整与「重置为默认」；所有改动前弹窗二次确认。
	///
	/// </summary>
	public partial class PluginsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private DiffViewPluginInfo[] _infos = Array.Empty<DiffViewPluginInfo>();

		/// <summary>当前勾选（待卸载）的插件 Id。</summary>
		private readonly HashSet<string> _checkedIds = new HashSet<string>();

		/// <summary>当前列表中可勾选（可卸载）的行复选框。</summary>
		private readonly List<CheckBox> _rowCheckboxes = new List<CheckBox>();

		private int _checkableCount;

		/// <summary>批量修改勾选状态时抑制单行/全选事件回环。</summary>
		private bool _syncingSelection;

		/// <summary>v5.2.2：当前搜索词（原样保存，匹配时 Trim；空 = 不过滤）。</summary>
		private string _searchFilter = string.Empty;

		/// <summary>v5.3.1：批量同步「全部启用/禁用」总开关状态时抑制事件回环。</summary>
		private bool _syncingMasterToggle;

		public PluginsUserControl()
		{
			InitializeComponent();
		}

		public void Initialize(ForkPlusDialogWindow parentWindow)
		{
			LoadPlugins();
		}

		public void ApplyLocalization()
		{
			SetStatus(string.Empty);
			LoadPlugins();
		}

		/// <summary>v5.6.4：填充「自定义后缀」目标插件下拉框，尽量保留当前选择。</summary>
		private void PopulateCustomPluginComboBox(DiffViewPluginInfo[] infos)
		{
			string selectedId = (CustomPluginComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
			CustomPluginComboBox.Items.Clear();
			foreach (DiffViewPluginInfo info in infos)
			{
				if (!info.CanToggle)
				{
					continue;
				}
				var item = new ComboBoxItem
				{
					Content = info.Name,
					Tag = info.Id
				};
				ToolTip.SetTip(item, info.Name + " · " + info.Id);
				CustomPluginComboBox.Items.Add(item);
				if (string.Equals(info.Id, selectedId, StringComparison.OrdinalIgnoreCase))
				{
					CustomPluginComboBox.SelectedItem = item;
				}
			}
			if (CustomPluginComboBox.SelectedItem == null && CustomPluginComboBox.Items.Count > 0)
			{
				CustomPluginComboBox.SelectedIndex = 0;
			}
			CustomExtensionTextBox.IsEnabled = CustomPluginComboBox.IsEnabled = CustomPluginComboBox.Items.Count > 0;
			AddCustomExtensionButton.IsEnabled = CustomPluginComboBox.Items.Count > 0;
		}

		/// <summary>v5.6.4：所有自定义改动前的二次确认弹窗。</summary>
		private bool ConfirmChange(string title, string message, string action, bool destructive = false)
		{
			var dialog = new MessageBoxWindow(title, message, action, showWarningIcon: true);
			if (destructive) dialog.AsDestructive();
			return dialog.ShowDialog() == true;
		}

		private void AddCustomExtensionButton_Click(object sender, RoutedEventArgs e)
		{
			if (!(CustomPluginComboBox.SelectedItem is ComboBoxItem item) || !(item.Tag is string pluginId))
			{
				return;
			}
			string extension = (CustomExtensionTextBox.Text ?? string.Empty).Trim();
			if (string.IsNullOrEmpty(extension))
			{
				SetStatus(Current("Enter a custom extension, e.g. .foo."));
				return;
			}
			string normalized = DiffViewPluginRegistry.NormalizeExtension(extension);
			if (string.IsNullOrEmpty(normalized) || normalized == "." || normalized == "*")
			{
				SetStatus(Current("Invalid extension. Use the format .foo."));
				return;
			}
			if (!ConfirmChange("Add custom extension",
				FormatCurrent("Assign {0} to {1}? This overrides the file types in the plugin manifest.", normalized, pluginId), "Add"))
			{
				return;
			}
			DiffViewPluginLoader.SetCustomExtension(pluginId, normalized);
			CustomExtensionTextBox.Text = string.Empty;
			LoadPlugins();
			SetStatus(FormatCurrent("Assigned {0} to {1}.", normalized, pluginId));
		}

		private void ResetCustomizationsButton_Click(object sender, RoutedEventArgs e)
		{
			if (!ConfirmChange("Reset plugin settings",
				Current("Remove all custom extensions and priorities and restore plugin defaults?"), "Reset", destructive: true))
			{
				return;
			}
			DiffViewPluginLoader.ResetPluginCustomizations();
			LoadPlugins();
			SetStatus(Current("Plugin defaults restored."));
		}

		private void RemoveCustomExtension(string pluginId, string extension)
		{
			if (!ConfirmChange("Remove custom extension",
				FormatCurrent("Remove {1} from {0} and restore the default file types?", pluginId, extension), "Remove", destructive: true))
			{
				return;
			}
			DiffViewPluginLoader.RemoveCustomExtension(extension);
			LoadPlugins();
			SetStatus(FormatCurrent("Removed {1} from {0}.", pluginId, extension));
		}

		private void AdjustPriority(string pluginId, int newPriority)
		{
			if (!ConfirmChange("Change plugin priority",
				FormatCurrent("Set the priority of {0} to {1}? This changes the order for plugins that match the same extension.", pluginId, newPriority), "Apply"))
			{
				return;
			}
			DiffViewPluginLoader.SetPriorityOverride(pluginId, newPriority);
			LoadPlugins();
			SetStatus(FormatCurrent("Priority of {0} set to {1}.", pluginId, newPriority));
		}

		private void ResetPriority(string pluginId)
		{
			if (!ConfirmChange("Reset plugin priority",
				FormatCurrent("Restore the default priority of {0}?", pluginId), "Reset"))
			{
				return;
			}
			DiffViewPluginLoader.RemovePriorityOverride(pluginId);
			LoadPlugins();
			SetStatus(FormatCurrent("Default priority restored for {0}.", pluginId));
		}

		private void LoadPlugins()
		{
			_infos = DiffViewPluginLoader.GetPluginInfos();
			PopulateCustomPluginComboBox(_infos);
			SyncMasterToggleState();
			RenderFilteredPlugins();
		}

		private void RenderFilteredPlugins()
		{
			_syncingSelection = true;
			SelectAllCheckBox.IsChecked = false;
			_syncingSelection = false;
			_checkedIds.Clear();
			_rowCheckboxes.Clear();
			_checkableCount = 0;
			PluginsListPanel.Children.Clear();
			foreach (var info in _infos)
			{
				if (!MatchesPluginFilter(info, _searchFilter)) continue;
				if (info.CanUninstall) _checkableCount++;
				PluginsListPanel.Children.Add(BuildPluginRow(info));
			}
			int visible = PluginsListPanel.Children.Count;
			PluginCount.Text = visible == _infos.Length ? visible.ToString() : $"{visible} / {_infos.Length}";
			if (visible == 0)
			{
				PluginsListPanel.Children.Add(new TextBlock
				{
					Classes = { "detail" },
					Text = _infos.Length == 0 ? Current("No plugins installed. Install a ZIP or reload the plugin folder.") : Current("No matches"),
					TextAlignment = TextAlignment.Center,
					Margin = new Thickness(16, 36)
				});
			}
			SelectAllCheckBox.IsEnabled = _checkableCount > 0;
			UpdateUninstallButton();
		}

		/// <summary>
		/// v5.3.1：根据当前全部插件的状态同步「全部启用/禁用」总开关——
		/// 可切换插件全部启用时勾选、全部禁用（或没有可切换插件）时不勾、部分启用时半选（null）；
		/// 没有可切换插件时总开关整体禁用。Avalonia ToggleSwitch 没有 null 的独立视觉
		/// （Fluent 主题只样式化 :checked / :unchecked），半选会按未勾选外观渲染，故此时把
		/// OffContent 动态换成「部分启用」，避免被误读成「已全部禁用」。批量同步期间抑制事件回环。
		/// </summary>
		private void SyncMasterToggleState()
		{
			int toggleable = 0;
			int enabledCount = 0;
			foreach (DiffViewPluginInfo info in _infos)
			{
				if (!info.CanToggle)
				{
					continue;
				}
				toggleable++;
				if (info.Status == DiffViewPluginStatus.Enabled)
				{
					enabledCount++;
				}
			}
			bool? masterState;
			if (toggleable == 0 || enabledCount == 0)
			{
				masterState = false;
			}
			else if (enabledCount == toggleable)
			{
				masterState = true;
			}
			else
			{
				masterState = null;
			}
			_syncingMasterToggle = true;
			MasterToggleSwitch.IsChecked = masterState;
			MasterToggleSwitch.OnContent = Current("All enabled");
			MasterToggleSwitch.OffContent = Current(masterState == null ? "Partially enabled" : "All disabled");
			_syncingMasterToggle = false;
			MasterToggleSwitch.IsEnabled = toggleable > 0;
		}

		/// <summary>
		/// v5.3.1：「全部启用/禁用」总开关——开 = 一键启用全部可切换插件，关 = 一键禁用；
		/// 部分启用（半选）时点击视为开。逐个写入注册表并持久化（跳过已处于目标状态的插件），
		/// 随后重建列表刷新各行开关与总开关状态。作用范围为全部可切换插件（不受搜索过滤影响）。
		/// </summary>
		private void MasterToggleSwitch_Changed(object sender, RoutedEventArgs e)
		{
			if (_syncingMasterToggle)
			{
				return;
			}
			bool enableAll = MasterToggleSwitch.IsChecked.GetValueOrDefault();
			foreach (DiffViewPluginInfo info in _infos)
			{
				if (info.CanToggle && (info.Status == DiffViewPluginStatus.Enabled) != enableAll)
				{
					DiffViewPluginLoader.SetPluginEnabled(info.Id, enableAll);
				}
			}
			LoadPlugins();
			SetStatus(Current(enableAll ? "All plugins enabled." : "All plugins disabled."));
		}

		/// <summary>
		/// v5.2.2：插件搜索过滤——按名称、描述与匹配扩展名（对每个扩展名单独匹配）做
		/// 不区分大小写的子串匹配（名称/描述已按宿主语言本地化，搜索词大小写不敏感）。
		/// 空白搜索词视为匹配全部；搜索扩展名时带不带点均可（".png"/"png" 命中同一条）。
		/// internal static 供回归测试直接用 <see cref="DiffViewPluginInfo"/> 样例验证，
		/// 不依赖 Headless 与真实 plugins/ 目录。
		/// </summary>
		internal static bool MatchesPluginFilter(DiffViewPluginInfo info, string filter)
		{
			string query = filter?.Trim();
			if (string.IsNullOrEmpty(query))
			{
				return true;
			}
			if (info.Name != null && info.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (info.Description != null && info.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			foreach (string extension in info.FileExtensions)
			{
				if (extension != null && extension.Contains(query, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			_searchFilter = SearchBox.Text ?? string.Empty;
			RenderFilteredPlugins();
		}

		private static TextBlock Metadata(string text)
		{
			var label = new TextBlock { Classes = { "meta" }, Text = text };
			ToolTip.SetTip(label, text);
			return label;
		}

		private static Button SmallAction(string label, string hint, Action invoke)
		{
			var button = new Button { Classes = { "compact" }, Content = label };
			ToolTip.SetTip(button, hint);
			global::Avalonia.Automation.AutomationProperties.SetName(button, hint);
			button.Click += (_, _) => invoke();
			return button;
		}

		private Control BuildPluginRow(DiffViewPluginInfo info)
		{
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
			var row = new Border { Classes = { "plugin" }, Child = grid };
			var checkbox = BuildUninstallCheckbox(info);
			grid.Children.Add(checkbox);
			if (checkbox is CheckBox check)
			{
				global::Avalonia.Automation.AutomationProperties.SetName(check, info.Name);
				check.IsCheckedChanged += (_, _) => row.Classes.Set("marked", check.IsChecked == true);
			}
			var title = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 0, 12, 0) };
			Grid.SetColumn(title, 1);
			grid.Children.Add(title);
			if (info.IsBuiltIn)
				title.Children.Add(new Border { Classes = { "tag" }, Margin = new Thickness(0, 0, 7, 0), Child = Metadata(Current("Built-in")) });
			var name = new TextBlock
			{
				Text = info.Name, FontSize = 14, FontWeight = FontWeight.SemiBold,
				TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
			};
			ToolTip.SetTip(name, string.Join(Environment.NewLine, new[] { info.Name, info.Id, info.SourceDirectory }.Where(x => !string.IsNullOrEmpty(x))));
			Grid.SetColumn(name, 1);
			title.Children.Add(name);
			if (info.Status != DiffViewPluginStatus.Failed)
			{
				string version = string.IsNullOrWhiteSpace(info.Version) || info.Version == "—" ? "—" : "v" + info.Version.TrimStart('v', 'V');
				string host = string.IsNullOrWhiteSpace(info.MinHostVersion) ? "—" : info.MinHostVersion;
				var metadata = Metadata(version + "   ·   ForkPlus ≥ " + host);
				metadata.MaxWidth = 200;
				metadata.Margin = new Thickness(8, 0, 0, 0);
				Grid.SetColumn(metadata, 2);
				title.Children.Add(metadata);
			}
			Control action = BuildPluginAction(info);
			Grid.SetColumn(action, 2);
			grid.Children.Add(action);
			var details = new StackPanel { Spacing = 4, Margin = new Thickness(0, 2, 0, 0) };
			Grid.SetRow(details, 1);
			Grid.SetColumn(details, 1);
			Grid.SetColumnSpan(details, 2);
			grid.Children.Add(details);
			if (!string.IsNullOrWhiteSpace(info.Description))
			{
				var description = new TextBlock { Classes = { "detail" }, Text = info.Description, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
				ToolTip.SetTip(description, info.Description);
				details.Children.Add(description);
			}
			if (!string.IsNullOrEmpty(info.Error))
				details.Children.Add(new TextBlock { Classes = { "detail" }, Text = info.Error });
			if (info.Status == DiffViewPluginStatus.Failed) return row;

			var options = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
			string extensions = info.FileExtensions.Count == 0 ? "—" : string.Join(", ", info.FileExtensions);
			options.Children.Add(Metadata(extensions));
			var priority = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
			Grid.SetColumn(priority, 1);
			options.Children.Add(priority);
			priority.Children.Add(Metadata(FormatCurrent("Priority {0}", info.Priority)));
			details.Children.Add(options);
			if (!info.CanToggle) return row;
			var raise = SmallAction("+", Current("Increase priority"), () => AdjustPriority(info.Id, info.Priority + 1));
			var lower = SmallAction("−", Current("Decrease priority"), () => AdjustPriority(info.Id, info.Priority - 1));
			raise.IsEnabled = info.Priority < int.MaxValue;
			lower.IsEnabled = info.Priority > int.MinValue;
			priority.Children.Add(lower);
			priority.Children.Add(raise);
			if (DiffViewPluginLoader.GetPriorityOverride(info.Id).HasValue)
				priority.Children.Add(SmallAction(Current("Reset"), Current("Reset to default"), () => ResetPriority(info.Id)));

			var custom = DiffViewPluginLoader.GetCustomExtensions(info.Id);
			if (custom.Length > 0)
			{
				var bindings = new WrapPanel();
				bindings.Children.Add(Metadata(Current("Custom extensions")));
				foreach (string extension in custom)
				{
					var remove = SmallAction(extension + " ×", Current("Remove") + " " + extension, () => RemoveCustomExtension(info.Id, extension));
					remove.MaxWidth = 200;
					bindings.Children.Add(remove);
				}
				details.Children.Add(bindings);
			}
			return row;
		}

		/// <summary>卸载勾选框：可卸载插件为可用复选框，其余（加载失败的坏条目）留空。</summary>
		private Control BuildUninstallCheckbox(DiffViewPluginInfo info)
		{
			if (info.CanUninstall)
			{
				CheckBox checkbox = new CheckBox
				{
					IsChecked = _checkedIds.Contains(info.Id),
					Tag = info.Id,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0, 0, 8, 0)
				};
				checkbox.IsCheckedChanged += RowCheckBox_Changed;
				_rowCheckboxes.Add(checkbox);
				if (info.IsBuiltIn)
				{
					ToolTip.SetTip(checkbox, Current("Uninstalling removes the entire plugin folder."));
				}
				return checkbox;
			}
			return new Border { Margin = new Thickness(0, 0, 8, 0) };
		}

		private void RowCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (_syncingSelection)
			{
				return;
			}
			if (!(sender is CheckBox checkbox) || !(checkbox.Tag is string pluginId))
			{
				return;
			}
			if (checkbox.IsChecked.GetValueOrDefault())
			{
				_checkedIds.Add(pluginId);
			}
			else
			{
				_checkedIds.Remove(pluginId);
			}
			UpdateSelectAllState();
			UpdateUninstallButton();
		}

		private void SelectAllCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (_syncingSelection)
			{
				return;
			}
			bool selectAll = SelectAllCheckBox.IsChecked.GetValueOrDefault();
			_syncingSelection = true;
			foreach (CheckBox checkbox in _rowCheckboxes)
			{
				checkbox.IsChecked = selectAll;
			}
			_syncingSelection = false;
			_checkedIds.Clear();
			if (selectAll)
			{
				foreach (CheckBox checkbox in _rowCheckboxes)
				{
					if (checkbox.Tag is string pluginId)
					{
						_checkedIds.Add(pluginId);
					}
				}
			}
			UpdateUninstallButton();
		}

		private void UpdateSelectAllState()
		{
			_syncingSelection = true;
			SelectAllCheckBox.IsChecked = _checkableCount > 0 && _checkedIds.Count >= _checkableCount;
			_syncingSelection = false;
		}

		private void UpdateUninstallButton()
		{
			int count = _checkedIds.Count;
			UninstallButton.IsEnabled = count > 0;
			UninstallButton.Content = Current("Uninstall selected") + (count > 0 ? $" ({count})" : "");
		}

		private Control BuildPluginAction(DiffViewPluginInfo info)
		{
			if (!info.CanToggle)
			{
				return new TextBlock
				{
					Text = Current(info.Status == DiffViewPluginStatus.Incompatible ? "Incompatible" : "Unavailable"),
					FontSize = 12,
					FontWeight = FontWeight.SemiBold,
					VerticalAlignment = VerticalAlignment.Center
				};
			}
			ToggleSwitch toggle = new ToggleSwitch
			{
				IsChecked = info.Status == DiffViewPluginStatus.Enabled,
				Tag = info.Id,
				OnContent = Current("Enabled"),
				OffContent = Current("Disabled"),
				VerticalAlignment = VerticalAlignment.Center
			};
			// 先赋初值再订阅事件，避免装配期触发 handler 造成回写。
			toggle.IsCheckedChanged += PluginToggle_Changed;
			return toggle;
		}

		private void PluginToggle_Changed(object sender, RoutedEventArgs e)
		{
			if (!(sender is ToggleSwitch toggle) || !(toggle.Tag is string pluginId))
			{
				return;
			}
			bool enabled = toggle.IsChecked.GetValueOrDefault();
			// 即时生效并持久化（禁用仅退出路由，插件条目保留）；随后重建列表刷新视觉状态。
			DiffViewPluginLoader.SetPluginEnabled(pluginId, enabled);
			LoadPlugins();
			SetStatus(FormatCurrent(enabled ? "Enabled {0}." : "Disabled {0}.", pluginId));
		}

		private void InstallButton_Click(object sender, RoutedEventArgs e)
		{
			Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = Current("Zip archive (*.zip)") + "|*.zip|" + Current("All files (*.*)") + "|*.*",
				Title = Current("Select plugin archive")
			};
			if (dialog.ShowDialog() != true)
			{
				return;
			}
			PluginInstallResult result = PluginPackageInstaller.InstallFromZip(dialog.FileName);
			if (!result.Success)
			{
				SetStatus(FormatCurrent("Installation failed: {0}", result.Error));
				return;
			}
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			string message = FormatCurrent("Files copied: {0}.", result.CopiedFiles);
			if (result.SkippedSharedAssemblies > 0)
			{
				message += " " + FormatCurrent("Skipped shared assemblies: {0}.", result.SkippedSharedAssemblies);
			}
			message += " " + FormatCurrent("Registered plugins: {0}.", DiffViewPluginLoader.RegisteredCount);
			if (result.RejectedReasons.Count > 0)
			{
				message += " " + FormatCurrent("Skipped {0} incompatible plugins: {1}", result.RejectedReasons.Count, string.Join(", ", result.RejectedReasons));
			}
			if (result.LockedFiles.Count > 0)
			{
				message += " " + FormatCurrent("Files in use: {0}. Close ForkPlus and try again.", result.LockedFiles.Count);
			}
			SetStatus(message);
		}

		private void UninstallButton_Click(object sender, RoutedEventArgs e)
		{
			if (_checkedIds.Count == 0)
			{
				return;
			}
			string[] pluginIds = _checkedIds.ToArray();
			bool? confirmed = new MessageBoxWindow(
				"Uninstall plugins",
				FormatCurrent("Uninstall {0} plugins and delete their folders? You will need to reinstall them to use them again.", pluginIds.Length),
				"Uninstall",
				"Cancel",
				showCancelButton: true,
				showWarningIcon: true).WithTargets(pluginIds).AsDestructive().ShowDialog();
			if (confirmed != true)
			{
				return;
			}
			PluginUninstallResult result = PluginUninstaller.Uninstall(pluginIds);
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			string message = FormatCurrent("Plugins removed: {0}.", result.RemovedIds.Count);
			if (result.NotFoundIds.Count > 0)
			{
				message += " " + FormatCurrent("Missing plugin folders: {0}.", result.NotFoundIds.Count);
			}
			if (result.HasPendingRestart)
			{
				message += " " + Current("Folders in use will be deleted on next launch.");
			}
			SetStatus(message);
		}

		private void ReloadButton_Click(object sender, RoutedEventArgs e)
		{
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			int count = DiffViewPluginLoader.RegisteredCount;
			SetStatus(FormatCurrent("Plugins reloaded. Registered: {0}.", count));
		}

		private void OpenDirectoryButton_Click(object sender, RoutedEventArgs e)
		{
			string directory = DiffViewPluginLoader.EnsurePluginDirectory();
			FileHelper.OpenInWindowsExplorer(directory);
		}

		private void SetStatus(string message)
		{
			StatusTextBlock.Text = message ?? string.Empty;
			StatusTextBlock.IsVisible = !string.IsNullOrWhiteSpace(message);
			ToolTip.SetTip(StatusTextBlock, message);
		}
	}
}
