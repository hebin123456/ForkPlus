using System;
using System.IO;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	/// <summary>
	/// 把贮藏另存为补丁文件。与谱系（ShowSaveAsPatchDialogCommand，工作区改动另存为补丁）
	/// 保持一致的交互：系统保存对话框选路径 → 模态进度弹窗 → 后台线程生成并写盘 →
	/// 记录 RecentPatchDirectory；出错弹 ErrorWindow。
	/// </summary>
	public class SaveStashAsPatchCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Save as Patch…";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public async void Execute(RepositoryUserControl repositoryUserControl, StashRevision stash)
		{
			GitModule gitModule = repositoryUserControl?.GitModule;
			if (gitModule == null || stash == null)
			{
				return;
			}
			string initialDirectory = ForkPlusSettings.Default.RecentPatchDirectory ?? global::ForkPlus.RepositoryManager.Instance.DefaultSourceDir();
			string defaultFileName = gitModule.RepositoryName + "-" + DateTime.Now.ToString("HH-mm-ss");
			if (OpenDialog.SelectPatchSaveLocation(MainWindow.Instance, "Save patch as...", initialDirectory, defaultFileName, out var filePath))
			{
				string stashRef = stash.ReflogName;
				await PatchProgressWindow.RunAsync(repositoryUserControl, filePath, _ =>
					new ExportStashPatchGitCommand().Execute(gitModule, stashRef, filePath));
			}
		}
	}
}
