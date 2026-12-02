using System;
using System.Collections.Generic;

namespace ForkPlus.Accounts.AiServices
{
	/// <summary>
	/// v5.7.0-feature：AI 给 hunk 归属建议标签时，喂给 AI 的单条输入。
	/// 只含纯数据（id / 路径 / 当前标签 / patch 文本），不依赖 UI。
	/// </summary>
	public sealed class HunkAttributionInput
	{
		public Guid Id { get; set; }

		public string FilePath { get; set; }

		public string CurrentLabel { get; set; }

		public string PatchText { get; set; }
	}

	/// <summary>
	/// v5.7.0-feature：AI 对单个 hunk 的标签建议（含一句理由，供 UI 提示）。
	/// </summary>
	public sealed class HunkLabelSuggestion
	{
		public string Label { get; set; }

		public string Reason { get; set; }
	}

	/// <summary>
	/// v5.7.0-feature：AI 智能分组的一条结果——把某个 id 的记录改成新标签。
	/// </summary>
	public sealed class HunkSuggestedLabel
	{
		public Guid Id { get; set; }

		public string Label { get; set; }
	}
}
