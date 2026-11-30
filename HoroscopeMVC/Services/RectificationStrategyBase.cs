using System;
using System.Collections.Generic;
using System.Linq;
using HoroscopeMVC.Models;
using SwissEphNet;

namespace HoroscopeMVC.Services
{
    public abstract class RectificationStrategyBase : IRectificationStrategy
    {
        protected const double NaibodKey = 0.985647;
        protected const double TropicalYear = 365.24219;
        protected const double Orb = 1.0;

        protected static readonly Dictionary<string, int> PlanetIds = new()
        {
            { "Nap", SwissEph.SE_SUN }, { "Hold", SwissEph.SE_MOON },
            { "Merkúr", SwissEph.SE_MERCURY }, { "Vénusz", SwissEph.SE_VENUS },
            { "Mars", SwissEph.SE_MARS }, { "Jupiter", SwissEph.SE_JUPITER },
            { "Szaturnusz", SwissEph.SE_SATURN }, { "Uránusz", SwissEph.SE_URANUS },
            { "Neptunusz", SwissEph.SE_NEPTUNE }, { "Plútó", SwissEph.SE_PLUTO }
        };

        protected static readonly Dictionary<int, string[]> SignRulers = new()
        {
            { 0, new[] { "Mars" } },                    { 1, new[] { "Vénusz" } },
            { 2, new[] { "Merkúr" } },                  { 3, new[] { "Hold" } },
            { 4, new[] { "Nap" } },                     { 5, new[] { "Merkúr" } },
            { 6, new[] { "Vénusz" } },                  { 7, new[] { "Mars", "Plútó" } },
            { 8, new[] { "Jupiter" } },                 { 9, new[] { "Szaturnusz" } },
            { 10, new[] { "Szaturnusz", "Uránusz" } },  { 11, new[] { "Jupiter", "Neptunusz" } }
        };

        protected static readonly Dictionary<double, string> MajorAspects = new()
        {
            { 0, "☌" }, { 60, "⚹" }, { 90, "□" }, { 120, "△" }, { 180, "☍" }
        };

        public abstract string Name { get; }

        public abstract RectificationSummary Execute(Person person, List<LifeEvent> events, TimeSpan startTime, TimeSpan endTime);

        protected (double eps, Dictionary<string, double> natalPlanets) CalculateNatalBase(SwissEph swe, Person person)
        {
            DateTime baseUtc = person.BirthDate.AddHours(-1);
            double baseJd = swe.swe_julday(baseUtc.Year, baseUtc.Month, baseUtc.Day,
                baseUtc.Hour + (baseUtc.Minute / 60.0), SwissEph.SE_GREG_CAL);

            double[] epsPos = new double[6];
            string err = "";
            swe.swe_calc_ut(baseJd, SwissEph.SE_ECL_NUT, 0, epsPos, ref err);

            var natalPlanets = new Dictionary<string, double>();
            foreach (var p in PlanetIds)
            {
                double[] pos = new double[6];
                swe.swe_calc_ut(baseJd, p.Value, SwissEph.SEFLG_SWIEPH, pos, ref err);
                natalPlanets[p.Key] = pos[0];
            }

            return (epsPos[0], natalPlanets);
        }

        protected (string? Description, double Score) EvaluateSingleEvent(
            SwissEph swe, Person person, LifeEvent ev, DateTime candidateTime,
            double birthRAMC, double eps, double[] cusps, Dictionary<string, double> natalPlanets,
            double customOrb = Orb)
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

            var targetPlanets = GetTargetPlanets(ev, cusps);

            string? bestDesc = null;
            double bestScore = 0.0;

            foreach (var axis in directedAxes)
            {
                foreach (var planetName in targetPlanets)
                {
                    if (!natalPlanets.TryGetValue(planetName, out double planetLon)) continue;

                    double diff = Math.Abs(axis.Value - planetLon);
                    if (diff > 180) diff = 360 - diff;

                    foreach (var aspect in MajorAspects)
                    {
                        double deviation = Math.Abs(diff - aspect.Key);
                        if (deviation <= customOrb)
                        {
                            double score = 1.0 - (deviation / customOrb);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestDesc = $"{axis.Key} {aspect.Value} {planetName} ({deviation:F2}°)";
                            }
                        }
                    }
                }
            }

            return (bestDesc, bestScore);
        }

        protected HashSet<string> GetTargetPlanets(LifeEvent ev, double[] cusps)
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

        protected double NormalizeDeg(double deg) => ((deg % 360.0) + 360.0) % 360.0;
    }
}
