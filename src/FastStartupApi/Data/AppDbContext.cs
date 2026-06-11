using FastStartupApi.Models;
using Microsoft.EntityFrameworkCore;

namespace FastStartupApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();
}
