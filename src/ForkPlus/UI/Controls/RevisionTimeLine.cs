using System;
using ForkPlus.UI.WpfCompat;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI.Controls
{
	public class RevisionTimeLine : global::Avalonia.Controls.Control
	{
		private readonly Typeface _typeface = new Typeface(FontConstants.ProportionalFontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

		private Brush _labelBrush;

		private DateTime _start, _end;

		private Pen _tickPen;

		private Pen _revisionPen;

		private Brush _activeRevisionBrush;

		private Pen _activeRevisionPen;

		private Sha? _activeRevision;

		private Sha? _activeRevision2;

		private RevisionWithFiles[] _revisions = new RevisionWithFiles[0];

		public Sha? ActiveRevision
		{
			get
			{
				return _activeRevision;
			}
			set
			{
				if (!(_activeRevision == value))
				{
					_activeRevision = value;
					InvalidateVisual();
				}
			}
		}

		public Sha? ActiveRevision2
		{
			get
			{
				return _activeRevision2;
			}
			set
			{
				if (!(_activeRevision2 == value))
				{
					_activeRevision2 = value;
					InvalidateVisual();
				}
			}
		}

		public RevisionWithFiles[] Revisions
		{
			get
			{
				return _revisions;
			}
			set
			{
				if (_revisions != value)
				{
					_revisions = value;
					if (value?.Length > 0)
						(_start, _end) = Period(value);
					InvalidateVisual();
				}
			}
		}

		public RevisionTimeLine()
		{
			RefreshBrushes();
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
		}

		public override void Render(DrawingContext drawingContext)
		{
			base.Render(drawingContext);
			Size renderSize = base.Bounds.Size;
			if (renderSize.Width < 1 || renderSize.Height <= 30) return;
			drawingContext.DrawRectangle(global::ForkPlus.UI.Theme.RevisionTimeLine.BackgroundBrush, null, new Rect(new Point(0.0, 0.0), new Size(renderSize.Width, renderSize.Height - 30.0)));
			RevisionWithFiles[] revisions = Revisions;
			if (revisions == null || revisions.Length == 0)
			{
				return;
			}
			drawingContext.DrawLine(_tickPen, new Point(0.0, renderSize.Height - 30.0), new Point(renderSize.Width, renderSize.Height - 30.0));
			DateTime dateTime = _start;
			DateTime dateTime2 = _end;
			double num = (dateTime2 - dateTime).TotalHours / renderSize.Width;
			DrawRuler(drawingContext, renderSize, dateTime, dateTime2, num);
			RevisionWithFiles revisionWithFiles = null;
			RevisionWithFiles revisionWithFiles2 = null;
			for (int i = 0; i < revisions.Length; i++)
			{
				Sha sha = revisions[i].Sha;
				Sha? activeRevision = ActiveRevision;
				if (sha == activeRevision)
				{
					revisionWithFiles = revisions[i];
					continue;
				}
				sha = revisions[i].Sha;
				activeRevision = ActiveRevision2;
				if (sha == activeRevision)
				{
					revisionWithFiles2 = revisions[i];
					continue;
				}
				double x2 = (revisions[i].AuthorDate - dateTime).TotalHours / num;
				drawingContext.DrawLine(_revisionPen, new Point(x2, 0.0), new Point(x2, renderSize.Height - 30.0));
			}
			if (revisionWithFiles != null)
			{
				DrawActiveRevision(drawingContext, revisionWithFiles, dateTime, num, renderSize.Height - 30.0);
			}
			if (revisionWithFiles2 != null)
			{
				DrawActiveRevision(drawingContext, revisionWithFiles2, dateTime, num, renderSize.Height - 30.0);
			}
		}

		private void DrawActiveRevision(DrawingContext ctx, RevisionWithFiles revision, DateTime startPeriod, double ratio, double height)
		{
			double x = GetX(startPeriod, revision.AuthorDate, ratio);
			PathFigure pathFigure = new PathFigure
			{
				StartPoint = new Point(x - 4.0, 0.0),
				IsClosed = true
			};
			pathFigure.Segments.Add(new PolyLineSegment
		{
			// Migration note：WPF PointCollection → Avalonia 用 List<Point>（Points 是 IList<Point>）。
			Points = new System.Collections.Generic.List<global::Avalonia.Point>
			{
				new Point(x + 4.0, 0.0),
				new Point(x, 5.0)
			},
			IsStroked = false
		});
			PathGeometry pathGeometry = new PathGeometry();
			pathGeometry.Figures.Add(pathFigure);
			ctx.DrawGeometry(_activeRevisionBrush, null, pathGeometry);
			ctx.DrawLine(_activeRevisionPen, new Point(x, 0.0), new Point(x, height));
		}

		// Git history follows ancestry, not author time. Rebased commits may be older than their parents.
		internal static (DateTime Start, DateTime End) Period(RevisionWithFiles[] revisions)
		{
			DateTime min = revisions[0].AuthorDate, max = min;
			foreach (var revision in revisions)
			{
				if (revision.AuthorDate < min) min = revision.AuthorDate;
				if (revision.AuthorDate > max) max = revision.AuthorDate;
			}
			var start = new DateTime(min.Year, min.Month, 1);
			var last = new DateTime(max.Year, max.Month, 1);
			return (start, last.Year == 9999 && last.Month == 12 ? DateTime.MaxValue : last.AddMonths(1));
		}

		private void DrawRuler(DrawingContext ctx, Size size, DateTime start, DateTime end, double ratio)
		{
			int months = (end.Year - start.Year) * 12 + end.Month - start.Month;
			int step = Math.Max(1, (int)Math.Ceiling(months / Math.Max(1, Math.Floor(size.Width / 78))));
			for (int i = 0; i < months; i += step)
			{
				var date = start.AddMonths(i);
				double x = GetX(start, date, ratio);
				ctx.DrawLine(_tickPen, new Point(x, size.Height - 30), new Point(x, size.Height - 24));
				var text = CreateFormattedText(date.ToString("yyyy-MM", CultureInfo.InvariantCulture), TextAlignment.Left);
				if (x + text.Width < size.Width)
					ctx.DrawText(text, new Point(x, size.Height - 21));
			}
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			RefreshBrushes();
			InvalidateVisual();
		}

		private FormattedText CreateFormattedText(string text, TextAlignment alignment = TextAlignment.Center)
		{
			// Migration note：WPF FormattedText 第 7 参 PixelsPerDip 在 Avalonia 不存在，直接省略。
			return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _typeface, 11.0, _labelBrush)
			{
				TextAlignment = alignment
			};
		}

		private static double GetX(DateTime start, DateTime date, double ratio)
		{
			return (date - start).TotalHours / ratio;
		}

		private void RefreshBrushes()
		{
			_labelBrush = global::ForkPlus.UI.Theme.LabelBrush;
			_tickPen = new Pen(global::ForkPlus.UI.Theme.RevisionTimeLine.TickBrush, 1.0);
			_revisionPen = new Pen(global::ForkPlus.UI.Theme.RevisionTimeLine.RevisionBrush, 1.0);
			_activeRevisionBrush = global::ForkPlus.UI.Theme.SystemAccentBrush;
			_activeRevisionPen = new Pen(_activeRevisionBrush, 1.0);
		}
	}
}
