using System;
using Runboard.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Runboard.Infrastructure.Storage
{
    public class RunboardDbContext : DbContext
    {
        public DbSet<Session> Sessions { get; set; } = null!;

        public RunboardDbContext(DbContextOptions<RunboardDbContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Session>().HasKey(s => s.Id);
            modelBuilder.Entity<Session>()
                .Property(s => s.Status)
                .HasConversion<string>();

            modelBuilder.Entity<Session>()
                .Property(s => s.Kind)
                .HasConversion<string>();

            modelBuilder.Entity<Session>()
                .Property(s => s.TagsJson)
                .HasColumnName("TagsJson")
                .HasDefaultValue("[]");
        }
    }
}
