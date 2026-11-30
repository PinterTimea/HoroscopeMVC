using SwissEphNet;
using HoroscopeMVC.Models;

namespace HoroscopeMVC.Services;

public class HoroscopeService
{
    private readonly SwissEph _ephemeris;
    private readonly string[] _zodiacSigns = { "Kos", "Bika", "Ikrek", "Rák", "Oroszlán", "Szűz", "Mérleg", "Skorpió", "Nyilas", "Bak", "Vízöntő", "Halak" };

    public HoroscopeService()
    {
        _ephemeris = new SwissEph();
        _ephemeris.swe_set_ephe_path("wwwroot/ephe");
    }

    public string GenerateSummary(Person person)
    {
        return $"{person.Name} horoszkóp elemzése elkészült.";
    }

    public List<PlanetaryPosition> CalculatePlanets(DateTime birthDateUtc)
    {
        var positions = new List<PlanetaryPosition>();

        double julianDay = _ephemeris.swe_julday(
            birthDateUtc.Year, birthDateUtc.Month, birthDateUtc.Day,
            birthDateUtc.Hour + (birthDateUtc.Minute / 60.0),
            SwissEph.SE_GREG_CAL);

        int[] planets = { SwissEph.SE_SUN, SwissEph.SE_MOON };
        string[] planetNames = { "Nap", "Hold" };

        for (int i = 0; i < planets.Length; i++)
        {
            double[] coordinates = new double[6];
            string error = "";

            int result = _ephemeris.swe_calc_ut(julianDay, planets[i], SwissEph.SEFLG_SWIEPH, coordinates, ref error);

            if (result >= 0)
            {
                double longitude = coordinates[0];
                int signIndex = (int)Math.Floor(longitude / 30.0);

                positions.Add(new PlanetaryPosition
                {
                    PlanetName = planetNames[i],
                    Longitude = longitude,
                    ZodiacSign = _zodiacSigns[signIndex]
                });
            }
        }

        return positions;
    }
}