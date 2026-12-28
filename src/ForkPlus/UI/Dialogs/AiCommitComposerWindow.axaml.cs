using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Utils.Http;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>AI Commit Composer (WIP拆分) 预览窗口。
	/// 调用方（CommitUserControl）传入 gitModule + 已暂存文件列表，本窗口：
	/// 1. 调 OpenAiService.GenerateWipCommitSplits 流式获取 AI 拆分方案（JSON）。
	/// 2. 用 OpenAiService.ParseWipCommitPlan 解析为 WipCommitPlan。
	/// 3. 左侧显示分组与文件，右侧保留所选分组的可编辑消息。
	/// 4. 用户点 Apply All 后用 ComposeWipCommitsGitCommand 按顺序 stage + commit。
	/// 5. 完成后关闭窗口，触发主界面 Refresh 让 commit 列表更新。
	/// v3.9.0：继承 AiResultWindowBase，复用 ModelComboBox 初始化逻辑。</summary>
	public partial class AiCommitComposerWindow : AiResultWindowBase, ILocalizableControl
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;
		private readonly bool _amend;
		private readonly ChangedFile[] _stagedFiles;

		private WipCommitPlan _plan;
		private bool _aiRunning;
		private bool _applying;
		private JobMonitor _currentMonitor;

		// 用户在 SubjectTextBox/BodyTextBox 中编辑时，回写到当前选中的 WipCommitGroup。
		// 切换分组时把新选中分组的 subject/body 写回 TextBox，期间用 _suppressTextBoxSync 抑制 TextChanged。
		private bool _suppressTextBoxSync;

		internal override ForkPlus.UI.Controls.AiTaskHeader HeaderBar => TaskHeader;

		public AiCommitComposerWindow(GitModule gitModule, ChangedFile[] stagedFiles, bool amend)
		{
			InitializeComponent();
			TaskHeader.Configure(StopButton_Click, RetryButton_Click);
			_gitModule = gitModule;
			_repository = MainWindow.ActiveRepositoryUserControl;
			_amend = amend;
			_stagedFiles = stagedFiles ?? new ChangedFile[0];
			PreferencesLocalization.ApplyCurrent(this);
			ApplyAllButton.IsEnabled = false;
			Loaded += AiCommitComposerWindow_Loaded;
			Closing += (_, e) =>
			{
				if (_applying)
				{
					e.Cancel = true;
				}
			};
			Closed += (_, _) => _currentMonitor?.Cancel();
		}

		private void AiCommitComposerWindow_Loaded(object sender, RoutedEventArgs e)
		{
			Loaded -= AiCommitComposerWindow_Loaded;
			InitializeModelComboBox();
			ApplyLocalizationToButtons();
			// 启动时立即触发一次 AI 请求
			StartAiRequest();
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.ApplyCurrent(this);
			ApplyLocalizationToButtons();
		}

		private void ApplyLocalizationToButtons()
		{
			TitleTextBlock.Text = PreferencesLocalization.Current("AI Commit Composer");
			GroupsHeaderLabel.Text = PreferencesLocalization.Current("Commit Groups");
			FilesHeaderLabel.Text = PreferencesLocalization.Current("Files in this group");
			MessageHeaderLabel.Text = PreferencesLocalization.Current("Commit Message");
			SubjectTextBox.Placeholder = PreferencesLocalization.Current("Subject");
			BodyTextBox.Placeholder = PreferencesLocalization.Current("Body (optional)");
			TaskHeader.ApplyLocalization();
			UpdateCommitAction();
			CancelButton.Content = PreferencesLocalization.Current("Cancel");
		}

		/// <summary>启动 AI 请求：拉取 staged diff → 调 GenerateWipCommitSplits 流式 → 解析为 WipCommitPlan → 填充 UI。</summary>
		private void StartAiRequest()
		{
			if (_aiRunning || _applying)
			{
				return;
			}
			if (!AiWindowService.EnsureAiConfigured())
			{
				// v3.10.3：未配置拦截统一走 AiWindowService（带"打开偏好设置"深链）。
				// 入口 OpenAiCommitComposer 已拦截，这里覆盖"窗口开着时清掉配置后点重试"的场景。
				return;
			}
			if (_stagedFiles.Length == 0)
			{
				new MessageBoxWindow(
					PreferencesLocalization.Current("AI Commit Composer"),
					PreferencesLocalization.Current("No staged files to compose. Stage some files first."),
					"OK",
					showCancelButton: false).ShowDialog();
				return;
			}

			string model = ModelComboBox.SelectedItem as string;
			_aiRunning = true;
			_plan = null;
			PlanEditor.IsEnabled = false;
			TaskHeader.SetBusy(true);
			ApplyAllButton.IsEnabled = false;
			UpdateCommitAction();
			StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Composing with {0}...", model ?? "AI");
			GroupsListBox.Items.Clear();
			FilesListBox.Items.Clear();
			ReasonPanel.IsVisible = false;
			SelectedGroupLabel.Text = ReasonTextBlock.Text = "";
			UpdateRuleWarning(null);
			SubjectTextBox.Text = "";
			BodyTextBox.Text = "";
			UnassignedFilesHint.Text = "";

			int chars = 0;
			RepositoryUserControl activeRepo = _repository;
			if (activeRepo == null || activeRepo.GitModule != _gitModule)
			{
				_aiRunning = false;
				CancelButton.IsEnabled = true;
				PlanEditor.IsEnabled = true;
				TaskHeader.SetBusy(false);
				StatusTextBlock.Text = PreferencesLocalization.Current("No active repository.");
				return;
			}
			_currentMonitor = activeRepo.JobQueue.Add(PreferencesLocalization.Current("AI Commit Composer"), delegate(JobMonitor monitor)
			{
				try
				{
					// 1. 获取 staged diff
					GitCommandResult<string> patchResult = new GetWorkingDirectoryFileChangesGitCommand().GetStagedPatch(_gitModule, _amend);
					if (!patchResult.Succeeded)
					{
						Dispatcher.Post(delegate
						{
							if (!monitor.IsCanceled) ShowError(patchResult.Error.FriendlyDescription);
						});
						return;
					}
					if (monitor.IsCanceled)
					{
						return;
					}

					// 2. AI 流式请求
					string[] filePaths = _stagedFiles.Select(f => f.Path).ToArray();
					OpenAiService openAiService = OpenAiService.CreateFromAiReviewSettings(model);
					ServiceResult<OpenAiResponse> response = openAiService.GenerateWipCommitSplits(
						patchResult.Result, filePaths, _gitModule, monitor,
						delegate(string chunk)
						{
							if (string.IsNullOrEmpty(chunk))
							{
								return;
							}
							chars += chunk.Length;
							int received = chars;
							Dispatcher.Post(delegate
							{
								if (!monitor.IsCanceled && _currentMonitor == monitor)
								{
									StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Generating... ({0} chars)", received);
								}
							});
						});

					if (monitor.IsCanceled)
					{
						return;
					}
					if (!response.Succeeded)
					{
						Dispatcher.Post(delegate
						{
							if (!monitor.IsCanceled) ShowError(response.Error.FriendlyMessage);
						});
						return;
					}

					// 3. 解析为 WipCommitPlan
					WipCommitPlan plan = OpenAiService.ParseWipCommitPlan(response.Result.Message, _stagedFiles);
					Dispatcher.Post(delegate
					{
						if (monitor.IsCanceled)
						{
							return;
						}
						if (plan == null || plan.Groups.Count == 0)
						{
							ShowError(PreferencesLocalization.Current("AI returned an invalid plan. Please retry, or compose commits manually."));
							return;
						}
						_plan = plan;
						PopulateGroupsListBox();
						int unassigned = plan.GetUnassignedFiles().Count;
						if (unassigned > 0)
						{
							UnassignedFilesHint.Text = PreferencesLocalization.FormatCurrent("{0} staged file(s) not assigned to any group.", unassigned);
						}
						else
						{
							UnassignedFilesHint.Text = "";
						}
						StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Composed {0} groups", plan.Groups.Count);
						UpdateCommitAction();
					});
				}
				catch (Exception ex)
				{
					Log.Error("Failed to generate AI commit plan", ex);
					Dispatcher.Post(delegate
					{
						if (!monitor.IsCanceled) ShowError(ex.Message);
					});
				}
				finally
				{
					Dispatcher.Post(delegate
					{
						_aiRunning = false;
						_currentMonitor = null;
						PlanEditor.IsEnabled = _plan != null;
						TaskHeader.SetBusy(false);
						if (monitor.IsCanceled)
						{
							StatusTextBlock.Text = PreferencesLocalization.Current("Stopped");
						}
					});
				}
			}, JobFlags.SaveToLog).Monitor;
		}

		private void UpdateCommitAction()
		{
			int commits = _plan?.Groups.Count(group => group.MatchedFileCount > 0) ?? 0;
			ApplyAllButton.IsEnabled = !_applying && commits > 0;
			ApplyAllButton.Content = commits > 0
				? PreferencesLocalization.FormatCurrent("Create commits ({0})", commits)
				: PreferencesLocalization.Current("Apply All");
		}

		private static TextBlock GroupLabel(int index, WipCommitGroup group)
		{
			string description = PreferencesLocalization.FormatCurrent("{0}. {1}  ({2} files)", index + 1, group.Subject, group.MatchedFileCount);
			var text = new TextBlock
			{
				Text = description,
				MaxLines = 2,
				TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
				TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis
			};
			ToolTip.SetTip(text, description);
			return text;
		}

		private void ShowError(string message)
		{
			StatusTextBlock.Text = PreferencesLocalization.Current("Failed");
			new ErrorWindow(message).ShowDialog();
		}

		/// <summary>把分组的 subject + 文件数填到左侧 ListBox。每个 ListBoxItem.Tag = WipCommitGroup。</summary>
		private void PopulateGroupsListBox()
		{
			GroupsListBox.Items.Clear();
			for (int i = 0; i < _plan.Groups.Count; i++)
			{
				WipCommitGroup group = _plan.Groups[i];
				ListBoxItem item = new ListBoxItem
				{
					Tag = group,
					Content = GroupLabel(i, group)
				};
				GroupsListBox.Items.Add(item);
			}
			if (GroupsListBox.Items.Count > 0)
			{
				GroupsListBox.SelectedIndex = 0;
			}
		}

		private void GroupsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (GroupsListBox.SelectedItem is ListBoxItem item && item.Tag is WipCommitGroup group)
			{
				DisplayGroupDetails(group);
			}
			else
			{
				FilesListBox.Items.Clear();
				ReasonPanel.IsVisible = false;
				SelectedGroupLabel.Text = ReasonTextBlock.Text = "";
				UpdateRuleWarning(null);
				SubjectTextBox.Text = "";
				BodyTextBox.Text = "";
			}
		}

		/// <summary>把选中分组的文件 / reason / subject / body 写到中间和右侧控件。</summary>
		private void DisplayGroupDetails(WipCommitGroup group)
		{
			_suppressTextBoxSync = true;
			try
			{
				FilesListBox.Items.Clear();
				foreach (ChangedFile matched in group.MatchedFiles)
				{
					FilesListBox.Items.Add(matched.Path);
				}
				// 显示 AI 给出但未匹配到 staged 文件的路径（让用户知道 AI 写错了路径）
				foreach (string unmatched in group.UnmatchedFiles)
				{
					ListBoxItem warn = new ListBoxItem
					{
						Content = PreferencesLocalization.FormatCurrent("{0}  (not staged)", unmatched),
						Foreground = global::Avalonia.Media.Brushes.OrangeRed
					};
					FilesListBox.Items.Add(warn);
				}
				SelectedGroupLabel.Text = $"{GroupsListBox.SelectedIndex + 1} / {GroupsListBox.ItemCount}";
				ReasonPanel.IsVisible = !string.IsNullOrWhiteSpace(group.Reason);
				ReasonPanel.Offset = default;
				ReasonTextBlock.Text = string.IsNullOrEmpty(group.Reason) ? "" : PreferencesLocalization.FormatCurrent("Reason: {0}", group.Reason);
				SubjectTextBox.Text = group.Subject ?? "";
				BodyTextBox.Text = group.Body ?? "";
				UpdateRuleWarning(group);
			}
			finally
			{
				_suppressTextBoxSync = false;
			}
		}

		private readonly CommitMessageRule _commitRule = new();

		private void UpdateRuleWarning(WipCommitGroup group)
		{
			RuleWarning.IsVisible = false;
			_commitRule.Schedule(group == null ? null : CommitMessageRule.Resolve(_gitModule), group?.BuildFullMessage(), warning =>
			{
				RuleWarning.Text = warning;
				ToolTip.SetTip(RuleWarning, warning);
				RuleWarning.IsVisible = true;
			});
		}

		private void SubjectTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (_suppressTextBoxSync)
			{
				return;
			}
			if (GroupsListBox.SelectedItem is ListBoxItem item && item.Tag is WipCommitGroup group)
			{
				group.Subject = SubjectTextBox.Text;
				UpdateRuleWarning(group);
				// 同步刷新左侧 ListBox 文案
				int idx = GroupsListBox.SelectedIndex;
				if (idx >= 0)
				{
					item.Content = GroupLabel(idx, group);
				}
			}
		}

		private void BodyTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (_suppressTextBoxSync)
			{
				return;
			}
			if (GroupsListBox.SelectedItem is ListBoxItem item && item.Tag is WipCommitGroup group)
			{
				group.Body = BodyTextBox.Text;
				UpdateRuleWarning(group);
			}
		}

		private void RetryButton_Click(object sender, RoutedEventArgs e)
		{
			StartAiRequest();
		}

		private void StopButton_Click(object sender, RoutedEventArgs e)
		{
			_currentMonitor?.Cancel();
		}

		private void CancelButton_Click(object sender, RoutedEventArgs e)
		{
			if (!_applying)
			{
				Close();
			}
		}

		/// <summary>Apply All：把所有分组（含用户编辑后的 subject/body）交给 ComposeWipCommitsGitCommand 执行。
		/// 用 AddUndoable 包裹，让 v3.0.0 引入的 Undo/Redo 栈能撤销整批 commit。</summary>
		private void ApplyAllButton_Click(object sender, RoutedEventArgs e)
		{
			if (_plan == null || _plan.Groups.Count == 0)
			{
				return;
			}
			if (_applying)
			{
				return;
			}
			// 校验每个分组的 subject 非空（git commit 不允许空 message）
			for (int i = 0; i < _plan.Groups.Count; i++)
			{
				WipCommitGroup g = _plan.Groups[i];
				if (g.MatchedFileCount == 0)
				{
					continue;
				}
				if (string.IsNullOrWhiteSpace(g.Subject))
				{
					GroupsListBox.SelectedIndex = i;
					SubjectTextBox.Focus();
					new MessageBoxWindow(
						PreferencesLocalization.Current("AI Commit Composer"),
						PreferencesLocalization.FormatCurrent("Group {0} has an empty subject. Please fill in a commit subject or skip the group.", i + 1),
						"OK",
						showCancelButton: false,
						showWarningIcon: true).ShowDialog();
					return;
				}
			}

			_applying = true;
			ApplyAllButton.IsEnabled = false;
			TaskHeader.SetBusy(true, canStop: false);
			PlanEditor.IsEnabled = false;
			CancelButton.IsEnabled = false;
			StatusTextBlock.Text = PreferencesLocalization.Current("Applying...");

			RepositoryUserControl activeRepo = _repository;
			if (activeRepo == null || activeRepo.GitModule != _gitModule)
			{
				_applying = false;
				ApplyAllButton.IsEnabled = true;
				CancelButton.IsEnabled = true;
				PlanEditor.IsEnabled = true;
				TaskHeader.SetBusy(false);
				StatusTextBlock.Text = PreferencesLocalization.Current("No active repository.");
				return;
			}
			activeRepo.AddUndoable(PreferencesLocalization.Current("Compose WIP commits"), delegate(JobMonitor monitor)
			{
				GitCommandResult<string[]> result;
				try
				{
					result = new ComposeWipCommitsGitCommand().Execute(_gitModule, _plan, commitAndPush: false, monitor: monitor);
				}
				catch (Exception ex)
				{
					Log.Error("Failed to apply AI commit plan", ex);
					result = GitCommandResult<string[]>.Failure(new GitCommandError.GitError("", ex.Message));
				}
				Dispatcher.Post(delegate
				{
					_applying = false;
					PlanEditor.IsEnabled = true;
					CancelButton.IsEnabled = true;
					TaskHeader.SetBusy(false);
					if (result.Succeeded)
					{
						StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Composed {0} commits", result.Result.Length);
						// 刷新仓库视图让 commit 列表和 staged 区更新
						try
						{
							activeRepo.InvalidateAndRefresh(SubDomain.All);
						}
						catch (Exception ex)
						{
							Log.Warn("AiCommitComposerWindow: failed to refresh after apply: " + ex.Message);
						}
						Close();
					}
					else
					{
						StatusTextBlock.Text = PreferencesLocalization.Current("Failed");
						new ErrorWindow(result.Error.FriendlyDescription).ShowDialog();
						ApplyAllButton.IsEnabled = true;
					}
				});
				return result.Succeeded ? GitCommandResult.Success() : GitCommandResult.Failure(result.Error);
			}, JobFlags.SaveToLog);
		}
	}
}
