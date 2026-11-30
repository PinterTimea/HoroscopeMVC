using System;
using System.Collections.Generic;

namespace HoroscopeMVC.Models
{
    public class RectificationResult
    {
        public DateTime CandidateTime { get; set; }
        public int TotalEvents { get; set; }
        public int HitsCount { get; set; }
        public int MissesCount => TotalEvents - HitsCount;

        // Valószínűségi pontozás
        public double TotalScore { get; set; }
        public double MatchPercentage => TotalEvents > 0
            ? Math.Round((TotalScore / TotalEvents) * 100.0, 1)
            : 0;

        public List<string> HitDetails { get; set; } = new List<string>();
    }
}