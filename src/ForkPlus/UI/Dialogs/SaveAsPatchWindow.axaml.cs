using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class SaveAsPatchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _gitModule;

		private Revision _revision;

		private Sha _src;

		private Sha? _dst;

		private bool _startsAtRoot;
		private bool _loaded;

		protected override bool IsSubmitAllowed => _loaded && base.IsSubmitAllowed;

		public SaveAsPatchWindow(RepositoryUserControl repositoryUserControl, GitModule gitModule, Revision revision, Sha? dst)
		{
			_repositoryUserControl = repositoryUserControl;
			_gitModule = gitModule;
			_revision = revision;
			_src = revision.Sha;
			_dst = dst;
			InitializeComponent();
			base.DialogTitle = Translate("Create Patch");
			base.DialogDescription = Translate("Save commit as patch");
			base.SubmitButtonTitle = Translate("Save");
			RevisionsTextBlock.Text = Translate(dst.HasValue ? "Revisions:" : "Revision:");
			// Migration note（根因，模块19 探针实证）：WPF 原仓在 OnInitialized override 里加载
			// revisions——WPF 的 Initialized 在构造完成后触发，字段已就绪。Avalonia 12 的
			// Initialized 在 TopLevel 基类构造链中触发（PresentationSource..ctor →
			// OnAttachedToVisualTreeCore → InitializeIfNeeded → OnInitialized），此刻派生类
			// 构造器字段全未赋值（_gitModule=null → GitRequest NRE → 列表永远装配不上）。
			// Avalonia 等价时机 = 构造器尾部（InitializeComponent 之后），逻辑与原版逐字节一致。
			LoadRevisions();
		}

		private async void LoadRevisions()
		{
			try
			{
				SetStatus(ForkPlusDialogStatus.InProgress, "Loading...");
				GitCommandResult<GetRevisionsInRangeGitCommand.Result> gitCommandResult = await Task.Run(() => new GetRevisionsInRangeGitCommand().Execute(_gitModule, _src, _dst));
				if (!gitCommandResult.Succeeded)
				{
					SetStatus(ForkPlusDialogStatus.Warning, gitCommandResult.Error.FriendlyDescription);
					return;
				}
				GetRevisionsInRangeGitCommand.Result result = gitCommandResult.Result;
				RevisionsItemsControl.ItemsSource = result.Revisions;
				_src = result.Src;
				_dst = result.Dst;
				_startsAtRoot = result.StartsAtRoot;
				_loaded = true;
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				UpdateSubmitButton();
				RefreshCommandPreview();
			}
			catch (Exception ex)
			{
				Log.Error("SaveAsPatchWindow load revisions failed", ex);
				SetStatus(ForkPlusDialogStatus.Warning, ex.Message);
			}
		}

		protected override string GetCommandPreview()
		{
			if (!_loaded || _src == Sha.Zero) return null;
			return "git format-patch --stdout " + string.Join(" ",
				ExportPatchGitCommand.Arguments(_src, _dst, _startsAtRoot, preview: true));
		}

		// 修复（2026-09-14，"另存为补丁内容多时界面卡住"）：ExportPatchGitCommand 原在 UI 线程
		// 同步执行，大范围补丁（多 commit/大改动）会冻结界面。改为后台执行 + 弹窗 InProgress
		// 状态（footer spinner，提交按钮经 IsOperationInProgress 自动禁用，防重复提交）。
		protected override async void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			string initialDirectory = ForkPlusSettings.Default.RecentPatchDirectory ?? RepositoryManager.Instance.DefaultSourceDir();
			string repositoryName = _gitModule.RepositoryName;
			string text = (_dst.HasValue ? (repositoryName + "-" + _src.ToAbbreviatedString() + "-" + _dst.Value.ToAbbreviatedString() + Consts.Git.PatchFileExtension) : (repositoryName + "-" + _src.ToAbbreviatedString() + "-" + _revision.Message));
			text = CutInvalidCharacters(text);
			if (OpenDialog.SelectPatchSaveLocation(this, Translate("Save patch as..."), initialDirectory, text, out var filePath))
			{
				await ExportAsync(filePath);
			}
		}

		internal async Task ExportAsync(string filePath)
		{
			if (!IsSubmitAllowed) return;
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Generating..."));
			UpdateSubmitButton();
			GitCommandResult result;
			try
			{
				result = await Task.Run(() => new ExportPatchGitCommand().Execute(_gitModule, _src, _dst, filePath));
			}
			catch (Exception ex)
			{
				result = GitCommandResult.Failure(ex);
			}

			if (result.Succeeded)
			{
				ForkPlusSettings.Default.RecentPatchDirectory = Path.GetDirectoryName(filePath);
				if (IsVisible) Close();
				return;
			}

			// The file picker may have returned a path that cannot be written.
			// Keep the revision selection and let the user pick a different path.
			if (IsVisible)
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				UpdateSubmitButton();
			}
			PatchProgressWindow.ShowExportError(IsVisible ? this : MainWindow.Instance, _repositoryUserControl, filePath, result.Error);
		}

		private static string CutInvalidCharacters(string text)
		{
			StringBuilder stringBuilder = new StringBuilder(text);
			stringBuilder.Replace(":", "");
			return stringBuilder.ToString();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
