using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public static class PersonaDbInitializer
{
    public static void EnsureTablesCreated(PersonaDbContext db)
    {
        db.Database.EnsureCreated();
    }
}
