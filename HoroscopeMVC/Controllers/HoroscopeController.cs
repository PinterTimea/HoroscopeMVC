using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using HoroscopeMVC.Data;
using HoroscopeMVC.Models;
using HoroscopeMVC.Services;
using Microsoft.AspNetCore.Mvc;
using SwissEphNet;

namespace HoroscopeMVC.Controllers;

public class HoroscopeController : Controller
{
    private readonly AppDbContext _context;

    public HoroscopeController(AppDbContext context)
    {
        _context = context;
    }

    public IActionResult Index() { return View(); }
    public IActionResult Info() { return View(); }
    public IActionResult Create() { return View(); }

    [HttpPost]
    public async Task<IActionResult> Add(Person person)
    {
        if (ModelState.IsValid)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", "HoroscopeMVC_App");

                string url = $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(person.BirthPlace!)}&format=json&limit=1";

                try
                {
                    var response = await client.GetAsync(url);
                    if (response.IsSuccessStatusCode)
                    {
                        var jsonString = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(jsonString))
                        {
                            if (doc.RootElement.GetArrayLength() > 0)
                            {
                                var location = doc.RootElement[0];
                                person.Latitude = double.Parse(location.GetProperty("lat").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                                person.Longitude = double.Parse(location.GetProperty("lon").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    // Ha nincs internet, vagy nem találja a várost, az alapértelmezett (0.0) marad
                }
            }

            _context.People.Add(person);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("List");
    }

    public IActionResult List()
    {
        return View(_context.People.ToList());
    }

    public IActionResult Delete(int id)
    {
        var person = _context.People.Find(id);
        if (person != null)
        {
            _context.People.Remove(person);
            _context.SaveChanges();
        }
        return RedirectToAction("List");
    }

    public IActionResult Chart(int id)
    {
        var person = _context.People.FirstOrDefault(x => x.Id == id);
        if (person == null) return NotFound();

        var results = new List<PlanetaryPosition>();

        string[] zodiacSigns = {
            "Kos", "Bika", "Ikrek", "Rák", "Oroszlán", "Szűz",
            "Mérleg", "Skorpió", "Nyilas", "Bak", "Vízöntő", "Halak"
        };

        var planets = new Dictionary<string, int> {
            { "Nap", SwissEph.SE_SUN },
            { "Hold", SwissEph.SE_MOON },
            { "Merkúr", SwissEph.SE_MERCURY },
            { "Vénusz", SwissEph.SE_VENUS },
            { "Mars", SwissEph.SE_MARS },
            { "Jupiter", SwissEph.SE_JUPITER },
            { "Szaturnusz", SwissEph.SE_SATURN },
            { "Uránusz", SwissEph.SE_URANUS },
            { "Neptunusz", SwissEph.SE_NEPTUNE },
            { "Plútó", SwissEph.SE_PLUTO }
        };

        try
        {
            using (var swe = new SwissEph())
            {
                swe.swe_set_ephe_path("wwwroot/ephe");

                DateTime utcBirthDate = person.BirthDate.AddHours(-1);

                double julianDay = swe.swe_julday(
                    utcBirthDate.Year, utcBirthDate.Month, utcBirthDate.Day,
                    utcBirthDate.Hour + (utcBirthDate.Minute / 60.0),
                    SwissEph.SE_GREG_CAL
                );

                double[] cusps = new double[13];
                double[] ascmc = new double[10];
                swe.swe_houses(julianDay, person.Latitude, person.Longitude, 'P', cusps, ascmc);

                var houses = new List<double>();
                for (int i = 1; i <= 12; i++)
                {
                    houses.Add(cusps[i]);
                }
                ViewBag.Houses = houses;

                double ascLon = ascmc[0];
                results.Add(new PlanetaryPosition
                {
                    PlanetName = "Aszcendens (ASC)",
                    Longitude = Math.Round(ascLon % 30, 2),
                    ZodiacSign = zodiacSigns[(int)(ascLon / 30)]
                });

                double mcLon = ascmc[1];
                results.Add(new PlanetaryPosition
                {
                    PlanetName = "Medium Coeli (MC)",
                    Longitude = Math.Round(mcLon % 30, 2),
                    ZodiacSign = zodiacSigns[(int)(mcLon / 30)]
                });

                foreach (var p in planets)
                {
                    double[] pos = new double[6];
                    string err = "";

                    swe.swe_calc_ut(julianDay, p.Value, SwissEph.SEFLG_SWIEPH | SwissEph.SEFLG_SPEED, pos, ref err);

                    double totalLon = pos[0];
                    int signIndex = (int)(totalLon / 30);
                    double degreeWithinSign = totalLon % 30;

                    results.Add(new PlanetaryPosition
                    {
                        PlanetName = p.Key,
                        Longitude = Math.Round(degreeWithinSign, 2),
                        ZodiacSign = zodiacSigns[signIndex]
                    });
                }
            }
        }
        catch (Exception)
        {
            return Content("Hiba történt a horoszkóp számítása közben.");
        }

        ViewBag.Positions = results;
        return View(person);
    }

    // GET: A pontosító felület megjelenítése
    public IActionResult Rectification(int id)
    {
        var person = _context.People.FirstOrDefault(p => p.Id == id);
        if (person == null) return NotFound();

        var events = _context.LifeEvents.Where(e => e.PersonId == id).OrderBy(e => e.EventDate).ToList();

        ViewBag.Person = person;
        return View(events);
    }

    // POST: Pontosítás lefuttatása a választott stratégiával
    [HttpPost]
    public IActionResult RunRectification(int id, TimeSpan? startTime, TimeSpan? endTime, string strategyType = "bruteforce")
    {
        var person = _context.People.FirstOrDefault(p => p.Id == id);
        if (person == null) return NotFound();

        var events = _context.LifeEvents.Where(e => e.PersonId == id).OrderBy(e => e.EventDate).ToList();

        TimeSpan start = startTime ?? TimeSpan.Zero;
        TimeSpan end = endTime ?? new TimeSpan(23, 59, 0);

        if (events.Count >= 3)
        {
            IRectificationStrategy strategy = strategyType switch
            {
                "branchandbound" => new BranchAndBoundStrategy(),
                "coarsetofine" => new CoarseToFineStrategy(),
                _ => new BruteForceStrategy()
            };

            var summary = strategy.Execute(person, events, start, end);
            ViewBag.Summary = summary;
            ViewBag.Results = summary.Results;
            ViewBag.HasRun = true;
        }

        ViewBag.StartTime = start.ToString(@"hh\:mm");
        ViewBag.EndTime = end.ToString(@"hh\:mm");
        ViewBag.StrategyType = strategyType;
        ViewBag.Person = person;
        return View("Rectification", events);
    }

    // POST: Új életesemény mentése vagy meglévő módosítása
    [HttpPost]
    public IActionResult AddLifeEvent(LifeEvent lifeEvent, string[] houses, string[] planets)
    {
        string selectedHouses = houses != null ? string.Join(",", houses) : "";
        string selectedPlanets = planets != null ? string.Join(",", planets) : "";

        if (lifeEvent.Id > 0)
        {
            var existing = _context.LifeEvents.Find(lifeEvent.Id);
            if (existing != null)
            {
                existing.EventName = lifeEvent.EventName;
                existing.EventDate = lifeEvent.EventDate;
                existing.SelectedHouses = selectedHouses;
                existing.SelectedPlanets = selectedPlanets;
                _context.SaveChanges();
            }
        }
        else
        {
            lifeEvent.SelectedHouses = selectedHouses;
            lifeEvent.SelectedPlanets = selectedPlanets;
            _context.LifeEvents.Add(lifeEvent);
            _context.SaveChanges();
        }

        return RedirectToAction("Rectification", new { id = lifeEvent.PersonId });
    }

    // Életesemény törlése
    public IActionResult DeleteLifeEvent(int id, int personId)
    {
        var lifeEvent = _context.LifeEvents.Find(id);
        if (lifeEvent != null)
        {
            _context.LifeEvents.Remove(lifeEvent);
            _context.SaveChanges();
        }
        return RedirectToAction("Rectification", new { id = personId });
    }
}