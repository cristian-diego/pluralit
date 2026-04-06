using Microsoft.EntityFrameworkCore;
using Pluralit.Api.Models.Entities;

namespace Pluralit.Api.Data;

public class AppDbContext : DbContext
{
    public DbSet<ProcessEntity> Processes => Set<ProcessEntity>();
    public DbSet<FileResultEntity> FileResults => Set<FileResultEntity>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProcessEntity>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Status).HasConversion<string>();
            e.HasMany(p => p.FileResults)
                .WithOne(f => f.Process)
                .HasForeignKey(f => f.ProcessId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FileResultEntity>(e =>
        {
            e.HasKey(f => f.Id);
        });
    }
}
