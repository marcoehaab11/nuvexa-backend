using FluentValidation;
using Nuvexa.Domain;

namespace Nuvexa.Application;

public interface ITranslationProvider { Task<TranslationResult> TranslateAsync(string sourceLanguage, string targetLanguage, string title, string description, CancellationToken cancellationToken); }
public sealed record TranslationResult(string Title, string Description);
public interface IFileStorageService { Task<StoredFile> SaveAsync(Stream stream, string contentType, string extension, CancellationToken cancellationToken); Task DeleteAsync(string path, CancellationToken cancellationToken); }
public sealed record StoredFile(string Path, long Size, string ContentType);
public interface IMapConfiguration { string StyleUrl { get; } }

public sealed record CreatePropertyCommand(string ReferenceNumber, Guid? CompanyId, PropertyType PropertyType, ListingPurpose ListingPurpose, decimal Price, string Currency, decimal AreaM2, int? Bedrooms, int? Bathrooms, Guid CountryId, Guid CityId, string? Address, string? CoverImageUrl, IReadOnlyList<string>? ImageUrls, string SourceLanguage, string Title, string Slug, string Description);
public sealed class CreatePropertyValidator : AbstractValidator<CreatePropertyCommand>
{
    public CreatePropertyValidator()
    {
        RuleFor(x => x.ReferenceNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty();
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AreaM2).GreaterThan(0);
        RuleFor(x => x.Currency).Length(3);
        RuleFor(x => x.SourceLanguage).NotEmpty().MaximumLength(10);
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.CoverImageUrl) || (x.ImageUrls != null && x.ImageUrls.Count > 0)).WithMessage("At least one image or cover image URL is required.");
    }
}

public sealed record CompanyDto(Guid Id, string Name, string Slug, string? LegalName, string? LogoUrl, string? Website, string? Email, string? Phone, string? Address, string? Description, bool IsActive, int PropertyCount);
public sealed record CompanySummaryDto(Guid Id, string Name, string Slug, string? LogoUrl);
public sealed record UpsertCompanyCommand(string Name, string Slug, string? LegalName, string? LogoUrl, string? Website, string? Email, string? Phone, string? Address, string? Description, bool IsActive = true);
public sealed record LocationOptionDto(Guid Id, string Name, Guid? ParentId = null);
public sealed record AdminLookupsDto(IReadOnlyList<LocationOptionDto> Countries, IReadOnlyList<LocationOptionDto> Cities, IReadOnlyList<CompanySummaryDto> Companies);
public sealed record PropertyCardDto(Guid Id, string ReferenceNumber, string Title, string Slug, string Location, decimal Price, string Currency, decimal AreaM2, int? Bedrooms, int? Bathrooms, string? CoverImage, bool IsFeatured, ListingStatus Status, CompanySummaryDto? Company);
public sealed record PropertyDetailDto(Guid Id, string ReferenceNumber, string Title, string Slug, string Description, string Location, decimal Price, string Currency, decimal AreaM2, int? Bedrooms, int? Bathrooms, PropertyType PropertyType, ListingStatus Status, decimal? Latitude, decimal? Longitude, IReadOnlyList<string> Images, CompanySummaryDto? Company);
public sealed record ProjectCardDto(Guid Id, string ReferenceNumber, string Name, string Slug, string Location, decimal? StartingPrice, string Currency, string? CoverImage, bool IsFeatured);
public sealed record ProjectDetailDto(Guid Id, string ReferenceNumber, string Name, string Slug, string Description, string Location, decimal? StartingPrice, string Currency, DateOnly? DeliveryDate, decimal? Latitude, decimal? Longitude, IReadOnlyList<PropertyCardDto> Properties);
public sealed record PropertyQuery(string Locale = "ar", string? Keyword = null, Guid? CityId = null, Guid? CompanyId = null, string? CompanySlug = null, PropertyType? Type = null, ListingPurpose? Purpose = null, decimal? MinPrice = null, decimal? MaxPrice = null, int Page = 1, int PageSize = 12);
