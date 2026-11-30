using System;
using System.ComponentModel.DataAnnotations;

namespace HoroscopeMVC.Models
{
    public class LifeEvent
    {
        public int Id { get; set; }
        public int PersonId { get; set; }

        [Required]
        public string EventName { get; set; }

        [Required]
        public DateTime EventDate { get; set; }

        // A kiválasztott házak (Analógiák) és bolygók (Determinálók) vesszővel elválasztva (pl. "3,4" vagy "Nap,Mars")
        public string SelectedHouses { get; set; }
        public string SelectedPlanets { get; set; }

        public Person Person { get; set; }
    }
}
