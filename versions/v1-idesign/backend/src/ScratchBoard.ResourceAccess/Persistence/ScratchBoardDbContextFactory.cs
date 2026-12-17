using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ScratchBoard.ResourceAccess.Persistence;

internal sealed class ScratchBoardDbContextFactory : IDesignTimeDbContextFactory<ScratchBoardDbContext>
{
    public ScratchBoardDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ScratchBoardDbContext>();
        optionsBuilder.UseSqlite("Data Source=scratchboard_design.db");
        return new ScratchBoardDbContext(optionsBuilder.Options);
    }
}
