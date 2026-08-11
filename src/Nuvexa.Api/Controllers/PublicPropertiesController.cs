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
        if (request.Type.HasValue) query = query.Where(x => x.PropertyType == request.Type);
        if (request.Purpose.HasValue) query = query.Where(x => x.ListingPurpose == request.Purpose);
        if (request.MinPrice.HasValue) query = query.Where(x => x.Price >= request.MinPrice);
        if (request.MaxPrice.HasValue) query = query.Where(x => x.Price <= request.MaxPrice);
        if (!string.IsNullOrWhiteSpace(request.Keyword)) query = query.Where(x => x.Translations.Any(t => t.LanguageCode == request.Locale && EF.Functions.Like(t.Title, $"%{request.Keyword}%")));
        var result = await query.OrderByDescending(x => x.IsFeatured).ThenByDescending(x => x.CreatedAt).Skip((Math.Max(1, request.Page) - 1) * Math.Clamp(request.PageSize, 1, 48)).Take(Math.Clamp(request.PageSize, 1, 48))
            .Select(x => new PropertyCardDto(x.Id, x.ReferenceNumber, x.Translations.Where(t => t.LanguageCode == request.Locale).Select(t => t.Title).FirstOrDefault()!, x.Translations.Where(t => t.LanguageCode == request.Locale).Select(t => t.Slug).FirstOrDefault()!, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault(), x.IsFeatured, x.Status)).ToListAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<PropertyDetailDto>> Detail(string slug, [FromQuery] string locale = "ar", CancellationToken cancellationToken = default)
    {
        var property = await db.Properties.AsNoTracking().Include(x => x.Translations).Include(x => x.Media)
            .FirstOrDefaultAsync(x => x.IsPublished && x.Translations.Any(t => t.Slug == slug), cancellationToken);
        if (property is null) return NotFound();
        var translation = property.Translations.FirstOrDefault(x => x.LanguageCode == locale)
            ?? property.Translations.First(x => x.LanguageCode == "en");
        return Ok(new PropertyDetailDto(property.Id, property.ReferenceNumber, translation.Title, translation.Slug, translation.Description,
            translation.ShortDescription ?? property.Address ?? "", property.Price, property.Currency, property.AreaM2, property.Bedrooms,
            property.Bathrooms, property.PropertyType, property.Status, property.Latitude, property.Longitude,
            property.Media.OrderBy(x => x.SortOrder).Select(x => x.FilePath).ToList()));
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
            .Select(x => new PropertyCardDto(x.Id, x.ReferenceNumber, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Title).FirstOrDefault()!, x.Translations.Where(t => t.LanguageCode == locale).Select(t => t.Slug).FirstOrDefault()!, x.Address ?? "", x.Price, x.Currency, x.AreaM2, x.Bedrooms, x.Bathrooms, x.Media.Where(m => m.IsCover).Select(m => m.FilePath).FirstOrDefault(), x.IsFeatured, x.Status)).ToListAsync(cancellationToken);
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
    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreatePropertyCommand request, CancellationToken cancellationToken)
    {
        var validator = new CreatePropertyValidator(); var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var property = new Property { ReferenceNumber = request.ReferenceNumber, PropertyType = request.PropertyType, ListingPurpose = request.ListingPurpose, Status = ListingStatus.Available, Price = request.Price, Currency = request.Currency.ToUpperInvariant(), AreaM2 = request.AreaM2, CountryId = request.CountryId, CityId = request.CityId };
        property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = request.SourceLanguage, Title = request.Title, Slug = request.Slug, Description = request.Description, Source = TranslationSource.Manual, ManuallyModified = true });
        db.Properties.Add(property); await db.SaveChangesAsync(cancellationToken); return CreatedAtAction(nameof(Create), new { id = property.Id }, property.Id);
    }
}
