using System;
using System.Collections.Generic;
using System.Linq;

namespace ForkPlus.Git.Diff
{
	/// <summary>
	/// v5.7.0-feature：一条「hunk 归属」记录——把 diff 视图里的一段选中行（逻辑意图）打上标签后存成快照。
	/// 只存 patch 字符串本身，不存行号：选中行的 int[] 是 Diff.Lines 索引，diff 一刷新就失效，
	/// 而 patch 字符串是可独立 git apply 的自包含快照。
	/// </summary>
	public sealed class HunkAttribution
	{
		/// <summary>逻辑意图标签，如 fix/bug、feat/coupon、refactor。同一标签的记录归为一组。</summary>
		public string Label { get; set; }

		/// <summary>改动所属文件路径（diff 的 NewFilepath / OldFilepath）。</summary>
		public string FilePath { get; set; }

		/// <summary>选中行导出的 patch 字符串（含 diff --git 头）。</summary>
		public string PatchText { get; set; }

		/// <summary>选中行数量（用于列表展示"N 行"）。</summary>
		public int SelectedLineCount { get; set; }

		/// <summary>记录创建时间。</summary>
		public DateTime CreatedAt { get; set; } = DateTime.Now;

		/// <summary>稳定 id：用于移除/定位，避免按引用比较。</summary>
		public Guid Id { get; set; } = Guid.NewGuid();

		public HunkAttribution()
		{
		}

		public HunkAttribution(string label, string filePath, string patchText, int selectedLineCount)
		{
			Label = label;
			FilePath = filePath;
			PatchText = patchText;
			SelectedLineCount = selectedLineCount;
		}
	}

	/// <summary>
	/// v5.7.0-feature：hunk 归属的纯逻辑服务。负责记录的增删、按标签分组、按组导出合并 patch。
	/// 不依赖任何 UI / git 调用，便于单元测试。工作区状态完全不接管——这里只是"给 patch 快照打标签分组"。
	/// </summary>
	public sealed class HunkAttributionService
	{
		private readonly List<HunkAttribution> _items = new List<HunkAttribution>();

		public IReadOnlyList<HunkAttribution> Items
		{
			get { return _items; }
		}

		public int Count
		{
			get { return _items.Count; }
		}

		/// <summary>添加一个归属记录；label 与 patch 文本为空则拒绝。</summary>
		public HunkAttribution Add(string label, string filePath, string patchText, int selectedLineCount)
		{
			if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(patchText))
			{
				return null;
			}
			HunkAttribution item = new HunkAttribution(label.Trim(), filePath, patchText, selectedLineCount);
			_items.Add(item);
			return item;
		}

		/// <summary>按 id 移除一条记录。</summary>
		public bool Remove(Guid id)
		{
			int index = _items.FindIndex(x => x.Id == id);
			if (index < 0)
			{
				return false;
			}
			_items.RemoveAt(index);
			return true;
		}

		/// <summary>按 id 修改一条记录的标签（AI 智能分组用）。空标签拒绝，返回是否真的改动。</summary>
		public bool UpdateLabel(Guid id, string newLabel)
		{
			if (string.IsNullOrWhiteSpace(newLabel))
			{
				return false;
			}
			HunkAttribution item = _items.Find(x => x.Id == id);
			if (item == null || string.Equals(item.Label, newLabel.Trim(), StringComparison.Ordinal))
			{
				return false;
			}
			item.Label = newLabel.Trim();
			return true;
		}

		/// <summary>批量应用标签建议（AI 智能分组用），返回实际改动的记录数。无效 id / 空标签被忽略。</summary>
		public int ApplyLabelSuggestions(IEnumerable<KeyValuePair<Guid, string>> suggestions)
		{
			if (suggestions == null)
			{
				return 0;
			}
			int changed = 0;
			foreach (KeyValuePair<Guid, string> pair in suggestions)
			{
				if (UpdateLabel(pair.Key, pair.Value))
				{
					changed++;
				}
			}
			return changed;
		}

		public void Clear()
		{
			_items.Clear();
		}

		/// <summary>所有出现过的标签，按首次出现顺序（便于下拉/列表稳定）。</summary>
		public IReadOnlyList<string> GetLabels()
		{
			List<string> labels = new List<string>();
			foreach (HunkAttribution item in _items)
			{
				if (!labels.Contains(item.Label, StringComparer.Ordinal))
				{
					labels.Add(item.Label);
				}
			}
			return labels;
		}

		/// <summary>取某个标签下的全部记录。</summary>
		public IReadOnlyList<HunkAttribution> GetByLabel(string label)
		{
			return _items.Where(x => string.Equals(x.Label, label, StringComparison.Ordinal)).ToList();
		}

		/// <summary>
		/// 把一组记录导出成一个合并 patch 字符串：用换行拼接各条 patch。
		/// 每条 patch 自带 diff --git 头，git apply 可整文件应用；顺序按加入时间。
		/// </summary>
		public string BuildGroupPatch(string label)
		{
			IReadOnlyList<HunkAttribution> group = GetByLabel(label);
			if (group.Count == 0)
			{
				return null;
			}
			List<string> parts = new List<string>();
			foreach (HunkAttribution item in group)
			{
				if (!string.IsNullOrWhiteSpace(item.PatchText))
				{
					parts.Add(item.PatchText.TrimEnd('\r', '\n'));
				}
			}
			if (parts.Count == 0)
			{
				return null;
			}
			return string.Join("\n", parts) + "\n";
		}

		/// <summary>把所有标签各自的合并 patch 生成出来，key 为标签。供"按标签批量导出多个文件"使用。</summary>
		public IDictionary<string, string> BuildAllGroupPatches()
		{
			Dictionary<string, string> result = new Dictionary<string, string>();
			foreach (string label in GetLabels())
			{
				string patch = BuildGroupPatch(label);
				if (patch != null)
				{
					result[label] = patch;
				}
			}
			return result;
		}
	}
}
