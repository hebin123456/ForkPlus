using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using ForkPlus.Git.Diff.Presentation;
using ForkPlus.Settings;
using AvaloniaEdit.Rendering;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using ForkPlus.UI.Controls.Editor.Diff.LineBlame;

namespace ForkPlus.UI.Controls.Editor.Diff
{
	internal class DiffLineNumberMargin : ClearTypeLineNumberMargin
	{
		private struct LineNumber
		{
			public int? From;

			public int? To;

			public LineNumber(int? from, int? to)
			{
				From = from;
				To = to;
			}
		}

		private static readonly Typeface _typeface;

		// Migration note：WPF 原基类（AvalonEdit TextEditorMargin 系）的 typeface/emSize 字段在此补声明
		private Typeface typeface = _typeface;

		private double emSize = 11.0;

		private static readonly Brush _lightBrush;

		private static readonly Brush _darkBrush;

		private static readonly Pen _separatorPenLight;

		private static readonly Pen _separatorPenDark;

		private static readonly double HorizontalMargin;

		private static readonly double ExtraMeasurePadding;

		private readonly FormattedText _minusText;

		private readonly FormattedText _plusText;

		private readonly DiffViewMode _diffViewMode;

		private Brush _brush;

		private Pen _separatorPen;

		private int _lineNumberLength = 2;

		private Dictionary<int, LineNumber> _lineNumbers = new Dictionary<int, LineNumber>();

		private bool _showDiffMarks;

		[Null]
		private LineBlameHoverController _lineBlameHoverController;

		private double DiffMarksColumnWidth
		{
			get
			{
				if (!_showDiffMarks)
				{
					return 0.0;
				}
				return 8.0;
			}
		}

		static DiffLineNumberMargin()
		{
			// v3.12 修复（行号/±标记被代码区遮挡）：WPF 原版 Typeface 第 5 参指定 fallback
			// FontFamily("Courier New")，迁移时丢失。Avalonia 无该构造重载，用内联 fallback
			// 列表等价表达：非 Windows 平台无 Consolas 时回退到等宽字体（Courier New →
			// monospace），避免回退到比例字体导致行号实际宽度与测量宽度（'9'×N）不一致、
			// 右缘被代码区遮住一点。
			_typeface = new Typeface(FontSetup.EditorFontFamily, FontStyles.Normal, FontWeights.Normal);
			_lightBrush = new SolidColorBrush(Color.FromRgb(192, 192, 192));
			_darkBrush = new SolidColorBrush(Color.FromRgb(160, 160, 160));
			_separatorPenLight = new Pen(new SolidColorBrush(Color.FromRgb(218, 218, 215)), 1.0);
			_separatorPenDark = new Pen(new SolidColorBrush(Color.FromRgb(110, 110, 110)), 1.0);
			HorizontalMargin = 7.0;
			ExtraMeasurePadding = 6.0;
		}

		public DiffLineNumberMargin(DiffViewMode diffViewMode)
		{
			// Migration note：WPF 原基类的 typeface/emSize 字段在此补声明
			this.typeface = _typeface;
			emSize = 11.0;
			RefreshBrushes();
			_minusText = new FormattedText("-", CultureInfo.InvariantCulture, FlowDirection.RightToLeft, _typeface, 15.0, _brush);
			_plusText = new FormattedText("+", CultureInfo.InvariantCulture, FlowDirection.RightToLeft, _typeface, 13.0, _brush);
			_diffViewMode = diffViewMode;
			_showDiffMarks = ForkPlusSettings.Default.DiffShowChangeMarks;
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
			WeakEventManager<NotificationCenter, EventArgs<bool>>.AddHandler(NotificationCenter.Current, "DiffShowChangeMarksChanged", DiffShowChangeMarksChanged);
			RenderOptionsShim.SetClearTypeHint(this, ClearTypeHint.Enabled);
		}

		/// <summary>由 FileDiffControl 在每次内容刷新时注入 blame 上下文；null 表示当前 diff 不提供 blame。</summary>
		internal void SetLineBlameContext([Null] LineBlameContext context)
		{
			_lineBlameHoverController?.Dispose();
			_lineBlameHoverController = null;
			if (context != null)
			{
				_lineBlameHoverController = new LineBlameHoverController(this, context);
			}
		}

		internal global::AvaloniaEdit.Rendering.TextView TextViewForBlame => base.TextView;

		/// <summary>
		/// 行号区命中测试：返回悬停的是 diff 哪一侧、两侧原始行号以及该行在视口中的位置。
		/// Split 模式下按 margin 水平中线分左右；所选一侧没有行号（新增行在旧侧/删除行在新侧）时
		/// 回退到另一侧，避免悬停空白行号时无反应。
		/// </summary>
		[Null]
		internal LineBlameHitInfo HitTestLineBlame(Point position)
		{
			global::AvaloniaEdit.Rendering.TextView textView = base.TextView;
			if (textView == null || !textView.VisualLinesValid)
			{
				return null;
			}
			try
			{
				global::AvaloniaEdit.Rendering.VisualLine visualLine = textView.GetVisualLineFromVisualTop(position.Y + textView.ScrollOffset.Y);
				if (visualLine == null)
				{
					return null;
				}
				if (!_lineNumbers.TryGetValue(visualLine.FirstDocumentLine.LineNumber - 1, out LineNumber value))
				{
					return null;
				}
				bool oldSide;
				if (_diffViewMode == DiffViewMode.SideBySideOld)
				{
					oldSide = true;
				}
				else if (_diffViewMode == DiffViewMode.SideBySideNew)
				{
					oldSide = false;
				}
				else
				{
					oldSide = position.X < base.Bounds.Width / 2.0;
				}
				int oldLine = value.From ?? 0;
				int newLine = value.To ?? 0;
				if (oldSide && oldLine == 0)
				{
					if (newLine == 0)
					{
						return null;
					}
					oldSide = false;
				}
				else if (!oldSide && newLine == 0)
				{
					if (oldLine == 0)
					{
						return null;
					}
					oldSide = true;
				}
				return new LineBlameHitInfo
				{
					OldSide = oldSide,
					OldLine = oldLine,
					NewLine = newLine,
					Top = visualLine.VisualTop - textView.ScrollOffset.Y,
					Height = visualLine.Height
				};
			}
			catch (Exception ex)
			{
				Log.Error("LineBlame hit test failed: " + ex);
				return null;
			}
		}

		protected override void OnPointerMoved(global::Avalonia.Input.PointerEventArgs e)
		{
			base.OnPointerMoved(e);
			_lineBlameHoverController?.OnPointerMoved(e);
		}

		protected override void OnPointerExited(global::Avalonia.Input.PointerEventArgs e)
		{
			base.OnPointerExited(e);
			_lineBlameHoverController?.OnPointerExited();
		}

		protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
		{
			base.OnDetachedFromVisualTree(e);
			_lineBlameHoverController?.OnMarginDetached();
		}

		// Reuse the rendered sides. Headers, alignment rows and EOF markers have no file line.
		internal (int? From, int? To) FileLines(int documentLine)
		{
			return _lineNumbers.TryGetValue(documentLine - 1, out LineNumber line) ? (line.From, line.To) : default;
		}

		public void UpdateLineNumbersData([Null] VisualPatch visualPatch)
		{
			_lineNumbers.Clear();
			if (visualPatch == null)
			{
				_lineNumberLength = 2;
				return;
			}
			int val = 0;
			VisualChunk[] visualChunks = visualPatch.VisualDiff.VisualChunks;
			foreach (VisualChunk obj in visualChunks)
			{
				int num = obj.Node.FromStart;
				int num2 = obj.Node.ToStart;
				ForkPlus.Git.Diff.Presentation.VisualLine[] visualLines = obj.VisualLines;
				foreach (ForkPlus.Git.Diff.Presentation.VisualLine visualLine in visualLines)
				{
					switch (visualLine.Type)
					{
					case LineType.Context:
						_lineNumbers[visualLine.LineNumber] = new LineNumber(num, num2);
						num++;
						num2++;
						break;
					case LineType.Deleted:
						_lineNumbers[visualLine.LineNumber] = new LineNumber(num, null);
						num++;
						break;
					case LineType.Added:
						_lineNumbers[visualLine.LineNumber] = new LineNumber(null, num2);
						num2++;
						break;
					}
				}
				val = Math.Max(num, val);
				val = Math.Max(num2, val);
			}
			int num3 = Math.Max(2, val.ToString().Length);
			if (num3 != _lineNumberLength)
			{
				_lineNumberLength = num3;
				InvalidateMeasure();
			}
		}

		protected override Size MeasureOverride(Size availableSize)
		{
			if (_diffViewMode == DiffViewMode.Split)
			{
				return new Size(CreateFormattedText(new string('9', _lineNumberLength * 2)).Width + HorizontalMargin * 3.0 + DiffMarksColumnWidth + ExtraMeasurePadding, 0.0);
			}
			return new Size(CreateFormattedText(new string('9', _lineNumberLength)).Width + HorizontalMargin * 2.0 + DiffMarksColumnWidth + ExtraMeasurePadding, 0.0);
		}

		public override void Render(DrawingContext drawingContext)
		{
			base.Render(drawingContext);
			// v4.0.12 同类加固（CodeEditorLineNumberMargin 崩溃同因）：视觉行失效期（Redraw()/
			// 文档变更后、Measure 重建前）访问 TextView.VisualLines 会抛 VisualLinesInvalidException，
			// 且 Avalonia 同步提交路径（WndProc → Compositor.Commit）会把异常上抛成进程终止。
			// 与 TextView.Render / CodeEditorLineNumberMargin 同款防御：无效期整帧跳过
			//（该帧 TextView 自身也不渲染任何文本），背景已由 base.Render 绘制。
			TextView textView = base.TextView;
			if (textView == null || !textView.VisualLinesValid)
			{
				return;
			}
			if (_diffViewMode == DiffViewMode.Split)
			{
				foreach (global::AvaloniaEdit.Rendering.VisualLine visualLine in textView.VisualLines)
				{
					if (!_lineNumbers.TryGetValue(visualLine.FirstDocumentLine.LineNumber - 1, out var value))
					{
						continue;
					}
					// 2026-09-15 修复：基线对齐（见 GetLineTextBaselineY 头注释），± 标记同理按自身 Baseline 落线。
					double baselineY = GetLineTextBaselineY(visualLine);
					int? from = value.From;
					if (from.HasValue)
					{
						DrawRightAlignedText(drawingContext, from.GetValueOrDefault().ToString(), (base.Bounds.Size.Width - HorizontalMargin - DiffMarksColumnWidth) / 2.0, baselineY);
						if (_showDiffMarks && !value.To.HasValue)
						{
							// v3.12 修复：WPF 的 RTL FormattedText DrawText(origin) 以 origin 为右上角向左绘制，
							// 原坐标 (Width-1) 即"右缘贴 Width-1"；Avalonia 的 origin 恒为左上角，须显式减宽度，
							// 否则 ±标记溢出 margin 右边界 ~7px 被代码区遮住一点。
							drawingContext.DrawText(_minusText, new Point(base.Bounds.Size.Width - 1.0 - _minusText.Width, baselineY - _minusText.Baseline));
						}
					}
					from = value.To;
					if (from.HasValue)
					{
						DrawRightAlignedText(drawingContext, from.GetValueOrDefault().ToString(), base.Bounds.Size.Width - HorizontalMargin - DiffMarksColumnWidth, baselineY);
						if (_showDiffMarks && !value.From.HasValue)
						{
							drawingContext.DrawText(_plusText, new Point(base.Bounds.Size.Width - 1.0 - _plusText.Width, baselineY - _plusText.Baseline));
						}
					}
				}
			}
			else if (_diffViewMode == DiffViewMode.SideBySideOld)
			{
				foreach (global::AvaloniaEdit.Rendering.VisualLine visualLine2 in textView.VisualLines)
				{
					if (!_lineNumbers.TryGetValue(visualLine2.FirstDocumentLine.LineNumber - 1, out var value2))
					{
						continue;
					}
					double baselineY2 = GetLineTextBaselineY(visualLine2);
					int? from = value2.From;
					if (from.HasValue)
					{
						DrawRightAlignedText(drawingContext, from.GetValueOrDefault().ToString(), base.Bounds.Size.Width - HorizontalMargin - DiffMarksColumnWidth, baselineY2);
						if (_showDiffMarks && !value2.To.HasValue)
						{
							drawingContext.DrawText(_minusText, new Point(base.Bounds.Size.Width - 1.0 - _minusText.Width, baselineY2 - _minusText.Baseline));
						}
					}
				}
			}
			else if (_diffViewMode == DiffViewMode.SideBySideNew)
			{
				foreach (global::AvaloniaEdit.Rendering.VisualLine visualLine3 in textView.VisualLines)
				{
					if (!_lineNumbers.TryGetValue(visualLine3.FirstDocumentLine.LineNumber - 1, out var value3))
					{
						continue;
					}
					double baselineY3 = GetLineTextBaselineY(visualLine3);
					int? from = value3.To;
					if (from.HasValue)
					{
						DrawRightAlignedText(drawingContext, from.GetValueOrDefault().ToString(), base.Bounds.Size.Width - HorizontalMargin - DiffMarksColumnWidth, baselineY3);
						if (_showDiffMarks && !value3.From.HasValue)
						{
							drawingContext.DrawText(_plusText, new Point(base.Bounds.Size.Width - 1.0 - _plusText.Width, baselineY3 - _plusText.Baseline));
						}
					}
				}
				drawingContext.DrawLine(_separatorPen, new Point(0.0, 0.0), new Point(0.0, base.Bounds.Size.Height));
			}
			drawingContext.DrawLine(_separatorPen, new Point(base.Bounds.Size.Width - DiffMarksColumnWidth - 2.0, 0.0), new Point(base.Bounds.Size.Width - DiffMarksColumnWidth - 2.0, base.Bounds.Size.Height));
		}

		private void DiffShowChangeMarksChanged(object sender, EventArgs<bool> e)
		{
			_showDiffMarks = ForkPlusSettings.Default.DiffShowChangeMarks;
			InvalidateMeasure();
			InvalidateVisual();
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			RefreshBrushes();
		}

		private void RefreshBrushes()
	{
		// 优先读资源（CustomColorsDialog 覆盖或主题字典），取不到回退到 light/dark 静态画刷。
		_brush = global::ForkPlus.UI.Theme.FindBrush("LineNumberTextBrush") ?? TryFindColorBrush("LineNumber.ForegroundColor")
			?? (global::ForkPlus.App.DisplayTheme.IsDarkBase() ? _darkBrush : _lightBrush);
		Color? sepColor = TryFindColor("LineNumber.SeparatorColor");
		_separatorPen = sepColor.HasValue
			? new Pen(new SolidColorBrush(sepColor.Value), 1.0)
			: (global::ForkPlus.App.DisplayTheme.IsDarkBase() ? _separatorPenDark : _separatorPenLight);
	}

	private static Color? TryFindColor(string key)
	{
		object res = Application.Current?.TryFindResource(key);
		if (res is Color c) return c;
		if (res is SolidColorBrush b) return b.Color;
		return null;
	}

	private static Brush TryFindColorBrush(string key)
	{
		Color? c = TryFindColor(key);
		return c.HasValue ? new SolidColorBrush(c.Value) : null;
	}

		private FormattedText CreateFormattedText(string text)
		{
			return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.RightToLeft, typeface, emSize, _brush);
		}

		/// <summary>右对齐绘制行号/数字，<paramref name="baseline" /> 为文本基线在视口内的 Y
		///（2026-09-15 修复：按 FormattedText.Baseline 落到代码基线上，替代旧的槽顶对齐，
		/// 消除 CJK 行/字号差异导致的行号与代码垂直错位，详见 ClearTypeLineNumberMargin.GetLineTextBaselineY）。</summary>
		private void DrawRightAlignedText(DrawingContext drawingContext, string text, double right, double baseline)
		{
			FormattedText formattedText = CreateFormattedText(text);
			drawingContext.DrawText(formattedText, new Point(right - formattedText.Width, baseline - formattedText.Baseline));
		}
	}
}
