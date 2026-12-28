using System;
using System.Collections.Generic;
using System.Linq;
using ForkPlus.Git.Interaction;
using CalendarDateRange = ForkPlus.Services.CalendarDateRange;

namespace ForkPlus.Git.Commands
{
	internal class GetRepositoryStatsGitCommand
	{
		internal class AuthorStatsComparer : IComparer<AuthorStats>
		{
			public int Compare(AuthorStats x, AuthorStats y)
			{
				int byCount = y.TotalCommits.CompareTo(x.TotalCommits);
				return byCount != 0 ? byCount : string.CompareOrdinal(x.Name, y.Name);
			}
		}

		public GitCommandResult<RepositoryStats> Execute(GitModule gitModule, CalendarDateRange? dateRange)
		{
			// Only author time and name are needed. Git's --since/--until use committer time,
			// which can be much later after a rebase. Filter the local author day inclusively.
			var log = new GitRequest(gitModule).Command("log", "--no-show-signature", "--no-notes",
				"--format=%at%x09%an", "--").Execute();
			if (!log.Success)
				return GitCommandResult<RepositoryStats>.Failure(log.ToGitCommandError());

			return GitCommandResult<RepositoryStats>.Success(Aggregate(log.Stdout, dateRange));
		}

		internal static RepositoryStats Aggregate(string log, CalendarDateRange? dateRange)
		{
			var monthly = new Dictionary<(string Author, DateTime Month), int>();
			var totals = new Dictionary<string, int>(StringComparer.Ordinal);
			var days = new Dictionary<DateTime, Dictionary<string, int>>();
			var weekdays = Enum.GetValues<DayOfWeek>().ToDictionary(day => day, _ => 0);
			var hours = Enumerable.Range(0, 24).ToDictionary(hour => hour, _ => 0);
			var first = DateTime.MaxValue;
			var last = DateTime.MinValue;
			foreach (var line in log.AsSpan().EnumerateLines())
			{
				int tab = line.IndexOf('\t');
				if (tab < 1 || !long.TryParse(line[..tab], out long seconds)
					|| seconds < -62135596800L || seconds > 253402300799L)
					continue;
				DateTime time = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
				DateTime day = time.Date;
				if (dateRange is { } range && (day < range.Start.Date || day > range.End.Date))
					continue;

				if (day < first) first = day;
				if (day > last) last = day;
				string author = line[(tab + 1)..].ToString();
				var key = (author, new DateTime(day.Year, day.Month, 1));
				monthly[key] = monthly.GetValueOrDefault(key) + 1;
				totals[author] = totals.GetValueOrDefault(author) + 1;
				weekdays[day.DayOfWeek]++;
				hours[time.Hour]++;
				if (!days.TryGetValue(day, out var authors))
					days[day] = authors = new Dictionary<string, int>();
				authors[author] = authors.GetValueOrDefault(author) + 1;
			}

			DateTime start = dateRange?.Start.Date ?? (days.Count == 0 ? DateTime.Today : first);
			DateTime end = dateRange?.End.Date ?? (days.Count == 0 ? DateTime.Today : last);
			var contributions = days.ToDictionary(d => d.Key, d => new DayContributionInfo(d.Value.Values.Sum(), d.Value));
			var authorsByCount = totals.Select(t => new AuthorStats(t.Key, t.Value, Array.Empty<Tuple<DateTime, int>>())).ToArray();
			Array.Sort(authorsByCount, new AuthorStatsComparer());
			// Only the plotted contributors need dense monthly series.
			DateTime month = new DateTime(start.Year, start.Month, 1);
			int months = (end.Year - start.Year) * 12 + end.Month - start.Month + 1;
			for (int i = 0; i < Math.Min(authorsByCount.Length, 20); i++)
			{
				var author = authorsByCount[i];
				var points = new Tuple<DateTime, int>[months];
				for (int m = 0; m < months; m++)
				{
					var date = month.AddMonths(m);
					points[m] = Tuple.Create(date, monthly.GetValueOrDefault((author.Name, date)));
				}
				authorsByCount[i] = new AuthorStats(author.Name, author.TotalCommits, points);
			}
			return new RepositoryStats(start, end, authorsByCount, weekdays, hours, contributions);
		}
	}
}
