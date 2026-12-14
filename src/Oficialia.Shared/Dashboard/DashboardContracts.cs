using System.Collections.Generic;

namespace Oficialia.Shared.Dashboard
{
    // GET /api/dashboard?year=2026 : numbers for the KPI cards and charts.
    // Cancelled documents are not counted.
    public sealed class DashboardDto
    {
        public int Year { get; set; }
        public int ReceivedToday { get; set; }
        public int ReceivedThisMonth { get; set; }
        public int ReceivedThisYear { get; set; }
        public int PendingAssignment { get; set; }   // status "received": not assigned yet
        public int NeedsReview { get; set; }
        public List<CountItem> ByUnit { get; set; } = new List<CountItem>();
        public List<CountItem> BySector { get; set; } = new List<CountItem>();
        public List<CountItem> ByMonth { get; set; } = new List<CountItem>();   // Label = "01".."12"
    }

    public sealed class CountItem
    {
        public string Label { get; set; } = "";
        public int Count { get; set; }
    }
}
