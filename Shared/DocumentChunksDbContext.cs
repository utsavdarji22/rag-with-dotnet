using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace SQLVectorColumnSample.Shared;

internal sealed class DocumentChunk
{
    public int Id { get; set; }

    public required string Text { get; set; }

    public required SqlVector<float> Vector { get; set; }
}

internal sealed class DocumentChunksDbContext : DbContext
{
    public const int VectorDimensions = 1536;

    public DocumentChunksDbContext(DbContextOptions<DocumentChunksDbContext> options)
        : base(options)
    {
    }

    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    public static DbContextOptions<DocumentChunksDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<DocumentChunksDbContext>()
            .UseSqlServer(connectionString, sqlOptions => sqlOptions.UseCompatibilityLevel(170))
            .Options;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DocumentChunk>(entity =>
        {
            entity.ToTable("DocumentChunks", "dbo");
            entity.HasKey(chunk => chunk.Id).HasName("PK_DocumentChunks");
            entity.Property(chunk => chunk.Id).UseIdentityColumn();
            entity.Property(chunk => chunk.Text).HasColumnName("Text").IsRequired();
            entity.Property(chunk => chunk.Vector)
                .HasColumnName("Vector")
                .HasColumnType($"vector({VectorDimensions})")
                .IsRequired();
        });
    }
}
