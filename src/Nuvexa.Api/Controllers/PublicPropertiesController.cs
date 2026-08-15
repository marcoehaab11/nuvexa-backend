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
        var result = await query.OrderByDescending(x => x.IsFeatured).ThenByDescending(x => x.CreatedAt).Skip((Math.Max(1, request.Page) - 1) * Math.Clamp(request.PageSize, 1, 48)).Take(Math.Clamp(request.PageSize, 1, 48))
            .Select(x => new PropertyCardDto(x.Id, x.ReferenceNumber, x.Translations.Where(t => t.LanguageCode == request.Locale).Select(t => t.Title).FirstOrDefault()!, x.Translations.Where(t => t.LanguageCode == request.Locale).Select(t => t.Slug).FirstOrDefault()!, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault(), x.IsFeatured, x.Status, x.Company == null ? null : new CompanySummaryDto(x.Company.Id, x.Company.Name, x.Company.Slug, x.Company.LogoUrl))).ToListAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<PropertyDetailDto>> Detail(string slug, [FromQuery] string locale = "ar", CancellationToken cancellationToken = default)
    {
        var property = await db.Properties.AsNoTracking().Include(x => x.Translations).Include(x => x.Media).Include(x => x.Company)
            .FirstOrDefaultAsync(x => x.IsPublished && x.Translations.Any(t => t.Slug == slug), cancellationToken);
        if (property is null) return NotFound();
        var translation = property.Translations.FirstOrDefault(x => x.LanguageCode == locale)
            ?? property.Translations.First(x => x.LanguageCode == "en");
        return Ok(new PropertyDetailDto(property.Id, property.ReferenceNumber, translation.Title, translation.Slug, translation.Description,
            translation.ShortDescription ?? property.Address ?? "", property.Price, property.Currency, property.AreaM2, property.Bedrooms,
            property.Bathrooms, property.PropertyType, property.Status, property.Latitude, property.Longitude,
            property.Media.OrderBy(x => x.SortOrder).Select(x => x.FilePath).ToList(), property.Company is null ? null : new CompanySummaryDto(property.Company.Id, property.Company.Name, property.Company.Slug, property.Company.LogoUrl)));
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
        if (request.CompanyId.HasValue && !await db.Companies.AnyAsync(x => x.Id == request.CompanyId && x.IsActive, cancellationToken)) return BadRequest(new { message = "The selected company does not exist or is inactive." });
        var property = new Property { ReferenceNumber = request.ReferenceNumber, CompanyId = request.CompanyId, PropertyType = request.PropertyType, ListingPurpose = request.ListingPurpose, Status = ListingStatus.Available, Price = request.Price, Currency = request.Currency.ToUpperInvariant(), AreaM2 = request.AreaM2, Bedrooms = request.Bedrooms, Bathrooms = request.Bathrooms, CountryId = request.CountryId, CityId = request.CityId, Address = request.Address };
        property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = request.SourceLanguage, Title = request.Title, Slug = request.Slug, Description = request.Description, Source = TranslationSource.Manual, ManuallyModified = true });
        
        var allImages = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.CoverImageUrl)) allImages.Add(request.CoverImageUrl);
        if (request.ImageUrls != null)
        {
            foreach (var img in request.ImageUrls)
            {
                if (!string.IsNullOrWhiteSpace(img) && !allImages.Contains(img)) allImages.Add(img);
            }
        }
        int sortOrder = 0;
        foreach (var imgUrl in allImages)
        {
            property.Media.Add(new PropertyMedia { PropertyId = property.Id, FilePath = imgUrl, MediaType = "image", AltText = request.Title, IsCover = sortOrder == 0, SortOrder = sortOrder++ });
        }
        property.Publish(request.SourceLanguage);
        db.Properties.Add(property); await db.SaveChangesAsync(cancellationToken); return CreatedAtAction(nameof(Create), new { id = property.Id }, property.Id);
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
        var countries = await db.Countries.AsNoTracking().Select(x => new LocationOptionDto(x.Id, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Name).FirstOrDefault() ?? x.Id.ToString())).ToListAsync(cancellationToken);
        var cities = await db.Cities.AsNoTracking().Select(x => new LocationOptionDto(x.Id, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Name).FirstOrDefault() ?? x.Id.ToString(), x.CountryId)).ToListAsync(cancellationToken);
        var companies = await db.Companies.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new CompanySummaryDto(x.Id, x.Name, x.Slug, x.LogoUrl)).ToListAsync(cancellationToken);
        return Ok(new AdminLookupsDto(countries, cities, companies));
    }
}
