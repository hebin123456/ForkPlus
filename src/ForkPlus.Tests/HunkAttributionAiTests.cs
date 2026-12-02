using System;
using System.Collections.Generic;
using System.Linq;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git.Diff;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// v5.7.0-feature：hunk 归属 AI 建议的纯逻辑回归——解析 AI 输出 + 批量应用标签。
	/// 不依赖真实 AI 服务 / 网络，全部用构造的 AI 输出文本。
	/// </summary>
	public class HunkAttributionAiTests
	{
		private const string PatchA = "diff --git a/A.cs b/A.cs\n--- a/A.cs\n+++ b/A.cs\n@@ -1 +1 @@\n-old\n+new";

		[Fact]
		public void ParseHunkLabelSuggestion_FencedJson_Parsed()
		{
			string output = "```forkplus-hunk-label\n[{\"label\":\"Fix/BUG\",\"reason\":\"修复空引用\"}]\n```";
			HunkLabelSuggestion result = OpenAiService.ParseHunkLabelSuggestion(output);
			Assert.NotNull(result);
			Assert.Equal("fix/bug", result.Label);
			Assert.Contains("空引用", result.Reason);
		}

		[Fact]
		public void ParseHunkLabelSuggestion_WithProse_Parsed()
		{
			string output = "Here is my suggestion:\n[{\"label\":\"refactor\", \"reason\":\"cleanup\"}]\nHope this helps.";
			HunkLabelSuggestion result = OpenAiService.ParseHunkLabelSuggestion(output);
			Assert.NotNull(result);
			Assert.Equal("refactor", result.Label);
		}

		[Fact]
		public void ParseHunkLabelSuggestion_Invalid_ReturnsNull()
		{
			Assert.Null(OpenAiService.ParseHunkLabelSuggestion("no json here"));
			Assert.Null(OpenAiService.ParseHunkLabelSuggestion("[]"));
			Assert.Null(OpenAiService.ParseHunkLabelSuggestion("[{\"reason\":\"missing label\"}]"));
		}

		[Fact]
		public void ParseHunkLabelSuggestion_LabelNormalized()
		{
			string output = "[{\"label\":\"  FEAT/Coupon Code  \",\"reason\":\"\"}]";
			HunkLabelSuggestion result = OpenAiService.ParseHunkLabelSuggestion(output);
			Assert.NotNull(result);
			Assert.Equal("feat/coupon code", result.Label);
		}

		[Fact]
		public void ParseHunkGroupingSuggestions_ParsedAndDeduplicated()
		{
			Guid id1 = Guid.NewGuid();
			Guid id2 = Guid.NewGuid();
			string out1 = "```forkplus-hunk-grouping\n["
				+ "{\"id\":\"" + id1.ToString("N") + "\",\"label\":\"fix/bug\"},"
				+ "{\"id\":\"" + id2.ToString() + "\",\"label\":\"feat/coupon\"},"
				+ "{\"id\":\"" + id1.ToString("N") + "\",\"label\":\"refactor\"},"
				+ "{\"id\":\"not-a-guid\",\"label\":\"ignored\"}"
				+ "]\n```";
			IReadOnlyList<HunkSuggestedLabel> result = OpenAiService.ParseHunkGroupingSuggestions(out1);
			Assert.Equal(2, result.Count);
			Assert.Equal("refactor", result.Single(x => x.Id == id1).Label); // 重复 id 取最后一条
			Assert.Equal("feat/coupon", result.Single(x => x.Id == id2).Label);
		}

		[Fact]
		public void ParseHunkGroupingSuggestions_Invalid_ReturnsEmpty()
		{
			Assert.Empty(OpenAiService.ParseHunkGroupingSuggestions("garbage"));
			Assert.Empty(OpenAiService.ParseHunkGroupingSuggestions("[]"));
		}

		[Fact]
		public void UpdateLabel_ChangesOnlyTarget()
		{
			HunkAttributionService service = new HunkAttributionService();
			HunkAttribution a = service.Add("old", "A.cs", PatchA, 1);
			HunkAttribution b = service.Add("keep", "B.cs", PatchA, 1);

			Assert.True(service.UpdateLabel(a.Id, "  new/label  "));
			Assert.Equal("new/label", a.Label);
			Assert.Equal("keep", b.Label);
			Assert.False(service.UpdateLabel(a.Id, "  new/label  ")); // 无变化返回 false
			Assert.False(service.UpdateLabel(a.Id, "   ")); // 空标签拒绝
			Assert.False(service.UpdateLabel(Guid.NewGuid(), "x")); // 未知 id 拒绝
		}

		[Fact]
		public void ApplyLabelSuggestions_BatchApply_CountsOnlyChanges()
		{
			HunkAttributionService service = new HunkAttributionService();
			HunkAttribution a = service.Add("old", "A.cs", PatchA, 1);
			HunkAttribution b = service.Add("old", "B.cs", PatchA, 1);

			int changed = service.ApplyLabelSuggestions(new[]
			{
				new KeyValuePair<Guid, string>(a.Id, "fix/bug"),
				new KeyValuePair<Guid, string>(b.Id, "old"),       // 无变化
				new KeyValuePair<Guid, string>(Guid.NewGuid(), "x") // 未知 id
			});

			Assert.Equal(1, changed);
			Assert.Equal("fix/bug", a.Label);
			Assert.Equal("old", b.Label);
			Assert.Equal(new[] { "fix/bug", "old" }, service.GetLabels());
		}
	}
}
