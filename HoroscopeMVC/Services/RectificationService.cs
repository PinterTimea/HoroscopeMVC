using System;
using System.Collections.Generic;
using System.Linq;
using HoroscopeMVC.Models;
using SwissEphNet;

namespace HoroscopeMVC.Services
{
    public class RectificationService
    {
        private const double NaibodKey = 0.985647; // 0° 59' 08.33" / év
        private const double TropicalYear = 365.24219;
        private const double Orb = 1.0; // 1 fokos orbisz

        // Jegyek uralkodói (tradicionális + modern társuralkodók)
        private static readonly Dictionary<int, string[]> SignRulers = new()
        {
            { 0, new[] { "Mars" } },                    // Kos
            { 1, new[] { "Vénusz" } },                  // Bika
            { 2, new[] { "Merkúr" } },                  // Ikrek
            { 3, new[] { "Hold" } },                    // Rák
            { 4, new[] { "Nap" } },                     // Oroszlán
            { 5, new[] { "Merkúr" } },                  // Szűz
            { 6, new[] { "Vénusz" } },                  // Mérleg
            { 7, new[] { "Mars", "Plútó" } },           // Skorpió
            { 8, new[] { "Jupiter" } },                 // Nyilas
            { 9, new[] { "Szaturnusz" } },              // Bak
            { 10, new[] { "Szaturnusz", "Uránusz" } },  // Vízöntő
            { 11, new[] { "Jupiter", "Neptunusz" } }    // Halak
        };

        private static readonly Dictionary<double, string> MajorAspects = new()
        {
            { 0, "☌" },
            { 60, "⚹" },
            { 90, "□" },
            { 120, "△" },
            { 180, "☍" }
        };

        public List<RectificationResult> CalculateRectification(Person person, List<LifeEvent> events, TimeSpan startTime, TimeSpan endTime)
        {
            var allCandidates = new List<RectificationResult>();
            if (events == null || events.Count < 3) return allCandidates;

            DateTime startDateTime = person.BirthDate.Date.Add(startTime);
            DateTime endDateTime = person.BirthDate.Date.Add(endTime);

            // Ha véletlenül fordítva adta meg a felhasználó, megcseréljük
            if (endDateTime < startDateTime)
            {
                (startDateTime, endDateTime) = (endDateTime, startDateTime);
            }

            var planetIds = new Dictionary<string, int> {
                { "Nap", SwissEph.SE_SUN }, { "Hold", SwissEph.SE_MOON },
                { "Merkúr", SwissEph.SE_MERCURY }, { "Vénusz", SwissEph.SE_VENUS },
                { "Mars", SwissEph.SE_MARS }, { "Jupiter", SwissEph.SE_JUPITER },
                { "Szaturnusz", SwissEph.SE_SATURN }, { "Uránusz", SwissEph.SE_URANUS },
                { "Neptunusz", SwissEph.SE_NEPTUNE }, { "Plútó", SwissEph.SE_PLUTO }
            };

            using (var swe = new SwissEph())
            {
                swe.swe_set_ephe_path("wwwroot/ephe");

                // 1. Alap bolygópozíciók és ekliptika ferdeségének (eps) lekérése
                DateTime baseUtc = person.BirthDate.AddHours(-1);
                double baseJd = swe.swe_julday(baseUtc.Year, baseUtc.Month, baseUtc.Day,
                    baseUtc.Hour + (baseUtc.Minute / 60.0), SwissEph.SE_GREG_CAL);

                double[] epsPos = new double[6];
                string err = "";
                swe.swe_calc_ut(baseJd, SwissEph.SE_ECL_NUT, 0, epsPos, ref err);
                double eps = epsPos[0];

                var natalPlanets = new Dictionary<string, double>();
                foreach (var p in planetIds)
                {
                    double[] pos = new double[6];
                    swe.swe_calc_ut(baseJd, p.Value, SwissEph.SEFLG_SWIEPH, pos, ref err);
                    natalPlanets[p.Key] = pos[0];
                }

                // 2. Végigmegyünk a megadott kezdő és záró időpont között 1 perces lépésekkel
                for (DateTime candidateTime = startDateTime; candidateTime <= endDateTime; candidateTime = candidateTime.AddMinutes(1))
                {
                    DateTime utcCandidate = candidateTime.AddHours(-1);

                    double jd = swe.swe_julday(utcCandidate.Year, utcCandidate.Month, utcCandidate.Day,
                        utcCandidate.Hour + (utcCandidate.Minute / 60.0), SwissEph.SE_GREG_CAL);

                    double[] cusps = new double[13];
                    double[] ascmc = new double[10];
                    swe.swe_houses(jd, person.Latitude, person.Longitude, 'P', cusps, ascmc);

                    double birthRAMC = ascmc[2]; // Születési RAMC

                    var result = new RectificationResult
                    {
                        CandidateTime = candidateTime,
                        TotalEvents = events.Count,
                        HitsCount = 0
                    };

                    // 3. Események ellenőrzése erre a percre
                    foreach (var ev in events)
                    {
                        double elapsedYears = (ev.EventDate - candidateTime).TotalDays / TropicalYear;
                        double naibodArc = elapsedYears * NaibodKey;

                        double directRAMC = NormalizeDeg(birthRAMC + naibodArc);
                        double converseRAMC = NormalizeDeg(birthRAMC - naibodArc);

                        double[] dCusps = new double[13], dAscmc = new double[10];
                        double[] cCusps = new double[13], cAscmc = new double[10];

                        swe.swe_houses_armc(directRAMC, person.Latitude, eps, 'P', dCusps, dAscmc);
                        swe.swe_houses_armc(converseRAMC, person.Latitude, eps, 'P', cCusps, cAscmc);

                        var directedAxes = new Dictionary<string, double>
                        {
                            { "dAs", dAscmc[0] }, { "dMc", dAscmc[1] },
                            { "cAs", cAscmc[0] }, { "cMc", cAscmc[1] }
                        };

                        // Célbolygók összegyűjtése (kijelölt bolygók + kijelölt házak uralkodói)
                        var targetPlanets = GetTargetPlanets(ev, cusps);

                        string hitDescription = CheckEventHit(directedAxes, targetPlanets, natalPlanets);
                        if (hitDescription != null)
                        {
                            result.HitsCount++;
                            result.HitDetails.Add($"{ev.EventName}: {hitDescription}");
                        }
                    }

                    allCandidates.Add(result);
                }
            }

            // 4. Összes érvényes találat visszaadása (0, 1 vagy 2 hibával), a legjobbakkal az élen
            return allCandidates
                .Where(r => r.MissesCount <= 2)
                .OrderBy(r => r.MissesCount)
                .ThenBy(r => r.CandidateTime)
                .ToList();
        }

        private HashSet<string> GetTargetPlanets(LifeEvent ev, double[] cusps)
        {
            var targets = new HashSet<string>();

            if (!string.IsNullOrWhiteSpace(ev.SelectedPlanets))
            {
                foreach (var p in ev.SelectedPlanets.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    targets.Add(p.Trim());
            }

            if (!string.IsNullOrWhiteSpace(ev.SelectedHouses))
            {
                foreach (var hStr in ev.SelectedHouses.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(hStr.Trim(), out int houseNum) && houseNum >= 1 && houseNum <= 12)
                    {
                        int signIdx = (int)(cusps[houseNum] / 30.0) % 12;
                        foreach (var ruler in SignRulers[signIdx])
                            targets.Add(ruler);
                    }
                }
            }

            return targets;
        }

        private string CheckEventHit(Dictionary<string, double> axes, HashSet<string> targetPlanets, Dictionary<string, double> natalPlanets)
        {
            foreach (var axis in axes)
            {
                foreach (var planetName in targetPlanets)
                {
                    if (!natalPlanets.TryGetValue(planetName, out double planetLon)) continue;

                    double diff = Math.Abs(axis.Value - planetLon);
                    if (diff > 180) diff = 360 - diff;

                    foreach (var aspect in MajorAspects)
                    {
                        if (Math.Abs(diff - aspect.Key) <= Orb)
                        {
                            return $"{axis.Key} {aspect.Value} {planetName}";
                        }
                    }
                }
            }
            return null;
        }

        private double NormalizeDeg(double deg) => ((deg % 360.0) + 360.0) % 360.0;
    }
}