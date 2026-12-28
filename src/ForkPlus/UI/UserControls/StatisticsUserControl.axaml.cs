using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using OxyPlot.Avalonia;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Avalonia.Threading;
using PieSeries = global::OxyPlot.Series.PieSeries;
using BarSeries = global::OxyPlot.Series.BarSeries;
using Axis = global::OxyPlot.Axes.Axis;
using LinearAxis = global::OxyPlot.Axes.LinearAxis;
using CategoryAxis = global::OxyPlot.Axes.CategoryAxis;
using Series = global::OxyPlot.Series.Series;

namespace ForkPlus.UI.UserControls
{
	public partial class StatisticsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		public class AuthorStatViewModel : INotifyPropertyChanged
		{
			public string Name { get; }

			public int TotalCommits { get; }
			public string Color { get; }

			public event PropertyChangedEventHandler PropertyChanged
			{
				add
				{
				}
				remove
				{
				}
			}

			public AuthorStatViewModel(string name, int totalCommits, string color)
			{
				Name = name;
				TotalCommits = totalCommits;
				Color = color;
			}
		}

		/// <summary>代码行数列表行 ViewModel。每行一个语言。</summary>
		public class CodeLineLanguageViewModel
		{
			public string Name { get; }
			public long Files { get; }
			public long Code { get; }
			public long Comments { get; }
			public long Blanks { get; }
			/// <summary>饼图色块颜色，XAML 里 Rectangle.Fill 绑定。</summary>
			public string Color { get; }

			public CodeLineLanguageViewModel(string name, long files, long code, long comments, long blanks, string color)
			{
				Name = name;
				Files = files;
				Code = code;
				Comments = comments;
				Blanks = blanks;
				Color = color;
			}
		}

		public static class PlotHelper
		{
			public static PlotModel CreateLinePlotModel()
			{
				PlotModel obj = new PlotModel
				{
					Axes = 
					{
						(Axis)new LinearAxis
						{
							Position = AxisPosition.Left,
							MinimumMajorStep = 1,
							Minimum = 0.0,
							IsZoomEnabled = false,
							TickStyle = TickStyle.None,
							MajorGridlineStyle = LineStyle.Solid,
							MinorGridlineStyle = LineStyle.Dot
						},
						(Axis)new CategoryAxis
						{
							Position = AxisPosition.Bottom,
							Angle = 0,
							IsPanEnabled = false,
							IsZoomEnabled = false,
							TickStyle = TickStyle.None,
							MajorGridlineStyle = LineStyle.Dot
						}
					}
				};
				RefreshPlotColors(obj);
				return obj;
			}

			public static PlotModel CreatePiePlotModel()
			{
				PlotModel obj = new PlotModel
				{
					Padding = new OxyThickness(4),
					PlotMargins = new OxyThickness(0.0, 0.0, 0.0, 0.0),
					Series = { (Series)new PieSeries
					{
						InnerDiameter = 0.60,
						InsideLabelFormat = null,
						OutsideLabelFormat = null,
						ExplodedDistance = 0.0,
						StrokeThickness = 0.0,
						StartAngle = 0.0,
						AngleSpan = 360.0,
						AreInsideLabelsAngled = true,
						TickLabelDistance = 0.0,
						TickDistance = 8.0,
						TickHorizontalLength = 0.0,
						TickRadialLength = 0.0,
						ColorField = "Fill",
						LabelField = "Label",
						ValueField = "Value",
						IsExplodedField = "IsExploded"
					} }
				};
				RefreshPlotColors(obj);
				return obj;
			}

			public static PlotModel CreateWeekDayPlotModel(DayOfWeek[] daysOfWeek)
			{
				PlotModel obj = new PlotModel
				{
					Padding = new OxyThickness(4),
					Axes = 
					{
						(Axis)new LinearAxis
						{
							Key = "Value",
							Position = AxisPosition.Left,
							Minimum = 0.0,
							IsZoomEnabled = false,
							TickStyle = TickStyle.None,
							MajorGridlineStyle = LineStyle.Solid,
							MinorGridlineStyle = LineStyle.Dot
						},
						(Axis)new CategoryAxis
						{
							Key = "Category",
							Position = AxisPosition.Bottom,
							IsZoomEnabled = false,
							TickStyle = TickStyle.None,
							MajorGridlineStyle = LineStyle.Solid,
							ItemsSource = daysOfWeek.Map((DayOfWeek x) => Translate(x.ToString().Substring(0, 3)))
						}
					},
				Series = { (Series)new BarSeries
				{
					XAxisKey = "Value",
					YAxisKey = "Category",
					StrokeThickness = 0.0,
					FillColor = _colors[0]
					// 2026-09-11：移除 TrackerFormatString，先用默认 tracker（与 PieSeries 一致），
					// 排查柱状图 tooltip 不显示的根因。若默认能显示再调格式。
				} }
				};
				RefreshPlotColors(obj);
				return obj;
			}

			public static PlotModel CreateDayHourPlotModel()
			{
				PlotModel plotModel = new PlotModel
				{
					Padding = new OxyThickness(4)
				};
				plotModel.Axes.Add(new LinearAxis
				{
					Key = "Value",
					Position = AxisPosition.Left,
					Minimum = 0.0,
					IsZoomEnabled = false,
					TickStyle = TickStyle.None,
					MajorGridlineStyle = LineStyle.Solid,
					MinorGridlineStyle = LineStyle.Dot
				});
				plotModel.Axes.Add(new CategoryAxis
				{
					Key = "Category",
					Position = AxisPosition.Bottom,
					IsZoomEnabled = false,
					TickStyle = TickStyle.None,
					MajorGridlineStyle = LineStyle.Solid,
					ItemsSource = new string[24]
					{
						"0", "1", "2", "3", "4", "5", "6", "7", "8", "9",
						"10", "11", "12", "13", "14", "15", "16", "17", "18", "19",
						"20", "21", "22", "23"
					}
				});
			plotModel.Series.Add(new BarSeries
			{
				XAxisKey = "Value",
				YAxisKey = "Category",
				StrokeThickness = 0.0,
				FillColor = _colors[0]
				// 2026-09-11：移除 TrackerFormatString，先用默认 tracker 排查。
			});
				RefreshPlotColors(plotModel);
				return plotModel;
			}

			public static void RefreshPlotColors(PlotModel plot)
			{
				plot.Background = BackgroundColor;
				plot.PlotAreaBorderColor = OxyColors.Transparent;
				plot.PlotAreaBackground = BackgroundColor;
				if (plot.Axes.FirstItem((Axis x) => x is LinearAxis) is LinearAxis linearAxis)
				{
					linearAxis.MinimumMajorStep = 1;
					linearAxis.MajorGridlineColor = BorderColor;
					linearAxis.MinorGridlineColor = BorderColor;
					linearAxis.TextColor = SecondaryLabelColor;
				}
				if (plot.Axes.FirstItem((Axis x) => x is CategoryAxis) is CategoryAxis categoryAxis)
				{
					categoryAxis.MajorGridlineColor = BorderColor;
					categoryAxis.TextColor = SecondaryLabelColor;
				}
				if (plot.Series.FirstItem((Series x) => x is PieSeries) is PieSeries pieSeries)
				{
					pieSeries.InsideLabelColor = LabelColor;
					pieSeries.TextColor = SecondaryLabelColor;
				}
			}
		}

		private static readonly OxyColor[] _colors = new OxyColor[13]
		{
			((Color)ColorConverter.ConvertFromString("#3982DD")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#27AD88")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#E8913E")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#FF3B30")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#A2845E")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#CB73E1")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#FFCC00")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#8E8E91")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#FF2968")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#30D5C8")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#5856D6")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B4D435")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#FF6F61")).ToOxyColor()
		};

		private static readonly OxyColor[] _pieChartColors = new OxyColor[13]
		{
			((Color)ColorConverter.ConvertFromString("#B33982DD")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B327AD88")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3E8913E")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3FF3B30")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3A2845E")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3CB73E1")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3FFCC00")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B38E8E91")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3FF2968")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B330D5C8")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B35856D6")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3B4D435")).ToOxyColor(),
			((Color)ColorConverter.ConvertFromString("#B3FF6F61")).ToOxyColor()
		};

		[Null]
		private GitModule _gitModule;

		[Null]
		private string _initialRef;
		private bool _activityLoaded, _codeLoaded, _aiLoaded;
		private ForkPlus.Services.CalendarDateRange? _activityFilter;
		private int _activityToken, _codeToken;

		private PlotModel _linePlotModel;

		private PlotModel _piePlotModel;

		private PlotModel _weekDayPlotModel;

		private PlotModel _dayHourPlotModel;

		/// <summary>代码行数饼图的 PlotModel（按语言代码行数占比）。</summary>
		private PlotModel _codeLinesPieModel;

		/// <summary>AI 作者归属饼图的 PlotModel（Human/AI/Unknown 新增行占比）。</summary>
		private PlotModel _aiPieModel;

		/// <summary>代码行数后台任务队列。串行化多次 refresh，避免切换 ref 时并发 spawn tokei。</summary>
		private readonly JobQueue _codeLinesJobQueue = new JobQueue();

		/// <summary>AI 统计后台任务队列。串行化多次 refresh（切范围/重试），避免并发 spawn git-ai。</summary>
		private readonly JobQueue _aiStatsJobQueue = new JobQueue();

		/// <summary>AI 统计刷新令牌。每次 RefreshAiStats 自增，回投 UI 时校验，丢弃过期任务结果。</summary>
		private int _aiStatsRefreshToken;

		/// <summary>当前 AI 统计选中的范围提交数；-1 = 全部历史。</summary>
		private int _currentAiRangeCount = -1;

		/// <summary>防止范围下拉初始化期间 SelectionChanged 触发查询。</summary>
		private bool _isAiRangeInitializing;

		/// <summary>当前代码行数查询选中的 refSpec。null/空 = 工作区 snapshot。</summary>
		[Null]
		private string _currentCodeLinesRef;

		/// <summary>防止 Ref 列表初始化 SelectionChanged 事件触发查询。</summary>
		private bool _isCodeLinesRefInitializing;


		/// <summary>Ref 下拉的当前过滤视图（搜索框输入时刷新，Workspace 项始终保留）。</summary>
		private ForkPlus.UI.WpfCompat.ListCollectionView _codeLineRefsView;

		private bool _isCalendarUpdatingInProgress;

		private static OxyColor BorderColor => global::ForkPlus.UI.Theme.BorderBrush.ToOxyColor();

		private static OxyColor BackgroundColor => global::ForkPlus.UI.Theme.RevisionList.ItemBackgroundBrush.ToOxyColor();

		private static OxyColor SecondaryLabelColor => global::ForkPlus.UI.Theme.SecondaryLabelBrush.ToOxyColor();

		private static OxyColor LabelColor => global::ForkPlus.UI.Theme.LabelBrush.ToOxyColor();

		public StatisticsUserControl()
		{
			InitializeComponent();
			ApplyLocalization();
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
			_linePlotModel = PlotHelper.CreateLinePlotModel();
			LinePlot.Model = _linePlotModel;
			_piePlotModel = PlotHelper.CreatePiePlotModel();
			PiePlot.Model = _piePlotModel;
			_weekDayPlotModel = PlotHelper.CreateWeekDayPlotModel(DaysOfWeek());
			WeekDayPlot.Model = _weekDayPlotModel;
			_dayHourPlotModel = PlotHelper.CreateDayHourPlotModel();
			DayHourPlot.Model = _dayHourPlotModel;
			// 代码行数饼图复用 CreatePiePlotModel（同样的 PieSeries 配置）
			_codeLinesPieModel = PlotHelper.CreatePiePlotModel();
			CodeLinesPiePlot.Model = _codeLinesPieModel;
			// AI 作者归属饼图同样复用（Human/AI/Unknown 三片）
			_aiPieModel = PlotHelper.CreatePiePlotModel();
			AiPiePlot.Model = _aiPieModel;
			DateRangeButton.DateRangeChanged += delegate
			{
				if (!_isCalendarUpdatingInProgress)
				{
					UpdatePreview(_gitModule, DateRangeButton.DateRange.ToServiceCalendarDateRange());
				}
			};
			StatsContainer.Collapse();
			FallbackUserControl.FallbackTitle = Translate("Generating statistics...");
			FallbackUserControl.Show();
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			FallbackUserControl.FallbackTitle = Translate(FallbackUserControl.FallbackTitle);
		}

		internal void StopLoading()
		{
			_gitModule = null;
			_activityToken++;
			_codeToken++;
			_aiStatsRefreshToken++;
		}

		public void ShowStatistics(GitModule gitModule)
		{
			ShowStatistics(gitModule, null, false);
		}

		/// <param name="initialRef">初始统计的 refSpec（分支/tag/sha）。null 或空 = Workspace snapshot。</param>
		/// <param name="scrollToCodeLines">直接打开代码行数页。</param>
		public void ShowStatistics(GitModule gitModule, [Null] string initialRef, bool scrollToCodeLines)
		{
			bool changed = _gitModule != gitModule;
			_gitModule = gitModule;
			_initialRef = initialRef;
			_activityToken++;
			_codeToken++;
			_aiStatsRefreshToken++;
			_activityLoaded = _codeLoaded = _aiLoaded = false;
			if (changed) CodeLinesExcludeBox.Text = "";
			Button active = AiPage.IsVisible ? AiTab : CodeLinesPage.IsVisible ? LinesTab : ActivityTab;
			ShowPage(scrollToCodeLines ? LinesTab : changed ? ActivityTab : active);
		}

		private void Page_Click(object sender, RoutedEventArgs e) => ShowPage((Button)sender);

		private void ShowPage(Button tab)
		{
			ActivityPage.IsVisible = ActivityTools.IsVisible = DateRangeButton.IsVisible = tab == ActivityTab;
			CodeLinesPage.IsVisible = tab == LinesTab;
			AiPage.IsVisible = tab == AiTab;
			foreach (var button in new[] { ActivityTab, LinesTab, AiTab })
				button.Classes.Set("active", button == tab);

			if (_gitModule == null) return;
			if (tab == ActivityTab && !_activityLoaded)
			{
				_activityLoaded = true;
				UpdatePreview(_gitModule, null);
			}
			else if (tab == LinesTab && !_codeLoaded)
			{
				_codeLoaded = true;
				RefreshCodeLines(_initialRef, reloadRefs: true);
			}
			else if (tab == AiTab && !_aiLoaded)
			{
				_aiLoaded = true;
				InitializeAiRangeComboBox();
			}
		}

		private void Navigation_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			// Leave the range and refresh actions on their own line on small panes.
			bool stacked = e.NewSize.Width < 780;
			Grid.SetRow(ActivityTools, stacked ? 1 : 0);
			Grid.SetColumn(ActivityTools, stacked ? 0 : 1);
			Grid.SetColumnSpan(ActivityTools, stacked ? 2 : 1);
		}

		internal void RefreshCurrentPage()
		{
			if (_gitModule == null) return;
			if (ActivityPage.IsVisible && ActivityRefreshButton.IsEnabled)
				UpdatePreview(_gitModule, _activityFilter);
			else if (CodeLinesPage.IsVisible && CodeLinesRefreshButton.IsEnabled)
				RefreshCodeLines(_currentCodeLinesRef, reloadRefs: true);
			else if (AiPage.IsVisible && AiRefreshButton.IsEnabled)
				RefreshAiStats(_currentAiRangeCount, forceRefresh: true);
		}

		private void ActivityRefresh_Click(object sender, RoutedEventArgs e) => RefreshCurrentPage();

		private void Charts_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			bool stacked = e.NewSize.Width < 810;
			ArrangePair(MonthlyPanel, AuthorsPanel, 2, stacked);
			ArrangePair(WeekPanel, HourPanel, 2, stacked);
		}

		private void Breakdown_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			var grid = (Grid)sender;
			ArrangePair(grid.Children[0], grid.Children[1], 1, !grid.Children[0].IsVisible || e.NewSize.Width < 820);
		}

		private static void ArrangePair(Control first, Control second, int column, bool stacked)
		{
			Grid.SetColumnSpan(first, stacked ? column + 1 : 1);
			Grid.SetColumnSpan(second, stacked ? column + 1 : 1);
			Grid.SetColumn(second, stacked ? 0 : column);
			Grid.SetRow(second, stacked ? 1 : 0);
			second.Margin = stacked ? new Thickness(0, 12, 0, 0) : new Thickness(column == 1 ? 12 : 0, 0, 0, 0);
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			foreach (var plot in new[] { LinePlot, PiePlot, WeekDayPlot, DayHourPlot, CodeLinesPiePlot, AiPiePlot })
			{
				if (plot.Model is not PlotModel model) continue;
				PlotHelper.RefreshPlotColors(model);
				plot.InvalidatePlot();
			}
		}

		private async void UpdatePreview(GitModule gitModule, ForkPlus.Services.CalendarDateRange? dateRange)
		{
			if (_gitModule != gitModule || gitModule == null) return;
			int token = ++_activityToken;
			_activityFilter = dateRange;
			ActivityRefreshButton.IsEnabled = false;
			if (dateRange.HasValue)
			{
				await Task.Delay(180);
				if (token != _activityToken || _gitModule != gitModule) return;
			}
			StatsContainer.Collapse();
			FallbackUserControl.FallbackTitle = Translate("Generating statistics...");
			FallbackUserControl.Show();
			RepositoryStats stats = null;
			try
			{
				var result = await Task.Run(() => new GetRepositoryStatsGitCommand().Execute(gitModule, dateRange));
				if (result.Succeeded) stats = result.Result;
			}
			catch (Exception ex)
			{
				Log.Warn("Cannot load repository statistics: " + ex.Message);
			}
			if (token != _activityToken || _gitModule != gitModule) return;
			ActivityRefreshButton.IsEnabled = true;
			if (stats == null || stats.AuthorStat.Length == 0)
			{
				FallbackUserControl.FallbackTitle = Translate(stats == null ? "Unable to generate statistics" : "No commits yet");
				_activityLoaded = false;
				return;
			}
			_activityLoaded = true;
			_isCalendarUpdatingInProgress = true;
			if (dateRange == null)
			{
				DateRangeButton.MinDate = stats.Start;
				DateRangeButton.MaxDate = stats.End;
			}
			DateRangeButton.DateRange = new CalendarDateRange(stats.Start, stats.End);
			_isCalendarUpdatingInProgress = false;
			UpdatePlots(stats);
			FallbackUserControl.Hide();
			StatsContainer.Show();
		}

		private void UpdatePlots(RepositoryStats stat)
		{
			AuthorStatListBox.ItemsSource = null;
			_linePlotModel.Series.Clear();
			(_piePlotModel.Series[0] as PieSeries).Slices.Clear();
			(_weekDayPlotModel.Series[0] as BarSeries).Items.Clear();
			(_dayHourPlotModel.Series[0] as BarSeries).Items.Clear();
			AuthorStats[] authorStat = stat.AuthorStat;
			for (int i = 0; i < authorStat.Length && i < 20; i++)
			{
				AuthorStats authorStat2 = authorStat[i];
				_linePlotModel.Series.Add(CreateLineSeries(authorStat2, i));
				(_piePlotModel.Series[0] as PieSeries).Slices.Add(CreatePieSlice(authorStat2, i));
			}
			if (authorStat.Length > 20)
				(_piePlotModel.Series[0] as PieSeries).Slices.Add(new PieSlice(Translate("Other"), authorStat.Skip(20).Sum(a => a.TotalCommits)) { Fill = _pieChartColors[7] });
			CommitTotal.Text = Translate("Commits") + "  " + authorStat.Sum(a => a.TotalCommits).ToString("N0");
			AuthorStatListBox.ItemsSource = authorStat.Select((x, i) =>
				new AuthorStatViewModel(x.Name, x.TotalCommits, OxyColorToHex(_colors[i < 20 ? i % _colors.Length : 7]))).ToArray();
			var dates = (CategoryAxis)_linePlotModel.Axes[1];
			var points = authorStat[0].CommitsByDate;
			dates.Labels.Clear();
			foreach (var point in points)
				dates.Labels.Add(point.Item1.ToString("yyyy-MM", CultureInfo.InvariantCulture));
			dates.Minimum = -0.5;
			dates.Maximum = points.Length - 0.5;
			dates.MajorStep = Math.Max(1, Math.Ceiling(points.Length / 6d));
			_linePlotModel.ResetAllAxes();
			Heatmap.EndDate = stat.End;
			LinePlot.InvalidatePlot();
			PiePlot.InvalidatePlot();
			UpdateCommitsPerWeekDayPlot(stat.CommitsByDayOfWeek);
			UpdateCommitsPerDayHourPlot(stat.CommitsByHourOfDay);
			Heatmap.CommitsByDate = stat.CommitsByDate;
		}

		private void UpdateCommitsPerWeekDayPlot(Dictionary<DayOfWeek, int> commitsPerWeekDay)
		{
			DayOfWeek[] array = DaysOfWeek();
			for (int i = 0; i < 7; i++)
			{
				int num = (commitsPerWeekDay.ContainsKey(array[i]) ? commitsPerWeekDay[array[i]] : 0);
				(_weekDayPlotModel.Series[0] as BarSeries).Items.Add(new BarItem(num, i));
			}
			WeekDayPlot.InvalidatePlot();
		}

		private static DayOfWeek[] DaysOfWeek()
		{
			DayOfWeek[] array = new DayOfWeek[7];
			DayOfWeek dayOfWeek = Thread.CurrentThread.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
			for (int i = 0; i < 7; i++)
			{
				array[i] = dayOfWeek;
				dayOfWeek = ((dayOfWeek != DayOfWeek.Saturday) ? (dayOfWeek + 1) : DayOfWeek.Sunday);
			}
			return array;
		}

		private void UpdateCommitsPerDayHourPlot(Dictionary<int, int> commitsPerDayHour)
		{
			for (int i = 0; i < 24; i++)
			{
				int num = (commitsPerDayHour.ContainsKey(i) ? commitsPerDayHour[i] : 0);
				(_dayHourPlotModel.Series[0] as BarSeries).Items.Add(new BarItem(num, i));
			}
			DayHourPlot.InvalidatePlot();
		}

		private global::OxyPlot.Series.LineSeries CreateLineSeries(AuthorStats authorStat, int colorIndex)
		{
			return new global::OxyPlot.Series.LineSeries
			{
				Title = authorStat.Name,
				MarkerType = authorStat.CommitsByDate.Length <= 36 ? MarkerType.Circle : MarkerType.None,
				MarkerSize = 3,
				MarkerFill = _colors[colorIndex % _colors.Length],
				CanTrackerInterpolatePoints = false,
				TrackerFormatString = "{2}\n{0}: {4}",
				Color = _colors[colorIndex % _colors.Length],
				ItemsSource = authorStat.CommitsByDate.Select((p, index) => new DataPoint(index, p.Item2)).ToArray()
			};
		}

		private PieSlice CreatePieSlice(AuthorStats authorStat, int colorIndex)
		{
			return new PieSlice(authorStat.Name ?? "", authorStat.TotalCommits)
			{
				Fill = _pieChartColors[colorIndex % _colors.Length]
			};
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		// ===================== 代码行数统计（tokei）=====================

		// Build the list off the UI thread. Asking Git to abbreviate every ref is
		// expensive in tag-heavy repositories and can make same-name refs ambiguous.
		internal static List<CodeLineRefItem> ReadCodeLineRefs(GitModule gitModule, string workspaceLabel)
		{
			var items = new List<CodeLineRefItem> { new CodeLineRefItem(workspaceLabel, null) };
			try
			{
				var result = new ForkPlus.Git.Interaction.GitRequest(gitModule)
					.Command("for-each-ref", "--format=%(refname)", "refs/heads/", "refs/tags/")
					.Execute(silent: true);
				if (!result.Success) return items;
				const string heads = "refs/heads/";
				const string tags = "refs/tags/";
				var names = result.Stdout.Split(Consts.Chars.NewLines, StringSplitOptions.RemoveEmptyEntries);
				var fullRefs = new HashSet<string>(names, StringComparer.Ordinal);
				foreach (var name in names)
				{
					bool branch = name.StartsWith(heads, StringComparison.Ordinal);
					if (!branch && !name.StartsWith(tags, StringComparison.Ordinal)) continue;
					string shortName = name[(branch ? heads.Length : tags.Length)..];
					bool ambiguous = fullRefs.Contains((branch ? tags : heads) + shortName);
					items.Add(new CodeLineRefItem(ambiguous ? name : shortName, name));
				}
			}
			catch (Exception ex)
			{
				Log.Error("Failed to list refs for CodeLines popup", ex);
			}
			return items;
		}

		private void BindCodeLineRefs(List<CodeLineRefItem> items, [Null] string refSpec)
		{
			var selected = string.IsNullOrEmpty(refSpec) ? items[0] : items.Find(item => item.RefSpec == refSpec);
			if (selected == null)
			{
				// A raw SHA may not match a branch or tag. Keep it selectable after filtering.
				selected = new CodeLineRefItem(refSpec, refSpec);
				items.Insert(1, selected);
			}
			_isCodeLinesRefInitializing = true;
			_codeLineRefsView = new global::ForkPlus.UI.WpfCompat.ListCollectionView(items);
			_codeLineRefsView.Filter = obj => FilterCodeLineRefItem((CodeLineRefItem)obj);
			CodeLinesRefListBox.ItemsSource = _codeLineRefsView;
			CodeLinesRefListBox.SelectedItem = selected;
			UpdateCodeLinesRefButton(selected);
			_isCodeLinesRefInitializing = false;
		}

		/// <summary>Ref 下拉过滤谓词。Workspace 项始终显示；其余项按 Display 包含搜索文本（忽略大小写）。</summary>
		private bool FilterCodeLineRefItem(CodeLineRefItem item)
		{
			string filter = CodeLinesRefSearchBox?.Text;
			if (string.IsNullOrEmpty(filter))
			{
				return true;
			}
			// Workspace（RefSpec 为空）始终保留，方便随时切回工作区 snapshot
			if (item.RefSpec == null)
			{
				return true;
			}
			return item.Display != null && item.Display.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>点按钮打开/关闭 Popup。</summary>
		private void CodeLinesRefButton_Click(object sender, RoutedEventArgs e)
		{
			CodeLinesRefPopup.IsOpen = !CodeLinesRefPopup.IsOpen;
		}

		/// <summary>Popup 打开：清空搜索、刷新列表、聚焦搜索框并全选，方便直接输入覆盖搜索。</summary>
		private void CodeLinesRefPopup_Opened(object sender, EventArgs e)
		{
			_isCodeLinesRefInitializing = true;
			if (!string.IsNullOrEmpty(CodeLinesRefSearchBox.Text))
			{
				CodeLinesRefSearchBox.Text = "";
			}
			else if (_codeLineRefsView != null)
			{
				_codeLineRefsView.Refresh();
			}
			CodeLinesRefSearchBox.Dispatcher.Post(new Action(() =>
			{
				CodeLinesRefSearchBox.Focus();
				CodeLinesRefSearchBox.SelectAll();
				_isCodeLinesRefInitializing = false;
			}));
		}

		/// <summary>Popup 关闭：清空搜索框文本，避免下次打开还带着旧过滤。</summary>
		private void CodeLinesRefPopup_Closed(object sender, EventArgs e)
		{
			_isCodeLinesRefInitializing = false;
			if (!string.IsNullOrEmpty(CodeLinesRefSearchBox.Text))
			{
				CodeLinesRefSearchBox.Text = "";
			}
		}

		/// <summary>搜索框文本变化：刷新 CollectionView 重新过滤。</summary>
		private void CodeLinesRefSearchBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			_isCodeLinesRefInitializing = true;
			_codeLineRefsView?.Refresh();
			CodeLinesRefSearchBox.Dispatcher.Post(new Action(() =>
			{
				_isCodeLinesRefInitializing = false;
			}));
		}

		/// <summary>Popup 内 ListBox 选中项变化：更新按钮显示、关闭 Popup、触发 tokei 查询。</summary>
		private void CodeLinesRefListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_isCodeLinesRefInitializing || _gitModule == null)
			{
				return;
			}
			CodeLineRefItem item = CodeLinesRefListBox.SelectedItem as CodeLineRefItem;
			if (item == null)
			{
				return;
			}
			UpdateCodeLinesRefButton(item);
			if (string.Equals(item.RefSpec, _currentCodeLinesRef, StringComparison.Ordinal))
			{
				return;
			}
			CodeLinesRefPopup.IsOpen = false;
			RefreshCodeLines(item.RefSpec);
		}

		/// <summary>更新按钮显示当前选中 ref 的 Display 文本。</summary>
		private void UpdateCodeLinesRefButton(CodeLineRefItem item)
		{
			CodeLinesRefButtonText.Text = item?.Display ?? "";
		}

		/// <summary>Refresh 按钮点击。用当前选中的 ref 重跑。</summary>
		private void CodeLinesRefreshButton_Click(object sender, RoutedEventArgs e)
		{
			RefreshCodeLines(_currentCodeLinesRef, reloadRefs: true);
		}

		/// <summary>"重新统计（按排除输入）"按钮点击。读取排除输入框，按行拆分为 glob 列表后重跑。</summary>
		private void CodeLinesRecountButton_Click(object sender, RoutedEventArgs e)
		{
			RefreshCodeLines(_currentCodeLinesRef);
		}

		/// <summary>从排除输入框读取非空行作为 glob pattern 列表；全空则返回 null。</summary>
		[Null]
		private List<string> ReadExcludePatterns()
		{
			string text = CodeLinesExcludeBox?.Text;
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			var patterns = new List<string>();
			foreach (string line in text.Split(Consts.Chars.NewLine))
			{
				string trimmed = line.Trim();
				if (!string.IsNullOrEmpty(trimmed))
				{
					patterns.Add(trimmed);
				}
			}
			return patterns.Count == 0 ? null : patterns;
		}

		/// <summary>异步跑 tokei 拿代码行数统计，更新饼图 + 列表 + 摘要。
		/// 走 JobQueue 串行化，避免切换 ref 时并发 spawn。</summary>
		private void RefreshCodeLines([Null] string refSpec, bool reloadRefs = false)
		{
			if (_gitModule == null)
			{
				return;
			}
			_currentCodeLinesRef = refSpec;
			string workspaceLabel = Translate("Workspace");
			if (reloadRefs)
			{
				CodeLinesRefPopup.IsOpen = false;
				CodeLinesRefButtonText.Text = string.IsNullOrEmpty(refSpec) ? workspaceLabel : refSpec;
			}
			// 立刻显示"加载中"，避免用户以为按钮没响应
			CodeLinesError.IsVisible = false;
			CodeLinesSummary.Text = Translate("Counting code lines...") + (string.IsNullOrEmpty(refSpec) ? "" : " (" + refSpec + ")");
			CodeLinesRefreshButton.IsEnabled = false;
			CodeLinesRefButton.IsEnabled = false;
			CodeLinesRecountButton.IsEnabled = false;

			// 复制一份避免闭包捕获到后续变化的 refSpec
			string refSpecCopy = refSpec;
			// 复制一份当前排除 patterns（按钮点击瞬间快照，后续输入框变化不影响本次查询）
			List<string> excludePatterns = ReadExcludePatterns();
			GitModule gitModule = _gitModule;
			int token = ++_codeToken;
			CodeLinesResults.IsVisible = false;
			_codeLinesJobQueue.Add("CodeLinesStats", delegate (JobMonitor monitor)
			{
				if (token != Volatile.Read(ref _codeToken)) return;
				var refs = reloadRefs ? ReadCodeLineRefs(gitModule, workspaceLabel) : null;
				if (token != Volatile.Read(ref _codeToken)) return;
				var result = new GetCodeLineStatsGitCommand().Execute(gitModule, refSpecCopy, monitor, excludePatterns);
				Dispatcher.Post(delegate
				{
					// 用户可能在此期间又触发了新查询，校验是否还是当前选中的 ref
					if (token != _codeToken || gitModule != _gitModule || refSpecCopy != _currentCodeLinesRef)
					{
						return;
					}
					if (refs != null) BindCodeLineRefs(refs, refSpecCopy);
					CodeLinesRefreshButton.IsEnabled = true;
					CodeLinesRefButton.IsEnabled = true;
					CodeLinesRecountButton.IsEnabled = true;
					if (!result.Succeeded)
					{
						ShowCodeLinesError(result.Error?.FriendlyDescription ?? "Failed");
						return;
					}
					UpdateCodeLinesPlot(result.Result);
				});
			}, JobFlags.LongRunning, showMessageWhenDone: false);
		}

		/// <summary>把 CodeLineStats 渲染到饼图 + 列表 + 摘要。</summary>
		private void UpdateCodeLinesPlot(CodeLineStats stats)
		{
			CodeLinesError.IsVisible = false;
			// 饼图
			var pieSeries = _codeLinesPieModel.Series[0] as PieSeries;
			pieSeries.Slices.Clear();
			var listItems = new List<CodeLineLanguageViewModel>(stats.Languages.Length);
			// 饼图最多显示 Top 12 语言（颜色有限），其余合并为 "Other"
			long otherCode = 0, otherCount = 0, otherComments = 0, otherBlanks = 0;
			for (int i = 0; i < stats.Languages.Length; i++)
			{
				var lang = stats.Languages[i];
				if (i < 12)
				{
					pieSeries.Slices.Add(new PieSlice(lang.Name, lang.Code)
					{
						Fill = _pieChartColors[i % _pieChartColors.Length]
					});
					listItems.Add(new CodeLineLanguageViewModel(
						lang.Name, lang.Files, lang.Code, lang.Comments, lang.Blanks,
						OxyColorToHex(_colors[i % _colors.Length])));
				}
				else
				{
					otherCode += lang.Code;
					otherCount += lang.Files;
					otherComments += lang.Comments;
					otherBlanks += lang.Blanks;
				}
			}
			if (stats.Languages.Length > 12)
			{
				int idx = 12;
				pieSeries.Slices.Add(new PieSlice(Translate("Other"), otherCode)
				{
					Fill = _pieChartColors[idx % _pieChartColors.Length]
				});
				listItems.Add(new CodeLineLanguageViewModel(
					Translate("Other"), otherCount, otherCode, otherComments, otherBlanks,
					OxyColorToHex(_colors[idx % _colors.Length])));
			}
			CodeLinesPiePlot.IsVisible = stats.TotalCode > 0;
			ArrangePair(CodeLinesPiePlot, CodeLinesResults.Children[1], 1, !CodeLinesPiePlot.IsVisible || CodeLinesResults.Bounds.Width < 820);
			CodeLinesResults.IsVisible = listItems.Count > 0;
			CodeLinesListBox.ItemsSource = listItems;
			CodeLinesPiePlot.InvalidatePlot();

			// 摘要：总文件数 · 总代码行 · 总注释 · 总空白 · 当前 ref
			string refLabel = CodeLinesRefButtonText.Text;
			CodeLinesSummary.Text = string.Format(CultureInfo.CurrentUICulture,
				Translate("{0}: {1} files · {2} code · {3} comments · {4} blanks"),
				refLabel,
				stats.TotalFiles.ToString("N0"),
				stats.TotalCode.ToString("N0"),
				stats.TotalComments.ToString("N0"),
				stats.TotalBlanks.ToString("N0"));
		}

		private void ShowCodeLinesError(string message)
		{
			CodeLinesError.Text = message;
			CodeLinesError.IsVisible = true;
			CodeLinesSummary.Text = "";
			// 清空饼图和列表
			(_codeLinesPieModel.Series[0] as PieSeries).Slices.Clear();
			CodeLinesPiePlot.InvalidatePlot();
			CodeLinesListBox.ItemsSource = null;
		}

		/// <summary>OxyColor → "#RRGGBB" 十六进制字符串，给 XAML Rectangle.Fill 用。</summary>
		private static string OxyColorToHex(OxyColor c)
		{
			return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
		}

		/// <summary>ComboBox 项：显示名 + 实际 refSpec（null=工作区 snapshot）。</summary>
		public class CodeLineRefItem
		{
			public string Display { get; }
			[Null]
			public string RefSpec { get; }
			public CodeLineRefItem(string display, [Null] string refSpec)
			{
				Display = display;
				RefSpec = refSpec;
			}
			public override string ToString() => Display;
		}

		// ===================== AI 作者归属统计（git-ai stats）=====================

		/// <summary>AI 统计细分列表行 ViewModel：一个 agent（tool · model）一行。</summary>
		public class AiAgentViewModel
		{
			public string Name { get; }
			public string AiLines { get; }
			public string Accepted { get; }
			public string Share { get; }
			/// <summary>色块颜色（与饼图同源色板），XAML Rectangle.Fill 绑定。</summary>
			public string Color { get; }

			public AiAgentViewModel(string name, string aiLines, string accepted, string share, string color)
			{
				Name = name;
				AiLines = aiLines;
				Accepted = accepted;
				Share = share;
				Color = color;
			}
		}

		/// <summary>AI 统计范围下拉项：显示名 + 提交数（-1 = 全部历史）。</summary>
		public class AiRangeItem
		{
			public string Display { get; }
			public int CommitCount { get; }
			public AiRangeItem(string display, int commitCount)
			{
				Display = display;
				CommitCount = commitCount;
			}
			public override string ToString() => Display;
		}

		/// <summary>初始化 AI 统计范围下拉：最近 100/500/1000 个提交 + 全部历史，默认选最近 100 个。</summary>
		private void InitializeAiRangeComboBox()
		{
			_isAiRangeInitializing = true;
			AiRangeComboBox.ItemsSource = new AiRangeItem[4]
			{
				new AiRangeItem(Translate("Last 100 commits"), 100),
				new AiRangeItem(Translate("Last 500 commits"), 500),
				new AiRangeItem(Translate("Last 1000 commits"), 1000),
				new AiRangeItem(Translate("All history"), -1)
			};
			AiRangeComboBox.SelectedIndex = 0;
			_currentAiRangeCount = 100;
			_isAiRangeInitializing = false;
			RefreshAiStats(100);
		}

		/// <summary>范围下拉选中项变化：触发 AI 统计查询。</summary>
		private void AiRangeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_isAiRangeInitializing || _gitModule == null)
			{
				return;
			}
			AiRangeItem item = AiRangeComboBox.SelectedItem as AiRangeItem;
			if (item == null || item.CommitCount == _currentAiRangeCount)
			{
				return;
			}
			RefreshAiStats(item.CommitCount);
		}

		/// <summary>Refresh 按钮点击：用当前选中范围重跑（跳过缓存，forceRefresh=true）。</summary>
		private void AiRefreshButton_Click(object sender, RoutedEventArgs e)
		{
			RefreshAiStats(_currentAiRangeCount, forceRefresh: true);
		}

		/// <summary>
		/// 异步跑 git-ai stats 获取 AI 作者归属统计，更新饼图 + 细分列表 + 摘要。
		/// 未启用 AI 归属时只显示提示不跑命令；走 JobQueue 串行化，令牌校验丢弃过期结果。
		/// </summary>
		private void RefreshAiStats(int commitCount, bool forceRefresh = false)
		{
			if (_gitModule == null)
			{
				return;
			}
			_currentAiRangeCount = commitCount;
			int token = ++_aiStatsRefreshToken;
			AiLegend.IsVisible = AiResults.IsVisible = false;
			AiStatsError.IsVisible = false;
			string cli = ForkPlusSettings.Default.AiAttributionEnabled ? App.GitAiPath : null;
			if (cli == null)
			{
				AiStatsSummary.Text = ForkPlusSettings.Default.AiAttributionEnabled
					? Translate("git-ai not found. Select an instance in Preferences → Git.")
					: Translate("Enable AI attribution in Preferences → Git to see AI authorship statistics.");
				ClearAiStatsPlot();
				AiRefreshButton.IsEnabled = true;
				AiRangeComboBox.IsEnabled = true;
				return;
			}
			AiStatsSummary.Text = Translate("Analyzing AI authorship...") + " (" + AiRangeLabel(commitCount) + ")";
			AiRefreshButton.IsEnabled = false;
			AiRangeComboBox.IsEnabled = false;

			GitModule gitModule = _gitModule;
			_aiStatsJobQueue.Add("AiStats", delegate (JobMonitor monitor)
			{
				GitCommandResult<GitAiStats> result;
				try
				{
					string revSpec = ResolveAiRevSpec(gitModule, commitCount);
					result = new GetGitAiStatsGitCommand().Execute(gitModule, cli, revSpec, forceRefresh);
				}
				catch (Exception ex)
				{
					result = GitCommandResult<GitAiStats>.Failure(new GitCommandError.GenericError(ex.Message));
				}
				Dispatcher.Post(delegate
				{
					// 期间用户又切了范围/仓库，丢弃过期结果
					if (token != _aiStatsRefreshToken || _gitModule != gitModule)
					{
						return;
					}
					if (!ForkPlusSettings.Default.AiAttributionEnabled || App.GitAiPath != cli)
					{
						RefreshAiStats(commitCount);
						return;
					}
					AiRefreshButton.IsEnabled = true;
					AiRangeComboBox.IsEnabled = true;
					if (!result.Succeeded)
					{
						ShowAiStatsError(result.Error?.FriendlyDescription ?? "Failed");
						return;
					}
					UpdateAiStatsPlot(result.Result, commitCount);
				});
			}, JobFlags.LongRunning, showMessageWhenDone: false);
		}

		/// <summary>范围提交数 → 显示名（下拉项文本）。</summary>
		private string AiRangeLabel(int commitCount)
		{
			switch (commitCount)
			{
				case 500:
					return Translate("Last 500 commits");
				case 1000:
					return Translate("Last 1000 commits");
				case -1:
					return Translate("All history");
				default:
					return Translate("Last 100 commits");
			}
		}

		// git-ai computes the net diff between *two trees*. Different sides
		// of a merge cannot be summed without counting the same lines twice.
		// Anchor the tip to a full id; only use an N+1 boundary when the selected
		// set has a single parent outside the range. Otherwise use the first
		// parent baseline and show the real number of commits reported by git-ai.
		internal static string ResolveAiRevSpec(GitModule gitModule, int commitCount)
		{
			var list = new Git.Interaction.GitRequest(gitModule)
				.Command("rev-list", "--parents", "--max-count=" + (commitCount > 0 ? commitCount + 1 : 1), "HEAD")
				.Execute(silent: true);
			if (!list.Success || string.IsNullOrWhiteSpace(list.Stdout))
				throw new InvalidOperationException("git rev-list HEAD: " + list.Stderr.Trim());
			var lines = list.Stdout.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
			string tip = lines[0].Split(' ')[0];
			if (commitCount > 0 && lines.Length > commitCount)
			{
				var selected = new Dictionary<string, string[]>(StringComparer.Ordinal);
				var boundary = new HashSet<string>(StringComparer.Ordinal);
				for (int i = 0; i < commitCount; i++)
				{
					var fields = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
					selected.Add(fields[0], fields);
					for (int j = 1; j < fields.Length; j++) boundary.Add(fields[j]);
				}
				boundary.ExceptWith(selected.Keys);
				if (boundary.Count == 1)
					foreach (string lower in boundary) return lower + ".." + tip;
				// Walk to the first parent outside the selection, not an unrelated
				// N+1th commit on another branch. Merges may span more than N.
				string parent = tip;
				while (selected.TryGetValue(parent, out var row) && row.Length > 1)
					parent = row[1];
				if (!selected.ContainsKey(parent)) return parent + ".." + tip;
			}
			var tree = new Shell.Interaction.ShellRequest(gitModule.Path, App.GitPath,
				new[] { "hash-object", "-t", "tree", "--stdin" }) { StandardInput = "" }.Execute();
			if (!tree.Success || string.IsNullOrWhiteSpace(tree.Stdout))
				throw new InvalidOperationException("git hash-object: " + tree.Stderr.Trim());
			return tree.Stdout.Trim() + ".." + tip;
		}

		/// <summary>把 GitAiStats 渲染到饼图（Human/AI/Unknown）+ 细分列表 + 摘要。</summary>
		private void UpdateAiStatsPlot(GitAiStats stats, int commitCount)
		{
			AiStatsError.IsVisible = false;
			var pieSeries = _aiPieModel.Series[0] as PieSeries;
			pieSeries.Slices.Clear();
			// 三片：人类 / AI / 未知（无归属数据）。human+unknown+ai == git_diff_added_lines（实测）
			long human = stats.HumanAdditions;
			long ai = stats.AiAdditions;
			long unknown = stats.UnknownAdditions;
			if (human > 0)
			{
				pieSeries.Slices.Add(new PieSlice(Translate("Human"), human) { Fill = _pieChartColors[2] });
			}
			if (ai > 0)
			{
				pieSeries.Slices.Add(new PieSlice("AI", ai) { Fill = _pieChartColors[5] });
			}
			if (unknown > 0)
			{
				pieSeries.Slices.Add(new PieSlice(Translate("Unknown"), unknown) { Fill = _pieChartColors[7] });
			}
			AiPiePlot.InvalidatePlot();
			AiLegend.Children.Clear();
			foreach (var slice in pieSeries.Slices)
			{
				AiLegend.Children.Add(new StackPanel
				{
					Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 22, 0),
					Children =
					{
						new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(2),
							Background = SolidColorBrush.Parse(OxyColorToHex(slice.Fill)), VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center },
						new TextBlock { Text = $"{slice.Label}  {slice.Value:N0}", Margin = new Thickness(6, 0, 0, 0) }
					}
				});
			}
			AiLegend.IsVisible = pieSeries.Slices.Count > 0;

			// 细分列表：按 tool · model 维度，Share = 该 agent AI 行数占 AI 总行数比例
			var breakdownItems = new List<AiAgentViewModel>(stats.Breakdown.Length);
			long totalAi = stats.AiAdditions;
			for (int i = 0; i < stats.Breakdown.Length; i++)
			{
				GitAiToolStats tool = stats.Breakdown[i];
				string share = totalAi > 0 ? Math.Round(tool.AiAdditions * 100.0 / totalAi, 1).ToString("0.#", CultureInfo.CurrentUICulture) + "%" : "-";
				breakdownItems.Add(new AiAgentViewModel(
					tool.DisplayName,
					tool.AiAdditions.ToString("N0", CultureInfo.CurrentUICulture),
					tool.AiAccepted.ToString("N0", CultureInfo.CurrentUICulture),
					share,
					OxyColorToHex(_colors[i % _colors.Length])));
			}
			AiBreakdown.IsVisible = breakdownItems.Count > 0;
			AiPiePlot.IsVisible = pieSeries.Slices.Count > 0;
			ArrangePair(AiPiePlot, AiBreakdown, 1, !AiPiePlot.IsVisible || AiResults.Bounds.Width < 820);
			AiResults.IsVisible = AiPiePlot.IsVisible || AiBreakdown.IsVisible;
			AiBreakdownListBox.ItemsSource = breakdownItems;

			// 摘要：范围内 AI 生成行数占比；区间模式追加带归属数据的提交数
			if (unknown > 0 && ai == 0 && human == 0)
			{
				AiStatsSummary.Text = Translate("No attribution data for the added lines in this range.");
				return;
			}
			string label = AiRangeLabel(commitCount);
			if (commitCount > 0 && stats.TotalCommits is long actual && actual != commitCount)
				label = PreferencesLocalization.FormatCurrent("Range covering {0} commits", actual);
			if (stats.TotalCommits.HasValue && stats.CommitsWithAuthorship.HasValue)
			{
				AiStatsSummary.Text = string.Format(CultureInfo.CurrentUICulture,
					Translate("{0}: {1} of {2} added lines were AI-generated ({3}%) · authorship data on {4} of {5} commits"),
					label,
					stats.AiAdditions.ToString("N0", CultureInfo.CurrentUICulture),
					stats.GitDiffAddedLines.ToString("N0", CultureInfo.CurrentUICulture),
					stats.AiPercentage.ToString("0.#", CultureInfo.CurrentUICulture),
					stats.CommitsWithAuthorship.Value.ToString("N0", CultureInfo.CurrentUICulture),
					stats.TotalCommits.Value.ToString("N0", CultureInfo.CurrentUICulture));
			}
			else
			{
				AiStatsSummary.Text = string.Format(CultureInfo.CurrentUICulture,
					Translate("{0}: {1} of {2} added lines were AI-generated ({3}%)"),
					label,
					stats.AiAdditions.ToString("N0", CultureInfo.CurrentUICulture),
					stats.GitDiffAddedLines.ToString("N0", CultureInfo.CurrentUICulture),
					stats.AiPercentage.ToString("0.#", CultureInfo.CurrentUICulture));
			}
		}

		private void ShowAiStatsError(string message)
		{
			AiStatsError.Text = message;
			AiStatsError.IsVisible = true;
			AiStatsSummary.Text = "";
			ClearAiStatsPlot();
		}

		/// <summary>清空 AI 饼图和细分列表（出错/未启用时）。</summary>
		private void ClearAiStatsPlot()
		{
			(_aiPieModel.Series[0] as PieSeries).Slices.Clear();
			AiPiePlot.InvalidatePlot();
			AiBreakdownListBox.ItemsSource = null;
		}

	}
}
