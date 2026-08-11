using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nuvexa.Domain;

namespace Nuvexa.Infrastructure;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, bool migrate)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NuvexaDbContext>();
        if (migrate) await db.Database.MigrateAsync();
        if (!await db.Database.CanConnectAsync()) return;

        await SeedRolesAsync(scope.ServiceProvider);
        await SeedLanguagesAsync(db);
        await SeedCatalogAsync(db);
        await SeedAdministratorAsync(scope.ServiceProvider, configuration);
    }

    private static async Task SeedRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "SuperAdmin", "Admin", "Editor", "Translator" })
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
    }

    private static async Task SeedLanguagesAsync(NuvexaDbContext db)
    {
        if (await db.Languages.AnyAsync()) return;
        db.Languages.AddRange(
            new Language { Code = "ar", Name = "Arabic", NativeName = "العربية", IsRtl = true, IsDefault = true, SortOrder = 1 },
            new Language { Code = "en", Name = "English", NativeName = "English", SortOrder = 2 },
            new Language { Code = "fr", Name = "French", NativeName = "Français", SortOrder = 3 },
            new Language { Code = "de", Name = "German", NativeName = "Deutsch", SortOrder = 4 },
            new Language { Code = "es", Name = "Spanish", NativeName = "Español", SortOrder = 5 },
            new Language { Code = "ru", Name = "Russian", NativeName = "Русский", SortOrder = 6 },
            new Language { Code = "zh", Name = "Chinese", NativeName = "中文", SortOrder = 7 });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCatalogAsync(NuvexaDbContext db)
    {
        if (await db.Properties.AnyAsync()) return;

        var egypt = new Country();
        egypt.Translations = [
            new LocationTranslation { LocationId = egypt.Id, LanguageCode = "ar", Name = "مصر", Slug = "egypt" },
            new LocationTranslation { LocationId = egypt.Id, LanguageCode = "en", Name = "Egypt", Slug = "egypt-en" }
        ];
        var cairo = new City { CountryId = egypt.Id };
        cairo.Translations = [
            new LocationTranslation { LocationId = cairo.Id, LanguageCode = "ar", Name = "القاهرة", Slug = "cairo" },
            new LocationTranslation { LocationId = cairo.Id, LanguageCode = "en", Name = "Cairo", Slug = "cairo-en" }
        ];
        var redSea = new City { CountryId = egypt.Id };
        redSea.Translations = [
            new LocationTranslation { LocationId = redSea.Id, LanguageCode = "ar", Name = "البحر الأحمر", Slug = "red-sea" },
            new LocationTranslation { LocationId = redSea.Id, LanguageCode = "en", Name = "Red Sea", Slug = "red-sea-en" }
        ];
        var newCairo = new Area { CityId = cairo.Id };
        newCairo.Translations = [
            new LocationTranslation { LocationId = newCairo.Id, LanguageCode = "ar", Name = "القاهرة الجديدة", Slug = "new-cairo" },
            new LocationTranslation { LocationId = newCairo.Id, LanguageCode = "en", Name = "New Cairo", Slug = "new-cairo-en" }
        ];
        var zamalek = new Area { CityId = cairo.Id };
        zamalek.Translations = [
            new LocationTranslation { LocationId = zamalek.Id, LanguageCode = "ar", Name = "الزمالك", Slug = "zamalek" },
            new LocationTranslation { LocationId = zamalek.Id, LanguageCode = "en", Name = "Zamalek", Slug = "zamalek-en" }
        ];
        db.AddRange(egypt, cairo, redSea, newCairo, zamalek);

        db.Companies.AddRange(
            new Company { Name = "NUVEXA Developments", Slug = "nuvexa-developments", LegalName = "NUVEXA Developments S.A.E.", LogoUrl = "https://placehold.co/400x160/173c34/ffffff?text=NUVEXA", Website = "https://nuvexa.com", Email = "developers@nuvexa.com", Phone = "+20 2 555 0140", Address = "New Cairo, Egypt", Description = "A residential developer focused on considered architecture and connected communities." },
            new Company { Name = "Red Sea Living", Slug = "red-sea-living", LegalName = "Red Sea Living Developments", LogoUrl = "https://placehold.co/400x160/b59256/ffffff?text=RED+SEA+LIVING", Website = "https://example.com", Email = "sales@example.com", Phone = "+20 65 555 0100", Address = "Red Sea, Egypt", Description = "A destination developer creating waterfront homes on Egypt's Red Sea coast." });

        foreach (var (icon, en, ar) in new[]
        {
            ("pool", "Swimming Pool", "حمام سباحة"), ("shield", "24/7 Security", "أمن على مدار الساعة"),
            ("parking", "Covered Parking", "موقف سيارات مغطى"), ("smart-home", "Smart Home", "منزل ذكي")
        })
        {
            var amenity = new Amenity { IconIdentifier = icon };
            amenity.Translations = [
                new AmenityTranslation { AmenityId = amenity.Id, LanguageCode = "en", Name = en },
                new AmenityTranslation { AmenityId = amenity.Id, LanguageCode = "ar", Name = ar }
            ];
            db.Amenities.Add(amenity);
        }

        var ridge = NewProject("NX-P-001", "The Ridge", "ذا ريدج", "New Cairo", egypt.Id, cairo.Id, newCairo.Id, 12_400_000m, 30.0131m, 31.4913m);
        var sola = NewProject("NX-P-002", "Sola Residences", "سولا ريزيدنسز", "Sheikh Zayed", egypt.Id, cairo.Id, null, 9_800_000m, 30.0490m, 30.9760m);
        db.Projects.AddRange(ridge, sola);

        db.Properties.AddRange(
            NewProperty("NX-1042", "azure-cove-villa", "Azure Cove Villa", "فيلا أزور كوف", "Soma Bay, Red Sea", "سوما باي، البحر الأحمر", PropertyType.Villa, 32_500_000m, 412m, 4, 5, egypt.Id, redSea.Id, null, null, "https://images.unsplash.com/photo-1600607687920-4e2a09cf159d?auto=format&fit=crop&w=1800&q=85", 26.8490m, 33.9910m),
            NewProperty("NX-1043", "nile-view-residence", "Nile View Residence", "ريزيدنس نايل فيو", "Zamalek, Cairo", "الزمالك، القاهرة", PropertyType.Apartment, 18_750_000m, 238m, 3, 3, egypt.Id, cairo.Id, zamalek.Id, null, "https://images.unsplash.com/photo-1600566753190-17f0baa2a6c3?auto=format&fit=crop&w=1600&q=85", 30.0626m, 31.2197m),
            NewProperty("NX-1044", "palm-hills-penthouse", "Palm Hills Penthouse", "بنتهاوس بالم هيلز", "New Cairo, Cairo", "القاهرة الجديدة", PropertyType.Penthouse, 24_800_000m, 325m, 4, 4, egypt.Id, cairo.Id, newCairo.Id, ridge.Id, "https://images.unsplash.com/photo-1600210492486-724fe5c67fb0?auto=format&fit=crop&w=1600&q=85", 30.0286m, 31.4948m),
            NewProperty("NX-1045", "marassi-seafront-chalet", "Marassi Seafront Chalet", "شاليه مراسي سي فرونت", "North Coast", "الساحل الشمالي", PropertyType.Chalet, 15_900_000m, 176m, 3, 2, egypt.Id, redSea.Id, null, sola.Id, "https://images.unsplash.com/photo-1613977257363-707ba9348227?auto=format&fit=crop&w=1600&q=85", 30.9840m, 28.7430m));

        await db.SaveChangesAsync();
    }

    private static Project NewProject(string reference, string enName, string arName, string address, Guid countryId, Guid cityId, Guid? areaId, decimal startingPrice, decimal latitude, decimal longitude)
    {
        var project = new Project { ReferenceNumber = reference, DeveloperName = "NUVEXA Developments", CountryId = countryId, CityId = cityId, AreaId = areaId, Address = address, Latitude = latitude, Longitude = longitude, StartingPrice = startingPrice, Currency = "EGP", IsFeatured = true, IsPublished = true };
        project.Translations = [
            new ProjectTranslation { ProjectId = project.Id, LanguageCode = "en", Name = enName, Slug = reference == "NX-P-001" ? "the-ridge" : "sola", ShortDescription = "A landmark residential address designed for modern living.", Description = "Thoughtfully designed homes, generous landscapes and a connected community in one exceptional destination." },
            new ProjectTranslation { ProjectId = project.Id, LanguageCode = "ar", Name = arName, Slug = reference == "NX-P-001" ? "the-ridge-ar" : "sola-ar", ShortDescription = "وجهة سكنية مميزة مصممة للحياة العصرية.", Description = "منازل مدروسة ومساحات خضراء رحبة ومجتمع متكامل في وجهة استثنائية واحدة." }
        ];
        return project;
    }

    private static Property NewProperty(string reference, string slug, string enTitle, string arTitle, string enLocation, string arLocation, PropertyType type, decimal price, decimal area, int beds, int baths, Guid countryId, Guid cityId, Guid? areaId, Guid? projectId, string cover, decimal latitude, decimal longitude)
    {
        var property = new Property { ReferenceNumber = reference, ProjectId = projectId, PropertyType = type, ListingPurpose = ListingPurpose.Sale, Status = ListingStatus.Available, Price = price, Currency = "EGP", AreaM2 = area, Bedrooms = beds, Bathrooms = baths, CountryId = countryId, CityId = cityId, AreaId = areaId, Address = enLocation, Latitude = latitude, Longitude = longitude, IsFeatured = true, IsNew = reference is "NX-1044" or "NX-1045" };
        property.Translations = [
            new PropertyTranslation { PropertyId = property.Id, LanguageCode = "en", Title = enTitle, Slug = slug, ShortDescription = enLocation, Description = "A refined residence selected for its architecture, setting and quality of everyday living.", Source = TranslationSource.Manual, ManuallyModified = true },
            new PropertyTranslation { PropertyId = property.Id, LanguageCode = "ar", Title = arTitle, Slug = $"{slug}-ar", ShortDescription = arLocation, Description = "مسكن راقٍ تم اختياره لجودة عمارته وموقعه وتفاصيل الحياة اليومية.", Source = TranslationSource.Manual, ManuallyModified = true }
        ];
        property.Media.Add(new PropertyMedia { PropertyId = property.Id, FilePath = cover, MediaType = "image/jpeg", AltText = enTitle, IsCover = true, Width = 1800, Height = 1200, FileSize = 0 });
        property.Publish("ar");
        return property;
    }

    private static async Task SeedAdministratorAsync(IServiceProvider services, IConfiguration configuration)
    {
        var email = configuration["ADMIN_EMAIL"]; var password = configuration["ADMIN_INITIAL_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        if (await users.FindByEmailAsync(email) is not null) return;
        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true, LockoutEnabled = true };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        await users.AddToRoleAsync(user, "SuperAdmin");
    }
}
