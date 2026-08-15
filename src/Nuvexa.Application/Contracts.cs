using FluentValidation;
using Nuvexa.Domain;

namespace Nuvexa.Application;

public interface ITranslationProvider { Task<TranslationResult> TranslateAsync(string sourceLanguage, string targetLanguage, string title, string description, CancellationToken cancellationToken); }
public sealed record TranslationResult(string Title, string Description);
public interface IFileStorageService { Task<StoredFile> SaveAsync(Stream stream, string contentType, string extension, CancellationToken cancellationToken); Task DeleteAsync(string path, CancellationToken cancellationToken); }
public sealed record StoredFile(string Path, long Size, string ContentType);
public interface IMapConfiguration { string StyleUrl { get; } }

public sealed record CreatePropertyCommand(string? ReferenceNumber, Guid? CompanyId, PropertyType? PropertyType, ListingPurpose? ListingPurpose, decimal? Price = null, string? Currency = null, decimal? AreaM2 = null, int? Bedrooms = null, int? Bathrooms = null, Guid? CountryId = null, Guid? CityId = null, string? Address = null, string? CoverImageUrl = null, IReadOnlyList<string>? ImageUrls = null, string? SourceLanguage = null, string Title = "", string? TitleEn = null, string? Slug = null, string? Description = null, string? DescriptionEn = null, bool IsInstallmentAvailable = false, decimal? DownPayment = null, int? InstallmentYears = null, decimal? MonthlyInstallment = null);
public sealed record UpdatePropertyCommand(string Title, string? TitleEn = null, string? Slug = null, string? ReferenceNumber = null, Guid? CompanyId = null, PropertyType? PropertyType = null, ListingPurpose? ListingPurpose = null, ListingStatus? Status = null, decimal? Price = null, string? Currency = null, decimal? AreaM2 = null, int? Bedrooms = null, int? Bathrooms = null, Guid? CountryId = null, Guid? CityId = null, string? Address = null, string? CoverImageUrl = null, IReadOnlyList<string>? ImageUrls = null, string? Description = null, string? DescriptionEn = null, bool IsInstallmentAvailable = false, decimal? DownPayment = null, int? InstallmentYears = null, decimal? MonthlyInstallment = null);
public sealed record UpdateStatusRequest(ListingStatus Status);

public sealed class CreatePropertyValidator : AbstractValidator<CreatePropertyCommand>
{
    public CreatePropertyValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Property title is required.").MaximumLength(200);
    }
}

public sealed record CompanyDto(Guid Id, string Name, string Slug, string? LegalName, string? LogoUrl, string? Website, string? Email, string? Phone, string? Address, string? Description, bool IsActive, int PropertyCount);
public sealed record CompanySummaryDto(Guid Id, string Name, string Slug, string? LogoUrl);
public sealed record UpsertCompanyCommand(string Name, string Slug, string? LegalName, string? LogoUrl, string? Website, string? Email, string? Phone, string? Address, string? Description, bool IsActive = true);
public sealed record LocationOptionDto(Guid Id, string Name, Guid? ParentId = null);
public sealed record AdminLookupsDto(IReadOnlyList<LocationOptionDto> Countries, IReadOnlyList<LocationOptionDto> Cities, IReadOnlyList<CompanySummaryDto> Companies);
public sealed record PropertyCardDto(Guid Id, string ReferenceNumber, string Title, string Slug, string Location, decimal Price, string Currency, decimal AreaM2, int? Bedrooms, int? Bathrooms, string? CoverImage, bool IsFeatured, ListingStatus Status, CompanySummaryDto? Company, bool IsInstallmentAvailable = false, decimal? DownPayment = null, int? InstallmentYears = null, decimal? MonthlyInstallment = null);
public sealed record PropertyDetailDto(Guid Id, string ReferenceNumber, string Title, string Slug, string Description, string Location, decimal Price, string Currency, decimal AreaM2, int? Bedrooms, int? Bathrooms, PropertyType PropertyType, ListingStatus Status, decimal? Latitude, decimal? Longitude, IReadOnlyList<string> Images, CompanySummaryDto? Company, bool IsInstallmentAvailable = false, decimal? DownPayment = null, int? InstallmentYears = null, decimal? MonthlyInstallment = null);
public sealed record ProjectCardDto(Guid Id, string ReferenceNumber, string Name, string Slug, string Location, decimal? StartingPrice, string Currency, string? CoverImage, bool IsFeatured);
public sealed record ProjectDetailDto(Guid Id, string ReferenceNumber, string Name, string Slug, string Description, string Location, decimal? StartingPrice, string Currency, DateOnly? DeliveryDate, decimal? Latitude, decimal? Longitude, IReadOnlyList<PropertyCardDto> Properties);
public sealed record PropertyQuery(string Locale = "ar", string? Keyword = null, Guid? CityId = null, Guid? CompanyId = null, string? CompanySlug = null, PropertyType? Type = null, ListingPurpose? Purpose = null, decimal? MinPrice = null, decimal? MaxPrice = null, int Page = 1, int PageSize = 12);
