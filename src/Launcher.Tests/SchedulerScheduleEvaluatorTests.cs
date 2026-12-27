using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class SchedulerScheduleEvaluatorTests
{
    #region MatchesDateCondition (Weekday)

    [Fact]
    public void Weekday_正しい曜日でtrue()
    {
        var schedule = MakeWeekdaySchedule([true, false, false, false, false, false, false]);
        var date = new DateOnly(2025, 6, 16);

        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, date).Should().BeTrue();
    }

    [Fact]
    public void Weekday_誤った曜日でfalse()
    {
        var schedule = MakeWeekdaySchedule([true, false, false, false, false, false, false]);
        var date = new DateOnly(2025, 6, 17);

        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, date).Should().BeFalse();
    }

    [Fact]
    public void Weekday_月日範囲外でfalse()
    {
        var schedule = MakeWeekdaySchedule([true, true, true, true, true, true, true]);
        schedule.WeeksStart = new MonthDay(7, 1);
        schedule.WeeksEnd = new MonthDay(8, 31);

        var date = new DateOnly(2025, 6, 16);
        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, date).Should().BeFalse();
    }

    #endregion

    #region MatchesDateCondition (DateInterval)

    [Fact]
    public void DateInterval_正しい日数間隔でtrue()
    {
        var schedule = MakeDateIntervalSchedule(new MonthDay(1, 1), new MonthDay(12, 31), 3);
        var date = new DateOnly(2025, 1, 4);
        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, date).Should().BeTrue();
    }

    [Fact]
    public void DateInterval_年をまたぐ場合も正しく動作()
    {
        var schedule = MakeDateIntervalSchedule(new MonthDay(12, 30), new MonthDay(1, 5), 2);
        var dec30 = new DateOnly(2025, 12, 30);
        var jan1 = new DateOnly(2026, 1, 1);
        var jan2 = new DateOnly(2026, 1, 2);

        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, dec30).Should().BeTrue();
        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, jan1).Should().BeTrue();
        SchedulerScheduleEvaluator.MatchesDateCondition(schedule, jan2).Should().BeFalse();
    }

    #endregion

    [Theory]
    [InlineData(11, 1, 2, 28, 12, 15, true)]
    [InlineData(11, 1, 2, 28, 1, 15, true)]
    [InlineData(11, 1, 2, 28, 11, 1, true)]
    [InlineData(11, 1, 2, 28, 2, 28, true)]
    [InlineData(11, 1, 2, 28, 3, 1, false)]
    [InlineData(11, 1, 2, 28, 4, 15, false)]
    [InlineData(11, 1, 2, 28, 5, 15, false)]
    [InlineData(11, 1, 2, 28, 6, 15, false)]
    [InlineData(11, 1, 2, 28, 7, 15, false)]
    [InlineData(11, 1, 2, 28, 8, 15, false)]
    [InlineData(11, 1, 2, 28, 9, 15, false)]
    [InlineData(11, 1, 2, 28, 10, 31, false)]
    [InlineData(4, 1, 9, 30, 4, 1, true)]
    [InlineData(4, 1, 9, 30, 9, 30, true)]
    [InlineData(4, 1, 9, 30, 3, 31, false)]
    [InlineData(4, 1, 9, 30, 10, 1, false)]
    [InlineData(6, 15, 6, 15, 6, 15, true)]
    [InlineData(6, 15, 6, 15, 6, 14, false)]
    [InlineData(6, 15, 6, 15, 6, 16, false)]
    public void 月日範囲_曜日と日数間隔で同じ期間を判定する(
        int startMonth, int startDay, int endMonth, int endDay, int month, int day, bool expected)
    {
        var start = new MonthDay(startMonth, startDay);
        var end = new MonthDay(endMonth, endDay);
        var weekday = MakeWeekdaySchedule([true, true, true, true, true, true, true]);
        weekday.WeeksStart = start;
        weekday.WeeksEnd = end;
        var interval = MakeDateIntervalSchedule(start, end, 1);
        var date = new DateOnly(2026, month, day);

        SchedulerScheduleEvaluator.MatchesDateCondition(weekday, date).Should().Be(expected);
        SchedulerScheduleEvaluator.MatchesDateCondition(interval, date).Should().Be(expected);
    }

    [Fact]
    public void 前回の確認時刻が未記録なら過去の予定を実行しない()
    {
        var schedule = MakeWeekdaySchedule([true, true, true, true, true, true, true]);
        var now = new DateTime(2026, 1, 10, 12, 0, 0);

        SchedulerScheduleEvaluator.IsScheduleActive(schedule, now, default).Should().BeFalse();
        SchedulerScheduleEvaluator.IsScheduleActive(schedule, now, now.Date.AddMinutes(-1)).Should().BeTrue();
    }

    [Fact]
    public void 月曜の夜だけを指定すると火曜の朝まで実行する()
    {
        var schedule = new Schedule
        {
            TimeType = ScheduleTimeType.Interval,
            TimeIntervalStart = new(22, 0),
            TimeIntervalEnd = new(2, 0),
            TimeIntervalMinutes = 30,
            Weekdays = [true, false, false, false, false, false, false],
        };
        var monday = new DateTime(2025, 6, 16);
        var runs = Enumerable.Range(0, 48 * 60).Select(minute => monday.AddMinutes(minute))
            .Where(now => SchedulerScheduleEvaluator.IsScheduleActive(schedule, now, now.AddMinutes(-1)));

        runs.Should().Equal(Enumerable.Range(0, 9).Select(i => monday.AddHours(22).AddMinutes(30 * i)));
    }

    [Fact]
    public void 期間の最終日から翌年へも開始時刻からの間隔を保つ()
    {
        var schedule = MakeDateIntervalSchedule(new(12, 29), new(12, 31), 2);
        schedule.TimeType = ScheduleTimeType.Interval;
        schedule.TimeIntervalStart = new(23, 45);
        schedule.TimeIntervalEnd = new(1, 0);
        schedule.TimeIntervalMinutes = 40;
        var midnight = new DateTime(2026, 1, 1);

        SchedulerScheduleEvaluator.IsScheduleActive(schedule, midnight, midnight.AddMinutes(-1)).Should().BeFalse();
        SchedulerScheduleEvaluator.IsScheduleActive(schedule, midnight.AddMinutes(25), midnight.AddMinutes(24)).Should().BeTrue();
        SchedulerScheduleEvaluator.IsScheduleActive(schedule, midnight.AddHours(1), midnight.AddMinutes(25)).Should().BeFalse();
    }

    private static Schedule MakeWeekdaySchedule(bool[] weekdays)
    {
        return new Schedule
        {
            Enable = true,
            TimeType = ScheduleTimeType.SpecificTimes,
            Times = [new HourMinute(0, 0)],
            DateType = ScheduleDateType.Weekday,
            WeeksStart = new MonthDay(1, 1),
            WeeksEnd = new MonthDay(12, 31),
            Weekdays = weekdays,
        };
    }

    private static Schedule MakeDateIntervalSchedule(MonthDay start, MonthDay end, int interval)
    {
        return new Schedule
        {
            Enable = true,
            TimeType = ScheduleTimeType.SpecificTimes,
            Times = [new HourMinute(0, 0)],
            DateType = ScheduleDateType.DateInterval,
            DateIntervalStart = start,
            DateIntervalEnd = end,
            DateIntervalDays = interval,
        };
    }
}
