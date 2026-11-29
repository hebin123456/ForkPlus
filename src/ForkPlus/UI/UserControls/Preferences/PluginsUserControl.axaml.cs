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
	/// - 「全部启用/禁用」总开关（v5.3.1）：位于列表右上角（与「全选」同一行），
	///   开 = 一键启用全部可切换插件，关 = 一键禁用；部分启用时显示「部分启用」，
	///   点击一键全部启用。
	/// - v5.6.4：自定义后缀绑定、手动优先级调整与「重置为默认」；所有改动前弹窗二次确认。
	///
	/// 本页文案固定中文，元数据国际化留待后续版本（插件名称/描述已按宿主语言本地化）。
	/// </summary>
	public partial class PluginsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private ForkPlusDialogWindow _parentWindow;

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
			_parentWindow = parentWindow;
			LoadPlugins();
		}

		public void ApplyLocalization()
		{
			// 本页文案固定中文，元数据国际化留待后续版本；此处仅重建动态行。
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
					Content = info.Name + "（" + info.Id + "）",
					Tag = info.Id
				};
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
			CustomPluginComboBox.IsEnabled = CustomPluginComboBox.Items.Count > 0;
			AddCustomExtensionButton.IsEnabled = CustomPluginComboBox.Items.Count > 0;
		}

		/// <summary>v5.6.4：所有自定义改动前的二次确认弹窗。</summary>
		private bool ConfirmChange(string title, string message)
		{
			bool? confirmed = new MessageBoxWindow(
				title,
				message,
				"确定",
				"取消",
				showCancelButton: true,
				showWarningIcon: true).ShowDialog();
			return confirmed == true;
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
				SetStatus("请输入自定义后缀，例如 .foo。");
				return;
			}
			string normalized = DiffViewPluginRegistry.NormalizeExtension(extension);
			if (string.IsNullOrEmpty(normalized) || normalized == "." || normalized == "*")
			{
				SetStatus("后缀无效：请输入形如 .foo 的文件后缀。");
				return;
			}
			if (!ConfirmChange("确认添加自定义后缀",
				"将后缀 " + normalized + " 绑定给插件 " + pluginId + "，覆盖插件清单声明的匹配范围。\n\n是否继续？"))
			{
				return;
			}
			DiffViewPluginLoader.SetCustomExtension(pluginId, normalized);
			CustomExtensionTextBox.Text = string.Empty;
			LoadPlugins();
			SetStatus("已为插件 " + pluginId + " 添加自定义后缀 " + normalized + "。");
		}

		private void ResetCustomizationsButton_Click(object sender, RoutedEventArgs e)
		{
			if (!ConfirmChange("确认重置插件配置",
				"将清空所有插件的自定义后缀与优先级覆盖，恢复插件清单默认配置。\n\n是否继续？"))
			{
				return;
			}
			DiffViewPluginLoader.ResetPluginCustomizations();
			LoadPlugins();
			SetStatus("已重置为插件清单默认配置。");
		}

		private void RemoveCustomExtension(string pluginId, string extension)
		{
			if (!ConfirmChange("确认移除自定义后缀",
				"将移除插件 " + pluginId + " 的自定义后缀 " + extension + "，恢复清单默认匹配范围。\n\n是否继续？"))
			{
				return;
			}
			DiffViewPluginLoader.RemoveCustomExtension(extension);
			LoadPlugins();
			SetStatus("已移除插件 " + pluginId + " 的自定义后缀 " + extension + "。");
		}

		private void AdjustPriority(string pluginId, int newPriority)
		{
			if (!ConfirmChange("确认调整插件优先级",
				"将插件 " + pluginId + " 的优先级调整为 " + newPriority + "，这会影响同一文件后缀的插件匹配顺序。\n\n是否继续？"))
			{
				return;
			}
			DiffViewPluginLoader.SetPriorityOverride(pluginId, newPriority);
			LoadPlugins();
			SetStatus("已将插件 " + pluginId + " 的优先级调整为 " + newPriority + "。");
		}

		private void ResetPriority(string pluginId)
		{
			if (!ConfirmChange("确认恢复默认优先级",
				"将移除插件 " + pluginId + " 的优先级覆盖，恢复插件清单声明的优先级。\n\n是否继续？"))
			{
				return;
			}
			DiffViewPluginLoader.RemovePriorityOverride(pluginId);
			LoadPlugins();
			SetStatus("已将插件 " + pluginId + " 的优先级恢复为清单默认值。");
		}

		private void LoadPlugins()
		{
			_syncingSelection = true;
			SelectAllCheckBox.IsChecked = false;
			_syncingSelection = false;
			_checkedIds.Clear();
			_rowCheckboxes.Clear();
			_checkableCount = 0;
			PluginsListPanel.Children.Clear();
			DiffViewPluginInfo[] infos = DiffViewPluginLoader.GetPluginInfos();
			PopulateCustomPluginComboBox(infos);
			if (infos.Length == 0)
			{
				PluginsListPanel.Children.Add(new TextBlock
				{
					Text = "未发现插件。可点击「安装插件...」安装插件压缩包，或把插件放入 plugins/<插件目录>/（含 plugin.json 清单）后点击「重新加载插件」。",
					FontSize = 13,
					Opacity = 0.7,
					Margin = new Thickness(0, 4, 0, 4)
				});
			}
			else
			{
				// v5.2.2：按搜索词过滤（名称 / 描述 / 匹配扩展名）；过滤后无匹配时给空态提示。
				int visibleCount = 0;
				foreach (DiffViewPluginInfo info in infos)
				{
					if (!MatchesPluginFilter(info, _searchFilter))
					{
						continue;
					}
					if (info.CanUninstall)
					{
						_checkableCount++;
					}
					PluginsListPanel.Children.Add(BuildPluginRow(info));
					visibleCount++;
				}
				if (visibleCount == 0)
				{
					PluginsListPanel.Children.Add(new TextBlock
					{
						Text = "没有插件匹配搜索词：" + _searchFilter.Trim() + "。",
						FontSize = 13,
						Opacity = 0.7,
						Margin = new Thickness(0, 4, 0, 4)
					});
				}
			}
			SelectAllCheckBox.IsEnabled = _checkableCount > 0;
			UpdateUninstallButton();
			// v5.3.1：列表重建后按各插件当前状态同步总开关（全启用勾选 / 全禁用不勾 / 部分启用显示「部分启用」）。
			SyncMasterToggleState();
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
			foreach (DiffViewPluginInfo info in DiffViewPluginLoader.GetPluginInfos())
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
			MasterToggleSwitch.OffContent = masterState == null ? "部分启用" : "全部禁用";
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
			foreach (DiffViewPluginInfo info in DiffViewPluginLoader.GetPluginInfos())
			{
				if (info.CanToggle && (info.Status == DiffViewPluginStatus.Enabled) != enableAll)
				{
					DiffViewPluginLoader.SetPluginEnabled(info.Id, enableAll);
				}
			}
			LoadPlugins();
			SetStatus(enableAll ? "已启用全部插件。" : "已禁用全部插件。");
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
			LoadPlugins();
		}

		private Control BuildPluginRow(DiffViewPluginInfo info)
		{
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			Control checkbox = BuildUninstallCheckbox(info);
			Grid.SetColumn(checkbox, 0);
			grid.Children.Add(checkbox);

			StackPanel details = new StackPanel();
			StackPanel title = new StackPanel { Orientation = Orientation.Horizontal };
			title.Children.Add(new TextBlock
			{
				Text = info.Name,
				FontSize = 13,
				FontWeight = FontWeight.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			});
			if (info.IsBuiltIn)
			{
				title.Children.Add(new TextBlock
				{
					Text = "内置",
					FontSize = 11,
					Opacity = 0.6,
					Margin = new Thickness(8, 0, 0, 0),
					VerticalAlignment = VerticalAlignment.Center
				});
			}
			details.Children.Add(title);

			// v5.1.0：插件自身版本与最低支持主软件版本（清单值，缺失时为 "—"）。
			string minHost = string.IsNullOrWhiteSpace(info.MinHostVersion) ? "—" : info.MinHostVersion;
			string version = string.IsNullOrWhiteSpace(info.Version) ? "—" : info.Version;
			details.Children.Add(new TextBlock
			{
				Text = "插件版本：v" + version + "　最低支持主软件版本：" + minHost,
				FontSize = 11,
				Opacity = 0.7,
				Margin = new Thickness(0, 3, 0, 0)
			});

			if (!string.IsNullOrWhiteSpace(info.Description))
			{
				details.Children.Add(new TextBlock
				{
					Text = info.Description,
					FontSize = 12,
					Opacity = 0.75,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0, 3, 12, 0)
				});
			}

			string extensions = info.FileExtensions.Count == 0 ? "—" : string.Join(", ", info.FileExtensions);
			details.Children.Add(new TextBlock
			{
				Text = "匹配扩展名：" + extensions,
				FontSize = 11,
				Opacity = 0.55,
				Margin = new Thickness(0, 3, 0, 0)
			});

			if (info.CanToggle)
			{
				// v5.6.4：自定义后缀列表（可单个移除，移除前二次确认）。
				var customPanel = new WrapPanel
				{
					Orientation = Orientation.Horizontal,
					Margin = new Thickness(0, 3, 0, 0)
				};
				customPanel.Children.Add(new TextBlock
				{
					Text = "自定义后缀：",
					FontSize = 11,
					Opacity = 0.55,
					VerticalAlignment = VerticalAlignment.Center
				});
				string[] customExtensions = DiffViewPluginLoader.GetCustomExtensions(info.Id);
				if (customExtensions.Length == 0)
				{
					customPanel.Children.Add(new TextBlock
					{
						Text = "无",
						FontSize = 11,
						Opacity = 0.45,
						VerticalAlignment = VerticalAlignment.Center
					});
				}
				else
				{
					foreach (string extension in customExtensions)
					{
						Button remove = new Button
						{
							Content = extension + " ×",
							FontSize = 11,
							Padding = new Thickness(6, 0, 6, 0),
							Margin = new Thickness(4, 0, 0, 0),
							VerticalAlignment = VerticalAlignment.Center
						};
						ToolTip.SetTip(remove, "移除该自定义后缀");
						remove.Click += (sender, args) => RemoveCustomExtension(info.Id, extension);
						customPanel.Children.Add(remove);
					}
				}
				details.Children.Add(customPanel);

				// v5.6.4：手动优先级（提高 / 降低 / 恢复默认，调整前二次确认）。
				int? priorityOverride = DiffViewPluginLoader.GetPriorityOverride(info.Id);
				var priorityPanel = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Margin = new Thickness(0, 3, 0, 0)
				};
				priorityPanel.Children.Add(new TextBlock
				{
					Text = "优先级：" + info.Priority + (priorityOverride.HasValue ? "（已手动调整）" : ""),
					FontSize = 11,
					Opacity = 0.55,
					VerticalAlignment = VerticalAlignment.Center
				});
				Button raise = new Button
				{
					Content = "提高",
					FontSize = 11,
					Padding = new Thickness(6, 0, 6, 0),
					Margin = new Thickness(8, 0, 0, 0),
					VerticalAlignment = VerticalAlignment.Center
				};
				ToolTip.SetTip(raise, "优先级 +1，更早参与同后缀匹配");
				raise.Click += (sender, args) => AdjustPriority(info.Id, info.Priority + 1);
				priorityPanel.Children.Add(raise);
				Button lower = new Button
				{
					Content = "降低",
					FontSize = 11,
					Padding = new Thickness(6, 0, 6, 0),
					Margin = new Thickness(4, 0, 0, 0),
					VerticalAlignment = VerticalAlignment.Center
				};
				ToolTip.SetTip(lower, "优先级 -1，更晚参与同后缀匹配");
				lower.Click += (sender, args) => AdjustPriority(info.Id, info.Priority - 1);
				priorityPanel.Children.Add(lower);
				if (priorityOverride.HasValue)
				{
					Button defaultPriority = new Button
					{
						Content = "恢复默认",
						FontSize = 11,
						Padding = new Thickness(6, 0, 6, 0),
						Margin = new Thickness(4, 0, 0, 0),
						VerticalAlignment = VerticalAlignment.Center
					};
					ToolTip.SetTip(defaultPriority, "移除手动优先级覆盖，恢复插件清单默认值");
					defaultPriority.Click += (sender, args) => ResetPriority(info.Id);
					priorityPanel.Children.Add(defaultPriority);
				}
				details.Children.Add(priorityPanel);
			}
			else
			{
				details.Children.Add(new TextBlock
				{
					Text = "优先级：" + info.Priority,
					FontSize = 11,
					Opacity = 0.55,
					Margin = new Thickness(0, 3, 0, 0)
				});
			}

			if (info.Status == DiffViewPluginStatus.Failed)
			{
				details.Children.Add(new TextBlock
				{
					Text = "加载失败：" + info.Error,
					FontSize = 11,
					Foreground = Brushes.OrangeRed,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0, 3, 0, 0)
				});
			}
			else if (info.Status == DiffViewPluginStatus.Incompatible)
			{
				details.Children.Add(new TextBlock
				{
					Text = "与当前主软件版本不兼容：" + info.Error,
					FontSize = 11,
					Foreground = Brushes.OrangeRed,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0, 3, 0, 0)
				});
			}
			Grid.SetColumn(details, 1);
			grid.Children.Add(details);

			Control action = BuildPluginAction(info);
			Grid.SetColumn(action, 2);
			grid.Children.Add(action);

			return new Border
			{
				BorderBrush = new SolidColorBrush(Color.Parse("#22000000")),
				BorderThickness = new Thickness(0, 0, 0, 1),
				Padding = new Thickness(0, 8, 0, 8),
				Child = grid
			};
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
					ToolTip.SetTip(checkbox, "内置插件，可卸载（卸载后可从插件仓下载对应插件包重装）");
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
			UninstallButton.Content = count > 0 ? $"卸载选中（{count}）" : "卸载选中";
		}

		private Control BuildPluginAction(DiffViewPluginInfo info)
		{
			if (!info.CanToggle)
			{
				return new TextBlock
				{
					Text = info.Status == DiffViewPluginStatus.Incompatible ? "不兼容" : "不可用",
					FontSize = 12,
					Opacity = 0.6,
					VerticalAlignment = VerticalAlignment.Center
				};
			}
			ToggleSwitch toggle = new ToggleSwitch
			{
				IsChecked = info.Status == DiffViewPluginStatus.Enabled,
				Tag = info.Id,
				OnContent = "启用",
				OffContent = "禁用",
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
			SetStatus("已" + (enabled ? "启用" : "禁用") + "插件：" + pluginId);
		}

		private void InstallButton_Click(object sender, RoutedEventArgs e)
		{
			Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = "插件压缩包 (*.zip)|*.zip|所有文件 (*.*)|*.*",
				Title = "选择插件压缩包"
			};
			if (dialog.ShowDialog() != true)
			{
				return;
			}
			PluginInstallResult result = PluginPackageInstaller.InstallFromZip(dialog.FileName);
			if (!result.Success)
			{
				SetStatus("安装失败：" + result.Error);
				return;
			}
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			string message = "已安装插件：复制 " + result.CopiedFiles + " 个文件";
			if (result.SkippedSharedAssemblies > 0)
			{
				message += "，跳过宿主共享程序集 " + result.SkippedSharedAssemblies + " 个";
			}
			message += "；当前共 " + DiffViewPluginLoader.RegisteredCount + " 个插件。";
			if (result.RejectedReasons.Count > 0)
			{
				message += " 跳过 " + result.RejectedReasons.Count + " 个不兼容插件：" + string.Join("；", result.RejectedReasons) + "。";
			}
			if (result.LockedFiles.Count > 0)
			{
				message += " 有 " + result.LockedFiles.Count + " 个文件被占用未能覆盖，请关闭 ForkPlus 后重试。";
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
				"确认卸载",
				"将卸载 " + pluginIds.Length + " 个插件（删除其插件目录），卸载后如需使用请重新安装。\n\n是否继续？",
				"卸载",
				"取消",
				showCancelButton: true,
				showWarningIcon: true).ShowDialog();
			if (confirmed != true)
			{
				return;
			}
			PluginUninstallResult result = PluginUninstaller.Uninstall(pluginIds);
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			string message = "已卸载 " + result.RemovedIds.Count + " 个插件。";
			if (result.NotFoundIds.Count > 0)
			{
				message += " " + result.NotFoundIds.Count + " 个未找到插件目录。";
			}
			if (result.HasPendingRestart)
			{
				message += " 部分插件目录被占用，将在下次启动完成删除。";
			}
			SetStatus(message);
		}

		private void ReloadButton_Click(object sender, RoutedEventArgs e)
		{
			DiffViewPluginLoader.Reload();
			LoadPlugins();
			int count = DiffViewPluginLoader.RegisteredCount;
			SetStatus("插件已重新加载，共 " + count + " 个注册成功。");
		}

		private void OpenDirectoryButton_Click(object sender, RoutedEventArgs e)
		{
			string directory = DiffViewPluginLoader.EnsurePluginDirectory();
			FileHelper.OpenInWindowsExplorer(directory);
		}

		private void SetStatus(string message)
		{
			StatusTextBlock.Text = message ?? string.Empty;
		}
	}
}
