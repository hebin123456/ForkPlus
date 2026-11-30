using System;
using System.Collections.Generic;
using System.Linq;
using ForkPlus.Git.Diff;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// v5.7.0-feature：hunk 归属轻量版的纯逻辑回归。
	/// 覆盖增删、按标签分组、按组导出合并 patch、文件名清洗等价逻辑。
	/// </summary>
	public class HunkAttributionServiceTests
	{
		private const string PatchA = "diff --git a/A.cs b/A.cs\n--- a/A.cs\n+++ b/A.cs\n@@ -1 +1 @@\n-old\n+new";
		private const string PatchB = "diff --git a/B.cs b/B.cs\n--- a/B.cs\n+++ b/B.cs\n@@ -2 +2 @@\n-x\n+y";
		private const string PatchC = "diff --git a/C.cs b/C.cs\n--- a/C.cs\n+++ b/C.cs\n@@ -3 +3 @@\n-p\n+q";

		[Fact]
		public void Add_EmptyLabel_Rejected()
		{
			HunkAttributionService service = new HunkAttributionService();
			Assert.Null(service.Add("   ", "A.cs", PatchA, 1));
			Assert.Equal(0, service.Count);
		}

		[Fact]
		public void Add_EmptyPatch_Rejected()
		{
			HunkAttributionService service = new HunkAttributionService();
			Assert.Null(service.Add("fix/bug", "A.cs", "  ", 1));
			Assert.Equal(0, service.Count);
		}

		[Fact]
		public void Add_LabelTrimmed_Stored()
		{
			HunkAttributionService service = new HunkAttributionService();
			HunkAttribution item = service.Add("  fix/bug  ", "A.cs", PatchA, 3);
			Assert.NotNull(item);
			Assert.Equal("fix/bug", item.Label);
			Assert.Equal("A.cs", item.FilePath);
			Assert.Equal(3, item.SelectedLineCount);
			Assert.Equal(1, service.Count);
		}

		[Fact]
		public void GetLabels_UniqueInFirstSeenOrder()
		{
			HunkAttributionService service = new HunkAttributionService();
			service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("feat/coupon", "B.cs", PatchB, 1);
			service.Add("fix/bug", "C.cs", PatchA, 1);

			IReadOnlyList<string> labels = service.GetLabels();
			Assert.Equal(new[] { "fix/bug", "feat/coupon" }, labels);
		}

		[Fact]
		public void GetByLabel_ReturnsOnlyMatchingGroup()
		{
			HunkAttributionService service = new HunkAttributionService();
			service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("feat/coupon", "B.cs", PatchB, 1);
			service.Add("fix/bug", "C.cs", PatchA, 2);

			Assert.Equal(2, service.GetByLabel("fix/bug").Count);
			Assert.Single(service.GetByLabel("feat/coupon"));
			Assert.Empty(service.GetByLabel("nonexistent"));
		}

		[Fact]
		public void BuildGroupPatch_ConcatenatesPatchesWithNewline()
		{
			HunkAttributionService service = new HunkAttributionService();
			service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("fix/bug", "B.cs", PatchB, 1);

			string patch = service.BuildGroupPatch("fix/bug");
			Assert.NotNull(patch);
			Assert.Contains("a/A.cs", patch);
			Assert.Contains("a/B.cs", patch);
			Assert.Equal(2, patch.Split(new[] { "diff --git" }, StringSplitOptions.None).Length - 1);
			Assert.EndsWith("\n", patch);
		}

		[Fact]
		public void BuildGroupPatch_MissingLabel_ReturnsNull()
		{
			HunkAttributionService service = new HunkAttributionService();
			Assert.Null(service.BuildGroupPatch("none"));
		}

		[Fact]
		public void BuildAllGroupPatches_OneEntryPerLabel()
		{
			HunkAttributionService service = new HunkAttributionService();
			service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("feat/coupon", "B.cs", PatchB, 1);
			service.Add("fix/bug", "C.cs", PatchC, 1);

			IDictionary<string, string> all = service.BuildAllGroupPatches();
			Assert.Equal(2, all.Count);
			Assert.Contains("fix/bug", all.Keys);
			Assert.Contains("feat/coupon", all.Keys);
			Assert.Contains("a/A.cs", all["fix/bug"]);
			Assert.Contains("a/C.cs", all["fix/bug"]);
			Assert.DoesNotContain("a/B.cs", all["fix/bug"]);
		}

		[Fact]
		public void Remove_ById_RemovesOnlyThatItem()
		{
			HunkAttributionService service = new HunkAttributionService();
			HunkAttribution first = service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("fix/bug", "B.cs", PatchB, 1);

			Assert.True(service.Remove(first.Id));
			Assert.False(service.Remove(first.Id));
			Assert.Equal(1, service.Count);
			Assert.Equal("B.cs", service.Items[0].FilePath);
		}

		[Fact]
		public void Clear_RemovesEverything()
		{
			HunkAttributionService service = new HunkAttributionService();
			service.Add("fix/bug", "A.cs", PatchA, 1);
			service.Add("feat/coupon", "B.cs", PatchB, 1);
			service.Clear();
			Assert.Equal(0, service.Count);
			Assert.Empty(service.GetLabels());
		}

		[Fact]
		public void Ids_AreUnique()
		{
			HunkAttributionService service = new HunkAttributionService();
			HunkAttribution a = service.Add("g", "A.cs", PatchA, 1);
			HunkAttribution b = service.Add("g", "B.cs", PatchB, 1);
			Assert.NotEqual(a.Id, b.Id);
		}
	}
}
