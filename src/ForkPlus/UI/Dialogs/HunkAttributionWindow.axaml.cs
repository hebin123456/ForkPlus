using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.Git.Diff;
using ForkPlus.Settings;
using ForkPlus.UI.Controls.Commands;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>
	/// v5.7.0-feature：hunk 归属管理器。把 diff 视图里选中的改动块按逻辑意图打标签分组，
	/// 按标签分别导出成多个 .patch 文件。不接管工作区状态，只操作 patch 字符串快照。
	/// </summary>
	public partial class HunkAttributionWindow : ForkPlusDialogWindow
	{
		/// <summary>明细列表显示项：行数文本在代码侧本地化，避免依赖 DataTemplate 视觉树遍历。</summary>
		private sealed class AttributionItemViewModel
		{
			public Guid Id { get; set; }
			public string FilePath { get; set; }
			public string LineCountText { get; set; }
			public string Label { get; set; }
		}

		private readonly HunkAttributionService _service;
		private readonly DiffCodeEditor _editor;
		private readonly string _defaultFilePath;
		private string _selectedLabel;

		public HunkAttributionWindow(HunkAttributionService service, DiffCodeEditor editor, string defaultFilePath)
		{
			_service = service ?? new HunkAttributionService();
			_editor = editor;
			_defaultFilePath = defaultFilePath;
			InitializeComponent();
			DialogTitle = Translate("Hunk Attribution");
			SubmitButtonTitle = Translate("Close");
			ShowCancelButton = false;
			RefreshLists();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private static string Format(string text, params object[] args)
		{
			return PreferencesLocalization.FormatCurrent(text, args);
		}

		private static void Info(string message)
		{
			new MessageBoxWindow("ForkPlus", message, "OK", showCancelButton: false).ShowDialog();
		}

		private void RefreshLists()
		{
			IReadOnlyList<string> labels = _service.GetLabels();
			GroupListBox.ItemsSource = labels.ToList();
			if (_selectedLabel != null && labels.Contains(_selectedLabel, StringComparer.Ordinal))
			{
				GroupListBox.SelectedItem = _selectedLabel;
			}
			else if (labels.Count > 0)
			{
				GroupListBox.SelectedIndex = 0;
			}
			else
			{
				ItemsListBox.ItemsSource = null;
			}
			CountTextBlock.Text = Format("Attributions: {0}", _service.Count);
		}

		private void RefreshItems()
		{
			if (_selectedLabel == null)
			{
				ItemsListBox.ItemsSource = null;
				return;
			}
			// 行数文本在代码侧用 FormatCurrent 生成（DataTemplate 静态文本遍历不可靠），
			// 绑定到一个轻量 viewmodel，确保任何语言下都显示本地化的 "N 行"。
			var items = _service.GetByLabel(_selectedLabel)
				.Select(x => new AttributionItemViewModel
				{
					Id = x.Id,
					FilePath = x.FilePath,
					LineCountText = Format("{0} lines", x.SelectedLineCount),
					Label = x.Label
				})
				.ToList();
			ItemsListBox.ItemsSource = items;
		}

		private void GroupListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			_selectedLabel = GroupListBox.SelectedItem as string;
			RefreshItems();
		}

		private void AddSelectionButton_Click(object sender, RoutedEventArgs e)
		{
			string label = LabelTextBox.Text?.Trim();
			if (string.IsNullOrWhiteSpace(label))
			{
				Info(Translate("Please enter a label first."));
				return;
			}
			string patchText = CopyAsPatchCommand.GetSelectedPatchString(_editor);
			if (string.IsNullOrWhiteSpace(patchText))
			{
				Info(Translate("No selected changes in the diff view."));
				return;
			}
			int lineCount = 0;
			if (_editor is CommitCodeEditor commitEditor)
			{
				int[] lines = commitEditor.GetSelectedPatchLines();
				lineCount = lines?.Length ?? 0;
			}
			else if (_editor != null && _editor.SelectionLength > 0)
			{
				lineCount = 1;
			}
			HunkAttribution added = _service.Add(label, _defaultFilePath, patchText, lineCount);
			if (added == null)
			{
				Info(Translate("Could not add attribution."));
				return;
			}
			_selectedLabel = label;
			LabelTextBox.Text = string.Empty;
			RefreshLists();
			RefreshItems();
		}

		private void RemoveButton_Click(object sender, RoutedEventArgs e)
		{
			if (ItemsListBox.SelectedItem is AttributionItemViewModel item && _service.Remove(item.Id))
			{
				RefreshLists();
				RefreshItems();
			}
		}

		private void ExportAllButton_Click(object sender, RoutedEventArgs e)
		{
			IDictionary<string, string> patches = _service.BuildAllGroupPatches();
			if (patches.Count == 0)
			{
				Info(Translate("No attributions to export."));
				return;
			}
			string initialDir = ForkPlusSettings.Default.RecentPatchDirectory
				?? global::ForkPlus.RepositoryManager.Instance.DefaultSourceDir();
			if (!OpenDialog.SelectDirectory(this, Translate("Select folder to export patches"), initialDir, out string directory))
			{
				return;
			}
			int exported = 0;
			foreach (KeyValuePair<string, string> kvp in patches)
			{
				string fileName = SanitizeFileName(kvp.Key) + Consts.Git.PatchFileExtension;
				string fullPath = Path.Combine(directory, fileName);
				File.WriteAllText(fullPath, kvp.Value);
				exported++;
			}
			ForkPlusSettings.Default.RecentPatchDirectory = directory;
			Info(string.Format(Translate("Exported {0} patch files"), exported));
		}

		private static string SanitizeFileName(string label)
		{
			if (string.IsNullOrWhiteSpace(label))
			{
				return "hunk-group";
			}
			char[] invalid = Path.GetInvalidFileNameChars();
			string result = label;
			foreach (char c in invalid)
			{
				result = result.Replace(c, '_');
			}
			return "hunk-" + result.Trim();
		}

		protected override void OnSubmit()
		{
			CloseWithOk();
		}
	}
}
