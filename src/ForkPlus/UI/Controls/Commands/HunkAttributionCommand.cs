using Avalonia.Controls;
using Avalonia.Input;
using ForkPlus.Git.Diff;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.Dialogs;

namespace ForkPlus.UI.Controls.Commands
{
	/// <summary>
	/// v5.7.0-feature：右键菜单「Hunk 归属…」入口。打开归属管理器，把当前 diff 选中行
	/// 按逻辑意图打标签分组，按标签分别导出多个 patch。服务用进程级单例，跨窗口保留记录。
	/// </summary>
	public class HunkAttributionCommand
	{
		/// <summary>进程内共享的归属服务（不持久化到磁盘，重启即清空，验证用）。</summary>
		public static readonly HunkAttributionService Instance = new HunkAttributionService();

		public void AddMenuItems(DiffCodeEditor editor, ContextMenu menu, string filePath)
		{
			menu.AddMenuItem("Hunk Attribution...", delegate
			{
				Execute(editor, filePath);
			}, null, new KeyGesture(Key.A, KeyModifiers.Control | KeyModifiers.Shift));
		}

		public static void Execute(DiffCodeEditor editor, string filePath)
		{
			HunkAttributionWindow window = new HunkAttributionWindow(Instance, editor, filePath);
			window.ShowDialog();
		}
	}
}
