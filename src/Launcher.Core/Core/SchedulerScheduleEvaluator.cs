namespace Launcher.Core;

public static class SchedulerScheduleEvaluator
{
    public static List<SchedulerItem> GetItemsToRun(SchedulerData data, DateTime lastCheckTime, DateTime now)
    {
        var result = new List<SchedulerItem>();
        foreach (var item in data.Items)
        {
            if (ShouldItemRun(item, now, lastCheckTime))
                result.Add(item);
        }
        return result;
    }

    public static bool ShouldItemRun(SchedulerItem item, DateTime now, DateTime last)
    {
        if (!item.Enable) return false;
        foreach (var schedule in item.Schedules)
        {
            if (IsScheduleActive(schedule, now, last))
                return true;
        }
        return false;
    }

    public static bool IsScheduleActive(Schedule schedule, DateTime now, DateTime last)
    {
        // 前回の確認時刻が未記録なら、過去の予定とはみなさない。 pyfltr: allow-comment
        if (!schedule.Enable || last == default) return false;

        var startDate = DateOnly.FromDateTime(last);
        var endDate = DateOnly.FromDateTime(now);
        int startMinute = schedule.TimeIntervalStart.ToMinutes();
        int endMinute = schedule.TimeIntervalEnd.ToMinutes();
        if (schedule.TimeType == ScheduleTimeType.Interval && endMinute < startMinute)
        {
            endMinute += 24 * 60;
            if (startDate > DateOnly.MinValue) startDate = startDate.AddDays(-1);
        }

        for (int day = startDate.DayNumber; day <= endDate.DayNumber; day++)
        {
            var date = DateOnly.FromDayNumber(day);
            if (!MatchesDateCondition(schedule, date)) continue;

            var midnight = date.ToDateTime(TimeOnly.MinValue);
            var from = last - midnight;
            var to = now - midnight;
            if (schedule.TimeType == ScheduleTimeType.SpecificTimes)
            {
                foreach (var time in schedule.Times)
                {
                    var offset = TimeSpan.FromMinutes(time.ToMinutes());
                    if (from < offset && offset <= to) return true;
                }
            }
            else
            {
                int interval = Math.Max(1, schedule.TimeIntervalMinutes);
                for (long minute = startMinute; minute <= endMinute; minute += interval)
                {
                    var offset = TimeSpan.FromMinutes(minute);
                    if (from < offset && offset <= to) return true;
                }
            }
        }
        return false;
    }

    public static bool MatchesDateCondition(Schedule schedule, DateOnly date)
    {
        if (schedule.DateType == ScheduleDateType.Weekday)
        {
            return MatchesWeekday(schedule, date);
        }
        else
        {
            return MatchesDateInterval(schedule, date);
        }
    }

    private static bool MatchesWeekday(Schedule schedule, DateOnly date)
    {
        var md = new MonthDay(date.Month, date.Day);
        if (!IsInMonthDayRange(md, schedule.WeeksStart, schedule.WeeksEnd))
            return false;

        int dayIndex = date.DayOfWeek switch
        {
            DayOfWeek.Monday => 0,
            DayOfWeek.Tuesday => 1,
            DayOfWeek.Wednesday => 2,
            DayOfWeek.Thursday => 3,
            DayOfWeek.Friday => 4,
            DayOfWeek.Saturday => 5,
            DayOfWeek.Sunday => 6,
            _ => -1,
        };
        return dayIndex >= 0 && dayIndex < schedule.Weekdays.Length && schedule.Weekdays[dayIndex];
    }

    private static bool MatchesDateInterval(Schedule schedule, DateOnly date)
    {
        var md = new MonthDay(date.Month, date.Day);
        var start = schedule.DateIntervalStart;
        var end = schedule.DateIntervalEnd;

        if (!IsInMonthDayRange(md, start, end))
            return false;

        int interval = schedule.DateIntervalDays;
        if (interval <= 0) interval = 1;

        var startDate = new DateOnly(date.Year, start.Month, Math.Min(start.Day, DateTime.DaysInMonth(date.Year, start.Month)));
        if (startDate > date)
            startDate = new DateOnly(date.Year - 1, start.Month, Math.Min(start.Day, DateTime.DaysInMonth(date.Year - 1, start.Month)));

        int daysSinceStart = date.DayNumber - startDate.DayNumber;
        return daysSinceStart >= 0 && (daysSinceStart % interval) == 0;
    }

    static bool IsInMonthDayRange(MonthDay value, MonthDay start, MonthDay end) =>
        start <= end ? value >= start && value <= end : value >= start || value <= end;
}
