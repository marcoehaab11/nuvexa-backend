using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Nuvexa.Application;
using Nuvexa.Domain;
using Nuvexa.Infrastructure;

namespace Nuvexa.Api.Controllers;

[ApiController, Route("api/public/properties")]
public sealed class PublicPropertiesController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PropertyCardDto>>> List([FromQuery] PropertyQuery request, CancellationToken cancellationToken)
    {
        var query = db.Properties.AsNoTracking().Where(x => x.IsPublished);
        if (request.CityId.HasValue) query = query.Where(x => x.CityId == request.CityId);
        if (request.CompanyId.HasValue) query = query.Where(x => x.CompanyId == request.CompanyId);
        if (!string.IsNullOrWhiteSpace(request.CompanySlug)) query = query.Where(x => x.Company != null && x.Company.Slug == request.CompanySlug);
        if (request.Type.HasValue) query = query.Where(x => x.PropertyType == request.Type);
        if (request.Purpose.HasValue) query = query.Where(x => x.ListingPurpose == request.Purpose);
        if (request.MinPrice.HasValue) query = query.Where(x => x.Price >= request.MinPrice);
        if (request.MaxPrice.HasValue) query = query.Where(x => x.Price <= request.MaxPrice);
        if (!string.IsNullOrWhiteSpace(request.Keyword)) query = query.Where(x => x.Translations.Any(t => t.LanguageCode == request.Locale && EF.Functions.Like(t.Title, $"%{request.Keyword}%")) || (x.Company != null && EF.Functions.Like(x.Company.Name, $"%{request.Keyword}%")));
        var listItems = await query.OrderByDescending(x => x.IsFeatured).ThenByDescending(x => x.CreatedAt).Skip((Math.Max(1, request.Page) - 1) * Math.Clamp(request.PageSize, 1, 48)).Take(Math.Clamp(request.PageSize, 1, 48))
            .Include(x => x.Translations).Include(x => x.Media).Include(x => x.Company).Include(x => x.Specifications)
            .ToListAsync(cancellationToken);

        var result = listItems.Select(x => {
            var isInst = x.Specifications.Any(s => s.Key == "IsInstallmentAvailable" && s.Value == "true");
            decimal? dp = decimal.TryParse(x.Specifications.FirstOrDefault(s => s.Key == "DownPayment")?.Value, out var vDp) ? vDp : null;
            int? iy = int.TryParse(x.Specifications.FirstOrDefault(s => s.Key == "InstallmentYears")?.Value, out var vIy) ? vIy : null;
            decimal? mi = decimal.TryParse(x.Specifications.FirstOrDefault(s => s.Key == "MonthlyInstallment")?.Value, out var vMi) ? vMi : null;

            var tr = x.Translations.FirstOrDefault(t => t.LanguageCode == request.Locale) 
                  ?? x.Translations.FirstOrDefault() 
                  ?? new PropertyTranslation { LanguageCode = "ar", Title = x.ReferenceNumber, Slug = x.Id.ToString(), Description = x.ReferenceNumber };

            var itemTitle = !string.IsNullOrWhiteSpace(tr.Title) ? tr.Title : x.ReferenceNumber;
            var itemSlug = !string.IsNullOrWhiteSpace(tr.Slug) ? tr.Slug : x.Id.ToString();

            return new PropertyCardDto(x.Id, x.ReferenceNumber, itemTitle, itemSlug, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault() ?? "/placeholder-property.svg", x.IsFeatured, x.Status, x.Company == null ? null : new CompanySummaryDto(x.Company.Id, x.Company.Name, x.Company.Slug, x.Company.LogoUrl), isInst || dp.HasValue || iy.HasValue || mi.HasValue, dp, iy, mi);
        }).ToList();
        return Ok(result);
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<PropertyDetailDto>> Detail(string slug, [FromQuery] string locale = "ar", CancellationToken cancellationToken = default)
    {
        var rawSlug = slug.Trim();
        var decodedSlug = Uri.UnescapeDataString(rawSlug).Trim();
        var isGuid = Guid.TryParse(decodedSlug, out var targetId) || Guid.TryParse(rawSlug, out targetId);

        var property = await db.Properties.AsNoTracking()
            .Include(x => x.Translations)
            .Include(x => x.Media)
            .Include(x => x.Company)
            .Include(x => x.Specifications)
            .FirstOrDefaultAsync(x => x.IsPublished && (
                (isGuid && x.Id == targetId) ||
                x.ReferenceNumber == decodedSlug ||
                x.ReferenceNumber == rawSlug ||
                x.Translations.Any(t => t.Slug.ToLower() == decodedSlug.ToLower() || t.Slug.ToLower() == rawSlug.ToLower())
            ), cancellationToken);

        if (property is null) return NotFound();

        var translation = property.Translations.FirstOrDefault(x => x.LanguageCode == locale)
            ?? property.Translations.FirstOrDefault(x => x.LanguageCode == "en")
            ?? property.Translations.FirstOrDefault()
            ?? new PropertyTranslation { LanguageCode = "ar", Title = property.ReferenceNumber, Slug = property.Id.ToString(), Description = property.ReferenceNumber };

        var isInst = property.Specifications.Any(s => s.Key == "IsInstallmentAvailable" && s.Value == "true");
        decimal? dp = decimal.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "DownPayment")?.Value, out var vDp) ? vDp : null;
        int? iy = int.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "InstallmentYears")?.Value, out var vIy) ? vIy : null;
        decimal? mi = decimal.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "MonthlyInstallment")?.Value, out var vMi) ? vMi : null;

        return Ok(new PropertyDetailDto(property.Id, property.ReferenceNumber, translation.Title, translation.Slug, translation.Description,
            translation.ShortDescription ?? property.Address ?? "", property.Price, property.Currency, property.AreaM2, property.Bedrooms,
            property.Bathrooms, property.PropertyType, property.Status, property.Latitude, property.Longitude,
            property.Media.OrderBy(x => x.SortOrder).Select(x => x.FilePath).ToList(), property.Company is null ? null : new CompanySummaryDto(property.Company.Id, property.Company.Name, property.Company.Slug, property.Company.LogoUrl),
            isInst || dp.HasValue || iy.HasValue || mi.HasValue, dp, iy, mi));
    }
}

[ApiController, Route("api/public/projects")]
public sealed class PublicProjectsController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProjectCardDto>>> List([FromQuery] string locale = "ar", CancellationToken cancellationToken = default)
    {
        var projects = await db.Projects.AsNoTracking().Where(x => x.IsPublished).Include(x => x.Translations).ToListAsync(cancellationToken);
        var result = await Task.WhenAll(projects.OrderByDescending(x => x.IsFeatured).Select(async project =>
        {
            var translation = project.Translations.FirstOrDefault(x => x.LanguageCode == locale) ?? project.Translations.First(x => x.LanguageCode == "en");
            var cover = await db.Properties.AsNoTracking().Where(x => x.ProjectId == project.Id && x.IsPublished).SelectMany(x => x.Media).Where(x => x.IsCover).Select(x => x.FilePath).FirstOrDefaultAsync(cancellationToken);
            return new ProjectCardDto(project.Id, project.ReferenceNumber, translation.Name, translation.Slug, project.Address ?? "", project.StartingPrice, project.Currency, cover, project.IsFeatured);
        }));
        return Ok(result);
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<ProjectDetailDto>> Detail(string slug, [FromQuery] string locale = "ar", CancellationToken cancellationToken = default)
    {
        var project = await db.Projects.AsNoTracking().Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.IsPublished && x.Translations.Any(t => t.Slug == slug), cancellationToken);
        if (project is null) return NotFound();
        var translation = project.Translations.FirstOrDefault(x => x.LanguageCode == locale) ?? project.Translations.First(x => x.LanguageCode == "en");
        var properties = await db.Properties.AsNoTracking().Where(x => x.ProjectId == project.Id && x.IsPublished)
            .Select(x => new PropertyCardDto(x.Id, x.ReferenceNumber, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Title).FirstOrDefault()!, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Slug).FirstOrDefault()!, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault(), x.IsFeatured, x.Status, x.Company == null ? null : new CompanySummaryDto(x.Company.Id, x.Company.Name, x.Company.Slug, x.Company.LogoUrl))).ToListAsync(cancellationToken);
        return Ok(new ProjectDetailDto(project.Id, project.ReferenceNumber, translation.Name, translation.Slug, translation.Description, project.Address ?? "", project.StartingPrice, project.Currency, project.DeliveryDate, project.Latitude, project.Longitude, properties));
    }
}

[ApiController, Route("api/public/contact")]
public sealed class ContactController(NuvexaDbContext db) : ControllerBase
{
    public sealed record InquiryRequest(string Name, string Phone, string? Email, string Message, Guid? PropertyId);
    [HttpPost, EnableRateLimiting("public-write")]
    public async Task<IActionResult> Create(InquiryRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Message)) return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["contact"] = ["Name, phone and message are required."] }));
        db.ContactInquiries.Add(new ContactInquiry { Name = request.Name.Trim(), Phone = request.Phone.Trim(), Email = request.Email?.Trim(), Message = request.Message.Trim(), PropertyId = request.PropertyId });
        await db.SaveChangesAsync(cancellationToken); return Accepted();
    }
}

[ApiController, Route("api/admin/properties"), Authorize(Roles = "SuperAdmin,Admin,Editor")]
public sealed class AdminPropertiesController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PropertyCardDto>>> List([FromQuery] string locale = "en", [FromQuery] string? search = null, CancellationToken cancellationToken = default)
    {
        var query = db.Properties.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => EF.Functions.Like(x.ReferenceNumber, $"%{search}%") || x.Translations.Any(t => EF.Functions.Like(t.Title, $"%{search}%")) || (x.Company != null && EF.Functions.Like(x.Company.Name, $"%{search}%")));
        return Ok(await query.OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new PropertyCardDto(x.Id, x.ReferenceNumber, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Title).FirstOrDefault()!, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Slug).FirstOrDefault()!, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault(), x.IsFeatured, x.Status, x.Company == null ? null : new CompanySummaryDto(x.Company.Id, x.Company.Name, x.Company.Slug, x.Company.LogoUrl))).ToListAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreatePropertyCommand request, CancellationToken cancellationToken)
    {
        var validator = new CreatePropertyValidator(); var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));

        Guid? companyId = (request.CompanyId.HasValue && request.CompanyId.Value != Guid.Empty) ? request.CompanyId : null;
        if (companyId.HasValue && !await db.Companies.AnyAsync(x => x.Id == companyId && x.IsActive, cancellationToken))
            return BadRequest(new { message = "الشركة المحددة غير موجودة أو غير مفعلة." });

        var targetCountryId = (request.CountryId.HasValue && request.CountryId.Value != Guid.Empty) ? request.CountryId.Value : await db.Countries.Select(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (targetCountryId == Guid.Empty)
        {
            var defaultCountry = new Country();
            defaultCountry.Translations.Add(new LocationTranslation { LocationId = defaultCountry.Id, LanguageCode = "en", Name = "Egypt", Slug = "egypt" });
            defaultCountry.Translations.Add(new LocationTranslation { LocationId = defaultCountry.Id, LanguageCode = "ar", Name = "مصر", Slug = "egypt-ar" });
            db.Countries.Add(defaultCountry);
            targetCountryId = defaultCountry.Id;
        }

        var targetCityId = (request.CityId.HasValue && request.CityId.Value != Guid.Empty) ? request.CityId.Value : await db.Cities.Where(x => x.CountryId == targetCountryId).Select(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (targetCityId == Guid.Empty)
        {
            var defaultCity = new City { CountryId = targetCountryId };
            defaultCity.Translations.Add(new LocationTranslation { LocationId = defaultCity.Id, LanguageCode = "en", Name = "Cairo", Slug = "cairo" });
            defaultCity.Translations.Add(new LocationTranslation { LocationId = defaultCity.Id, LanguageCode = "ar", Name = "القاهرة", Slug = "cairo-ar" });
            db.Cities.Add(defaultCity);
            targetCityId = defaultCity.Id;
        }

        var refNum = !string.IsNullOrWhiteSpace(request.ReferenceNumber) ? request.ReferenceNumber : $"REF-{Random.Shared.Next(1000, 9999)}";
        var titleAr = !string.IsNullOrWhiteSpace(request.Title) ? request.Title.Trim() : "عقار جديد";
        var titleEn = !string.IsNullOrWhiteSpace(request.TitleEn) ? request.TitleEn.Trim() : titleAr;
        var slugAr = !string.IsNullOrWhiteSpace(request.Slug) ? request.Slug.Trim().ToLowerInvariant() : $"{titleAr.ToLowerInvariant().Replace(" ", "-")}-{Random.Shared.Next(100, 999)}";
        var slugEn = !string.IsNullOrWhiteSpace(request.TitleEn) ? titleEn.ToLowerInvariant().Replace(" ", "-") : slugAr;
        var descAr = !string.IsNullOrWhiteSpace(request.Description) ? request.Description : titleAr;
        var descEn = !string.IsNullOrWhiteSpace(request.DescriptionEn) ? request.DescriptionEn : descAr;
        var lang = !string.IsNullOrWhiteSpace(request.SourceLanguage) ? request.SourceLanguage : "en";
        var pType = request.PropertyType ?? PropertyType.Apartment;
        var lPurpose = request.ListingPurpose ?? ListingPurpose.Sale;

        var property = new Property {
            ReferenceNumber = refNum,
            CompanyId = companyId,
            PropertyType = pType,
            ListingPurpose = lPurpose,
            Status = ListingStatus.Available,
            Price = request.Price ?? 0,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "EGP" : request.Currency.ToUpperInvariant(),
            AreaM2 = (request.AreaM2.HasValue && request.AreaM2.Value > 0) ? request.AreaM2.Value : 0,
            Bedrooms = request.Bedrooms,
            Bathrooms = request.Bathrooms,
            CountryId = targetCountryId,
            CityId = targetCityId,
            Address = request.Address
        };
        property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = "ar", Title = titleAr, Slug = slugAr, Description = descAr, Source = TranslationSource.Manual, ManuallyModified = true });
        property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = "en", Title = titleEn, Slug = slugEn, Description = descEn, Source = TranslationSource.Manual, ManuallyModified = true });
        
        var allImages = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.CoverImageUrl)) allImages.Add(request.CoverImageUrl);
        if (request.ImageUrls != null)
        {
            foreach (var img in request.ImageUrls)
            {
                if (!string.IsNullOrWhiteSpace(img) && !allImages.Contains(img)) allImages.Add(img);
            }
        }
        if (allImages.Count == 0)
        {
            allImages.Add("/placeholder-property.svg");
        }

        int sortOrder = 0;
        foreach (var imgUrl in allImages)
        {
            property.Media.Add(new PropertyMedia { PropertyId = property.Id, FilePath = imgUrl, MediaType = "image", AltText = titleAr, IsCover = sortOrder == 0, SortOrder = sortOrder++ });
        }

        if (request.IsInstallmentAvailable || request.DownPayment.HasValue || request.InstallmentYears.HasValue || request.MonthlyInstallment.HasValue)
        {
            property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "IsInstallmentAvailable", Value = "true" });
            if (request.DownPayment.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "DownPayment", Value = request.DownPayment.Value.ToString() });
            if (request.InstallmentYears.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "InstallmentYears", Value = request.InstallmentYears.Value.ToString() });
            if (request.MonthlyInstallment.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "MonthlyInstallment", Value = request.MonthlyInstallment.Value.ToString() });
        }

        property.Publish(lang);
        db.Properties.Add(property); await db.SaveChangesAsync(cancellationToken); return CreatedAtAction(nameof(Create), new { id = property.Id }, property.Id);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PropertyDetailDto>> GetById(Guid id, [FromQuery] string locale = "en", CancellationToken cancellationToken = default)
    {
        var property = await db.Properties.AsNoTracking()
            .Include(x => x.Translations)
            .Include(x => x.Media)
            .Include(x => x.Company)
            .Include(x => x.Specifications)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (property is null) return NotFound();

        var translation = property.Translations.FirstOrDefault(x => x.LanguageCode == locale)
            ?? property.Translations.FirstOrDefault(x => x.LanguageCode == "en")
            ?? property.Translations.FirstOrDefault()
            ?? new PropertyTranslation { LanguageCode = "ar", Title = property.ReferenceNumber, Slug = property.Id.ToString(), Description = property.ReferenceNumber };

        var isInst = property.Specifications.Any(s => s.Key == "IsInstallmentAvailable" && s.Value == "true");
        decimal? dp = decimal.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "DownPayment")?.Value, out var vDp) ? vDp : null;
        int? iy = int.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "InstallmentYears")?.Value, out var vIy) ? vIy : null;
        decimal? mi = decimal.TryParse(property.Specifications.FirstOrDefault(s => s.Key == "MonthlyInstallment")?.Value, out var vMi) ? vMi : null;

        return Ok(new PropertyDetailDto(property.Id, property.ReferenceNumber, translation.Title, translation.Slug, translation.Description,
            translation.ShortDescription ?? property.Address ?? "", property.Price, property.Currency, property.AreaM2, property.Bedrooms,
            property.Bathrooms, property.PropertyType, property.Status, property.Latitude, property.Longitude,
            property.Media.OrderBy(x => x.SortOrder).Select(x => x.FilePath).ToList(), property.Company is null ? null : new CompanySummaryDto(property.Company.Id, property.Company.Name, property.Company.Slug, property.Company.LogoUrl),
            isInst || dp.HasValue || iy.HasValue || mi.HasValue, dp, iy, mi));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, UpdatePropertyCommand request, CancellationToken cancellationToken)
    {
        var property = await db.Properties
            .Include(x => x.Translations)
            .Include(x => x.Media)
            .Include(x => x.Specifications)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (property is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(request.ReferenceNumber)) property.ReferenceNumber = request.ReferenceNumber;
        property.CompanyId = (request.CompanyId.HasValue && request.CompanyId.Value != Guid.Empty) ? request.CompanyId : null;
        if (request.PropertyType.HasValue) property.PropertyType = request.PropertyType.Value;
        if (request.ListingPurpose.HasValue) property.ListingPurpose = request.ListingPurpose.Value;
        if (request.Status.HasValue) property.Status = request.Status.Value;
        if (request.Price.HasValue) property.Price = request.Price.Value;
        if (!string.IsNullOrWhiteSpace(request.Currency)) property.Currency = request.Currency.ToUpperInvariant();
        if (request.AreaM2.HasValue) property.AreaM2 = request.AreaM2.Value;
        property.Bedrooms = request.Bedrooms;
        property.Bathrooms = request.Bathrooms;
        if (request.CountryId.HasValue && request.CountryId.Value != Guid.Empty) property.CountryId = request.CountryId.Value;
        if (request.CityId.HasValue && request.CityId.Value != Guid.Empty) property.CityId = request.CityId.Value;
        property.Address = request.Address;

        var titleAr = !string.IsNullOrWhiteSpace(request.Title) ? request.Title.Trim() : property.ReferenceNumber;
        var titleEn = !string.IsNullOrWhiteSpace(request.TitleEn) ? request.TitleEn.Trim() : titleAr;
        var descAr = request.Description ?? titleAr;
        var descEn = request.DescriptionEn ?? descAr;
        var slugAr = !string.IsNullOrWhiteSpace(request.Slug) ? request.Slug.Trim().ToLowerInvariant() : $"{titleAr.ToLowerInvariant().Replace(" ", "-")}";
        var slugEn = !string.IsNullOrWhiteSpace(request.TitleEn) ? titleEn.ToLowerInvariant().Replace(" ", "-") : slugAr;

        var trAr = property.Translations.FirstOrDefault(x => x.LanguageCode == "ar");
        if (trAr != null)
        {
            trAr.Title = titleAr;
            trAr.Description = descAr;
            trAr.Slug = slugAr;
            trAr.ManuallyModified = true;
        }
        else
        {
            property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = "ar", Title = titleAr, Slug = slugAr, Description = descAr });
        }

        var trEn = property.Translations.FirstOrDefault(x => x.LanguageCode == "en");
        if (trEn != null)
        {
            trEn.Title = titleEn;
            trEn.Description = descEn;
            trEn.Slug = slugEn;
            trEn.ManuallyModified = true;
        }
        else
        {
            property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = "en", Title = titleEn, Slug = slugEn, Description = descEn });
        }

        if (request.ImageUrls != null && request.ImageUrls.Count > 0)
        {
            property.Media.Clear();
            int sort = 0;
            foreach (var img in request.ImageUrls.Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                property.Media.Add(new PropertyMedia { PropertyId = property.Id, FilePath = img, MediaType = "image", AltText = titleAr, IsCover = sort == 0, SortOrder = sort++ });
            }
        }

        property.Specifications.Clear();
        if (request.IsInstallmentAvailable || request.DownPayment.HasValue || request.InstallmentYears.HasValue || request.MonthlyInstallment.HasValue)
        {
            property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "IsInstallmentAvailable", Value = "true" });
            if (request.DownPayment.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "DownPayment", Value = request.DownPayment.Value.ToString() });
            if (request.InstallmentYears.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "InstallmentYears", Value = request.InstallmentYears.Value.ToString() });
            if (request.MonthlyInstallment.HasValue) property.Specifications.Add(new PropertySpecification { PropertyId = property.Id, Key = "MonthlyInstallment", Value = request.MonthlyInstallment.Value.ToString() });
        }

        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var property = await db.Properties.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (property is null) return NotFound();
        db.Properties.Remove(property);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest request, CancellationToken cancellationToken)
    {
        var property = await db.Properties.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (property is null) return NotFound();
        property.Status = request.Status;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

[ApiController, Route("api/public/companies")]
public sealed class PublicCompaniesController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CompanyDto>>> List([FromQuery] string? search = null, CancellationToken cancellationToken = default)
    {
        var query = db.Companies.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => EF.Functions.Like(x.Name, $"%{search}%") || EF.Functions.Like(x.Slug, $"%{search}%"));
        return Ok(await query.OrderBy(x => x.Name).Select(x => new CompanyDto(x.Id, x.Name, x.Slug, x.LegalName, x.LogoUrl, x.Website, x.Email, x.Phone, x.Address, x.Description, x.IsActive, x.Properties.Count)).ToListAsync(cancellationToken));
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<CompanyDto>> Detail(string slug, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking().Where(x => x.IsActive && x.Slug == slug).Select(x => new CompanyDto(x.Id, x.Name, x.Slug, x.LegalName, x.LogoUrl, x.Website, x.Email, x.Phone, x.Address, x.Description, x.IsActive, x.Properties.Count)).FirstOrDefaultAsync(cancellationToken);
        return company is null ? NotFound() : Ok(company);
    }
}

[ApiController, Route("api/admin/companies"), Authorize(Roles = "SuperAdmin,Admin,Editor")]
public sealed class AdminCompaniesController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CompanyDto>>> List([FromQuery] string? search = null, CancellationToken cancellationToken = default)
    {
        var query = db.Companies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => EF.Functions.Like(x.Name, $"%{search}%") || EF.Functions.Like(x.Slug, $"%{search}%") || (x.LegalName != null && EF.Functions.Like(x.LegalName, $"%{search}%")));
        return Ok(await query.OrderBy(x => x.Name).Select(x => new CompanyDto(x.Id, x.Name, x.Slug, x.LegalName, x.LogoUrl, x.Website, x.Email, x.Phone, x.Address, x.Description, x.IsActive, x.Properties.Count)).ToListAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<Guid>> Create(UpsertCompanyCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Slug)) return BadRequest(new { message = "Name and slug are required." });
        if (await db.Companies.AnyAsync(x => x.Slug == request.Slug, cancellationToken)) return Conflict(new { message = "Company slug already exists." });
        var company = new Company { Name = request.Name.Trim(), Slug = request.Slug.Trim().ToLowerInvariant(), LegalName = request.LegalName?.Trim(), LogoUrl = request.LogoUrl?.Trim(), Website = request.Website?.Trim(), Email = request.Email?.Trim(), Phone = request.Phone?.Trim(), Address = request.Address?.Trim(), Description = request.Description?.Trim(), IsActive = request.IsActive };
        db.Companies.Add(company); await db.SaveChangesAsync(cancellationToken); return Created($"/api/admin/companies/{company.Id}", company.Id);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpsertCompanyCommand request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken); if (company is null) return NotFound();
        if (await db.Companies.AnyAsync(x => x.Id != id && x.Slug == request.Slug, cancellationToken)) return Conflict(new { message = "Company slug already exists." });
        company.Name = request.Name.Trim(); company.Slug = request.Slug.Trim().ToLowerInvariant(); company.LegalName = request.LegalName?.Trim(); company.LogoUrl = request.LogoUrl?.Trim(); company.Website = request.Website?.Trim(); company.Email = request.Email?.Trim(); company.Phone = request.Phone?.Trim(); company.Address = request.Address?.Trim(); company.Description = request.Description?.Trim(); company.IsActive = request.IsActive; company.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken); return NoContent();
    }
}

[ApiController, Route("api/admin/lookups"), Authorize(Roles = "SuperAdmin,Admin,Editor")]
public sealed class AdminLookupsController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminLookupsDto>> Get([FromQuery] string locale = "en", CancellationToken cancellationToken = default)
    {
        var countries = await db.Countries.AsNoTracking().Select(x => new LocationOptionDto(x.Id, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Name).FirstOrDefault() ?? x.Translations.Select(t => t.Name).FirstOrDefault() ?? "Egypt")).ToListAsync(cancellationToken);
        if (countries.Count == 0)
        {
            var defaultCountry = await db.Countries.FirstOrDefaultAsync(cancellationToken);
            if (defaultCountry == null)
            {
                defaultCountry = new Country();
                defaultCountry.Translations.Add(new LocationTranslation { LocationId = defaultCountry.Id, LanguageCode = "en", Name = "Egypt", Slug = "egypt" });
                defaultCountry.Translations.Add(new LocationTranslation { LocationId = defaultCountry.Id, LanguageCode = "ar", Name = "مصر", Slug = "egypt-ar" });
                db.Countries.Add(defaultCountry);
                await db.SaveChangesAsync(cancellationToken);
            }
            countries.Add(new LocationOptionDto(defaultCountry.Id, "Egypt / مصر"));
        }

        var countryId = countries[0].Id;
        var existingCities = await db.Cities.AsNoTracking().Include(x => x.Translations).ToListAsync(cancellationToken);
        
        var citySeeds = new[]
        {
            ("Hurghada", "الغردقة", "hurghada"),
            ("Sahl Hasheesh", "سهل حشيش", "sahl-hasheesh"),
            ("El Gouna", "الجونة", "el-gouna"),
            ("Soma Bay", "سوما باي", "soma-bay"),
            ("Makadi Bay", "مكادي باي", "makadi-bay"),
            ("Ain Sokhna", "العين السخنة", "ain-sokhna"),
            ("North Coast", "الساحل الشمالي", "north-coast"),
            ("Cairo", "القاهرة", "cairo"),
            ("New Cairo", "التجمع الخامس وقاهرة جديدة", "new-cairo"),
            ("Sheikh Zayed", "الشيخ زايد", "sheikh-zayed"),
            ("Sharm El Sheikh", "شرم الشيخ", "sharm-el-sheikh"),
            ("Alexandria", "الإسكندرية", "alexandria")
        };

        bool addedNewCity = false;
        foreach (var (nameEn, nameAr, slug) in citySeeds)
        {
            if (!existingCities.Any(c => c.Translations.Any(t => t.Slug == slug || t.Name == nameEn || t.Name == nameAr)))
            {
                var newCity = new City { CountryId = countryId };
                newCity.Translations.Add(new LocationTranslation { LocationId = newCity.Id, LanguageCode = "en", Name = nameEn, Slug = slug });
                newCity.Translations.Add(new LocationTranslation { LocationId = newCity.Id, LanguageCode = "ar", Name = nameAr, Slug = $"{slug}-ar" });
                db.Cities.Add(newCity);
                addedNewCity = true;
            }
        }
        if (addedNewCity)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var cities = await db.Cities.AsNoTracking().Select(x => new LocationOptionDto(x.Id, (x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Name).FirstOrDefault() ?? x.Translations.Select(t => t.Name).FirstOrDefault() ?? "Hurghada") + " / " + (x.Translations.Where(t => t.LanguageCode == "ar").Select(t => t.Name).FirstOrDefault() ?? ""), x.CountryId)).ToListAsync(cancellationToken);

        var companies = await db.Companies.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new CompanySummaryDto(x.Id, x.Name, x.Slug, x.LogoUrl)).ToListAsync(cancellationToken);
        return Ok(new AdminLookupsDto(countries, cities, companies));
    }
}

public sealed record ContactInquiryDto(Guid Id, string Name, string Phone, string? Email, string Message, Guid? PropertyId, string? PropertyTitle, string? ReferenceNumber, DateTimeOffset CreatedAt);

[ApiController, Route("api/admin/inquiries"), Authorize(Roles = "SuperAdmin,Admin,Editor")]
public sealed class AdminInquiriesController(NuvexaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ContactInquiryDto>>> List(CancellationToken cancellationToken = default)
    {
        var inquiries = await db.ContactInquiries.AsNoTracking()
            .Include(x => x.Property).ThenInclude(p => p!.Translations)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new ContactInquiryDto(
                x.Id,
                x.Name,
                x.Phone,
                x.Email,
                x.Message,
                x.PropertyId,
                x.Property != null ? (x.Property.Translations.Where(t => t.LanguageCode == "ar").Select(t => t.Title).FirstOrDefault() ?? x.Property.ReferenceNumber) : null,
                x.Property != null ? x.Property.ReferenceNumber : null,
                x.CreatedAt
            )).ToListAsync(cancellationToken);

        return Ok(inquiries);
    }
}
