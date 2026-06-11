using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Runboard.Core.Interfaces;
using Runboard.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Runboard.Infrastructure.Storage
{
    public class SqliteSessionStore : ISessionStore
    {
        private readonly IDbContextFactory<RunboardDbContext> _contextFactory;

        public SqliteSessionStore(IDbContextFactory<RunboardDbContext> contextFactory)
        {
            _contextFactory = contextFactory;
            
            // MVP schema evolution strategy: if EnsureCreated fails due to model drift,
            // recreate the local DB file instead of introducing migrations yet.
            using var context = _contextFactory.CreateDbContext();
            try
            {
                context.Database.EnsureCreated();
            }
            catch
            {
                context.Database.EnsureDeleted();
                context.Database.EnsureCreated();
            }
        }

        public async Task<IEnumerable<Session>> GetAllSessionsAsync()
        {
            using var context = _contextFactory.CreateDbContext();
            return await context.Sessions.ToListAsync();
        }

        public async Task<Session?> GetSessionAsync(Guid id)
        {
            using var context = _contextFactory.CreateDbContext();
            return await context.Sessions.FindAsync(id);
        }

        public async Task SaveSessionAsync(Session session)
        {
            using var context = _contextFactory.CreateDbContext();
            var existing = await context.Sessions.FindAsync(session.Id);
            if (existing == null)
            {
                context.Sessions.Add(session);
            }
            else
            {
                context.Entry(existing).CurrentValues.SetValues(session);
            }
            await context.SaveChangesAsync();
        }

        public async Task DeleteSessionAsync(Guid id)
        {
            using var context = _contextFactory.CreateDbContext();
            var session = await context.Sessions.FindAsync(id);
            if (session != null)
            {
                context.Sessions.Remove(session);
                await context.SaveChangesAsync();
            }
        }
    }
}
