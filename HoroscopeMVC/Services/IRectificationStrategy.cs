using System;
using System.Collections.Generic;
using HoroscopeMVC.Models;

namespace HoroscopeMVC.Services
{
    public interface IRectificationStrategy
    {
        string Name { get; }
        RectificationSummary Execute(Person person, List<LifeEvent> events, TimeSpan startTime, TimeSpan endTime);
    }
}