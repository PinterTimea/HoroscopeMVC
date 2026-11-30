namespace HoroscopeMVC.Models
{
    public class PlanetaryPosition
    {
        public string PlanetName { get; set; } = string.Empty;

        // A kiszámolt hosszúsági fok (0-360)
        public double Longitude { get; set; }

        // A hozzátartozó jegy neve
        public string ZodiacSign { get; set; } = string.Empty;
    }
}
