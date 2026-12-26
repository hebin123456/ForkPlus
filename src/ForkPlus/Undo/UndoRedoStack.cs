using System.Collections.Generic;
using System.Linq;

namespace ForkPlus.Undo
{
	/// <summary>UI reads and background jobs share this bounded, per-repository history.</summary>
	public class UndoRedoStack
	{
		public const int MaxDepth = 50;
		private readonly object _sync = new();
		private readonly LinkedList<UndoEntry> _undoStack = new();
		private readonly LinkedList<UndoEntry> _redoStack = new();

		public bool CanUndo { get { lock (_sync) return _undoStack.Count > 0; } }
		public bool CanRedo { get { lock (_sync) return _redoStack.Count > 0; } }
		public int LostCount { get; private set; }
		public string LastUndoOperationName { get { lock (_sync) return _undoStack.First?.Value.OperationName; } }
		public string LastRedoOperationName { get { lock (_sync) return _redoStack.First?.Value.OperationName; } }
		public IReadOnlyList<UndoEntry> UndoHistory { get { lock (_sync) return _undoStack.ToArray(); } }
		public IReadOnlyList<UndoEntry> RedoHistory { get { lock (_sync) return _redoStack.ToArray(); } }

		// State snapshots cannot jump over a separate ref-only operation.
		internal IReadOnlyList<UndoEntry> AvailableUndos
		{
			get
			{
				lock (_sync)
				{
					if (_undoStack.First?.Value.DeletedBranches != null) return [_undoStack.First.Value];
					return _undoStack.TakeWhile(entry => entry.DeletedBranches == null).ToArray();
				}
			}
		}

		internal void CompleteBranchRecovery(UndoEntry entry)
		{
			// Do not schedule a second destructive branch deletion as a redo.
			lock (_sync)
				if (_undoStack.First?.Value == entry && entry?.DeletedBranches != null) _undoStack.RemoveFirst();
		}

		public void RecordBeforeOperation(UndoEntry entry)
		{
			if (entry == null) return;
			lock (_sync)
			{
				_undoStack.AddFirst(entry);
				if (_undoStack.Count > MaxDepth)
				{
					_undoStack.RemoveLast();
					LostCount++;
				}
				_redoStack.Clear();
			}
		}

		public void CancelLastRecord()
		{
			lock (_sync)
				if (_undoStack.Count > 0) _undoStack.RemoveFirst();
		}

		public UndoEntry PopForUndo(UndoEntry currentEntry)
		{
			lock (_sync) return _undoStack.Count == 0 ? null : MoveTo(_undoStack, _redoStack, _undoStack.First.Value, currentEntry);
		}

		public UndoEntry PopForRedo(UndoEntry currentEntry)
		{
			lock (_sync) return _redoStack.Count == 0 ? null : MoveTo(_redoStack, _undoStack, _redoStack.First.Value, currentEntry);
		}

		public UndoEntry JumpTo(UndoEntry target, UndoEntry currentEntry)
		{
			lock (_sync)
			{
				if (_undoStack.Contains(target)) return MoveTo(_undoStack, _redoStack, target, currentEntry);
				if (_redoStack.Contains(target)) return MoveTo(_redoStack, _undoStack, target, currentEntry);
				return null;
			}
		}

		// Equivalent to moving one step at a time. The adjacent state must be on top.
		private static UndoEntry MoveTo(LinkedList<UndoEntry> source, LinkedList<UndoEntry> destination,
			UndoEntry target, UndoEntry current)
		{
			if (current != null) destination.AddFirst(current);
			while (source.First.Value != target)
			{
				destination.AddFirst(source.First.Value);
				source.RemoveFirst();
			}
			source.RemoveFirst();
			return target;
		}

		public void Clear()
		{
			lock (_sync)
			{
				_undoStack.Clear();
				_redoStack.Clear();
				LostCount = 0;
			}
		}
	}
}
