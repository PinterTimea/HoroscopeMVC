using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HoroscopeMVC.Models;
using SwissEphNet;

namespace HoroscopeMVC.Services
{
    public class BruteForceStrategy : RectificationStrategyBase
    {
        public override string Name => "Brute-Force (Teljes bejárás)";

        public override RectificationSummary Execute(Person person, List<LifeEvent> events, TimeSpan startTime, TimeSpan endTime)
        {
            var sw = Stopwatch.StartNew();
            var allCandidates = new List<RectificationResult>();
            int evaluatedMinutes = 0;

            if (events == null || events.Count < 3)
                return new RectificationSummary { StrategyName = Name };

            DateTime startDt = person.BirthDate.Date.Add(startTime);
            DateTime endDt = person.BirthDate.Date.Add(endTime);
            if (endDt < startDt) (startDt, endDt) = (endDt, startDt);

            using (var swe = new SwissEph())
            {
                swe.swe_set_ephe_path("wwwroot/ephe");
                var (eps, natalPlanets) = CalculateNatalBase(swe, person);

                for (DateTime candidate = startDt; candidate <= endDt; candidate = candidate.AddMinutes(1))
                {
                    evaluatedMinutes++;
                    DateTime utc = candidate.AddHours(-1);
                    double jd = swe.swe_julday(utc.Year, utc.Month, utc.Day, utc.Hour + (utc.Minute / 60.0), SwissEph.SE_GREG_CAL);

                    double[] cusps = new double[13], ascmc = new double[10];
                    swe.swe_houses(jd, person.Latitude, person.Longitude, 'P', cusps, ascmc);

                    var result = new RectificationResult { CandidateTime = candidate, TotalEvents = events.Count };

                    foreach (var ev in events)
                    {
                        var (hit, score) = EvaluateSingleEvent(swe, person, ev, candidate, ascmc[2], eps, cusps, natalPlanets);
                        if (hit != null)
                        {
                            result.HitsCount++;
                            result.TotalScore += score;
                            result.HitDetails.Add($"{ev.EventName}: {hit}");
                        }
                    }

                    if (result.MissesCount <= 2)
                        allCandidates.Add(result);
                }
            }

            sw.Stop();
            return new RectificationSummary
            {
                StrategyName = Name,
                ExecutionTimeMs = sw.ElapsedMilliseconds,
                EvaluatedMinutes = evaluatedMinutes,
                Results = allCandidates
                    .OrderBy(r => r.MissesCount)
                    .ThenByDescending(r => r.TotalScore)
                    .ThenBy(r => r.CandidateTime)
                    .ToList()
            };
        }
    }
}