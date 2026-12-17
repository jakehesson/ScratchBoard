using Microsoft.EntityFrameworkCore;
using ScratchBoard.Resources;

namespace ScratchBoard.ResourceAccess.Persistence;

internal sealed class ScratchBoardDbContext(DbContextOptions<ScratchBoardDbContext> options)
    : DbContext(options)
{
    public DbSet<ScratchItemEntity> ScratchItems => Set<ScratchItemEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ScratchItemEntityConfiguration());
    }
}
