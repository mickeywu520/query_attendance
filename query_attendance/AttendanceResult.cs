using System.Collections.Generic;

namespace query_attendance
{
    public class AttendanceResult
    {
        public bool Success { get; set; }
        public string ClockInTime { get; set; }
        public string ErrorMessage { get; set; }
        public List<AttendanceRecord> Records { get; set; }
    }

    public class AttendanceRecord
    {
        public string CardType { get; set; }
        public string Scheduled { get; set; }
        public string Actual { get; set; }
        public string Status { get; set; }
    }
}
