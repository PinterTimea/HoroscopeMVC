using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HoroscopeMVC.Models;
using SwissEphNet;

namespace HoroscopeMVC.Services
{
    public class CoarseToFineStrategy : RectificationStrategyBase
    {
        public override string Name => "Durva–finom (Coarse-to-Fine)";
        private const int CoarseStepMinutes = 10;
        private const double CoarseOrb = 3.5; // 10 perc alatt ~2.5° elmozdulás + 1° alap orbisz
        private const int MaxAllowedMisses = 2;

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

                // 1. FÁZIS: Durva pásztázás (10 percenként, tágabb orbisszal)
                var promisingCenters = new List<DateTime>();
                for (DateTime candidate = startDt; candidate <= endDt; candidate = candidate.AddMinutes(CoarseStepMinutes))
                {
                    evaluatedMinutes++;
                    DateTime utc = candidate.AddHours(-1);
                    double jd = swe.swe_julday(utc.Year, utc.Month, utc.Day, utc.Hour + (utc.Minute / 60.0), SwissEph.SE_GREG_CAL);

                    double[] cusps = new double[13], ascmc = new double[10];
                    swe.swe_houses(jd, person.Latitude, person.Longitude, 'P', cusps, ascmc);

                    int misses = 0;
                    foreach (var ev in events)
                    {
                        var (hit, _) = EvaluateSingleEvent(swe, person, ev, candidate, ascmc[2], eps, cusps, natalPlanets, CoarseOrb);
                        if (hit == null)
                        {
                            misses++;
                            if (misses > MaxAllowedMisses) break;
                        }
                    }

                    if (misses <= MaxAllowedMisses)
                        promisingCenters.Add(candidate);
                }

                // 2. FÁZIS: Finomítás (1 percenként, csak az ígéretes ablakokban)
                var checkedMinutes = new HashSet<DateTime>();
                int halfWindow = CoarseStepMinutes / 2;

                foreach (var center in promisingCenters)
                {
                    DateTime winStart = center.AddMinutes(-halfWindow) < startDt ? startDt : center.AddMinutes(-halfWindow);
                    DateTime winEnd = center.AddMinutes(halfWindow) > endDt ? endDt : center.AddMinutes(halfWindow);

                    for (DateTime candidate = winStart; candidate <= winEnd; candidate = candidate.AddMinutes(1))
                    {
                        if (!checkedMinutes.Add(candidate)) continue; // Duplikáció elkerülése

                        evaluatedMinutes++;
                        DateTime utc = candidate.AddHours(-1);
                        double jd = swe.swe_julday(utc.Year, utc.Month, utc.Day, utc.Hour + (utc.Minute / 60.0), SwissEph.SE_GREG_CAL);

                        double[] cusps = new double[13], ascmc = new double[10];
                        swe.swe_houses(jd, person.Latitude, person.Longitude, 'P', cusps, ascmc);

                        var result = new RectificationResult { CandidateTime = candidate, TotalEvents = events.Count };
                        int misses = 0;

                        foreach (var ev in events)
                        {
                            var (hit, score) = EvaluateSingleEvent(swe, person, ev, candidate, ascmc[2], eps, cusps, natalPlanets, Orb);
                            if (hit != null)
                            {
                                result.HitsCount++;
                                result.TotalScore += score;
                                result.HitDetails.Add($"{ev.EventName}: {hit}");
                            }
                            else
                            {
                                misses++;
                                if (misses > MaxAllowedMisses) break;
                            }
                        }

                        if (misses <= MaxAllowedMisses)
                            allCandidates.Add(result);
                    }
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
