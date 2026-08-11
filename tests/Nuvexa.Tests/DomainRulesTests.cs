using Nuvexa.Domain;

namespace Nuvexa.Tests;

public sealed class DomainRulesTests
{
    [Fact]
    public void Automatic_translation_does_not_overwrite_manual_content()
    {
        var translation = new PropertyTranslation { PropertyId = Guid.NewGuid(), LanguageCode = "en", Title = "Manual title", Slug = "manual-title", Description = "Manual description", Source = TranslationSource.Manual, ManuallyModified = true };
        translation.ApplyAutomatic("Generated title", "Generated description");
        Assert.Equal("Manual title", translation.Title);
        Assert.Equal(TranslationSource.Manual, translation.Source);
    }

    [Fact]
    public void Force_translation_is_explicit_and_can_replace_manual_content()
    {
        var translation = new PropertyTranslation { PropertyId = Guid.NewGuid(), LanguageCode = "en", Title = "Manual", Slug = "manual", Description = "Manual", Source = TranslationSource.Manual, ManuallyModified = true };
        translation.ApplyAutomatic("Generated", "Generated", force: true);
        Assert.Equal("Generated", translation.Title);
        Assert.Equal(TranslationSource.Automatic, translation.Source);
    }

    [Fact]
    public void Publishing_requires_a_cover_image()
    {
        var property = ValidProperty();
        var error = Assert.Throws<InvalidOperationException>(() => property.Publish("ar"));
        Assert.Contains("cover image", error.Message);
    }

    [Fact]
    public void Complete_property_can_be_published()
    {
        var property = ValidProperty();
        property.Media.Add(new PropertyMedia { PropertyId = property.Id, FilePath = "/media/cover.webp", MediaType = "image/webp", IsCover = true });
        property.Publish("ar");
        Assert.True(property.IsPublished); Assert.NotNull(property.PublishedAt);
    }

    private static Property ValidProperty()
    {
        var property = new Property { ReferenceNumber = "NX-TEST", PropertyType = PropertyType.Villa, ListingPurpose = ListingPurpose.Sale, Status = ListingStatus.Available, Price = 10, Currency = "EGP", AreaM2 = 100, CountryId = Guid.NewGuid(), CityId = Guid.NewGuid() };
        property.Translations.Add(new PropertyTranslation { PropertyId = property.Id, LanguageCode = "ar", Title = "فيلا", Slug = "villa", Description = "وصف", Source = TranslationSource.Manual });
        return property;
    }
}
