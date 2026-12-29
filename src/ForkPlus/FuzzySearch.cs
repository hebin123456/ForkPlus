using System;
using System.Collections.Generic;

namespace ForkPlus
{
	public static class FuzzySearch
	{
		public const double SCORE_MIN = double.MinValue;

		public const double SCORE_MAX = double.MaxValue;

		public const double SCORE_GAP_LEADING = -0.005;

		public const double SCORE_GAP_TRAILING = -0.005;

		public const double SCORE_GAP_INNER = -0.01;

		public const double SCORE_MATCH_CONSECUTIVE = 1.0;

		public const double SCORE_MATCH_SLASH = 0.9;

		public const double SCORE_MATCH_WORD = 0.8;

		public const double SCORE_MATCH_CAPITAL = 0.7;

		public const double SCORE_MATCH_DOT = 0.6;

		private static readonly int[] BonusIndex = CreateBonusIndex();

		private static readonly double[,] BonusStates = CreateBonusStates();

		public static IReadOnlyList<T> FuzzyFilter<T>(this IReadOnlyList<T> entries, string filterString, Func<T, string> primarySelector, Func<T, string> secondarySelector = null)
		{
			if (string.IsNullOrEmpty(filterString))
			{
				return entries;
			}
			// A score ranks matches. Even a single matching character in the middle
			// of a path can have a negative score because of the surrounding gaps.
			var results = new List<(double Score, int Index, T Item)>();
			for (int index = 0; index < entries.Count; index++)
			{
				var item = entries[index];
				double score = Score(primarySelector(item));
				if (secondarySelector != null && score != SCORE_MAX)
					score = Math.Max(score, Score(secondarySelector(item)));
				if (score != SCORE_MIN)
					results.Add((score, index, item));
			}
			results.Sort(static (a, b) => a.Score == b.Score ? a.Index.CompareTo(b.Index) : b.Score.CompareTo(a.Score));
			return results.Map(static result => result.Item);

			double Score(string value) => value.HasFuzzyMatch(filterString) ? value.Match(filterString) : SCORE_MIN;
		}

		public static bool HasFuzzyMatch(this string target, string substring)
		{
			return FindSubsequence(target, substring, null);
		}

		private static bool FindSubsequence(string target, string query, int[] positions)
		{
			if (string.IsNullOrEmpty(query)) return true;
			if (string.IsNullOrEmpty(target) || query.Length > target.Length) return false;
			int start = 0;
			for (int i = 0; i < query.Length; i++)
			{
				int offset = target.AsSpan(start).IndexOf(query.AsSpan(i, 1), StringComparison.OrdinalIgnoreCase);
				if (offset < 0) return false;
				start += offset;
				if (positions != null) positions[i] = start;
				start++;
			}
			return true;
		}

		public static double Match(this string target, string substring)
		{
			return target.MatchPositions(substring, null);
		}

		public static double MatchPositions(this string haystack, string needle, int[] positions)
		{
			if (string.IsNullOrEmpty(needle) || string.IsNullOrEmpty(haystack) || needle.Length > haystack.Length)
				return SCORE_MIN;
			int width = haystack.Length;
			if (needle.Length == width)
			{
				if (!haystack.Equals(needle, StringComparison.OrdinalIgnoreCase)) return SCORE_MIN;
				if (positions != null)
					for (int i = 0; i < width; i++) positions[i] = i;
				return SCORE_MAX;
			}
			// Very long paths should still be searchable and have valid highlight
			// positions without building unbounded scoring matrices.
			if (width > 1024)
				return FindSubsequence(haystack, needle, positions) ? width * SCORE_GAP_INNER : SCORE_MIN;

			// Ranking only needs the previous row. Keep all rows only when the
			// caller needs to trace the best path back for visible highlights.
			int rows = positions == null ? Math.Min(needle.Length, 2) : needle.Length;
			int cells = rows * width;
			Span<double> matched = cells <= 256 ? stackalloc double[cells] : new double[cells];
			Span<double> best = cells <= 256 ? stackalloc double[cells] : new double[cells];
			int row = 0;
			for (int i = 0; i < needle.Length; i++)
			{
				int previous = row;
				row = (i % rows) * width;
				char query = char.ToUpperInvariant(needle[i]);
				double score = SCORE_MIN;
				double gap = i == needle.Length - 1 ? SCORE_GAP_TRAILING : SCORE_GAP_INNER;
				for (int j = 0; j < width; j++)
				{
					double exact = SCORE_MIN;
					if (char.ToUpperInvariant(haystack[j]) == query)
					{
						double bonus = ComputeBonus(j == 0 ? '/' : haystack[j - 1], haystack[j]);
						if (i == 0)
							exact = j * SCORE_GAP_LEADING + bonus;
						else if (j > 0)
							exact = Math.Max(best[previous + j - 1] + bonus, matched[previous + j - 1] + SCORE_MATCH_CONSECUTIVE);
					}
					matched[row + j] = exact;
					best[row + j] = score = Math.Max(exact, score + gap);
				}
			}
			double result = best[row + width - 1];
			if (positions != null && result != SCORE_MIN)
			{
				bool consecutive = false;
				int j = width - 1;
				for (int i = needle.Length - 1; i >= 0; i--)
				{
					for (; j >= 0; j--)
					{
						int cell = i * width + j;
						if (matched[cell] == SCORE_MIN || (!consecutive && matched[cell] != best[cell])) continue;
						consecutive = i > 0 && j > 0 && matched[cell] == matched[cell - width - 1] + SCORE_MATCH_CONSECUTIVE;
						positions[i] = j--;
						break;
					}
				}
			}
			return result;
		}

		private static double ComputeBonus(char previous, char current)
		{
			// Truncating a CJK character to a byte accidentally treated some
			// characters as ASCII punctuation or capitals and ignored the rest.
			int category = current <= 255 ? BonusIndex[current] : 0;
			if (category == 0 && char.IsLetterOrDigit(current)) category = 1;
			return previous <= 255 ? BonusStates[category, previous] : 0;
		}

		private static int[] CreateBonusIndex()
		{
			int[] array = new int[256];
			for (char c = 'A'; c <= 'Z'; c = (char)(c + 1))
			{
				array[(uint)c] = 2;
			}
			for (char c2 = 'a'; c2 <= 'z'; c2 = (char)(c2 + 1))
			{
				array[(uint)c2] = 1;
			}
			for (char c3 = '0'; c3 <= '9'; c3 = (char)(c3 + 1))
			{
				array[(uint)c3] = 1;
			}
			return array;
		}

		private static double[,] CreateBonusStates()
		{
			double[,] array = new double[3, 256];
			array[1, 47] = 0.9;
			array[1, 45] = 0.8;
			array[1, 95] = 0.8;
			array[1, 32] = 0.8;
			array[1, 46] = 0.6;
			array[2, 47] = 0.9;
			array[2, 45] = 0.8;
			array[2, 95] = 0.8;
			array[2, 32] = 0.8;
			array[2, 46] = 0.6;
			for (char c = 'a'; c <= 'z'; c = (char)(c + 1))
			{
				array[2, (uint)c] = 0.7;
			}
			return array;
		}
	}
}
