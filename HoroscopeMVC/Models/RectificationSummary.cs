using System.Collections.Generic;

namespace HoroscopeMVC.Models
{
    public class RectificationSummary
    {
        public string StrategyName { get; set; } = string.Empty;
        public long ExecutionTimeMs { get; set; }
        public int EvaluatedMinutes { get; set; }
        public List<RectificationResult> Results { get; set; } = new();
    }
}
