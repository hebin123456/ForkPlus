using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	public class FuzzySearchTests
	{
		[Theory]
		[InlineData("hello", "hello", true)]
		[InlineData("axbxc", "abc", true)]
		[InlineData("Hello World", "hlo", true)]
		[InlineData("HELLO", "hlo", true)]
		[InlineData("hello", "xyz", false)]
		[InlineData("hello", "", true)]
		[InlineData("", "", true)]
		[InlineData("", "a", false)]
		public void HasFuzzyMatch_VariousCases(string target, string substring, bool expected)
		{
			Assert.Equal(expected, target.HasFuzzyMatch(substring));
		}

		[Fact]
		public void HasFuzzyMatch_SubsequenceAcrossString()
		{
			Assert.True("axbxc".HasFuzzyMatch("abc"));
			Assert.False("axbxc".HasFuzzyMatch("abd"));
		}

		[Fact]
		public void HasFuzzyMatch_CaseInsensitive()
		{
			Assert.True("HelloWorld".HasFuzzyMatch("hlo"));
			Assert.True("HELLOWORLD".HasFuzzyMatch("hlo"));
		}

		[Fact]
		public void Match_EqualLengthReturnsScoreMax()
		{
			Assert.Equal(FuzzySearch.SCORE_MAX, "abc".Match("abc"));
		}

		[Fact]
		public void Match_SubsequenceWithGapsIsPositiveButLowerThanMax()
		{
			double score = "axbxc".Match("abc");
			Assert.True(score > 0.0);
			Assert.True(score < FuzzySearch.SCORE_MAX);
		}

		[Fact]
		public void Match_LargeGapScoresLowerThanSmallGap()
		{
			double smallGap = "abcde".Match("abc");
			double largeGap = "axbxc".Match("abc");
			Assert.True(largeGap < smallGap);
		}

		[Fact]
		public void Match_EmptyNeedleReturnsScoreMin()
		{
			Assert.Equal(FuzzySearch.SCORE_MIN, "abc".Match(""));
		}

		[Fact]
		public void Match_NullNeedleReturnsScoreMin()
		{
			Assert.Equal(FuzzySearch.SCORE_MIN, "abc".Match(null));
		}

		[Fact]
		public void Match_NoMatchReturnsScoreMin()
		{
			Assert.Equal(FuzzySearch.SCORE_MIN, "abcdef".Match("axd"));
		}

		[Fact]
		public void FuzzyFilter_FiltersAndSortsByScoreDescending()
		{
			var entries = new List<string> { "README.md", "readme.txt", "config.json" };
			var result = entries.FuzzyFilter("read", s => s);
			Assert.Equal(2, result.Count);
			Assert.Equal("README.md", result[0]);
			Assert.Equal("readme.txt", result[1]);
		}

		[Fact]
		public void LocalizedSingleCharacterAndNonPositiveScoresAreSearchable()
		{
			string[] commands = { "Fetch", "Push...", "Push", "Other" };
			var result = commands.FuzzyFilter("推", s => s, s => s.StartsWith("Push") ? "推送" + s[4..] : null);
			Assert.Equal(new[] { "Push", "Push..." }, result);
			Assert.Equal(new[] { "说明", "提交说明" }, new[] { "提交说明", "说明", "Other" }.FuzzyFilter("明", x => x));
			Assert.True("repo/FEATURE".HasFuzzyMatch("RePo/fE"));
			Assert.Equal(FuzzySearch.SCORE_MIN, "abc".Match("xyz"));
			Assert.Equal(FuzzySearch.SCORE_MIN, "".Match("x"));
		}

		[Theory]
		[InlineData("src/view/NewTabControl.cs", "nTc")]
		[InlineData("工作区/上海分支", "工区分支")]
		[InlineData("shared/sharp/ShellScript", "shscr")]
		[InlineData("développer", "DÉV")]
		[InlineData("docs/gitmm.ja.md", "gitmd")]
		public void SearchAndHighlightAgree(string target, string query)
		{
			var positions = new int[query.Length];
			double score = target.MatchPositions(query, positions);
			Assert.NotEqual(FuzzySearch.SCORE_MIN, score);
			Assert.Equal(target.Match(query), score);
			Assert.Equal(query.ToUpperInvariant(), new string(positions.Select(i => target[i]).ToArray()).ToUpperInvariant());
			Assert.Equal(positions.OrderBy(i => i).Distinct(), positions);
		}

		[Fact]
		public void VeryLongPathsUseBoundedSearchWithValidHighlights()
		{
			var path = new string('q', 1500) + "/分支说明";
			Assert.Single(new[] { path }.FuzzyFilter("分明", s => s));
			var positions = new int[2];
			Assert.NotEqual(FuzzySearch.SCORE_MIN, path.MatchPositions("分明", positions));
			Assert.Equal(new[] { 1501, 1504 }, positions);
		}

		[Fact]
		public void FuzzyFilter_EmptyFilterReturnsAllEntries()
		{
			var entries = new List<string> { "a", "b", "c" };
			var result = entries.FuzzyFilter("", s => s);
			Assert.Equal(3, result.Count);
		}

		[Fact]
		public void FuzzyFilter_NullFilterReturnsAllEntries()
		{
			var entries = new List<string> { "a", "b", "c" };
			var result = entries.FuzzyFilter(null, s => s);
			Assert.Equal(3, result.Count);
		}

		[Fact]
		public void FuzzyFilter_NoMatchReturnsEmpty()
		{
			var entries = new List<string> { "abc", "def" };
			var result = entries.FuzzyFilter("xyz", s => s);
			Assert.Empty(result);
		}

		[Fact]
		public void FuzzyFilter_NullSecondarySelectorWorks()
		{
			var entries = new List<string> { "README.md", "config.json" };
			var result = entries.FuzzyFilter("read", s => s, null);
			Assert.Single(result);
			Assert.Equal("README.md", result[0]);
		}

		[Fact]
		public void FuzzyFilter_UsesSecondarySelectorWhenPrimaryDoesNotMatch()
		{
			var entries = new List<string> { "file1.txt", "file2.txt" };
			var result = entries.FuzzyFilter("read", s => s, s => "readme-" + s);
			Assert.Equal(2, result.Count);
		}
	}
}
