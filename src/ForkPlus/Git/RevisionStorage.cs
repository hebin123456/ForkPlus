using System;
using ForkPlus.Git.Commands;

namespace ForkPlus.Git
{
	public class RevisionStorage
	{
		public struct Handle
		{
			private const uint StashMask = 2147483648u;

			private const uint GenMask = 2139095040u;

			private const uint IndexMask = 8388607u;

			private readonly uint _val;

			public int Index => (int)(_val & 0x7FFFFF);

			public bool IsStash => (_val & 0x80000000u) != 0;

			public byte Gen => (byte)((_val & 0x7F800000) >> 23);

			public Handle(int index, bool isStash, byte gen)
			{
				if (isStash)
				{
					_val = 0x80000000u | (uint)(gen << 23) | (uint)index;
				}
				else
				{
					_val = (uint)((gen << 23) | index);
				}
			}
		}

		private static readonly Random _random = new Random();

		public static readonly RevisionStorage Empty = new RevisionStorage(new Sha[0], new Sha[0], new int[0], hasMore: false, 0L);

		public int Count => Shas.Length;

		private Sha[] Shas { get; }

		private Sha[] Parents { get; }

		private int[] ParentsIndexes { get; }

		public bool HasMore { get; }

		public byte Gen { get; }

		public long Timestamp { get; }

		public int PageCount()
		{
			if (Count != 0)
			{
				return (Count - 1) / 10000 + 1;
			}
			return 0;
		}

		public RevisionStorage(Sha[] shas, Sha[] parents, int[] parentsIndexes, bool hasMore, long timestamp)
		{
			Shas = shas;
			Parents = parents;
			ParentsIndexes = parentsIndexes;
			HasMore = hasMore;
			Timestamp = timestamp;
			Gen = (byte)_random.Next(256);
		}

		public HandleEnumerator GetEnumerator()
		{
			return new HandleEnumerator(0, Shas.Length, isStash: false, Gen);
		}

		public Handle? First()
		{
			if (Shas.Length != 0)
			{
				return new Handle(0, isStash: false, Gen);
			}
			return null;
		}

		public Sha GetSha(Handle handle) => GetSha(handle.Index);

		internal Sha GetSha(int index) => Shas[index];

		public ShaBufferIterator GetParents(Handle handle) => GetParents(handle.Index);

		internal ShaBufferIterator GetParents(int index)
		{
			int end = index + 1 == Count ? Parents.Length : ParentsIndexes[index + 1];
			return new ShaBufferIterator(Parents, ParentsIndexes[index], end);
		}

		internal Sha[] CopyShasFrom(int offset) => Shas[offset..];

		public GitCommandResult<RevisionStorage> Extend(RevisionStorage additionalRevisionStorage)
		{
			var page = additionalRevisionStorage;
			if (page.Count == 0)
			{
				if (page.HasMore)
					return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug("Empty revision page marked as having more commits"));
				return GitCommandResult<RevisionStorage>.Success(new RevisionStorage(Shas, Parents, ParentsIndexes, false, Timestamp));
			}

			// Both inputs are immutable, compact arrays. Only offsets in the new
			// page need adjusting, including repeated offsets for root commits.
			var shas = new Sha[Count + page.Count];
			var parents = new Sha[Parents.Length + page.Parents.Length];
			var offsets = new int[shas.Length];
			Shas.CopyTo(shas, 0);
			page.Shas.CopyTo(shas, Count);
			Parents.CopyTo(parents, 0);
			page.Parents.CopyTo(parents, Parents.Length);
			ParentsIndexes.CopyTo(offsets, 0);
			for (int i = 0; i < page.Count; i++)
				offsets[Count + i] = Parents.Length + page.ParentsIndexes[i];

			return GitCommandResult<RevisionStorage>.Success(new RevisionStorage(shas, parents, offsets, page.HasMore, Timestamp));
		}
	}
}
