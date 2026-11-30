using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls.Commands;

namespace ForkPlus.UI.Controls
{
	public class FileDiffControlCommands : CommandContainer
	{
		private OpenFileInExternalEditorCommand _openFileInExternalEditor;

		private CopyCommand _copy;

		private CopyAsPatchCommand _copyAsPatch;

		private HunkHistoryCommand _hunkHistory;

		private HunkAttributionCommand _hunkAttribution;

		public OpenFileInExternalEditorCommand OpenFileInExternalEditor => CommandContainer.Lazy(ref _openFileInExternalEditor);

		public CopyCommand Copy => CommandContainer.Lazy(ref _copy);

		public CopyAsPatchCommand CopyAsPatch => CommandContainer.Lazy(ref _copyAsPatch);

		public HunkHistoryCommand HunkHistory => CommandContainer.Lazy(ref _hunkHistory);

		// v5.7.0-feature：hunk 级归属轻量版入口。
		public HunkAttributionCommand HunkAttribution => CommandContainer.Lazy(ref _hunkAttribution);
	}
}
