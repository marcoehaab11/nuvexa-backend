namespace Nuvexa.Domain;

public enum PropertyType { Apartment, Villa, Duplex, Penthouse, Townhouse, Chalet, Office, Retail, Commercial, Land, Building, Warehouse, Other }
public enum ListingPurpose { Sale, Rent }
public enum ListingStatus { Available, Reserved, Sold, Rented, ComingSoon, Hidden }
public enum TranslationSource { Manual, Automatic }
public enum TranslationStatus { Current, NeedsReview, Outdated }

public abstract class AuditedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public sealed class Language
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string NativeName { get; set; }
    public bool IsRtl { get; set; }
    public bool Enabled { get; set; } = true;
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}

public sealed class Property : AuditedEntity
{
    public required string ReferenceNumber { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? ProjectId { get; set; }
    public PropertyType PropertyType { get; set; }
    public ListingPurpose ListingPurpose { get; set; }
    public ListingStatus Status { get; set; }
    public decimal Price { get; set; }
    public required string Currency { get; set; }
    public decimal AreaM2 { get; set; }
    public decimal? LandAreaM2 { get; set; }
    public decimal? BuiltUpAreaM2 { get; set; }
    public int? Bedrooms { get; set; }
    public int? Bathrooms { get; set; }
    public int? FloorNumber { get; set; }
    public int? TotalFloors { get; set; }
    public int? ParkingSpaces { get; set; }
    public Guid CountryId { get; set; }
    public Guid CityId { get; set; }
    public Guid? AreaId { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsNew { get; set; }
    public bool IsPublished { get; private set; }
    public int SortOrder { get; set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public ICollection<PropertyTranslation> Translations { get; set; } = [];
    public ICollection<PropertyMedia> Media { get; set; } = [];
    public ICollection<PropertySpecification> Specifications { get; set; } = [];

    public void Publish(string sourceLanguage)
    {
        var source = Translations.SingleOrDefault(x => x.LanguageCode == sourceLanguage);
        if (source is null || string.IsNullOrWhiteSpace(source.Title) || string.IsNullOrWhiteSpace(source.Description))
            throw new InvalidOperationException("A complete source-language translation is required before publishing.");
        if (CountryId == Guid.Empty || CityId == Guid.Empty) throw new InvalidOperationException("A structured location is required before publishing.");
        if (!Media.Any(x => x.IsCover)) throw new InvalidOperationException("A cover image is required before publishing.");
        IsPublished = true; PublishedAt = DateTimeOffset.UtcNow;
    }
}

public sealed class Company : AuditedEntity
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? LegalName { get; set; }
    public string? LogoUrl { get; set; }
    public string? Website { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Property> Properties { get; set; } = [];
}

public sealed class PropertyTranslation : AuditedEntity
{
    public Guid PropertyId { get; set; }
    public required string LanguageCode { get; set; }
    public required string Title { get; set; }
    public required string Slug { get; set; }
    public string? ShortDescription { get; set; }
    public required string Description { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public TranslationSource Source { get; set; }
    public TranslationStatus Status { get; set; } = TranslationStatus.Current;
    public bool ManuallyModified { get; set; }

    public void ApplyAutomatic(string title, string description, bool force = false)
    {
        if (ManuallyModified && !force) return;
        Title = title; Description = description; Source = TranslationSource.Automatic; Status = TranslationStatus.Current;
    }
}

public sealed class PropertyMedia : AuditedEntity
{
    public Guid PropertyId { get; set; }
    public required string FilePath { get; set; }
    public required string MediaType { get; set; }
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
    public bool IsCover { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long FileSize { get; set; }
}

public sealed class PropertySpecification : AuditedEntity
{
    public Guid PropertyId { get; set; }
    public required string Key { get; set; }
    public required string Value { get; set; }
    public int SortOrder { get; set; }
}

public sealed class Project : AuditedEntity
{
    public required string ReferenceNumber { get; set; }
    public string? DeveloperName { get; set; }
    public Guid CountryId { get; set; }
    public Guid CityId { get; set; }
    public Guid? AreaId { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? StartingPrice { get; set; }
    public required string Currency { get; set; }
    public DateOnly? DeliveryDate { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsPublished { get; set; }
    public ICollection<ProjectTranslation> Translations { get; set; } = [];
}

public sealed class ProjectTranslation : AuditedEntity
{
    public Guid ProjectId { get; set; }
    public required string LanguageCode { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? ShortDescription { get; set; }
    public required string Description { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
}

public abstract class Location : AuditedEntity { public ICollection<LocationTranslation> Translations { get; set; } = []; }
public sealed class Country : Location { public ICollection<City> Cities { get; set; } = []; }
public sealed class City : Location { public Guid CountryId { get; set; } public ICollection<Area> Areas { get; set; } = []; }
public sealed class Area : Location { public Guid CityId { get; set; } }
public sealed class LocationTranslation : AuditedEntity { public Guid LocationId { get; set; } public required string LanguageCode { get; set; } public required string Name { get; set; } public required string Slug { get; set; } }
public sealed class Amenity : AuditedEntity { public string? IconIdentifier { get; set; } public ICollection<AmenityTranslation> Translations { get; set; } = []; }
public sealed class AmenityTranslation : AuditedEntity { public Guid AmenityId { get; set; } public required string LanguageCode { get; set; } public required string Name { get; set; } }
public sealed class ContactInquiry : AuditedEntity { public required string Name { get; set; } public required string Phone { get; set; } public string? Email { get; set; } public required string Message { get; set; } public Guid? PropertyId { get; set; } }
