using HoroscopeMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace HoroscopeMVC.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Person> People => Set<Person>();
    public DbSet<LifeEvent> LifeEvents { get; set; }
}
