using AkahuMcp.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AkahuMcp.Infrastructure.Persistence;

public sealed class AkahuDbContext(DbContextOptions<AkahuDbContext> options) : DbContext(options)
{
    public DbSet<TransactionEntity> Transactions => Set<TransactionEntity>();

    public DbSet<SyncStateEntity> SyncStates => Set<SyncStateEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var transaction = modelBuilder.Entity<TransactionEntity>();
        transaction.ToTable("transactions");
        transaction.HasKey(x => x.Id);
        transaction.Property(x => x.Id).HasMaxLength(64);
        transaction.Property(x => x.AccountId).HasMaxLength(64);
        transaction.Property(x => x.ConnectionId).HasMaxLength(64);
        transaction.Property(x => x.UserId).HasMaxLength(64);
        transaction.Property(x => x.Description).HasMaxLength(512);
        transaction.Property(x => x.Type).HasMaxLength(64);
        transaction.Property(x => x.Hash).HasMaxLength(128);
        transaction.Property(x => x.MerchantId).HasMaxLength(64);
        transaction.Property(x => x.MerchantName).HasMaxLength(256);
        transaction.Property(x => x.MerchantWebsite).HasMaxLength(256);
        transaction.Property(x => x.MerchantNzbn).HasMaxLength(32);
        transaction.Property(x => x.CategoryId).HasMaxLength(64);
        transaction.Property(x => x.CategoryName).HasMaxLength(256);
        transaction.Property(x => x.CategoryGroupId).HasMaxLength(64);
        transaction.Property(x => x.CategoryGroupName).HasMaxLength(256);
        transaction.Property(x => x.CardSuffix).HasMaxLength(16);
        transaction.Property(x => x.LogoUrl).HasMaxLength(512);
        transaction.Property(x => x.LocalDate).HasMaxLength(10);
        transaction.Property(x => x.LocalYearMonth).HasMaxLength(7);
        transaction.Property(x => x.DescriptionNormalized).HasMaxLength(512);
        transaction.Property(x => x.MerchantNameNormalized).HasMaxLength(256);
        transaction.Property(x => x.CategoryNameNormalized).HasMaxLength(256);
        transaction.Property(x => x.SearchTextNormalized).HasMaxLength(1024);

        transaction.HasIndex(x => x.DateUtc);
        transaction.HasIndex(x => x.LocalYearMonth);
        transaction.HasIndex(x => x.AccountId);
        transaction.HasIndex(x => x.MerchantNameNormalized);
        transaction.HasIndex(x => x.CategoryNameNormalized);
        transaction.HasIndex(x => x.SearchTextNormalized);

        var syncState = modelBuilder.Entity<SyncStateEntity>();
        syncState.ToTable("sync_state");
        syncState.HasKey(x => x.Key);
        syncState.Property(x => x.Key).HasMaxLength(128);
        syncState.Property(x => x.LastSource).HasMaxLength(64);
    }
}
