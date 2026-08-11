using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Nuvexa.Application;
using Nuvexa.Domain;

namespace Nuvexa.Infrastructure;

public sealed class NuvexaDbContext(DbContextOptions<NuvexaDbContext> options) : IdentityDbContext<IdentityUser, IdentityRole, string>(options)
{
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<PropertyTranslation> PropertyTranslations => Set<PropertyTranslation>();
    public DbSet<PropertyMedia> PropertyMedia => Set<PropertyMedia>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectTranslation> ProjectTranslations => Set<ProjectTranslation>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<ContactInquiry> ContactInquiries => Set<ContactInquiry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Language>().HasKey(x => x.Code);
        builder.Entity<Property>().HasIndex(x => new { x.IsPublished, x.IsFeatured, x.Status, x.CityId });
        builder.Entity<Property>().HasIndex(x => new { x.PropertyType, x.ListingPurpose, x.Price, x.AreaM2 });
        builder.Entity<Property>().HasIndex(x => x.ReferenceNumber).IsUnique();
        builder.Entity<Company>().HasIndex(x => x.Slug).IsUnique();
        builder.Entity<Company>().HasIndex(x => new { x.IsActive, x.Name });
        builder.Entity<Company>().HasQueryFilter(x => x.DeletedAt == null);
        builder.Entity<Property>().HasOne(x => x.Company).WithMany(x => x.Properties).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Property>().HasQueryFilter(x => x.DeletedAt == null);
        builder.Entity<Project>().HasQueryFilter(x => x.DeletedAt == null);
        builder.Entity<PropertyTranslation>().HasIndex(x => new { x.LanguageCode, x.Slug }).IsUnique();
        builder.Entity<ProjectTranslation>().HasIndex(x => new { x.LanguageCode, x.Slug }).IsUnique();
        builder.Entity<LocationTranslation>().HasIndex(x => new { x.LanguageCode, x.Slug });
        builder.Entity<Property>().Property(x => x.Price).HasPrecision(18, 2);
        builder.Entity<Property>().Property(x => x.AreaM2).HasPrecision(12, 2);
        builder.Entity<Property>().Property(x => x.LandAreaM2).HasPrecision(12, 2);
        builder.Entity<Property>().Property(x => x.BuiltUpAreaM2).HasPrecision(12, 2);
        builder.Entity<Property>().Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Entity<Property>().Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Entity<Project>().Property(x => x.StartingPrice).HasPrecision(18, 2);
        builder.Entity<Project>().Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Entity<Project>().Property(x => x.Longitude).HasPrecision(9, 6);
    }
}

public sealed class MockTranslationProvider : ITranslationProvider
{
    public Task<TranslationResult> TranslateAsync(string sourceLanguage, string targetLanguage, string title, string description, CancellationToken cancellationToken) =>
        Task.FromResult(new TranslationResult($"[{targetLanguage}] {title}", $"[{targetLanguage}] {description}"));
}

public sealed class LocalFileStorageService : IFileStorageService
{
    private static readonly HashSet<string> Allowed = [".jpg", ".jpeg", ".png", ".webp", ".avif", ".pdf"];
    private readonly string _root;
    public LocalFileStorageService(string root) => _root = Path.GetFullPath(root);
    public async Task<StoredFile> SaveAsync(Stream stream, string contentType, string extension, CancellationToken cancellationToken)
    {
        extension = extension.ToLowerInvariant();
        if (!Allowed.Contains(extension)) throw new InvalidOperationException("Unsupported file extension.");
        Directory.CreateDirectory(_root);
        var name = $"{Guid.NewGuid():N}{extension}";
        var path = Path.GetFullPath(Path.Combine(_root, name));
        if (!path.StartsWith(_root, StringComparison.Ordinal)) throw new InvalidOperationException("Invalid media path.");
        await using var file = File.Create(path); await stream.CopyToAsync(file, cancellationToken);
        return new StoredFile($"/media/{name}", file.Length, contentType);
    }
    public Task DeleteAsync(string path, CancellationToken cancellationToken) { var safe = Path.GetFullPath(Path.Combine(_root, Path.GetFileName(path))); if (safe.StartsWith(_root, StringComparison.Ordinal) && File.Exists(safe)) File.Delete(safe); return Task.CompletedTask; }
}
