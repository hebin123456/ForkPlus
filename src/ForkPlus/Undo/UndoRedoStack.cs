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

		private UndoEntry _expectedPosition;

		internal bool Matches(UndoEntry current)
		{
			lock (_sync) return _expectedPosition == null || _expectedPosition.SamePosition(current);
		}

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

		public void RecordBeforeOperation(UndoEntry entry) => RecordBeforeOperation(entry, null);

		internal void RecordBeforeOperation(UndoEntry entry, UndoEntry after)
		{
			if (entry == null) return;
			lock (_sync)
			{
				if (entry.DeletedBranches == null)
				{
					// Do not bridge unrecorded commits or checkouts when starting a new chain.
					if (!Matches(entry)) Clear();
					_expectedPosition = after;
				}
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
				if (target == null || target.DeletedBranches != null) return null;
				if (AvailableUndos.Contains(target)) return MoveTo(_undoStack, _redoStack, target, currentEntry);
				if (_redoStack.Contains(target)) return MoveTo(_redoStack, _undoStack, target, currentEntry);
				return null;
			}
		}

		// Operation names describe transitions, not the saved states themselves.
		// Undo C,B,A stores state after A with label A, after B with B and after C with C.
		internal void CommitRestore(UndoEntry target, UndoEntry current)
		{
			lock (_sync)
			{
				bool undo = _undoStack.Contains(target);
				var source = undo ? _undoStack : _redoStack;
				var destination = undo ? _redoStack : _undoStack;
				MoveTo(source, destination, target, current, transferLabels: true);
				_expectedPosition = target;
			}
		}

		private static UndoEntry MoveTo(LinkedList<UndoEntry> source, LinkedList<UndoEntry> destination,
			UndoEntry target, UndoEntry current, bool transferLabels = false)
		{
			void Push(UndoEntry state, UndoEntry transition)
			{
				if (state != null) destination.AddFirst(transferLabels ? state.WithOperationName(transition.OperationName) : state);
			}
			Push(current, source.First.Value);
			while (source.First.Value != target)
			{
				Push(source.First.Value, source.First.Next.Value);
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
				_expectedPosition = null;
				LostCount = 0;
			}
		}
	}
}
