using System.Collections.Generic;
using Avalonia.Controls;
using ForkPlus.Settings;
using ForkPlus.Services;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitMmSyncWindow : ForkPlusDialogWindow
	{
		public string[] SyncArgs { get; private set; }

		internal bool ReviewRequested => ReviewCheckBox.IsChecked == true;

		public int CheckoutJobs { get; private set; } = 4;

		public GitMmSyncWindow(string workspacePath)
		{
			InitializeComponent();
			base.DialogTitle = Translate("Sync git mm");
			base.DialogDescription = Translate("Sync git mm workspace");
			base.SubmitButtonTitle = Translate("Sync");
			WorkspacePathTextBlock.Text = workspacePath ?? "";
			global::Avalonia.Controls.ToolTip.SetTip(WorkspacePathTextBlock,WorkspacePathTextBlock.Text);
			global::Avalonia.Controls.ToolTip.SetTip(ForceSyncWarningImage,Translate("Discard local sync state and force git mm to resync projects."));
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			SelectCheckoutJobs(ForkPlusSettings.Default.GitMm.SyncJobs);
			SelectJobs(FetchJobsComboBox, ForkPlusSettings.Default.GitMm.GetDialogOption("sync.fetchJobs"), defaultValue: 8);
			RestoreDialogOptions();
			// Migrate ambiguous old settings to the normal mode.
			if (LocalOnlyCheckBox.IsChecked == true && NetworkOnlyCheckBox.IsChecked == true)
				LocalOnlyCheckBox.IsChecked = NetworkOnlyCheckBox.IsChecked = false;
			LocalOnlyCheckBox.IsCheckedChanged += (_, _) =>
			{
				if (LocalOnlyCheckBox.IsChecked == true) NetworkOnlyCheckBox.IsChecked = false;
			};
			NetworkOnlyCheckBox.IsCheckedChanged += (_, _) =>
			{
				if (NetworkOnlyCheckBox.IsChecked == true) LocalOnlyCheckBox.IsChecked = false;
			};
			ReviewCheckBox.IsCheckedChanged += (_, _) => SubmitButtonTitle = Translate(ReviewRequested ? "Review sync" : "Sync");
			InitializeCommandPreviewHandlers();
			SyncArgs = CreateArgs();
			RefreshCommandPreview();
			base.Loaded += delegate
			{
				Dispatcher.Post(new System.Action(RefreshCommandPreview), global::Avalonia.Threading.DispatcherPriority.Loaded);
			};
		}

		protected override void OnSubmit()
		{
			CheckoutJobs = SelectedCheckoutJobs();
			SyncArgs = CreateArgs();
			SaveDialogOptions();
			base.OnSubmit();
		}

		private string[] CreateArgs()
		{
			List<string> args = new List<string> { "sync" };
			args.Add("-J");
			args.Add(SelectedCheckoutJobs().ToString());
			args.Add("-j");
			args.Add(SelectedFetchJobs().ToString());
			// 5.6.2：根 MR id（git mm sync -s <id>）——留空 / 非法 / 0 都不加该参数
			string rootMrId = DigitsOnly(RootMrIdTextBox?.Text);
			if (int.TryParse(rootMrId, out int rootId) && rootId > 0)
			{
				args.Add("-s");
				args.Add(rootId.ToString());
			}
			if (ForceSyncCheckBox.IsChecked.GetValueOrDefault())
			{
				args.Add("--force-sync");
			}
			if (DetachCheckBox.IsChecked.GetValueOrDefault())
			{
				args.Add("-d");
			}
			if (UpdateManifestCheckBox.IsChecked.GetValueOrDefault())
			{
				args.Add("--update-manifest");
			}
			AddFlag(args, LocalOnlyCheckBox, "-l");
			AddFlag(args, NetworkOnlyCheckBox, "-n");
			AddFlag(args, FailFastCheckBox, "--fail-fast");
			AddFlag(args, AllBranchesCheckBox, "-a");
			AddFlag(args, TagsCheckBox, "--tags");
			AddFlag(args, FetchSubmodulesCheckBox, "--fetch-submodules");
			if (ForceSyncCheckBox.IsChecked != true)
			{
				AddFlag(args, ForceCheckoutCheckBox, "--force-checkout");
				AddFlag(args, ForceFetchCheckBox, "--force-fetch");
				AddFlag(args, ForceRemoveDirtyCheckBox, "--force-remove-dirty");
			}
			return args.ToArray();
		}

		private static void AddFlag(List<string> args, CheckBox checkBox, string flag)
		{
			if (checkBox.IsChecked.GetValueOrDefault())
			{
				args.Add(flag);
			}
		}

		// 5.6.2：根 MR id 输入框仅允许正整数——逐字符过滤非数字，去前导 0，
		// 非法输入当场被剔除；留空即不为命令追加 -s 参数。
		private bool _filteringRootMrId;

		private void RootMrIdTextBox_TextChanged(object sender, Avalonia.Controls.TextChangedEventArgs e)
		{
			if (_filteringRootMrId)
			{
				return;
			}
			string text = RootMrIdTextBox.Text ?? string.Empty;
			string digits = DigitsOnly(text).TrimStart('0');
			if (!string.Equals(digits, text, System.StringComparison.Ordinal))
			{
				_filteringRootMrId = true;
				int caret = System.Math.Min(RootMrIdTextBox.CaretIndex, digits.Length);
				RootMrIdTextBox.Text = digits;
				RootMrIdTextBox.CaretIndex = caret;
				_filteringRootMrId = false;
			}
			RefreshCommandPreview();
		}

		private static string DigitsOnly(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return string.Empty;
			}
			var builder = new System.Text.StringBuilder(text.Length);
			foreach (char c in text)
			{
				if (c >= '0' && c <= '9')
				{
					builder.Append(c);
				}
			}
			return builder.ToString();
		}

		private void SelectCheckoutJobs(string value)
		{
			SelectJobs(CheckoutJobsComboBox, value, defaultValue: 4);
		}

		private static void SelectJobs(ComboBox comboBox, string value, int defaultValue)
		{
			int jobs = defaultValue;
			if (int.TryParse(value, out int parsedJobs))
			{
				jobs = ClampCheckoutJobs(parsedJobs);
			}
			comboBox.SelectedIndex = jobs - 1;
		}

		private int SelectedCheckoutJobs()
		{
			return SelectedJobs(CheckoutJobsComboBox, defaultValue: 4);
		}

		private int SelectedFetchJobs()
		{
			return SelectedJobs(FetchJobsComboBox, defaultValue: 8);
		}

		private static int SelectedJobs(ComboBox comboBox, int defaultValue)
		{
			if (comboBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out int jobs))
			{
				return ClampCheckoutJobs(jobs);
			}
			return defaultValue;
		}

		private static int ClampCheckoutJobs(int jobs)
		{
			return System.Math.Max(1, System.Math.Min(10, jobs));
		}

		private void RestoreDialogOptions()
		{
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			ForceSyncCheckBox.IsChecked = false;
			DetachCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.detach");
			UpdateManifestCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.updateManifest");
			LocalOnlyCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.localOnly");
			NetworkOnlyCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.networkOnly");
			FailFastCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.failFast");
			AllBranchesCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.allBranches");
			TagsCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.tags");
			FetchSubmodulesCheckBox.IsChecked = IsDialogOptionChecked(settings, "sync.fetchSubmodules");
			ForceCheckoutCheckBox.IsChecked = false;
			ForceFetchCheckBox.IsChecked = false;
			ForceRemoveDirtyCheckBox.IsChecked = false;
		}

		private static bool IsDialogOptionChecked(ForkPlusSettings.GitMmSettings settings, string key)
		{
			return string.Equals(settings.GetDialogOption(key), "true", System.StringComparison.OrdinalIgnoreCase);
		}

		private void SaveDialogOptions()
		{
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			Dictionary<string, string> dialogOptions = new Dictionary<string, string>(settings.DialogOptions, System.StringComparer.OrdinalIgnoreCase);
			dialogOptions["sync.fetchJobs"] = SelectedFetchJobs().ToString();
			dialogOptions.Remove("sync.forceSync");
			SaveCheckBox(dialogOptions, "sync.detach", DetachCheckBox);
			SaveCheckBox(dialogOptions, "sync.updateManifest", UpdateManifestCheckBox);
			SaveCheckBox(dialogOptions, "sync.localOnly", LocalOnlyCheckBox);
			SaveCheckBox(dialogOptions, "sync.networkOnly", NetworkOnlyCheckBox);
			SaveCheckBox(dialogOptions, "sync.failFast", FailFastCheckBox);
			SaveCheckBox(dialogOptions, "sync.allBranches", AllBranchesCheckBox);
			SaveCheckBox(dialogOptions, "sync.tags", TagsCheckBox);
			SaveCheckBox(dialogOptions, "sync.fetchSubmodules", FetchSubmodulesCheckBox);
			dialogOptions.Remove("sync.forceCheckout");
			dialogOptions.Remove("sync.forceFetch");
			dialogOptions.Remove("sync.forceRemoveDirty");
			ForkPlusSettings.Default.GitMm = new ForkPlusSettings.GitMmSettings(
				settings.Workspaces,
				settings.ActiveWorkspace,
				settings.ActiveSubrepo,
				settings.ActiveSubrepos,
				settings.SubrepoOrders,
				settings.VisibleSubrepos,
				settings.CommandOutputCollapsed,
				settings.CommandOutputHeight,
				settings.CommandHistory,
				settings.UploadLinks,
				settings.UploadLinksByWorkspace,
				CheckoutJobs.ToString(),
				settings.StartBranch,
				settings.InitUrl,
				settings.InitManifest,
				settings.InitBranch,
				settings.InitGroup,
				dialogOptions);
			ForkPlusSettings.Default.Save();
		}

		private static void SaveCheckBox(Dictionary<string, string> dialogOptions, string key, CheckBox checkBox)
		{
			dialogOptions[key] = checkBox.IsChecked.GetValueOrDefault() ? "true" : "false";
		}

		private void InitializeCommandPreviewHandlers()
		{
			CheckoutJobsComboBox.SelectionChanged += delegate { RefreshCommandPreview(); };
			FetchJobsComboBox.SelectionChanged += delegate { RefreshCommandPreview(); };
			RootMrIdTextBox.TextChanged += RootMrIdTextBox_TextChanged;
			foreach (CheckBox checkBox in new CheckBox[]
			{
				ForceSyncCheckBox,
				DetachCheckBox,
				UpdateManifestCheckBox,
				LocalOnlyCheckBox,
				NetworkOnlyCheckBox,
				FailFastCheckBox,
				AllBranchesCheckBox,
				TagsCheckBox,
				FetchSubmodulesCheckBox,
				ForceCheckoutCheckBox,
				ForceFetchCheckBox,
				ForceRemoveDirtyCheckBox
			})
			{
				checkBox.IsCheckedChanged+=delegate { RefreshCommandPreview(); };
			}
		}

		// Bug 修复（2026-09-07，"命令预览右侧没有复制按钮"）：同 InitGitMmRepositoryWindow——
		// XAML 内联预览不走基类 AddCommandPreview（自带复制按钮），迁移漏掉了，点击复制到剪贴板。
		private void CommandPreviewCopyButton_Click(object sender, RoutedEventArgs e)
		{
			if (!string.IsNullOrWhiteSpace(CommandPreviewTextBlock.Text))
			{
				ServiceLocator.Clipboard.SetText(CommandPreviewTextBlock.Text);
			}
		}

		private void RefreshCommandPreview()
		{
			if (CommandPreviewTextBlock != null)
			{
				ForceCheckoutCheckBox.IsEnabled = ForceFetchCheckBox.IsEnabled =
					ForceRemoveDirtyCheckBox.IsEnabled = ForceSyncCheckBox.IsChecked != true;
				string cmd = GitMmCommandPreviewHelper.Format(CreateArgs());
				CommandPreviewTextBlock.Text = cmd;
				// 鼠标悬停显示完整命令文本（预览区可能因 MaxHeight 截断）
				global::Avalonia.Controls.ToolTip.SetTip(CommandPreviewTextBlock,cmd);
			}
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
