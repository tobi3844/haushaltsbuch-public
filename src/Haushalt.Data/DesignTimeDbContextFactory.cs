using Microsoft.EntityFrameworkCore.Design;

namespace Haushalt.Data;

// Used by "dotnet ef migrations add" only.
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HaushaltDbContext>
{
    public HaushaltDbContext CreateDbContext(string[] args) => HaushaltDbContext.Open("design-time.db");
}
