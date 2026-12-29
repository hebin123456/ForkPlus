using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.Git.Diff.Presentation;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls.Editor;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.Controls.Editor.Diff.LineBlame;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Controls.Commands
{
	public class HunkHistoryCommand
	{
		public void AddMenuItems(RepositoryUserControl repositoryUserControl, DiffCodeEditor editor, string path, ContextMenu menu)
		{
			var selection = GetHistorySelection(editor, path);
			menu.AddMenuItem("History for Selected Lines", delegate
			{
				if (selection != null)
				{
					RepositoryUserControl.Commands.ShowFileHistoryWindow.Execute(repositoryUserControl, selection, null);
				}
			}, null, null, selection != null);
		}

		public void AddMenuItems(RepositoryUserControl repositoryUserControl, TextContentControl editor, string path, ContextMenu menu, Sha? revision = null)
		{
			Range? selection = GetLineSelection(editor);
			menu.AddMenuItem("History for Selected Lines", delegate
			{
				if (selection.HasValue)
				{
					RepositoryUserControl.Commands.ShowFileHistoryWindow.Execute(repositoryUserControl,
						new ShowFileHistoryWindowCommand.Mode.Hunk(path, selection.Value), revision);
				}
			}, null, null, selection.HasValue);
		}

		internal static ShowFileHistoryWindowCommand.Mode.Hunk GetHistorySelection(DiffCodeEditor editor, string path)
		{
			var context = editor.LineContext;
			if (editor.VisualPatch == null || context == null || context.Info.Mode == LineBlameMode.Disabled ||
				GetLineSelection(editor) is not Range selection)
			{
				return null;
			}

			int? oldStart = null, oldEnd = null, newStart = null, newEnd = null;
			bool hasDeleted = false, hasAdded = false;
			for (int i = selection.Start; i <= selection.End; i++)
			{
				var (from, to) = editor.FileLines(i);
				if (from > 0)
				{
					oldStart ??= from;
					oldEnd = from;
					hasDeleted |= !to.HasValue;
				}
				if (to > 0)
				{
					newStart ??= to;
					newEnd = to;
					hasAdded |= !from.HasValue;
				}
			}
			if (oldStart == null && newStart == null) return null;

			// Only the base side is committed for staged/unstaged changes. An added
			// line can have the same number as an unrelated line in HEAD.
			bool worktree = context.Info.Mode == LineBlameMode.WorkingTree;
			if (worktree && (oldStart == null || context.Info.IsUntracked))
			{
				return new ShowFileHistoryWindowCommand.Mode.Hunk(path, Range.Zero);
			}
			bool oldSide = worktree || editor.DiffViewMode == DiffViewMode.SideBySideOld ||
				newStart == null || (hasDeleted && !hasAdded);
			if (oldSide && oldStart.HasValue)
			{
				return new ShowFileHistoryWindowCommand.Mode.Hunk(context.GetBlamePath(oldSide: true),
					new Range(oldStart.Value, oldEnd.Value), worktree ? context.Info.OldRevisionSpec : context.GetOldRevisionSpec());
			}
			return new ShowFileHistoryWindowCommand.Mode.Hunk(path, new Range(newStart.Value, newEnd.Value), context.Info.NewRevisionSpec);
		}

		internal static Range? GetLineSelection(CodeEditor editor)
		{
			if (editor.SelectionLength == 0) return null;
			// SelectionEnd is exclusive. Selecting through a newline must not add the next line.
			int start = editor.SelectionStart;
			return new Range(editor.Document.GetLineByOffset(start).LineNumber,
				editor.Document.GetLineByOffset(start + editor.SelectionLength - 1).LineNumber);
		}
	}
}
