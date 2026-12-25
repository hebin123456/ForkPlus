using System;
using System.Collections.Generic;

namespace ForkPlus.Git.Commands
{
	public struct ChangedFilesCollection
	{
		public int FilesCount { get; }

		public ChangedFile[] ChangedFiles { get; }

		public ChangedFilesCollection(int filesCount, ChangedFile[] changedFiles)
		{
			FilesCount = filesCount;
			ChangedFiles = changedFiles;
		}

		internal static ChangedFilesCollection FromSorted(List<ChangedFile> files)
		{
			int count = 0;
			for (int i = 0; i < files.Count; i++)
				if (i == 0 || files[i].Path != files[i - 1].Path)
					count++;
			return new ChangedFilesCollection(count, files.ToArray());
		}

		// Both inputs use ChangedFile.Comparer. A fresh path replaces all its old
		// rows, including transitions between untracked, staged and unstaged.
		internal static ChangedFilesCollection MergeSorted(ChangedFile[] old, ChangedFile[] refreshed, Func<ChangedFile, bool> keepOld)
		{
			var files = new List<ChangedFile>(Math.Max(old.Length, refreshed.Length));
			int i = 0;
			foreach (var current in refreshed)
			{
				while (i < old.Length && string.CompareOrdinal(old[i].Path, current.Path) < 0)
				{
					if (keepOld(old[i]))
						files.Add(old[i]);
					i++;
				}
				while (i < old.Length && old[i].Path == current.Path)
					i++;
				files.Add(current);
			}
			for (; i < old.Length; i++)
				if (keepOld(old[i]))
					files.Add(old[i]);
			return FromSorted(files);
		}
	}
}
