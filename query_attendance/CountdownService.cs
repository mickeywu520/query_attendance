using System;

namespace query_attendance
{
    public static class CountdownService
    {
        private static readonly TimeSpan EarliestEnd = new TimeSpan(17, 30, 0);
        private static readonly TimeSpan LatestEnd = new TimeSpan(18, 30, 0);
        private static readonly TimeSpan WorkDaySpan = new TimeSpan(9, 0, 0);

        public static TimeSpan CalculateEndTime(string clockInTimeStr)
        {
            // Extract time portion from possible "YYYY/MM/DD HH:mm" format
            var timePart = clockInTimeStr;
            var spaceIdx = clockInTimeStr.IndexOf(' ');
            if (spaceIdx > 0)
                timePart = clockInTimeStr.Substring(spaceIdx + 1);

            if (!TimeSpan.TryParse(timePart, out var clockIn))
                return EarliestEnd;

            var rawEnd = clockIn.Add(WorkDaySpan);

            if (rawEnd < EarliestEnd) return EarliestEnd;
            if (rawEnd > LatestEnd) return LatestEnd;
            return rawEnd;
        }

        public static string FormatSecondLine(TimeSpan endTime, string countdownPrefix = null, string overtimeMessage = null)
        {
            var now = DateTime.Now.TimeOfDay;

            if (now < endTime)
            {
                var remaining = endTime - now;
                var prefix = string.IsNullOrWhiteSpace(countdownPrefix) ? "距離下班" : countdownPrefix;
                return $"{prefix}: {remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
            }
            else
            {
                var overtime = now - endTime;
                var msg = string.IsNullOrWhiteSpace(overtimeMessage) ? "該下班啦!" : overtimeMessage;
                return $"{msg} 超時: {overtime.Hours:D2}:{overtime.Minutes:D2}:{overtime.Seconds:D2}";
            }
        }

        public static bool IsOvertime(TimeSpan endTime)
        {
            return DateTime.Now.TimeOfDay >= endTime;
        }
    }
}
